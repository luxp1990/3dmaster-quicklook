using System.Diagnostics;
using QuickLook.Plugin.ThreeDMaster;

static void Fail(string message) => throw new Exception(message);

static void WriteManifest(string pluginDir, params string[] entries)
{
    File.WriteAllLines(Path.Combine(pluginDir, "files.manifest"), entries);
}

static void CreateDirectoryLink(string linkPath, string targetPath)
{
    if (OperatingSystem.IsWindows())
    {
        var start = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c mklink /J \"{linkPath}\" \"{targetPath}\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        using var process = Process.Start(start) ?? throw new Exception("Failed to start mklink");
        process.WaitForExit();
        if (process.ExitCode != 0 || !Directory.Exists(linkPath))
        {
            throw new Exception("Failed to create directory junction: " + process.StandardError.ReadToEnd());
        }
        return;
    }

    Directory.CreateSymbolicLink(linkPath, targetPath);
}

var root = Path.Combine(Path.GetTempPath(), "ql-cleaner-" + Guid.NewGuid().ToString("N"));
var pluginDir = Path.Combine(root, "plugin");
var outsideDir = Path.Combine(root, "outside");
Directory.CreateDirectory(pluginDir);
Directory.CreateDirectory(outsideDir);
Directory.CreateDirectory(Path.Combine(pluginDir, "nested"));

try
{
    WriteManifest(pluginDir, "QuickLook.Plugin.ThreeDMaster.dll", "keep.dll");
    File.WriteAllText(Path.Combine(pluginDir, "keep.dll"), "keep");
    File.WriteAllText(Path.Combine(pluginDir, "leftover.dll"), "leftover");
    File.WriteAllText(Path.Combine(pluginDir, "notes.txt"), "notes");
    File.WriteAllText(Path.Combine(pluginDir, "nested", "old.dll"), "nested");

    var victim = Path.Combine(outsideDir, "victim.dll");
    File.WriteAllText(victim, "victim");
    CreateDirectoryLink(Path.Combine(pluginDir, "outside-link"), outsideDir);

    PluginFolderCleaner.Clean(pluginDir);

    if (!File.Exists(Path.Combine(pluginDir, "keep.dll")))
        Fail("Manifest-listed DLL was deleted");
    if (File.Exists(Path.Combine(pluginDir, "leftover.dll")))
        Fail("Leftover DLL inside the plugin folder was not deleted");
    if (File.Exists(Path.Combine(pluginDir, "nested", "old.dll")))
        Fail("Leftover DLL in a real subdirectory was not deleted");
    if (!File.Exists(Path.Combine(pluginDir, "notes.txt")))
        Fail("Non DLL/EXE leftover should be left in place");
    if (!File.Exists(victim))
        Fail("Cleanup followed a nested directory link and deleted a file outside the plugin folder");

    Console.WriteLine("PluginFolderCleaner skipped nested reparse points and cleaned real leftovers");

    var realPlugin = Path.Combine(root, "real-plugin");
    var junctionPlugin = Path.Combine(root, "junction-plugin");
    Directory.CreateDirectory(realPlugin);
    WriteManifest(realPlugin, "keep.dll");
    File.WriteAllText(Path.Combine(realPlugin, "keep.dll"), "keep");
    File.WriteAllText(Path.Combine(realPlugin, "stale.exe"), "stale");
    CreateDirectoryLink(junctionPlugin, realPlugin);

    PluginFolderCleaner.Clean(junctionPlugin);

    if (!File.Exists(Path.Combine(realPlugin, "keep.dll")))
        Fail("Cleanup through a plugin-root junction deleted a manifest file");
    if (File.Exists(Path.Combine(realPlugin, "stale.exe")))
        Fail("Cleanup skipped the plugin root when that root itself was a junction");

    Console.WriteLine("PluginFolderCleaner still cleans a plugin folder reached through a root junction");
}
finally
{
    try { Directory.Delete(root, recursive: true); } catch { }
}
