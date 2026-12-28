package com.master202p.luminote;

import android.content.Context;
import android.os.Build;
import android.os.StatFs;
import android.util.DisplayMetrics;
import org.json.JSONArray;
import org.json.JSONObject;
import java.io.BufferedReader;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.InputStreamReader;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.security.MessageDigest;
import java.text.SimpleDateFormat;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Date;
import java.util.HashSet;
import java.util.Iterator;
import java.util.List;
import java.util.Locale;
import java.util.Set;
import java.util.TimeZone;
import java.util.UUID;
import java.util.regex.Pattern;

public final class TelemetryClient {
    public static final String ENDPOINT_URL = "https://master202p-telemetry.master202p.workers.dev/v1/event";
    private static final String APP_NAME = "LumiNote";
    private static final int MAX_EVENTS_PER_DAY = 20;
    private static final int HTTP_TIMEOUT_MS = 4000;
    private static final int MAX_PENDING_FILES = 15;
    private static final int MAX_ACTION_LOG_LINES = 60;
    private static final int BREADCRUMB_LINES = 15;

    private static final Pattern RX_URL = Pattern.compile("(?i)\\b(?:https?|ftp)://[^\\s\"'<>]+");
    private static final Pattern RX_EMAIL = Pattern.compile("(?i)\\b[\\w.+-]+@[\\w-]+\\.[\\w.-]+\\b");
    private static final Pattern RX_IPV4 = Pattern.compile("\\b(?:\\d{1,3}\\.){3}\\d{1,3}\\b");
    private static final Pattern RX_SECRET = Pattern.compile("(?i)(token|apikey|api_key|password|secret|cookie|authorization)\\s*[:=]\\s*[^\\s;,&\"']+");
    private static final Pattern RX_USER_POSIX = Pattern.compile("(?i)(/(?:home|users)/)[^/\\r\\n\"']+");
    private static final Pattern RX_USER_WIN = Pattern.compile("(?i)([a-z]:\\\\Users\\\\)[^\\\\/\\r\\n\"']+");

    private final Context _ctx;
    private final File _queueDir;
    private final File _actionLogFile;
    private final String _appVersion;
    private final long _sessionStartMs;
    private final Object _lock = new Object();
    private final List<String> _actionLog = new ArrayList<String>();
    private final Set<String> _sentFingerprints = new HashSet<String>();

    private volatile boolean _enabled = false;
    private String _installId = "";
    private String _lang = "ru";
    private String _dayKey = "";
    private int _sentToday = 0;
    private int _sessionActionCount = 0;
    private String _lastContextJson = "{}";

    public TelemetryClient(Context ctx, String appVersionXY) {
        _ctx = ctx.getApplicationContext();
        _appVersion = (appVersionXY != null && appVersionXY.length() > 0) ? appVersionXY : "2.6";
        _queueDir = new File(_ctx.getFilesDir(), "telemetry");
        _actionLogFile = new File(_queueDir, "action-log.jsonl");
        _sessionStartMs = System.currentTimeMillis();
    }

    public static String scrub(String input, int maxLen) {
        if (input == null || input.length() == 0) return "";
        String s = input;
        s = RX_URL.matcher(s).replaceAll("<URL>");
        s = RX_EMAIL.matcher(s).replaceAll("<EMAIL>");
        s = RX_SECRET.matcher(s).replaceAll("$1=<REDACTED>");
        s = RX_USER_WIN.matcher(s).replaceAll("$1<USER>");
        s = RX_USER_POSIX.matcher(s).replaceAll("$1<USER>");
        s = RX_IPV4.matcher(s).replaceAll("<IP>");
        s = s.replace('\r', ' ').replace('\n', ' ').trim();
        if (maxLen > 0 && s.length() > maxLen) {
            s = s.substring(0, maxLen) + "...";
        }
        return s;
    }

