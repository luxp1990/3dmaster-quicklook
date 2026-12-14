using System;
using System.Reflection;
using System.Threading.Tasks;
using QuickLook.Plugin.ThreeDMaster;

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
