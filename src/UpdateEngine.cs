using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Cache;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace LumiNote
{
    public class ManifestFileEntry
    {
        public string name { get; set; }
        public string sha256 { get; set; }
        public long size { get; set; }
        public string url { get; set; }
        public bool required { get; set; }
    }

    public class UpdateManifestInfo
    {
        public string app { get; set; }
        public string version { get; set; }
        public string released { get; set; }
        public string siteUrl { get; set; }
        public string repoUrl { get; set; }
        public string installerUrl { get; set; }
        public long installerSize { get; set; }
        public string installerSha256 { get; set; }
        public List<string> notes { get; set; }
        public List<string> notes_en { get; set; }
        public List<ManifestFileEntry> files { get; set; }
        public List<string> obsoleteFiles { get; set; }
        public List<string> obsoletePatterns { get; set; }
    }

    public static class UpdateEngine
    {
        public const int DefaultTimeoutMs = 8000;
        public const int DownloadTimeoutMs = 20000;

        public static void EnsureTls12()
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
            }
            catch { }
        }

        // Safe numeric version parser supporting X.Y and legacy X.Y.Z
        public static bool TryParseVersion(string raw, out int major, out int minor, out int patch)
        {
            major = 0; minor = 0; patch = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = raw.Trim().TrimStart('v', 'V');
            string[] parts = s.Split('.');
            if (parts.Length < 2 || parts.Length > 4) return false;
            if (!int.TryParse(parts[0], out major) || major < 0) return false;
            if (!int.TryParse(parts[1], out minor) || minor < 0) return false;
            if (parts.Length >= 3 && (!int.TryParse(parts[2], out patch) || patch < 0)) return false;
            int rev = 0;
            if (parts.Length == 4 && (!int.TryParse(parts[3], out rev) || rev < 0)) return false;
            return true;
        }

        // Returns >0 if a is newer than b; 0 if equal; <0 if a is older than b.
        public static int CompareVersions(string a, string b)
        {
            int a1, a2, a3, b1, b2, b3;
            bool okA = TryParseVersion(a, out a1, out a2, out a3);
            bool okB = TryParseVersion(b, out b1, out b2, out b3);
            if (!okA && !okB) return 0;
            if (!okA) return -1;
            if (!okB) return 1;
            if (a1 != b1) return a1.CompareTo(b1);
            if (a2 != b2) return a2.CompareTo(b2);
            return a3.CompareTo(b3);
        }

        // Strict check that a release URL belongs to exactly targetVer (prevents version mixing!).
        public static bool UrlMatchesVersionTag(string url, string targetVer)
        {
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(targetVer)) return false;
            string marker = "/releases/download/v" + targetVer.Trim().TrimStart('v', 'V') + "/";
            return url.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsValidSha256Hex(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex) || hex.Length != 64) return false;
            for (int i = 0; i < hex.Length; i++)
            {
                char c = hex[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!ok) return false;
            }
            return true;
        }

        // Validates all three invariants: version match, single tag across installerUrl & files[], valid SHA-256 hashes.
        public static bool ValidateManifestIntegrity(UpdateManifestInfo m, string expectedTargetVer, out string errorRu, out string errorEn)
        {
            errorRu = ""; errorEn = "";
            if (m == null || string.IsNullOrWhiteSpace(m.version))
            {
                errorRu = "Пустой или повреждённый манифест обновления.";
                errorEn = "Empty or malformed update manifest.";
                return false;
            }
            int mj, mn, pt;
            if (!TryParseVersion(m.version, out mj, out mn, out pt))
            {
                errorRu = "Некорректный формат версии в манифесте: " + m.version;
                errorEn = "Invalid manifest version format: " + m.version;
                return false;
            }
            if (!string.IsNullOrWhiteSpace(expectedTargetVer) && CompareVersions(m.version, expectedTargetVer) != 0)
            {
                errorRu = string.Format("Несовпадение версии манифеста ({0} вместо {1}).", m.version, expectedTargetVer);
                errorEn = string.Format("Manifest version mismatch ({0} expected {1}).", m.version, expectedTargetVer);
                return false;
            }
            if (!UrlMatchesVersionTag(m.installerUrl, m.version))
            {
                errorRu = "Обновление отклонено: ссылка установщика не соответствует тегу v" + m.version + ".";
                errorEn = "Update rejected: installer URL does not match tag v" + m.version + ".";
                return false;
            }
            if (!IsValidSha256Hex(m.installerSha256))
            {
                errorRu = "Обновление отклонено: отсутствует корректный SHA-256 установщика.";
                errorEn = "Update rejected: missing valid installer SHA-256.";
                return false;
            }
            if (m.files == null || m.files.Count == 0)
            {
                errorRu = "Обновление отклонено: список файлов в манифесте пуст.";
                errorEn = "Update rejected: manifest file list is empty.";
                return false;
            }
            for (int i = 0; i < m.files.Count; i++)
            {
                ManifestFileEntry f = m.files[i];
                if (f == null || string.IsNullOrWhiteSpace(f.name))
                {
                    errorRu = "Обновление отклонено: некорректная запись файла в манифесте.";
                    errorEn = "Update rejected: invalid file entry in manifest.";
                    return false;
                }
                if (f.name.IndexOf("..", StringComparison.Ordinal) >= 0 || f.name.IndexOf('\\') >= 0 || f.name.IndexOf('/') >= 0)
                {
                    errorRu = "Обновление отклонено: недопустимое имя файла " + f.name + ".";
                    errorEn = "Update rejected: unsafe file name " + f.name + ".";
                    return false;
                }
                if (!UrlMatchesVersionTag(f.url, m.version))
                {
                    errorRu = "Обновление отклонено: смешанная версия в ссылке файла " + f.name + ".";
                    errorEn = "Update rejected: version mismatch in file URL for " + f.name + ".";
                    return false;
                }
                if (!IsValidSha256Hex(f.sha256))
                {
                    errorRu = "Обновление отклонено: отсутствует корректный SHA-256 для " + f.name + ".";
                    errorEn = "Update rejected: missing valid SHA-256 for " + f.name + ".";
                    return false;
                }
            }
            return true;
        }

        public static long ComputeRequiredPayloadBytes(UpdateManifestInfo m)
        {
            long total = 0;
            if (m != null)
            {
                if (m.installerSize > 0) total += m.installerSize;
                if (m.files != null)
                {
                    for (int i = 0; i < m.files.Count; i++)
                        if (m.files[i] != null && m.files[i].size > 0) total += m.files[i].size;
                }
            }
            if (total <= 0) total = 2 * 1024 * 1024;
            return total;
        }

        // Requires at least 2.5x payload size free on the drive hosting targetPath.
        public static bool HasSufficientDiskSpace(string targetPath, long payloadBytes, out long availableBytes)
        {
            availableBytes = -1;
            try
            {
                string full = Path.GetFullPath(targetPath);
                string root = Path.GetPathRoot(full);
                if (string.IsNullOrEmpty(root)) return true;
                DriveInfo di = new DriveInfo(root);
                availableBytes = di.AvailableFreeSpace;
                long needed = (long)Math.Ceiling(Math.Max(payloadBytes, 512 * 1024) * 2.5);
                return availableBytes >= needed;
            }
            catch
            {
                return true;
            }
        }

        public static string FetchManifestNoCache(string baseUrl, int timeoutMs, Action<HttpWebRequest> trackReq)
        {
            EnsureTls12();
            string sep = baseUrl.IndexOf('?') >= 0 ? "&" : "?";
            string url = baseUrl + sep + "t=" + DateTime.UtcNow.Ticks;

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = timeoutMs > 0 ? timeoutMs : DefaultTimeoutMs;
            req.ReadWriteTimeout = req.Timeout;
            req.AllowAutoRedirect = true;
            req.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
            req.Headers.Add("Cache-Control", "no-cache, no-store, max-age=0");
            req.Headers.Add("Pragma", "no-cache");
            req.UserAgent = "LumiNote-Updater/" + VersionInfo.Current;
            if (trackReq != null) trackReq(req);

            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                    return sr.ReadToEnd();
            }
            finally
            {
                if (trackReq != null) trackReq(null);
            }
        }

        public static UpdateManifestInfo ParseManifest(string json)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            return ser.Deserialize<UpdateManifestInfo>(json);
        }

        // Streams a file to partPath with cancel/abort support, throttled progress (100-150ms), and cleanup on failure.
        public static void DownloadFileToPart(string url, string partPath, long expectedSize, int timeoutMs,
            Action<HttpWebRequest> trackReq, Func<bool> isCancelled, Action<int, long, long> onProgress)
        {
            EnsureTls12();
            string sep = url.IndexOf('?') >= 0 ? "&" : "?";
            string reqUrl = url + sep + "t=" + DateTime.UtcNow.Ticks;

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(reqUrl);
            req.Method = "GET";
            req.Timeout = timeoutMs > 0 ? timeoutMs : DownloadTimeoutMs;
            req.ReadWriteTimeout = req.Timeout;
            req.AllowAutoRedirect = true;
            req.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
            req.Headers.Add("Cache-Control", "no-cache, no-store, max-age=0");
            req.Headers.Add("Pragma", "no-cache");
            req.UserAgent = "LumiNote-Updater/" + VersionInfo.Current;
            if (trackReq != null) trackReq(req);

            bool completed = false;
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream net = resp.GetResponseStream())
                using (FileStream fs = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    long total = resp.ContentLength > 0 ? resp.ContentLength : expectedSize;
                    byte[] buf = new byte[32768];
                    long done = 0;
                    int lastTick = Environment.TickCount - 200;
                    int read;
                    while ((read = net.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (isCancelled != null && isCancelled())
                        {
                            try { req.Abort(); } catch { }
                            throw new OperationCanceledException("Download cancelled");
                        }
                        fs.Write(buf, 0, read);
                        done += read;

                        int now = Environment.TickCount;
                        if (onProgress != null && (now - lastTick >= 120 || (total > 0 && done >= total)))
                        {
                            lastTick = now;
                            int pct = total > 0 ? (int)Math.Min(100, (done * 100L) / total) : 0;
                            onProgress(pct, done, total);
                        }
                    }
                    fs.Flush();
                    if (onProgress != null) onProgress(100, done, total > 0 ? total : done);
                }
                if (isCancelled != null && isCancelled())
                    throw new OperationCanceledException("Download cancelled");
                completed = true;
            }
            finally
            {
                if (trackReq != null) trackReq(null);
                if (!completed)
                {
                    try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
                }
            }
        }

        public static string ComputeSha256(string filePath)
        {
            using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(64);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static string ComputeSha256Bytes(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                StringBuilder sb = new StringBuilder(64);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static string GetUpdatesRootDir()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "LumiNote", "updates");
        }

        // Cleans old completed update directories inside %LOCALAPPDATA%\LumiNote\updates\, skipping any hosting the running exe.
        public static void CleanupOldUpdateDirs(string updatesRoot, string activeDirToKeep)
        {
            try
            {
                if (string.IsNullOrEmpty(updatesRoot) || !Directory.Exists(updatesRoot)) return;
                string keepNorm = string.IsNullOrEmpty(activeDirToKeep) ? "" : Path.GetFullPath(activeDirToKeep).TrimEnd('\\');
                string curExeDir = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
                foreach (string dir in Directory.GetDirectories(updatesRoot))
                {
                    string norm = Path.GetFullPath(dir).TrimEnd('\\');
                    if (string.Equals(norm, keepNorm, StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(norm, curExeDir, StringComparison.OrdinalIgnoreCase)) continue;
                    if (curExeDir.StartsWith(norm + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                    try { Directory.Delete(dir, true); } catch { }
                }
            }
            catch { }
        }

        public static bool WaitForProcessExit(int pid, int timeoutMs)
        {
            if (pid <= 0) return true;
            try
            {
                Process p = Process.GetProcessById(pid);
                if (p.HasExited) return true;
                return p.WaitForExit(timeoutMs > 0 ? timeoutMs : 15000);
            }
            catch
            {
                return true; // Process already exited
            }
        }

        // Atomic swap of all staged files into installDir with FULL rollback on ANY error (never leaves mixed versions!).
        public static void SwapWithRollback(string installDir, string stagingDir, string[] relativeNames, string oldTag)
        {
            string safeTag = string.IsNullOrWhiteSpace(oldTag) ? "prev" : oldTag.Trim().TrimStart('v', 'V');
            string rollbackDir = Path.Combine(installDir, ".rollback-v" + safeTag + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            List<string> movedOld = new List<string>();
            List<string> movedNew = new List<string>();
            Directory.CreateDirectory(rollbackDir);

            try
            {
                // Step A: Move live files out to rollback (with AV-lock retries)
                for (int i = 0; i < relativeNames.Length; i++)
                {
                    string name = relativeNames[i];
                    string live = Path.Combine(installDir, name);
                    string bak = Path.Combine(rollbackDir, name);
                    if (File.Exists(live))
                    {
                        MoveWithRetry(live, bak, 10, 250);
                        movedOld.Add(name);
                    }
                }

                // Step B: Move ALL verified new files from staging into installDir
                for (int i = 0; i < relativeNames.Length; i++)
                {
                    string name = relativeNames[i];
                    string src = Path.Combine(stagingDir, name);
                    string dst = Path.Combine(installDir, name);
                    MoveWithRetry(src, dst, 10, 250);
                    movedNew.Add(name);
                }
            }
            catch
            {
                // Full rollback: restore EVERY old file and remove any newly placed file!
                for (int i = 0; i < movedNew.Count; i++)
                {
                    try
                    {
                        string dst = Path.Combine(installDir, movedNew[i]);
                        if (File.Exists(dst)) File.Delete(dst);
                    }
                    catch { }
                }
                for (int i = 0; i < movedOld.Count; i++)
                {
                    try
                    {
                        string bak = Path.Combine(rollbackDir, movedOld[i]);
                        string live = Path.Combine(installDir, movedOld[i]);
                        if (File.Exists(bak)) MoveWithRetry(bak, live, 6, 200);
                    }
                    catch { }
                }
                throw;
            }
            finally
            {
                try { if (Directory.Exists(rollbackDir)) Directory.Delete(rollbackDir, true); } catch { }
            }
        }

        private static void MoveWithRetry(string src, string dst, int attempts, int delayMs)
        {
            for (int i = 1; i <= attempts; i++)
            {
                try
                {
                    if (File.Exists(dst)) File.Delete(dst);
                    File.Move(src, dst);
                    return;
                }
                catch (IOException)
                {
                    if (i == attempts) throw;
                    Thread.Sleep(delayMs);
                }
                catch (UnauthorizedAccessException)
                {
                    if (i == attempts) throw;
                    Thread.Sleep(delayMs);
                }
            }
        }

        // Reads FileVersionInfo of installed exe and verifies it matches targetVer (prevents infinite update loops!).
        public static bool VerifyExeFileVersionMatches(string exePath, string expectedVer, out string detectedVersion)
        {
            detectedVersion = "";
            if (!File.Exists(exePath)) return false;
            try
            {
                FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(exePath);
                detectedVersion = !string.IsNullOrWhiteSpace(fvi.FileVersion) ? fvi.FileVersion : (fvi.ProductVersion ?? "");
                return CompareVersions(detectedVersion, expectedVer) == 0;
            }
            catch
            {
                return false;
            }
        }
    }
}