    public static String scrubMultiline(String input, int maxLen) {
        if (input == null || input.length() == 0) return "";
        String s = input;
        s = RX_URL.matcher(s).replaceAll("<URL>");
        s = RX_EMAIL.matcher(s).replaceAll("<EMAIL>");
        s = RX_SECRET.matcher(s).replaceAll("$1=<REDACTED>");
        s = RX_USER_WIN.matcher(s).replaceAll("$1<USER>");
        s = RX_USER_POSIX.matcher(s).replaceAll("$1<USER>");
        s = RX_IPV4.matcher(s).replaceAll("<IP>");
        if (maxLen > 0 && s.length() > maxLen) {
            s = s.substring(0, maxLen) + "...";
        }
        return s;
    }

    public void init(boolean optIn, String installId, String lang) {
        synchronized (_lock) {
            _enabled = optIn;
            _installId = (installId != null && installId.length() > 0)
                    ? installId
                    : UUID.randomUUID().toString().replace("-", "");
            _lang = "en".equalsIgnoreCase(lang) ? "en" : "ru";
        }
        if (optIn) {
            loadActionLog();
            flushPendingAsync();
        } else {
            clearPendingAndLogs();
        }
    }

    public String setEnabled(boolean optIn) {
        String id;
        synchronized (_lock) {
            _enabled = optIn;
            if (!optIn) {
                _installId = UUID.randomUUID().toString().replace("-", "");
                _actionLog.clear();
                _sessionActionCount = 0;
                _sentFingerprints.clear();
            }
            id = _installId;
        }
        if (!optIn) clearPendingAndLogs();
        return id;
    }

    public boolean isEnabled() {
        return _enabled;
    }

    public String getInstallId() {
        synchronized (_lock) { return _installId; }
    }

    public void setContextJson(String ctxJson) {
        if (ctxJson != null && ctxJson.length() > 0 && ctxJson.length() < 4096) {
            synchronized (_lock) { _lastContextJson = ctxJson; }
        }
    }

    public void setLang(String lang) {
        synchronized (_lock) { _lang = "en".equalsIgnoreCase(lang) ? "en" : "ru"; }
    }

    public void recordAction(String action, boolean ok, long durationMs, String detail) {
        SimpleDateFormat fmt = new SimpleDateFormat("HH:mm:ss'Z'", Locale.US);
        fmt.setTimeZone(TimeZone.getTimeZone("UTC"));
        String ts = fmt.format(new Date());
        String act = scrub(action != null ? action : "action", 36);
        String det = scrub(detail != null ? detail : "", 80);
        String line = ts + " | " + act + " | " + (ok ? "OK" : "FAIL") + " | " + Math.max(0, durationMs) + "ms"
                + (det.length() > 0 ? " | " + det : "");

        boolean persist;
        synchronized (_lock) {
            _actionLog.add(line);
            while (_actionLog.size() > MAX_ACTION_LOG_LINES) _actionLog.remove(0);
            _sessionActionCount++;
            persist = _enabled;
        }

        if (persist) {
            try {
                if (!_queueDir.exists()) _queueDir.mkdirs();
                FileOutputStream fos = new FileOutputStream(_actionLogFile, true);
                fos.write((line + "\n").getBytes("UTF-8"));
                fos.close();
                trimActionLogFile();
            } catch (Throwable ignored) {}
        }
    }

    public List<String> getActionLogSnapshot(int maxLines) {
        synchronized (_lock) {
            int take = Math.max(0, Math.min(maxLines > 0 ? maxLines : MAX_ACTION_LOG_LINES, _actionLog.size()));
            int start = _actionLog.size() - take;
            return new ArrayList<String>(_actionLog.subList(start, _actionLog.size()));
        }
    }

