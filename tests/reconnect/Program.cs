using System;
using System.Reflection;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using QuickLook.Plugin.ThreeDMaster;

// On Windows the same test apphost can stand in for a mismatched daemon.
if (args.Length > 0 && args[0] == "--unrelated") { Thread.Sleep(30000); return; }
if (args.Length >= 2 && args[0] == "--pipe")
{
    using var server = new NamedPipeServerStream(args[1], PipeDirection.InOut);
    server.WaitForConnection();
    using var reader = new StreamReader(server);
    using var writer = new StreamWriter(server) { AutoFlush = true };
    while (reader.ReadLine() is string line)
        if (line == "VERSION")
            writer.WriteLine("VERSION mismatch-fixture");
    return;
}

// Hold the previous attempt open while a failure handler asks for a retry.
var field = typeof(DaemonClient).GetField("_reconnectTask", BindingFlags.Static | BindingFlags.NonPublic);
var previous = new TaskCompletionSource<bool>();
field.SetValue(null, previous.Task);
DaemonClient.EnsureConnected();
var retry = (Task)field.GetValue(null);
DaemonClient.EnsureConnected();
if (retry == previous.Task || retry.IsCompleted || field.GetValue(null) != retry)
    throw new Exception("Expected one queued retry");
// Invalidate before release so the test never starts an external daemon.
DaemonClient.KillProcess();
previous.SetResult(true);
if (!retry.Wait(3000) || DaemonClient.State != DaemonConnectionState.Dead)
    throw new Exception("Cancelled retry did not finish cleanly");
Console.WriteLine("Reconnect scheduling passed");

var pipe = (int)typeof(DaemonClient).GetField("_pipeGeneration", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
bool? Feed(long generation, string msg, int? source = null)
{
    var parts = msg.Split(' ');
    return DaemonClient.RecordReply(source ?? pipe, generation, parts[0], parts, out _);
}
void Check(bool cond) { if (!cond) throw new Exception("Preview regression"); }
var g = DaemonClient.NextGenerationId();
Check(Feed(g, "LOADED 1 OK") == null);
Check(Feed(g, "ATTACH_FAILED") == false);
Check(Feed(g, "LOADED 1 OK") == null);
var fresh = DaemonClient.NextGenerationId();
Check(Feed(g, "ATTACHED") == null && Feed(fresh, "ATTACHED", pipe - 1) == null);
Check(!DaemonClient.SendClearWait(g, 0)); // destruction of an old HWND after switch
DaemonClient.SendClear(g); // stale plugin-level cleanup must also be ignored
Check(Feed(fresh, "LOADED 2 OK") == null);
Check(Feed(fresh, "ATTACHED") == true);
Check(Feed(fresh, "ATTACHED") == null);
g = DaemonClient.NextGenerationId();
Check(Feed(g, "ATTACHED") == null && Feed(g, "LOADED 3 ERROR invalid model") == false);
g = DaemonClient.NextGenerationId();
Check(Feed(g, "ATTACHED") == null && Feed(g, "LOADED 4 OK") == true);
DaemonClient.SendClear(g);
Check(Feed(g, "ATTACHED") == null);
Console.WriteLine("Tagged attach/load replies passed");

if (OperatingSystem.IsWindows())
{
    var exe = Path.Combine(AppContext.BaseDirectory, "3dmaster-preview.exe");
    File.Copy(Environment.ProcessPath, exe, false);
    try
    {
        using var other = Process.Start(new ProcessStartInfo(exe, "--unrelated") { UseShellExecute = false });
        try
        {
            using var failed = new ManualResetEventSlim(false);
            string observed = null;
            DaemonClient.ConnectionFailed += reason => { observed = reason; failed.Set(); };
            DaemonClient.EnsureConnected();
            Check(failed.Wait(25000) && observed.Contains("version mismatch exceeded"));
            Check(!other.HasExited);
            Console.WriteLine("Three mismatches left the unrelated same-name process alive");
        }
        finally
        {
            DaemonClient.KillProcess();
            if (!other.HasExited) other.Kill();
            other.WaitForExit();
        }
    }
    finally { File.Delete(exe); }
}
