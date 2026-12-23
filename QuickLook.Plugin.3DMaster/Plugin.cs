using System;
using System.IO;
using System.Linq;
using System.Windows;
using QuickLook.Common.Plugin;

namespace QuickLook.Plugin.ThreeDMaster
{
    public class Plugin : IViewer
    {
        private static readonly string[] SupportedExtensions = new[]
        {
            ".step", ".stp",
            ".iges", ".igs",
            ".gltf", ".glb",
            ".3mf",
            ".stl",
            ".obj",
            ".ply",
            ".off",
            ".prt"
        };

        private Model3DViewerHost _host;
        private long _generation;
        private Action<long, bool, string> _loadCallback;
        private Action<string> _connectionFailedCallback;

        public int Priority => 10;

        public void Init()
        {
            // Background pre-warm daemon connection
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    PluginFolderCleaner.Clean();
                }
                catch { }

                try
                {
                    DaemonClient.EnsureConnected();
                }
                catch { }
            });
        }

        public bool CanHandle(string path)
        {
            if (Directory.Exists(path))
                return false;

            string ext = Path.GetExtension(path)?.ToLowerInvariant();
            if (string.IsNullOrEmpty(ext))
                return false;

            return SupportedExtensions.Contains(ext);
        }

        public void Prepare(string path, ContextObject context)
        {
            // 0ms 纯数学屏幕自适应计算，严禁发起阻塞式 IPC 查询
            context.SetPreferredSizeFit(new Size { Width = 1200, Height = 800 }, 0.85d);
        }

        public void View(string path, ContextObject context)
        {
            try
            {
                DaemonClient.EnsureConnected();

                long genId = _generation = DaemonClient.NextGenerationId();
                _host = new Model3DViewerHost
                {
                    GenerationId = genId,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch
                };
                var host = _host;
                context.Title = Path.GetFileName(path);

                bool callbackFired = false;

                _loadCallback = (finishedGenId, ok, errMsg) =>
                {
                    if (finishedGenId != genId) return;
                    callbackFired = true;

                    var disp = _host?.Dispatcher ?? Application.Current?.Dispatcher;
                    if (disp != null && !disp.HasShutdownStarted)
                    {
                        disp.BeginInvoke(new Action(() =>
                        {
                            if (!ReferenceEquals(_host, host)) return;
                            context.IsBusy = false;
                            if (!ok && !string.IsNullOrEmpty(errMsg))
                            {
                                context.Title = $"{Path.GetFileName(path)} ({errMsg})";
                            }
                        }));
                    }
                    else
                    {
                        context.IsBusy = false;
                    }
                };

                Action handleEngineFailed = () =>
                {
                    if (callbackFired) return;
                    callbackFired = true;

                    var disp = _host?.Dispatcher ?? Application.Current?.Dispatcher;
                    Action applyUi = () =>
                    {
                        if (!ReferenceEquals(_host, host)) return;
                        context.IsBusy = false;
                        bool isZh = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
                            .Equals("zh", StringComparison.OrdinalIgnoreCase);
                        string errText = isZh
                            ? "3dmaster 预览引擎启动失败，请检查运行库"
                            : "3dmaster preview engine failed to start, please check runtime libraries";
                        context.Title = $"{Path.GetFileName(path)} ({errText})";
                    };
                    if (disp != null && !disp.HasShutdownStarted)
                    {
                        disp.BeginInvoke(applyUi);
                    }
                    else
                    {
                        applyUi();
                    }
                };

                _connectionFailedCallback = _ => handleEngineFailed();

                DaemonClient.ModelLoadFinished += _loadCallback;
                DaemonClient.ConnectionFailed += _connectionFailedCallback;
                context.ViewerContent = _host;
                DaemonClient.SendLoad(path, genId);

                // 5秒守护进程状态看门狗：防止后台异常退出导致前台无限转圈（兜底）
                System.Threading.Tasks.Task.Delay(5000).ContinueWith(t =>
                {
                    if (!callbackFired && DaemonClient.State == DaemonConnectionState.Dead)
                    {
                        handleEngineFailed();
                    }
                });
            }
            catch (Exception ex)
            {
                bool isZh = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
                    .Equals("zh", StringComparison.OrdinalIgnoreCase);
                context.ViewerContent = new System.Windows.Controls.Label
                {
                    Content = isZh ? $"3dmaster 启动异常: {ex.Message}" : $"3dmaster startup error: {ex.Message}",
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                context.IsBusy = false;
            }
        }

        public void Cleanup()
        {
            if (_loadCallback != null)
            {
                DaemonClient.ModelLoadFinished -= _loadCallback;
                _loadCallback = null;
            }
            if (_connectionFailedCallback != null)
            {
                DaemonClient.ConnectionFailed -= _connectionFailedCallback;
                _connectionFailedCallback = null;
            }

            if (_host != null)
            {
                _host.Dispose();
                _host = null;
            }
            // No unscoped CLEAR when an older or never-shown host is cleaned up.
            DaemonClient.SendClear(_generation);
            _generation = 0;
        }
    }
}
