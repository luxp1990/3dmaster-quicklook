using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace QuickLook.Plugin.ThreeDMaster
{
    public static class PluginFolderCleaner
    {
        public static void Clean()
        {
            try
            {
                string pluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                Clean(pluginDir);
            }
            catch { }
        }

        public static void Clean(string pluginDir)
        {
            try
            {
                if (string.IsNullOrEmpty(pluginDir) || !Directory.Exists(pluginDir))
                    return;

                string manifestPath = Path.Combine(pluginDir, "files.manifest");
                if (!File.Exists(manifestPath))
                    return;

                var manifestEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "files.manifest"
                };

                foreach (string rawLine in File.ReadAllLines(manifestPath, Encoding.UTF8))
                {
                    string entry = rawLine.Trim().Replace('\\', '/').TrimStart('/');
                    if (!string.IsNullOrEmpty(entry))
                    {
                        manifestEntries.Add(entry);
                    }
                }

                string baseDir = pluginDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                                 + Path.DirectorySeparatorChar;

                // EnumerateFiles(..., AllDirectories) follows directory junctions and
                // symlinks, while returned paths still start with pluginDir. Skip
                // nested reparse points so cleanup cannot delete files outside the
                // plugin folder. The plugin root itself may be a junction (Microsoft
                // Store / MSIX installs) and is still cleaned.
                var files = new List<string>();
                CollectFilesSkippingNestedReparsePoints(pluginDir, files, isRoot: true);

                foreach (string filePath in files)
                {
                    if (!filePath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string relPath = filePath.Substring(baseDir.Length).Replace('\\', '/');
                    if (manifestEntries.Contains(relPath))
                        continue;

                    if (filePath.EndsWith(".to_be_deleted", StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Delete(filePath); } catch { }
                        continue;
                    }

                    string ext = Path.GetExtension(filePath);
                    if (string.Equals(ext, ".dll", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            File.Delete(filePath);
                        }
                        catch
                        {
                            try
                            {
                                string dir = Path.GetDirectoryName(filePath);
                                string tombPath = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".to_be_deleted");
                                File.Move(filePath, tombPath);
                            }
                            catch { }
                        }
                    }
                }
            }
            catch { }
        }

        private static void CollectFilesSkippingNestedReparsePoints(string dir, List<string> sink, bool isRoot)
        {
            if (!isRoot && IsReparsePoint(dir))
                return;

            foreach (string file in Directory.EnumerateFiles(dir))
            {
                if (IsReparsePoint(file))
                    continue;
                sink.Add(file);
            }

            foreach (string sub in Directory.EnumerateDirectories(dir))
            {
                if (IsReparsePoint(sub))
                    continue;
                CollectFilesSkippingNestedReparsePoints(sub, sink, isRoot: false);
            }
        }

        private static bool IsReparsePoint(string path)
        {
            try
            {
                return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            }
            catch
            {
                return true;
            }
        }
    }
}
