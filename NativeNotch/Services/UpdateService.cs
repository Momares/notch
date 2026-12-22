using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace NativeNotch.Services
{
    public class UpdateCheckResult
    {
        public bool Success;
        public bool UpdateAvailable;
        public string CurrentVersion = AppVersion.Current;
        public string LatestVersion = "";
        public string ReleaseNotes = "";
        public string ReleasePageUrl = "https://github.com/Momares/notch/releases";
        public string DownloadUrl = "";
        public long ExpectedSizeBytes = 0;
        public string ExpectedSha256 = "";
        public string ErrorMessage = "";
        public bool NoReleasesYet;
    }

    public static class AppVersion
    {
        public const string Current = "1.3.0";
    }

    public class UpdateService
    {
        private const string LatestReleaseApi = "https://api.github.com/repos/Momares/notch/releases/latest";
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4194304 };

        public void CheckForUpdatesAsync(Action<UpdateCheckResult> callback)
        {
            ThreadPool.QueueUserWorkItem(delegate {
                UpdateCheckResult res = CheckNow();
                if (callback != null) callback(res);
            });
        }

        public UpdateCheckResult CheckNow()
        {
            UpdateCheckResult res = new UpdateCheckResult();
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(LatestReleaseApi);
                req.Method = "GET";
                req.UserAgent = "Notch-Windows/" + AppVersion.Current;
                req.Accept = "application/vnd.github+json";
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string body = sr.ReadToEnd();
                    ParseReleaseJson(body, res);
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse httpResp = wex.Response as HttpWebResponse;
                if (httpResp != null && httpResp.StatusCode == HttpStatusCode.NotFound)
                {
                    res.Success = true;
                    res.NoReleasesYet = true;
                    res.UpdateAvailable = false;
                }
                else
                {
                    res.Success = false;
                    res.ErrorMessage = wex.Message;
                    AppLogger.Warn("UpdateService.Check", wex.Message, 30);
                }
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.ErrorMessage = ex.Message;
                AppLogger.Error("UpdateService.Check", ex, 30);
            }
            return res;
        }

        private static void ParseReleaseJson(string body, UpdateCheckResult res)
        {
            Dictionary<string, object> d = Json.Deserialize<Dictionary<string, object>>(body);
            if (d == null)
            {
                res.Success = false;
                res.ErrorMessage = "Invalid GitHub response";
                return;
            }

            string tag = d.ContainsKey("tag_name") ? Convert.ToString(d["tag_name"]) : "";
            string cleanVer = tag.Trim().TrimStart('v', 'V');
            res.LatestVersion = cleanVer;
            res.ReleaseNotes = d.ContainsKey("body") ? Convert.ToString(d["body"]) : "";
            if (d.ContainsKey("html_url")) res.ReleasePageUrl = Convert.ToString(d["html_url"]);

            // Check for embedded SHA-256 hash in release body if published
            Match shaMatch = Regex.Match(res.ReleaseNotes ?? "", @"\b([a-fA-F0-9]{64})\b");
            if (shaMatch.Success) res.ExpectedSha256 = shaMatch.Groups[1].Value.ToLowerInvariant();

            // Locate Notch.exe asset
            if (d.ContainsKey("assets"))
            {
                IEnumerable assets = d["assets"] as IEnumerable;
                if (assets != null)
                {
                    foreach (object ao in assets)
                    {
                        Dictionary<string, object> ad = ao as Dictionary<string, object>;
                        if (ad == null) continue;
                        string name = ad.ContainsKey("name") ? Convert.ToString(ad["name"]) : "";
                        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            res.DownloadUrl = ad.ContainsKey("browser_download_url") ? Convert.ToString(ad["browser_download_url"]) : "";
                            res.ExpectedSizeBytes = ad.ContainsKey("size") ? Convert.ToInt64(ad["size"]) : 0;
                            break;
                        }
                    }
                }
            }

            Version curV, latV;
            if (TryParseSemVer(AppVersion.Current, out curV) && TryParseSemVer(cleanVer, out latV))
            {
                res.UpdateAvailable = latV > curV;
            }
            res.Success = true;
        }

        private static bool TryParseSemVer(string s, out Version v)
        {
            v = new Version(0, 0, 0);
            if (string.IsNullOrWhiteSpace(s)) return false;
            int dash = s.IndexOf('-');
            if (dash > 0) s = s.Substring(0, dash);
            return Version.TryParse(s.Trim(), out v);
        }

        public void DownloadAndVerifyAsync(UpdateCheckResult info, Action<int> onProgress, Action<bool, string, string> onDone)
        {
            ThreadPool.QueueUserWorkItem(delegate {
                if (info == null || string.IsNullOrEmpty(info.DownloadUrl))
                {
                    if (onDone != null) onDone(false, "", "No downloadable .exe asset found in release.");
                    return;
                }

                string tempDir = Path.Combine(Path.GetTempPath(), "NotchUpdate");
                Directory.CreateDirectory(tempDir);
                string destPath = Path.Combine(tempDir, "Notch_" + info.LatestVersion + ".exe");

                try
                {
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(info.DownloadUrl);
                    req.UserAgent = "Notch-Windows/" + AppVersion.Current;
                    req.Timeout = 20000;
                    req.ReadWriteTimeout = 30000;

                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (Stream netStream = resp.GetResponseStream())
                    using (FileStream fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        long total = resp.ContentLength > 0 ? resp.ContentLength : info.ExpectedSizeBytes;
                        byte[] buf = new byte[32768];
                        long readTotal = 0;
                        int lastPct = -1;
                        int n;
                        while ((n = netStream.Read(buf, 0, buf.Length)) > 0)
                        {
                            fs.Write(buf, 0, n);
                            readTotal += n;
                            if (total > 0 && onProgress != null)
                            {
                                int pct = (int)Math.Min(100, (readTotal * 100L) / total);
                                if (pct != lastPct) { lastPct = pct; onProgress(pct); }
                            }
                        }
                    }

                    // 1. Verify exact size if reported by GitHub API
                    FileInfo fi = new FileInfo(destPath);
                    if (fi.Length < 65536 || (info.ExpectedSizeBytes > 0 && fi.Length != info.ExpectedSizeBytes))
                    {
                        TryDelete(destPath);
                        if (onDone != null) onDone(false, "", "Downloaded file size mismatch.");
                        return;
                    }

                    // 2. Verify authentic Windows PE executable header ("MZ" + "PE\0\0")
                    if (!IsValidWindowsPeExecutable(destPath))
                    {
                        TryDelete(destPath);
                        if (onDone != null) onDone(false, "", "Downloaded file is not a valid Windows executable.");
                        return;
                    }

                    // 3. Verify SHA-256 checksum if release provided one
                    if (!string.IsNullOrEmpty(info.ExpectedSha256))
                    {
                        string actual = ComputeSha256(destPath);
                        if (!string.Equals(actual, info.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
                        {
                            TryDelete(destPath);
                            if (onDone != null) onDone(false, "", "SHA-256 verification failed.");
                            return;
                        }
                    }

                    if (onDone != null) onDone(true, destPath, "");
                }
                catch (Exception ex)
                {
                    TryDelete(destPath);
                    AppLogger.Error("UpdateService.Download", ex, 10);
                    if (onDone != null) onDone(false, "", ex.Message);
                }
            });
        }

        public bool ApplyVerifiedUpdateAndRestart(string verifiedNewExePath)
        {
            if (string.IsNullOrEmpty(verifiedNewExePath) || !File.Exists(verifiedNewExePath)) return false;
            if (!IsValidWindowsPeExecutable(verifiedNewExePath)) return false;

            try
            {
                string currentExe = Assembly.GetExecutingAssembly().Location;
                string batPath = Path.Combine(Path.GetTempPath(), "NotchUpdate", "apply_update.cmd");
                int pid = Process.GetCurrentProcess().Id;

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("@echo off");
                sb.AppendLine(":waitloop");
                sb.AppendLine("tasklist /FI \"PID eq " + pid + "\" 2>NUL | find /I \"" + pid + "\" >NUL");
                sb.AppendLine("if \"%ERRORLEVEL%\"==\"0\" (");
                sb.AppendLine("  timeout /t 1 /nobreak >NUL");
                sb.AppendLine("  goto waitloop");
                sb.AppendLine(")");
                sb.AppendLine("copy /Y \"" + verifiedNewExePath + "\" \"" + currentExe + "\" >NUL");
                sb.AppendLine("start \"\" \"" + currentExe + "\"");
                sb.AppendLine("del /Q \"" + verifiedNewExePath + "\" >NUL 2>&1");
                sb.AppendLine("del \"%~f0\" >NUL 2>&1");

                File.WriteAllText(batPath, sb.ToString(), Encoding.ASCII);
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c \"" + batPath + "\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("UpdateService.Apply", ex, 0);
                return false;
            }
        }

        private static bool IsValidWindowsPeExecutable(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (BinaryReader br = new BinaryReader(fs))
                {
                    if (fs.Length < 256) return false;
                    if (br.ReadByte() != 'M' || br.ReadByte() != 'Z') return false;
                    fs.Seek(0x3C, SeekOrigin.Begin);
                    int peOffset = br.ReadInt32();
                    if (peOffset <= 0 || peOffset + 4 > fs.Length) return false;
                    fs.Seek(peOffset, SeekOrigin.Begin);
                    return br.ReadByte() == 'P' && br.ReadByte() == 'E' && br.ReadByte() == 0 && br.ReadByte() == 0;
                }
            }
            catch { return false; }
        }

        private static string ComputeSha256(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (SHA256Managed sha = new SHA256Managed())
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(64);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static void TryDelete(string p)
        {
            try { if (File.Exists(p)) File.Delete(p); } catch { }
        }
    }
}
