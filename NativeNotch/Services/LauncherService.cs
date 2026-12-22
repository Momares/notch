using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Web.Script.Serialization;

namespace NativeNotch.Services
{
    public class LauncherItem
    {
        public string Id = "";
        public string Name = "";
        public string TargetPath = "";
    }

    public class LauncherService
    {
        public event Action Changed;

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 2097152 };
        private readonly string _filePath;
        public List<LauncherItem> Items { get; private set; }

        public LauncherService()
        {
            _filePath = Path.Combine(AppSettings.GetAppDataDir(), "launcher.json");
            Items = Load();
        }

        public LauncherItem AddPath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return null;
            string full;
            try { full = Path.GetFullPath(rawPath.Trim()); }
            catch { return null; }

            if (!File.Exists(full) && !Directory.Exists(full)) return null;

            for (int i = 0; i < Items.Count; i++)
            {
                if (string.Equals(Items[i].TargetPath, full, StringComparison.OrdinalIgnoreCase))
                    return Items[i];
            }

            string name = Directory.Exists(full)
                ? Path.GetFileName(full.TrimEnd('\\'))
                : Path.GetFileNameWithoutExtension(full);
            if (string.IsNullOrEmpty(name)) name = full;

            LauncherItem item = new LauncherItem {
                Id = Guid.NewGuid().ToString("N"),
                Name = name,
                TargetPath = full
            };
            Items.Add(item);
            Save();
            if (Changed != null) Changed();
            return item;
        }

        public void Rename(string id, string newName)
        {
            string clean = (newName ?? "").Trim();
            if (clean.Length == 0) return;
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].Id == id)
                {
                    Items[i].Name = clean;
                    Save();
                    if (Changed != null) Changed();
                    return;
                }
            }
        }

        public void Remove(string id)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].Id == id)
                {
                    Items.RemoveAt(i);
                    Save();
                    if (Changed != null) Changed();
                    return;
                }
            }
        }

        public void MoveItem(string sourceId, string targetId)
        {
            if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(targetId) || sourceId == targetId) return;
            int from = -1, to = -1;
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].Id == sourceId) from = i;
                if (Items[i].Id == targetId) to = i;
            }
            if (from < 0 || to < 0 || from == to) return;

            LauncherItem item = Items[from];
            Items.RemoveAt(from);
            Items.Insert(to, item);
            Save();
            if (Changed != null) Changed();
        }

        public bool Launch(LauncherItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.TargetPath)) return false;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(item.TargetPath) { UseShellExecute = true };
                if (File.Exists(item.TargetPath))
                {
                    string dir = Path.GetDirectoryName(item.TargetPath);
                    if (!string.IsNullOrEmpty(dir)) psi.WorkingDirectory = dir;
                }
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("Launcher.Launch", "Failed launching " + item.TargetPath, ex);
                return false;
            }
        }

        private List<LauncherItem> Load()
        {
            return SafeStorage.ReadWithRecovery<List<LauncherItem>>(
                _filePath,
                delegate(string raw) {
                    IEnumerable seq = Json.Deserialize<object>(raw) as IEnumerable;
                    List<LauncherItem> list = new List<LauncherItem>();
                    if (seq != null)
                    {
                        foreach (object o in seq)
                        {
                            Dictionary<string, object> d = o as Dictionary<string, object>;
                            if (d == null) continue;
                            LauncherItem it = new LauncherItem();
                            it.Id = d.ContainsKey("Id") ? Convert.ToString(d["Id"]) : Guid.NewGuid().ToString("N");
                            it.Name = d.ContainsKey("Name") ? Convert.ToString(d["Name"]) : "";
                            it.TargetPath = d.ContainsKey("TargetPath") ? Convert.ToString(d["TargetPath"]) : "";
                            if (!string.IsNullOrEmpty(it.TargetPath)) list.Add(it);
                        }
                    }
                    return list;
                },
                delegate { return new List<LauncherItem>(); }
            );
        }

        private void Save()
        {
            try
            {
                List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
                for (int i = 0; i < Items.Count; i++)
                {
                    list.Add(new Dictionary<string, object> {
                        { "Id", Items[i].Id },
                        { "Name", Items[i].Name },
                        { "TargetPath", Items[i].TargetPath }
                    });
                }
                SafeStorage.WriteAllTextAtomic(_filePath, Json.Serialize(list));
            }
            catch (Exception ex)
            {
                AppLogger.Error("Launcher.Save", ex, 30);
            }
        }
    }
}