    public String getActionLogText() {
        List<String> lines = getActionLogSnapshot(MAX_ACTION_LOG_LINES);
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < lines.size(); i++) {
            if (i > 0) sb.append('\n');
            sb.append(lines.get(i));
        }
        return sb.toString();
    }

    public String buildEventJson(String eventType, String action, Throwable ex, long durationMs, boolean ok) {
        try {
            JSONObject d = new JSONObject();
            String instId;
            String lang;
            String ctxJson;
            int acts;
            synchronized (_lock) {
                instId = _installId;
                lang = _lang;
                ctxJson = _lastContextJson;
                acts = _sessionActionCount;
            }

            SimpleDateFormat iso = new SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ss'Z'", Locale.US);
            iso.setTimeZone(TimeZone.getTimeZone("UTC"));

            d.put("app", APP_NAME);
            d.put("version", _appVersion);
            d.put("event", eventType);
            d.put("ts_utc", iso.format(new Date()));
            d.put("install_id", instId);
            d.put("os_ver", "Android " + Build.VERSION.RELEASE);
            d.put("arch", is64Bit() ? "x64" : "x86");
            d.put("dotnet", "API-" + Build.VERSION.SDK_INT);
            d.put("lang", lang);
            d.put("action", scrub(action != null ? action : "", 64));
            d.put("duration_ms", Math.max(0, durationMs));
            d.put("ok", ok);

            Runtime rt = Runtime.getRuntime();
            long usedMb = Math.max(1, (rt.totalMemory() - rt.freeMemory()) / (1024L * 1024L));
            d.put("mem_mb", (int) usedMb);
            d.put("free_disk_gb", getFreeDiskGb());

            JSONObject tools = new JSONObject();
            tools.put("platform", "android-webview");
            tools.put("device", primaryAbi() + " / API-" + Build.VERSION.SDK_INT);
            DisplayMetrics dm = _ctx.getResources().getDisplayMetrics();
            if (dm != null && dm.density > 0) {
                int wDp = Math.round(dm.widthPixels / dm.density);
                int hDp = Math.round(dm.heightPixels / dm.density);
                tools.put("screen", wDp + "x" + hDp + "dp");
            }
            if (Build.VERSION.SDK_INT >= 26) {
                try {
                    tools.put("can_install", _ctx.getPackageManager().canRequestPackageInstalls() ? "yes" : "no");
                } catch (Throwable ignored) {}
            }
            long upSec = Math.max(0, (System.currentTimeMillis() - _sessionStartMs) / 1000L);
            tools.put("session", (upSec / 60) + "m" + String.format(Locale.US, "%02d", (upSec % 60)) + "s / " + acts + " acts");

            try {
                JSONObject extra = new JSONObject(ctxJson);
                Iterator<String> it = extra.keys();
                int cnt = tools.length();
                while (it.hasNext() && cnt < 16) {
                    String k = it.next();
                    tools.put(scrub(k, 28), scrub(String.valueOf(extra.opt(k)), 48));
                    cnt++;
                }
            } catch (Throwable ignored) {}
            d.put("tools", tools);

            if (!"start".equals(eventType)) {
                int cap = "log".equals(eventType) ? MAX_ACTION_LOG_LINES : BREADCRUMB_LINES;
                List<String> logLines = getActionLogSnapshot(cap);
                if (logLines.size() > 0) {
                    JSONArray arr = new JSONArray();
                    for (int i = 0; i < logLines.size(); i++) arr.put(logLines.get(i));
                    d.put("action_log", arr);
                }
            }

            if (ex != null) {
                String excType = scrub(ex.getClass().getName(), 120);
                String msg = scrub(ex.getMessage() != null ? ex.getMessage() : "", 400);
                String stack = scrubMultiline(formatStack(ex), 2000);
                d.put("exc_type", excType);
                d.put("message", msg);
                d.put("stack", stack);
                d.put("fingerprint", fingerprint(APP_NAME + "|" + _appVersion + "|" + excType + "|" + topFrame(stack)));
            }

            return d.toString();
        } catch (Throwable t) {
            return "{}";
        }
    }

    public String buildSamplePreviewJson() {
        try {
            JSONObject obj = new JSONObject(buildEventJson("op", "sample_preview", null, 14, true));
            return obj.toString(2);
        } catch (Throwable t) {
            return "{}";
        }
    }

    public void trackEventAsync(final String eventType, final String action, final Throwable ex, final long durationMs, final boolean ok) {
        if (!_enabled) return;
        final String json = buildEventJson(eventType, action, ex, durationMs, ok);
        String fp = "";
        if (ex != null) {
            String stack = scrubMultiline(formatStack(ex), 2000);
            fp = fingerprint(APP_NAME + "|" + _appVersion + "|" + ex.getClass().getName() + "|" + topFrame(stack));
        }
        if (!reserveQuota(fp)) return;

        new Thread(new Runnable() {
            @Override
            public void run() {
                if (!tryPostJson(json)) savePending(json);
            }
        }).start();
    }

    public String saveCrashSync(String action, Throwable ex) {
        recordAction("crash:" + action, false, 0, ex != null ? ex.getClass().getSimpleName() : "crash");
        String json = buildEventJson("crash", action, ex, 0, false);
        if (_enabled) savePending(json);
        return json;
    }

    public void saveSessionSummaryOnStop() {
        int acts;
        boolean on;
        synchronized (_lock) { acts = _sessionActionCount; on = _enabled; }
        if (!on || acts < 2) return;
        savePending(buildEventJson("log", "session_summary", null, 0, true));
    }

    public boolean sendActionLogNow(String action) {
        if (_actionLog.size() == 0) loadActionLog();
        return tryPostJson(buildEventJson("log", action != null && action.length() > 0 ? action : "send_logs", null, 0, true));
    }

    public boolean sendReportNow(String json) {
        return tryPostJson(json);
    }

    public void flushPendingAsync() {
        if (!_enabled) return;
        new Thread(new Runnable() {
            @Override
            public void run() {
                try {
                    if (!_queueDir.exists()) return;
                    File[] files = _queueDir.listFiles();
                    if (files == null) return;
                    Arrays.sort(files);
                    for (int i = 0; i < files.length; i++) {
                        if (!_enabled) break;
                        File f = files[i];
                        if (!f.getName().startsWith("pending-") || !f.getName().endsWith(".json")) continue;
                        String payload = readFileUtf8(f);
                        if (tryPostJson(payload)) {
                            try { f.delete(); } catch (Throwable ignored) {}
                        } else {
                            break;
                        }
                    }
                } catch (Throwable ignored) {}
            }
        }).start();
    }

    public void clearPendingAndLogs() {
        try {
            if (!_queueDir.exists()) return;
            File[] files = _queueDir.listFiles();
            if (files != null) {
                for (int i = 0; i < files.length; i++) {
                    String n = files[i].getName();
                    if (n.startsWith("pending-") || n.equals("action-log.jsonl")) {
                        try { files[i].delete(); } catch (Throwable ignored) {}
                    }
                }
            }
        } catch (Throwable ignored) {}
    }

    private boolean reserveQuota(String fp) {
        synchronized (_lock) {
            SimpleDateFormat dayFmt = new SimpleDateFormat("yyyy-MM-dd", Locale.US);
            dayFmt.setTimeZone(TimeZone.getTimeZone("UTC"));
            String today = dayFmt.format(new Date());
            if (!today.equals(_dayKey)) {
                _dayKey = today;
                _sentToday = 0;
                _sentFingerprints.clear();
            }
            if (_sentToday >= MAX_EVENTS_PER_DAY) return false;
            if (fp != null && fp.length() > 0 && _sentFingerprints.contains(fp)) return false;
            _sentToday++;
            if (fp != null && fp.length() > 0) _sentFingerprints.add(fp);
            return true;
        }
    }

    private boolean tryPostJson(String json) {
        if (json == null || json.length() == 0) return false;
        HttpURLConnection conn = null;
        try {
            byte[] data = json.getBytes("UTF-8");
            if (data.length > 16000) return false;
            conn = (HttpURLConnection) new URL(ENDPOINT_URL).openConnection();
            conn.setRequestMethod("POST");
            conn.setConnectTimeout(HTTP_TIMEOUT_MS);
            conn.setReadTimeout(HTTP_TIMEOUT_MS);
            conn.setDoOutput(true);
            conn.setRequestProperty("Content-Type", "application/json; charset=utf-8");
            conn.setRequestProperty("User-Agent", "Master202p-Telemetry/1.0");
            conn.setFixedLengthStreamingMode(data.length);
            OutputStream os = conn.getOutputStream();
            os.write(data);
            os.flush();
            os.close();
            int code = conn.getResponseCode();
            return code >= 200 && code < 300;
        } catch (Throwable ignored) {
            return false;
        } finally {
            if (conn != null) {
                try { conn.disconnect(); } catch (Throwable ignored) {}
            }
        }
    }

    private void savePending(String json) {
        try {
            if (!_queueDir.exists()) _queueDir.mkdirs();
            File[] files = _queueDir.listFiles();
            if (files != null) {
                List<File> pend = new ArrayList<File>();
                for (int i = 0; i < files.length; i++) {
                    if (files[i].getName().startsWith("pending-")) pend.add(files[i]);
                }
                if (pend.size() >= MAX_PENDING_FILES) {
                    File[] arr = pend.toArray(new File[pend.size()]);
                    Arrays.sort(arr);
                    try { arr[0].delete(); } catch (Throwable ignored) {}
                }
            }
            File out = new File(_queueDir, "pending-" + System.currentTimeMillis() + ".json");
            FileOutputStream fos = new FileOutputStream(out);
            fos.write(json.getBytes("UTF-8"));
            fos.close();
        } catch (Throwable ignored) {}
    }

    private void loadActionLog() {
        try {
            if (!_actionLogFile.exists()) return;
            String text = readFileUtf8(_actionLogFile);
            String[] lines = text.split("\\r?\\n");
            synchronized (_lock) {
                _actionLog.clear();
                int start = Math.max(0, lines.length - MAX_ACTION_LOG_LINES);
                for (int i = start; i < lines.length; i++) {
                    String ln = scrub(lines[i], 180);
                    if (ln.length() > 0) _actionLog.add(ln);
                }
            }
        } catch (Throwable ignored) {}
    }

    private void trimActionLogFile() {
        try {
            if (!_actionLogFile.exists() || _actionLogFile.length() < 12 * 1024) return;
            List<String> snap = getActionLogSnapshot(MAX_ACTION_LOG_LINES);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < snap.size(); i++) sb.append(snap.get(i)).append('\n');
            FileOutputStream fos = new FileOutputStream(_actionLogFile, false);
            fos.write(sb.toString().getBytes("UTF-8"));
            fos.close();
        } catch (Throwable ignored) {}
    }

    private static String readFileUtf8(File f) throws Exception {
        FileInputStream fis = new FileInputStream(f);
        BufferedReader br = new BufferedReader(new InputStreamReader(fis, "UTF-8"));
        StringBuilder sb = new StringBuilder();
        String ln;
        while ((ln = br.readLine()) != null) {
            if (sb.length() > 0) sb.append('\n');
            sb.append(ln);
        }
        br.close();
        return sb.toString();
    }

    private static String formatStack(Throwable ex) {
        StringBuilder sb = new StringBuilder();
        StackTraceElement[] st = ex.getStackTrace();
        int lim = Math.min(st.length, 20);
        for (int i = 0; i < lim; i++) {
            sb.append("at ").append(st[i].toString()).append('\n');
        }
        return sb.toString();
    }

    private static String topFrame(String stack) {
        if (stack == null || stack.length() == 0) return "";
        String[] lines = stack.split("\\r?\\n");
        return lines.length > 0 ? lines[0].trim() : "";
    }

    private static String fingerprint(String raw) {
        try {
            MessageDigest md = MessageDigest.getInstance("SHA-256");
            byte[] b = md.digest(raw.getBytes("UTF-8"));
            StringBuilder sb = new StringBuilder(16);
            for (int i = 0; i < 8; i++) sb.append(String.format(Locale.US, "%02x", b[i] & 0xFF));
            return sb.toString();
        } catch (Throwable t) {
            return "";
        }
    }

    private int getFreeDiskGb() {
        try {
            StatFs sf = new StatFs(_ctx.getFilesDir().getAbsolutePath());
            long bytes = sf.getAvailableBytes();
            return (int) (bytes / (1024L * 1024L * 1024L));
        } catch (Throwable t) {
            return -1;
        }
    }

    private static boolean is64Bit() {
        if (Build.VERSION.SDK_INT >= 21 && Build.SUPPORTED_64_BIT_ABIS != null) {
            return Build.SUPPORTED_64_BIT_ABIS.length > 0;
        }
        return false;
    }

    private static String primaryAbi() {
        if (Build.VERSION.SDK_INT >= 21 && Build.SUPPORTED_ABIS != null && Build.SUPPORTED_ABIS.length > 0) {
            return Build.SUPPORTED_ABIS[0];
        }
        return "arm";
    }
}
