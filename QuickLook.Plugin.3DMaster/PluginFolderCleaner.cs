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

                foreach (string filePath in Directory.EnumerateFiles(pluginDir, "*", SearchOption.AllDirectories))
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
    }
}
