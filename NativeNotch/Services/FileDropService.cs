using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;

namespace NativeNotch.Services
{
    public class FileDropItem
    {
        public string Path = "";
        public string Name = "";
        public bool IsDirectory = false;
        public long SizeBytes = 0;
        public string TypeLabel = "";
        public bool Exists = true;
    }

    public class FileDropService
    {
        public event Action Changed;

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 2097152 };
        private readonly string _filePath;
        private readonly AppSettings _settings;
        public List<FileDropItem> Items { get; private set; }

        public FileDropService(AppSettings settings)
        {
            _settings = settings;
            _filePath = System.IO.Path.Combine(AppSettings.GetAppDataDir(), "filedrop.json");
            Items = new List<FileDropItem>();
            if (_settings.PersistFileDrop)
            {
                Load();
            }
        }

        public int Count { get { return Items.Count; } }

        public int AddPaths(IEnumerable<string> paths)
        {
            if (paths == null) return 0;
            int added = 0;
            foreach (string raw in paths)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string full;
                try { full = System.IO.Path.GetFullPath(raw.Trim()); }
                catch { continue; }

                bool isDir = Directory.Exists(full);
                bool isFile = !isDir && File.Exists(full);
                if (!isDir && !isFile) continue;

                // Prevent duplicate paths
                bool dup = false;
                for (int i = 0; i < Items.Count; i++)
                {
                    if (string.Equals(Items[i].Path, full, StringComparison.OrdinalIgnoreCase))
                    {
                        dup = true;
                        break;
                    }
                }
                if (dup) continue;

                FileDropItem item = BuildItem(full);
                Items.Insert(0, item);
                added++;
            }

            if (added > 0)
            {
                PersistIfEnabled();
                if (Changed != null) Changed();
            }
            return added;
        }

        private static FileDropItem BuildItem(string fullPath)
        {
            bool isDir = Directory.Exists(fullPath);
            bool isFile = !isDir && File.Exists(fullPath);
            string name = System.IO.Path.GetFileName(fullPath.TrimEnd('\\'));
            if (string.IsNullOrEmpty(name)) name = fullPath;

            long size = 0;
            if (isFile)
            {
                try { size = new FileInfo(fullPath).Length; } catch { }
            }

            string ext = isDir ? "" : (System.IO.Path.GetExtension(fullPath) ?? "").TrimStart('.').ToUpperInvariant();
            return new FileDropItem {
                Path = fullPath,
                Name = name,
                IsDirectory = isDir,
                SizeBytes = size,
                TypeLabel = isDir ? "Folder" : (string.IsNullOrEmpty(ext) ? "File" : ext),
                Exists = isDir || isFile
            };
        }

        public void RefreshExistence()
        {
            bool anyChanged = false;
            for (int i = 0; i < Items.Count; i++)
            {
                FileDropItem it = Items[i];
                bool nowExists = it.IsDirectory ? Directory.Exists(it.Path) : File.Exists(it.Path);
                if (it.Exists != nowExists)
                {
                    it.Exists = nowExists;
                    anyChanged = true;
                }
                if (nowExists && !it.IsDirectory)
                {
                    try { it.SizeBytes = new FileInfo(it.Path).Length; } catch { }
                }
            }
            if (anyChanged && Changed != null) Changed();
        }

        public void Remove(string path)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (string.Equals(Items[i].Path, path, StringComparison.OrdinalIgnoreCase))
                {
                    Items.RemoveAt(i);
                    PersistIfEnabled();
                    if (Changed != null) Changed();
                    return;
                }
            }
        }

        public void Clear()
        {
            if (Items.Count == 0) return;
            Items.Clear();
            PersistIfEnabled();
            if (Changed != null) Changed();
        }

        public string[] GetExistingPaths()
        {
            List<string> valid = new List<string>();
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].IsDirectory ? Directory.Exists(Items[i].Path) : File.Exists(Items[i].Path))
                    valid.Add(Items[i].Path);
            }
            return valid.ToArray();
        }

        public bool OpenItem(string path)
        {
            if (!File.Exists(path) && !Directory.Exists(path)) return false;
            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("FileDrop.Open", ex, 10);
                return false;
            }
        }

        public bool RevealInExplorer(string path)
        {
            if (!File.Exists(path) && !Directory.Exists(path)) return false;
            try
            {
                Process.Start("explorer.exe", "/select,\"" + path + "\"");
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("FileDrop.Reveal", ex, 10);
                return false;
            }
        }

        public static string FormatSize(long bytes, bool isFa)
        {
            string s;
            if (bytes < 1024) s = bytes + " B";
            else if (bytes < 1024L * 1024L) s = (bytes / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " KB";
            else if (bytes < 1024L * 1024L * 1024L) s = (bytes / (1024.0 * 1024.0)).ToString("0.1", CultureInfo.InvariantCulture) + " MB";
            else s = (bytes / (1024.0 * 1024.0 * 1024.0)).ToString("0.2", CultureInfo.InvariantCulture) + " GB";
            return isFa ? JalaliHelper.ToFaDigits(s) : s;
        }

        public void PersistIfEnabled()
        {
            if (!_settings.PersistFileDrop)
            {
                try { if (File.Exists(_filePath)) File.Delete(_filePath); } catch { }
                return;
            }
            try
            {
                List<string> paths = new List<string>();
                for (int i = 0; i < Items.Count; i++) paths.Add(Items[i].Path);
                SafeStorage.WriteAllTextAtomic(_filePath, Json.Serialize(paths));
            }
            catch (Exception ex)
            {
                AppLogger.Error("FileDrop.Save", ex, 30);
            }
        }

        private void Load()
        {
            List<string> paths = SafeStorage.ReadWithRecovery<List<string>>(
                _filePath,
                delegate(string raw) {
                    IEnumerable seq = Json.Deserialize<object>(raw) as IEnumerable;
                    List<string> res = new List<string>();
                    if (seq != null)
                    {
                        foreach (object o in seq)
                        {
                            string p = Convert.ToString(o);
                            if (!string.IsNullOrEmpty(p)) res.Add(p);
                        }
                    }
                    return res;
                },
                delegate { return new List<string>(); }
            );

            Items.Clear();
            for (int i = 0; i < paths.Count; i++)
            {
                Items.Add(BuildItem(paths[i]));
            }
        }
    }
}
