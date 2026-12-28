using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace QuickLook.Plugin.ThreeDMaster
{
    public enum DaemonConnectionState
    {
        Dead,
        Reconnecting,
        Connected
    }

    public static class DaemonClient
    {
        // 发版时由 release.yml 从 tag 自动改写
        public const string PluginVersion = "1.2.10";
        private static readonly string PipeName = "3dmaster_quicklook_" + PluginVersion.Replace('.', '_') + "_" + Guid.NewGuid().ToString("N");
        private static readonly object _syncLock = new object();

        private static DaemonConnectionState _state = DaemonConnectionState.Dead;
        private static Process _daemonProcess;
        private static NamedPipeClientStream _pipeStream;
        private static StreamWriter _writer;
        private static StreamReader _reader;
        private static CancellationTokenSource _cts;
        private static int _pipeGeneration;
        private static long _generationCounter;
        private static bool _attached, _loaded, _reported;

        // 单飞重连控制
        private static Task _reconnectTask;

        // 会话恢复意图缓存（锁内更新）
        private static IntPtr _lastAttachHwnd = IntPtr.Zero;
        private static string _lastLoadPath = null;
        private static long _lastLoadGenId = 0;
        private static int _lastResizeW = 0;
        private static int _lastResizeH = 0;

        // CLEARED 同步回执信号
        private static TaskCompletionSource<bool> _clearedTcs;

        // VERSION 同步回执信号与连续异版自愈计数
        private static TaskCompletionSource<string> _versionTcs;
        private static int _versionMismatchCount;

        public static event Action<long, bool, string> ModelLoadFinished;
        public static event Action<string> ConnectionFailed;

        public static DaemonConnectionState State
        {
            get
            {
                lock (_syncLock) return _state;
            }
        }

        public static long NextGenerationId()
        {
            lock (_syncLock)
            {
                _lastLoadGenId = ++_generationCounter;
                _lastAttachHwnd = IntPtr.Zero;
                _lastLoadPath = null;
                _lastResizeW = _lastResizeH = 0;
                _attached = _loaded = _reported = false;
                return _generationCounter;
            }
        }

        public static void EnsureConnected()
        {
            lock (_syncLock)
            {
                if (_state == DaemonConnectionState.Connected && _pipeStream != null && _pipeStream.IsConnected)
                    return;

                TriggerReconnect_Locked();
            }
        }

        private static string MarkDeadCore_Locked(string reason)
        {
            bool transitioned = _state != DaemonConnectionState.Dead;
            Debug.WriteLine($"[DaemonClient] MarkDeadCore: {reason}");
            _state = DaemonConnectionState.Dead;

            try { _cts?.Cancel(); } catch { }
            try { _writer?.Dispose(); } catch { }
            try { _reader?.Dispose(); } catch { }
            try { _pipeStream?.Dispose(); } catch { }

            _writer = null;
            _reader = null;
            _pipeStream = null;
            _cts = null;

            var pendingClear = _clearedTcs;
            _clearedTcs = null;
            pendingClear?.TrySetResult(false);

            var pendingVersion = _versionTcs;
            _versionTcs = null;
            pendingVersion?.TrySetResult(null);

            return transitioned ? (reason ?? string.Empty) : null;
        }

        private static void TriggerReconnect_Locked()
        {
            if (_state == DaemonConnectionState.Reconnecting)
                return;

            _state = DaemonConnectionState.Reconnecting;
            int targetGen = unchecked(++_pipeGeneration);

            // A failure callback can request another connection before its task returns.
            // Serialize attempts without losing that request. Caller holds _syncLock.
            var previous = _reconnectTask ?? Task.CompletedTask;
            _reconnectTask = previous.ContinueWith(_ => DoReconnectWork(targetGen),
                CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }

        private static void DoReconnectWork(int currentGen)
        {
            Process oldProc = null;
            lock (_syncLock)
            {
                if (_pipeGeneration != currentGen || _state != DaemonConnectionState.Reconnecting)
                    return;
                oldProc = _daemonProcess;
                _daemonProcess = null;
            }

            // 锁外安全终止残留进程
            StopOwnedProcess(oldProc);

            // 锁外启动守护进程并重连管道（最多 5 次快速重试，单次间隔 50ms）
            NamedPipeClientStream newStream = null;
            StreamWriter newWriter = null;
            StreamReader newReader = null;
            CancellationTokenSource newCts = null;
            Process newProc = null;
            bool connectSuccess = false;

            for (int attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    StopOwnedProcess(newProc);
                    newProc = null;
                    newProc = StartDaemonProcess();

                    for (int retry = 0; retry < 6; retry++)
                    {
                        try
                        {
                            newStream = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
                            newStream.Connect(500);
                            newWriter = new StreamWriter(newStream, new UTF8Encoding(false)) { AutoFlush = true };
                            newReader = new StreamReader(newStream, Encoding.UTF8);
                            newCts = new CancellationTokenSource();
                            connectSuccess = true;
                            break;
                        }
                        catch
                        {
                            newStream?.Dispose();
                            newStream = null;
                            if (newProc != null && newProc.HasExited)
                            {
                                break;
                            }
                            Thread.Sleep(60);
                        }
                    }

                    if (connectSuccess) break;
                    if (newProc != null && newProc.HasExited)
                    {
                        Debug.WriteLine("[DaemonClient] Daemon process exited during connect; aborting retries");
                        break;
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[DaemonClient] Reconnect attempt {attempt} failed: {ex.Message}");
                    if (newProc != null && newProc.HasExited)
                    {
                        break;
                    }
                    Thread.Sleep(150);
                }
            }

            if (!connectSuccess)
            {
                StopOwnedProcess(newProc);
                string failedReason = null;
                lock (_syncLock)
                {
                    if (_pipeGeneration == currentGen)
                    {
                        failedReason = MarkDeadCore_Locked("Failed to reconnect after retries");
                    }
                }
                if (failedReason != null)
                {
                    ConnectionFailed?.Invoke(failedReason);
                }
                return;
            }

            // 连接成功，回填状态并在锁内按顺序重放上下文意图，防止与并发 SendCommand 交错
            string replayFailedReason = null;
            TaskCompletionSource<string> versionTcs = null;

            lock (_syncLock)
            {
                if (_pipeGeneration != currentGen || _state != DaemonConnectionState.Reconnecting)
                {
                    StopOwnedProcess(newProc);
                    // 已有更新的世代启动，丢弃当前连接
                    try { newWriter.Dispose(); } catch { }
                    try { newReader.Dispose(); } catch { }
                    try { newStream.Dispose(); } catch { }
                    try { newCts.Dispose(); } catch { }
                    return;
                }

                _daemonProcess = newProc;
                _pipeStream = newStream;
                _writer = newWriter;
                _reader = newReader;
                _cts = newCts;
                _state = DaemonConnectionState.Connected;

                // 提取需要重放的意图并在锁内写入，保证与 SendCommand 互斥及顺序性
                _attached = _loaded = _reported = false;
                IntPtr replayAttach = _lastAttachHwnd;
                string replayLoadPath = _lastLoadPath;
                long replayLoadGen = _lastLoadGenId;
                int replayW = _lastResizeW;
                int replayH = _lastResizeH;

                try
                {
                    if (replayAttach != IntPtr.Zero)
                    {
                        newWriter.WriteLine($"ATTACH {replayLoadGen} 0x{replayAttach.ToInt64():X}");
                    }
                    if (!string.IsNullOrEmpty(replayLoadPath))
                    {
                        newWriter.WriteLine($"LOAD {replayLoadGen} {replayLoadPath}");
                    }
                    if (replayW > 0 && replayH > 0)
                    {
                        newWriter.WriteLine($"RESIZE {replayW} {replayH}");
                    }

                    versionTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _versionTcs = versionTcs;
                    newWriter.WriteLine("VERSION");

                    _ = Task.Run(() => ReadLoop(newReader, currentGen, newCts.Token));
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[DaemonClient] Error replaying intent: {ex.Message}");
                    replayFailedReason = MarkDeadCore_Locked("Replay intent exception");
                }
            }

            if (replayFailedReason != null)
            {
                ConnectionFailed?.Invoke(replayFailedReason);
                return;
            }

            if (versionTcs != null)
            {
                _ = Task.Run(() => VerifyDaemonVersionAsync(currentGen, versionTcs, newCts.Token));
            }
        }

        private static async Task VerifyDaemonVersionAsync(int expectedGen, TaskCompletionSource<string> versionTcs, CancellationToken ct)
        {
            try
            {
                Task completed = await Task.WhenAny(versionTcs.Task, Task.Delay(800, ct)).ConfigureAwait(false);
                if (ct.IsCancellationRequested)
                    return;

                if (completed != versionTcs.Task)
                {
                    // 超时无回执则不处理、照常工作
                    lock (_syncLock)
                    {
                        if (ReferenceEquals(_versionTcs, versionTcs))
                            _versionTcs = null;
                    }
                    return;
                }

                string remoteVersion = await versionTcs.Task.ConfigureAwait(false);
                if (string.IsNullOrEmpty(remoteVersion))
                    return;

                int mismatchCount;
                lock (_syncLock)
                {
                    if (_pipeGeneration != expectedGen || _state != DaemonConnectionState.Connected)
                        return;
                    if (string.Equals(remoteVersion, PluginVersion, StringComparison.Ordinal))
                    {
                        _versionMismatchCount = 0;
                        return;
                    }
                    mismatchCount = ++_versionMismatchCount;
                }

                Debug.WriteLine($"[DaemonClient] Daemon version mismatch: expected '{PluginVersion}', got '{remoteVersion}'.");

                if (mismatchCount > 2)
                {
                    string failedReason = null;
                    Process owned = null;
                    lock (_syncLock)
                    {
                        if (_pipeGeneration == expectedGen && _state == DaemonConnectionState.Connected)
                        {
                            owned = _daemonProcess;
                            _daemonProcess = null;
                            failedReason = MarkDeadCore_Locked($"Daemon version mismatch exceeded retry limit: expected {PluginVersion}, got {remoteVersion}");
                        }
                    }
                    StopOwnedProcess(owned);
                    if (failedReason != null)
                    {
                        ConnectionFailed?.Invoke(failedReason);
                    }
                    return;
                }

                // Wait for the connection attempt before replacing its daemon.
                Task prevReconnect;
                lock (_syncLock)
                {
                    prevReconnect = _reconnectTask;
                }
                if (prevReconnect != null && !prevReconnect.IsCompleted)
                {
                    try { await prevReconnect.ConfigureAwait(false); } catch { }
                }

                lock (_syncLock)
                {
                    if (_pipeGeneration != expectedGen || _state != DaemonConnectionState.Connected)
                        return;

                    MarkDeadCore_Locked($"Daemon version mismatch: expected {PluginVersion}, got {remoteVersion}");
                    // The reconnect worker takes the original Process.Start handle.
                    // Never look up or terminate daemons by name or PID.
                    TriggerReconnect_Locked();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DaemonClient] VerifyDaemonVersionAsync error: {ex.Message}");
            }
        }

        private static void StopOwnedProcess(Process process)
        {
            if (process == null) return;
            try
            {
                if (!process.HasExited) { process.Kill(); process.WaitForExit(500); }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            finally { process.Dispose(); }
        }

        private static Process StartDaemonProcess()
        {
            string exePath = ResolveExecutablePath();
            if (!File.Exists(exePath))
            {
                throw new FileNotFoundException($"Cannot locate 3dmaster-preview.exe at '{exePath}'");
            }

            string uiLang = System.Globalization.CultureInfo.CurrentUICulture.Name;
            if (string.IsNullOrWhiteSpace(uiLang)) uiLang = "auto";

            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = $"--pipe {PipeName} --lang {uiLang}",
                WorkingDirectory = Path.GetDirectoryName(exePath),
                UseShellExecute = false,
                CreateNoWindow = true
            };

            string exeDir = Path.GetDirectoryName(exePath);
            string curPath = Environment.GetEnvironmentVariable("PATH") ?? "";
            psi.EnvironmentVariables["PATH"] = $"{exeDir};{Path.Combine(exeDir, "platforms")};{curPath}";
            psi.EnvironmentVariables["QT_QPA_PLATFORM_PLUGIN_PATH"] = Path.Combine(exeDir, "platforms");

            return Process.Start(psi);
        }

        private static string ResolveExecutablePath()
        {
            string pluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string localExe = Path.Combine(pluginDir, "3dmaster-preview.exe");
            if (File.Exists(localExe))
                return localExe;

            string subExe = Path.Combine(pluginDir, "3dmaster-native", "3dmaster-preview.exe");
            if (File.Exists(subExe))
                return subExe;

            return localExe;
        }

        public static void SendAttach(IntPtr hwnd, long generationId)
        {
            lock (_syncLock)
            {
                if (generationId != _lastLoadGenId) return;
                _lastAttachHwnd = hwnd;
                SendCommand($"ATTACH {generationId} 0x{hwnd.ToInt64():X}");
            }
        }

        public static void SendLoad(string filePath, long generationId)
        {
            lock (_syncLock)
            {
                if (generationId != _lastLoadGenId) return;
                _lastLoadPath = filePath;
                SendCommand($"LOAD {generationId} {filePath}");
            }
        }

        public static void SendResize(int width, int height, long generationId)
        {
            lock (_syncLock)
            {
                if (generationId != _lastLoadGenId) return;
                _lastResizeW = width;
                _lastResizeH = height;
                SendCommand($"RESIZE {width} {height}");
            }
        }

        public static void SendClear(long generationId)
        {
            lock (_syncLock)
            {
                if (generationId <= 0 || generationId != _lastLoadGenId) return;
                _lastAttachHwnd = IntPtr.Zero;
                _lastLoadPath = null;
                _lastLoadGenId = 0;
                if (_state != DaemonConnectionState.Connected)
                {
                    // 未连接时没有可清的远端状态，不要为了发 CLEAR 反而把守护进程重新拉起来
                    return;
                }
                SendCommand("CLEAR");
            }
        }

        public static bool SendClearWait(long generationId, int timeoutMs = 200)
        {
            TaskCompletionSource<bool> tcs;
            lock (_syncLock)
            {
                if (generationId != _lastLoadGenId) return false;
                _lastAttachHwnd = IntPtr.Zero;
                _lastLoadPath = null;
                _lastLoadGenId = 0;
                if (_state != DaemonConnectionState.Connected)
                {
                    return false;
                }
                tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _clearedTcs = tcs;
                SendCommand("CLEAR");
            }

            try
            {
                return tcs.Task.Wait(timeoutMs) && tcs.Task.Result;
            }
            catch
            {
                return false;
            }
        }

        public static void SendPing()
        {
            SendCommand("PING");
        }

        private static void SendCommand(string cmd)
        {
            string failedReason = null;
            lock (_syncLock)
            {
                if (_state == DaemonConnectionState.Connected && _writer != null && _pipeStream != null && _pipeStream.IsConnected)
                {
                    try
                    {
                        _writer.WriteLine(cmd);
                        return;
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"[DaemonClient] SendCommand write error: {ex.Message}");
                        failedReason = MarkDeadCore_Locked(ex.Message);
                    }
                }

                // 未连接或写失败，触发单飞重连
                TriggerReconnect_Locked();
            }

            if (failedReason != null)
            {
                ConnectionFailed?.Invoke(failedReason);
            }
        }

        private static async Task ReadLoop(StreamReader reader, int boundGeneration, CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested && reader != null)
                {
                    string line = await reader.ReadLineAsync().ConfigureAwait(false);
                    if (line == null) break; // EOF 管道断开

                    line = line.Trim();
                    if (string.IsNullOrEmpty(line)) continue;

                    string[] parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 0) continue;

                    string cmd = parts[0].ToUpperInvariant();

                    if (cmd == "CLEARED")
                    {
                        TaskCompletionSource<bool> tcs;
                        lock (_syncLock)
                        {
                            if (boundGeneration != _pipeGeneration) continue;
                            tcs = _clearedTcs;
                            _clearedTcs = null;
                        }
                        tcs?.TrySetResult(true);
                    }
                    else if (cmd == "VERSION" && parts.Length >= 2)
                    {
                        TaskCompletionSource<string> tcs;
                        lock (_syncLock)
                        {
                            if (boundGeneration != _pipeGeneration) continue;
                            tcs = _versionTcs;
                            _versionTcs = null;
                        }
                        tcs?.TrySetResult(parts[1]);
                    }
                    else if (parts.Length >= 2 && long.TryParse(parts[1], out long genId))
                    {
                        bool? result;
                        string error;
                        lock (_syncLock)
                            result = RecordReply(boundGeneration, genId, cmd, parts, out error);
                        if (result.HasValue)
                            ModelLoadFinished?.Invoke(genId, result.Value, error);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DaemonClient] ReadLoop error: {ex.Message}");
            }
            finally
            {
                string failedReason = null;
                lock (_syncLock)
                {
                    // 仅当世代匹配时标记为 Dead，防止旧循环晚退误杀新连接
                    if (_pipeGeneration == boundGeneration && _state == DaemonConnectionState.Connected)
                    {
                        failedReason = MarkDeadCore_Locked("ReadLoop EOF or disconnected");
                    }
                }
                if (failedReason != null)
                {
                    ConnectionFailed?.Invoke(failedReason);
                }
            }
        }

        // Caller holds _syncLock. A reply belongs to one pipe and one preview.
        internal static bool? RecordReply(int pipe, long gen, string cmd, string[] parts, out string error)
        {
            error = null;
            if (pipe != _pipeGeneration || gen <= 0 || gen != _lastLoadGenId || _reported) return null;
            if (cmd == "ATTACH_FAILED") error = "Preview window could not be attached";
            else if (cmd == "ATTACHED") _attached = true;
            else if (cmd == "LOADED" && parts.Length >= 3)
            {
                if (parts[2] == "OK") _loaded = true;
                else error = parts.Length > 3 ? string.Join(" ", parts, 3, parts.Length - 3) : "Model load failed";
            }
            else return null;
            if (error == null && !(_attached && _loaded)) return null;
            _reported = true;
            return error == null;
        }

        public static void KillProcess()
        {
            Process procToKill = null;
            string failedReason = null;
            lock (_syncLock)
            {
                failedReason = MarkDeadCore_Locked("Explicit KillProcess");
                ++_pipeGeneration;
                _lastLoadGenId = 0;
                procToKill = _daemonProcess;
                _daemonProcess = null;
                _lastAttachHwnd = IntPtr.Zero;
                _lastLoadPath = null;
            }

            if (failedReason != null)
            {
                ConnectionFailed?.Invoke(failedReason);
            }

            StopOwnedProcess(procToKill);
        }
    }
}
