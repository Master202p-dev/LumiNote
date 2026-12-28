using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace LumiNote
{
    public static class TelemetryClient
    {
        public const string DefaultEndpointUrl = "https://master202p-telemetry.master202p.workers.dev/v1/event";
        private const int MAX_EVENTS_PER_DAY = 20;
        private const int HTTP_TIMEOUT_MS = 4000;
        private const int MAX_PENDING_FILES = 15;
        private const int MAX_ACTION_LOG_LINES = 60;
        private const int BREADCRUMB_LINES = 15;

        private static readonly object _sync = new object();
        private static readonly HashSet<string> _sentFingerprints = new HashSet<string>();
        private static readonly List<string> _actionLog = new List<string>();
        private static readonly DateTime _sessionStartUtc = DateTime.UtcNow;

        private static string _appName = "LumiNote";
        private static string _appVersion = "2.6";
        private static string _endpointUrl = DefaultEndpointUrl;
        private static string _lang = "ru";
        private static bool _enabled;
        private static string _installId = "";
        private static int _sentToday;
        private static string _dayKey = "";
        private static int _sessionActionCount;
        private static Func<Dictionary<string, object>> _contextProvider;

        public static bool IsEnabled { get { lock (_sync) { return _enabled; } } }
        public static string InstallId { get { lock (_sync) { return _installId; } } }

        public static string QueueDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    _appName, "telemetry");
            }
        }

        public static string ActionLogPath
        {
            get { return Path.Combine(QueueDir, "action-log.jsonl"); }
        }

        public static void SetContextProvider(Func<Dictionary<string, object>> provider)
        {
            lock (_sync) { _contextProvider = provider; }
        }

        public static void SetLang(string lang)
        {
            lock (_sync) { _lang = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ru"; }
        }

        public static void Init(string appName, string appVersionXY, string endpointUrl, bool optIn, string installId, string lang)
        {
            lock (_sync)
            {
                _appName = string.IsNullOrEmpty(appName) ? "LumiNote" : appName;
                _appVersion = string.IsNullOrEmpty(appVersionXY) ? VersionInfo.Current : appVersionXY;
                _endpointUrl = string.IsNullOrEmpty(endpointUrl) ? DefaultEndpointUrl : endpointUrl;
                _enabled = optIn;
                _installId = string.IsNullOrEmpty(installId) ? Guid.NewGuid().ToString("N") : installId;
                _lang = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ru";
            }
            if (optIn)
            {
                LoadActionLogFromDisk();
                FlushPendingAsync();
            }
            else
            {
                ClearPendingAndLogs();
            }
        }

        public static void SetEnabled(bool optIn, out string newInstallId)
        {
            lock (_sync)
            {
                _enabled = optIn;
                if (!optIn)
                {
                    _installId = Guid.NewGuid().ToString("N");
                    _actionLog.Clear();
                    _sessionActionCount = 0;
                    _sentFingerprints.Clear();
                }
                newInstallId = _installId;
            }
            if (!optIn) ClearPendingAndLogs();
        }

        public static void RecordAction(string action, bool ok, long durationMs, string detail)
        {
            string ts = DateTime.UtcNow.ToString("HH:mm:ssZ");
            string safeAct = TelemetryScrubber.Clean(action ?? "action", 36);
            string safeDet = TelemetryScrubber.Clean(detail ?? "", 80);
            string line = string.Format("{0} | {1} | {2} | {3}ms{4}",
                ts, safeAct, ok ? "OK" : "FAIL", Math.Max(0, durationMs),
                string.IsNullOrEmpty(safeDet) ? "" : (" | " + safeDet));

            bool shouldPersist;
            lock (_sync)
            {
                _actionLog.Add(line);
                while (_actionLog.Count > MAX_ACTION_LOG_LINES) _actionLog.RemoveAt(0);
                _sessionActionCount++;
                shouldPersist = _enabled;
            }

            if (shouldPersist)
            {
                try
                {
                    Directory.CreateDirectory(QueueDir);
                    File.AppendAllText(ActionLogPath, line + Environment.NewLine, new UTF8Encoding(false));
                    TrimActionLogFile();
                }
                catch { }
            }
        }

        public static List<string> GetActionLogSnapshot(int maxLines)
        {
            lock (_sync)
            {
                int take = Math.Max(0, Math.Min(maxLines > 0 ? maxLines : MAX_ACTION_LOG_LINES, _actionLog.Count));
                int start = _actionLog.Count - take;
                List<string> copy = new List<string>(take);
                for (int i = start; i < _actionLog.Count; i++) copy.Add(_actionLog[i]);
                return copy;
            }
        }

        public static string FormatSessionStats()
        {
            TimeSpan up = DateTime.UtcNow - _sessionStartUtc;
            int acts;
            lock (_sync) { acts = _sessionActionCount; }
            return string.Format("{0}m{1:00}s / {2} acts", (int)up.TotalMinutes, up.Seconds, acts);
        }

        private static Dictionary<string, object> SafeCollectContext()
        {
            Func<Dictionary<string, object>> fn;
            lock (_sync) { fn = _contextProvider; }
            Dictionary<string, object> ctx = null;
            if (fn != null)
            {
                try { ctx = fn(); } catch { ctx = null; }
            }
            if (ctx == null) ctx = new Dictionary<string, object>();
            if (!ctx.ContainsKey("platform")) ctx["platform"] = "windows-wpf";
            if (!ctx.ContainsKey("session")) ctx["session"] = FormatSessionStats();

            Dictionary<string, object> clean = new Dictionary<string, object>();
            int n = 0;
            foreach (KeyValuePair<string, object> kv in ctx)
            {
                if (n >= 16) break;
                string k = TelemetryScrubber.Clean(kv.Key ?? "", 28);
                string v = TelemetryScrubber.Clean(kv.Value != null ? kv.Value.ToString() : "", 48);
                if (!string.IsNullOrEmpty(k)) { clean[k] = v; n++; }
            }
            return clean;
        }

        public static string BuildEventJson(string eventType, string action, Exception ex, long durationMs, bool ok, Dictionary<string, object> extraTools)
        {
            string appName, appVer, instId, lang;
            lock (_sync)
            {
                appName = _appName;
                appVer = _appVersion;
                instId = _installId;
                lang = _lang;
            }

            Dictionary<string, object> d = new Dictionary<string, object>();
            d["app"] = appName;
            d["version"] = appVer;
            d["event"] = eventType; // start | op | error | crash | log
            d["ts_utc"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            d["install_id"] = instId;
            d["os_ver"] = Environment.OSVersion.Version.ToString();
            d["arch"] = Environment.Is64BitOperatingSystem ? "x64" : "x86";
            d["dotnet"] = Environment.Version.ToString();
            d["lang"] = lang;
            d["action"] = TelemetryScrubber.Clean(action ?? "", 64);
            d["duration_ms"] = Math.Max(0, durationMs);
            d["ok"] = ok;
            d["mem_mb"] = (int)(Process.GetCurrentProcess().WorkingSet64 / (1024L * 1024L));
            d["free_disk_gb"] = GetFreeDiskGb();

            Dictionary<string, object> tools = SafeCollectContext();
            if (extraTools != null)
            {
                foreach (KeyValuePair<string, object> kv in extraTools)
                {
                    if (tools.Count >= 16) break;
                    string k = TelemetryScrubber.Clean(kv.Key ?? "", 28);
                    string v = TelemetryScrubber.Clean(kv.Value != null ? kv.Value.ToString() : "", 48);
                    if (!string.IsNullOrEmpty(k)) tools[k] = v;
                }
            }
            d["tools"] = tools;

            int logCap = eventType == "log" ? MAX_ACTION_LOG_LINES : BREADCRUMB_LINES;
            List<string> logLines = GetActionLogSnapshot(logCap);
            if (eventType != "start" && logLines.Count > 0)
            {
                d["action_log"] = logLines;
            }

            if (ex != null)
            {
                string excType = TelemetryScrubber.Clean(ex.GetType().FullName ?? "Exception", 120);
                string msg = TelemetryScrubber.Clean(ex.Message ?? "", 400);
                string stack = TelemetryScrubber.CleanMultiline(ex.StackTrace ?? "", 2000);
                d["exc_type"] = excType;
                d["message"] = msg;
                d["stack"] = stack;
                d["fingerprint"] = ComputeFingerprint(appName + "|" + appVer + "|" + excType + "|" + TopFrame(stack));
            }

            JavaScriptSerializer js = new JavaScriptSerializer();
            return js.Serialize(d);
        }

        public static string BuildSamplePreviewJson()
        {
            Dictionary<string, object> sampleTools = SafeCollectContext();
            string raw = BuildEventJson("op", "sample_preview", null, 18, true, sampleTools);
            try
            {
                JavaScriptSerializer js = new JavaScriptSerializer();
                Dictionary<string, object> obj = js.Deserialize<Dictionary<string, object>>(raw);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("{");
                int i = 0;
                foreach (KeyValuePair<string, object> kv in obj)
                {
                    i++;
                    string val = js.Serialize(kv.Value);
                    sb.Append("  \"").Append(kv.Key).Append("\": ").Append(val);
                    sb.AppendLine(i < obj.Count ? "," : "");
                }
                sb.Append("}");
                return sb.ToString();
            }
            catch { return raw; }
        }

        public static void TrackEventAsync(string eventType, string action, Exception ex, long durationMs, bool ok, Dictionary<string, object> tools)
        {
            if (!IsEnabled || string.IsNullOrEmpty(_endpointUrl)) return;
            string json = BuildEventJson(eventType, action, ex, durationMs, ok, tools);
            string fp = "";
            if (ex != null)
            {
                string cleanStack = TelemetryScrubber.CleanMultiline(ex.StackTrace ?? "", 2000);
                fp = ComputeFingerprint(_appName + "|" + _appVersion + "|" + (ex.GetType().FullName ?? "Exception") + "|" + TopFrame(cleanStack));
            }
            if (!ReserveQuota(fp)) return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                if (!TryPostJson(json)) SavePending(json);
            });
        }

        public static string SaveCrashForNextLaunch(string action, Exception ex, Dictionary<string, object> tools)
        {
            RecordAction("crash:" + (action ?? "fatal"), false, 0, ex != null ? ex.GetType().Name : "crash");
            string json = BuildEventJson("crash", action, ex, 0, false, tools);
            if (IsEnabled) SavePending(json);
            return json;
        }

        public static void SaveSessionSummaryOnExit()
        {
            int acts;
            bool on;
            lock (_sync) { acts = _sessionActionCount; on = _enabled; }
            if (!on || acts < 2) return;
            string json = BuildEventJson("log", "session_summary", null, 0, true, null);
            SavePending(json);
        }

        public static bool SendActionLogNow(string action)
        {
            LoadActionLogFromDiskIfEmpty();
            string json = BuildEventJson("log", string.IsNullOrEmpty(action) ? "send_logs" : action, null, 0, true, null);
            return TryPostJson(json);
        }

        public static bool SendReportNow(string json)
        {
            return TryPostJson(json);
        }

        public static void FlushPendingAsync()
        {
            if (!IsEnabled || string.IsNullOrEmpty(_endpointUrl)) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (!Directory.Exists(QueueDir)) return;
                    string[] files = Directory.GetFiles(QueueDir, "pending-*.json");
                    Array.Sort(files);
                    for (int i = 0; i < files.Length; i++)
                    {
                        if (!IsEnabled) break;
                        string payload = File.ReadAllText(files[i], Encoding.UTF8);
                        if (TryPostJson(payload))
                        {
                            try { File.Delete(files[i]); } catch { }
                        }
                        else break;
                    }
                }
                catch { }
            });
        }

        public static void ClearPendingAndLogs()
        {
            try
            {
                if (!Directory.Exists(QueueDir)) return;
                string[] files = Directory.GetFiles(QueueDir, "pending-*.json");
                for (int i = 0; i < files.Length; i++)
                {
                    try { File.Delete(files[i]); } catch { }
                }
                if (File.Exists(ActionLogPath))
                {
                    try { File.Delete(ActionLogPath); } catch { }
                }
            }
            catch { }
        }

        private static void LoadActionLogFromDisk()
        {
            try
            {
                if (!File.Exists(ActionLogPath)) return;
                string[] lines = File.ReadAllLines(ActionLogPath, Encoding.UTF8);
                lock (_sync)
                {
                    _actionLog.Clear();
                    int start = Math.Max(0, lines.Length - MAX_ACTION_LOG_LINES);
                    for (int i = start; i < lines.Length; i++)
                    {
                        if (!string.IsNullOrWhiteSpace(lines[i])) _actionLog.Add(TelemetryScrubber.Clean(lines[i], 180));
                    }
                }
            }
            catch { }
        }

        private static void LoadActionLogFromDiskIfEmpty()
        {
            bool empty;
            lock (_sync) { empty = _actionLog.Count == 0; }
            if (empty) LoadActionLogFromDisk();
        }

        private static void TrimActionLogFile()
        {
            try
            {
                if (!File.Exists(ActionLogPath)) return;
                FileInfo fi = new FileInfo(ActionLogPath);
                if (fi.Length < 12 * 1024) return;
                string[] lines = File.ReadAllLines(ActionLogPath, Encoding.UTF8);
                if (lines.Length <= MAX_ACTION_LOG_LINES) return;
                List<string> tail = new List<string>(MAX_ACTION_LOG_LINES);
                for (int i = lines.Length - MAX_ACTION_LOG_LINES; i < lines.Length; i++) tail.Add(lines[i]);
                File.WriteAllLines(ActionLogPath, tail.ToArray(), new UTF8Encoding(false));
            }
            catch { }
        }

        private static bool ReserveQuota(string fp)
        {
            lock (_sync)
            {
                string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
                if (_dayKey != today) { _dayKey = today; _sentToday = 0; _sentFingerprints.Clear(); }
                if (_sentToday >= MAX_EVENTS_PER_DAY) return false;
                if (!string.IsNullOrEmpty(fp) && _sentFingerprints.Contains(fp)) return false;
                _sentToday++;
                if (!string.IsNullOrEmpty(fp)) _sentFingerprints.Add(fp);
                return true;
            }
        }

        private static bool TryPostJson(string json)
        {
            if (string.IsNullOrEmpty(_endpointUrl) || string.IsNullOrEmpty(json)) return false;
            byte[] data = Encoding.UTF8.GetBytes(json);
            if (data.Length > 16000) return false;
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(_endpointUrl);
                req.Method = "POST";
                req.ContentType = "application/json; charset=utf-8";
                req.Timeout = HTTP_TIMEOUT_MS;
                req.ReadWriteTimeout = HTTP_TIMEOUT_MS;
                req.UserAgent = "Master202p-Telemetry/1.0";
                req.ContentLength = data.Length;
                using (Stream st = req.GetRequestStream()) st.Write(data, 0, data.Length);
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    int code = (int)resp.StatusCode;
                    return code >= 200 && code < 300;
                }
            }
            catch (Exception ex)
            {
                LogDebugOnce(ex.Message);
                return false;
            }
        }

        private static string _lastDbgMsg = "";
        private static void LogDebugOnce(string msg)
        {
            try
            {
                if (!IsEnabled || msg == _lastDbgMsg) return;
                _lastDbgMsg = msg;
                Directory.CreateDirectory(QueueDir);
                File.AppendAllText(Path.Combine(QueueDir, "telemetry-debug.log"),
                    DateTime.UtcNow.ToString("o") + " " + TelemetryScrubber.Clean(msg, 200) + Environment.NewLine,
                    new UTF8Encoding(false));
            }
            catch { }
        }

        private static void SavePending(string json)
        {
            try
            {
                Directory.CreateDirectory(QueueDir);
                string[] existing = Directory.GetFiles(QueueDir, "pending-*.json");
                if (existing.Length >= MAX_PENDING_FILES)
                {
                    Array.Sort(existing);
                    try { File.Delete(existing[0]); } catch { }
                }
                string path = Path.Combine(QueueDir, "pending-" + DateTime.UtcNow.Ticks + ".json");
                File.WriteAllText(path, json, new UTF8Encoding(false));
            }
            catch { }
        }

        private static string TopFrame(string stack)
        {
            if (string.IsNullOrEmpty(stack)) return "";
            string[] lines = stack.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return lines.Length > 0 ? lines[0].Trim() : "";
        }

        private static string ComputeFingerprint(string raw)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] b = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
                StringBuilder sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++) sb.Append(b[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static int GetFreeDiskGb()
        {
            try
            {
                string root = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
                DriveInfo di = new DriveInfo(root);
                return (int)(di.AvailableFreeSpace / (1024L * 1024L * 1024L));
            }
            catch { return -1; }
        }
    }
}
