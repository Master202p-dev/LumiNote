package com.master202p.luminote;

import android.app.Activity;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageInfo;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Color;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.util.Base64;
import android.view.View;
import android.view.Window;
import android.view.WindowInsetsController;
import android.view.WindowManager;
import android.webkit.JavascriptInterface;
import android.webkit.ValueCallback;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.io.BufferedReader;
import java.net.HttpURLConnection;
import java.net.URL;
import java.util.Locale;

public final class MainActivity extends Activity {
    private static final String VIRTUAL_HOST = "app.luminote.local";
    private static final String START_URL = "https://" + VIRTUAL_HOST + "/index.html";
    private static final int REQ_PICK_IMAGE = 1001;
    private static final int REQ_IMPORT_FILE = 1002;
    private static final String MANIFEST_URL = "https://master202p-dev.github.io/LumiNote/manifest.json";

    private WebView _webView;
    private TelemetryClient _telemetry;
    private File _storeFile;
    private File _settingsFile;
    private File _exportsDir;
    private String _appVersion = "2.6";

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);

        try {
            PackageInfo pi = getPackageManager().getPackageInfo(getPackageName(), 0);
            if (pi != null && pi.versionName != null && pi.versionName.length() > 0) {
                _appVersion = pi.versionName;
            }
        } catch (Throwable ignored) {}

        _storeFile = new File(getFilesDir(), "notes.json");
        _settingsFile = new File(getFilesDir(), "settings.json");
        _exportsDir = new File(getCacheDir(), "exports");
        _telemetry = new TelemetryClient(this, _appVersion);

        final Thread.UncaughtExceptionHandler prevHandler = Thread.getDefaultUncaughtExceptionHandler();
        Thread.setDefaultUncaughtExceptionHandler(new Thread.UncaughtExceptionHandler() {
            @Override
            public void uncaughtException(Thread t, Throwable e) {
                try { _telemetry.saveCrashSync("android_uncaught", e); } catch (Throwable ignored) {}
                if (prevHandler != null) prevHandler.uncaughtException(t, e);
            }
        });

        applySystemBars(false);

        _webView = new WebView(this);
        _webView.setBackgroundColor(Color.parseColor("#111113"));
        _webView.setOverScrollMode(View.OVER_SCROLL_NEVER);

        WebSettings ws = _webView.getSettings();
        ws.setJavaScriptEnabled(true);
        ws.setDomStorageEnabled(true);
        ws.setDatabaseEnabled(true);
        ws.setAllowFileAccess(false);
        ws.setAllowContentAccess(false);
        ws.setLoadWithOverviewMode(true);
        ws.setUseWideViewPort(true);
        ws.setSupportZoom(false);
        ws.setBuiltInZoomControls(false);
        ws.setDisplayZoomControls(false);
        ws.setMediaPlaybackRequiresUserGesture(false);
        ws.setUserAgentString("Mozilla/5.0 (Linux; Android " + Build.VERSION.RELEASE + "; Mobile) Chrome/131.0.0.0 Mobile Safari/537.36");

        _webView.setWebChromeClient(new WebChromeClient());
        _webView.setWebViewClient(new WebViewClient() {
            @Override
            public WebResourceResponse shouldInterceptRequest(WebView view, WebResourceRequest request) {
                Uri uri = request.getUrl();
                if (uri != null && VIRTUAL_HOST.equalsIgnoreCase(uri.getHost())) {
                    return serveLocalAsset(uri.getPath());
                }
                return super.shouldInterceptRequest(view, request);
            }

            @Override
            public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
                Uri uri = request.getUrl();
                if (uri == null) return false;
                if (VIRTUAL_HOST.equalsIgnoreCase(uri.getHost())) return false;
                String scheme = uri.getScheme();
                if ("http".equalsIgnoreCase(scheme) || "https".equalsIgnoreCase(scheme)) {
                    try {
                        startActivity(new Intent(Intent.ACTION_VIEW, uri));
                    } catch (Throwable ignored) {}
                    return true;
                }
                return true;
            }
        });

        _webView.addJavascriptInterface(new LumiBridge(), "LumiNative");
        setContentView(_webView);
        _webView.loadUrl(START_URL);
    }

    private WebResourceResponse serveLocalAsset(String rawPath) {
        String p = (rawPath == null || rawPath.length() == 0 || "/".equals(rawPath)) ? "index.html" : rawPath;
        while (p.startsWith("/")) p = p.substring(1);
        if (p.contains("..") || p.contains("\\")) {
            return new WebResourceResponse("text/plain", "UTF-8", 403, "Forbidden", null, new ByteArrayInputStream(new byte[0]));
        }
        String assetPath = "www/" + p;
        try {
            InputStream is = getAssets().open(assetPath);
            String mime = guessMime(p);
            WebResourceResponse resp = new WebResourceResponse(mime, "UTF-8", is);
            if (Build.VERSION.SDK_INT >= 21) {
                java.util.Map<String, String> headers = new java.util.HashMap<String, String>();
                headers.put("Access-Control-Allow-Origin", "*");
                headers.put("Cache-Control", "no-store");
                resp.setResponseHeaders(headers);
            }
            return resp;
        } catch (Throwable t) {
            return new WebResourceResponse("text/plain", "UTF-8", 404, "Not Found", null, new ByteArrayInputStream("Not Found".getBytes()));
        }
    }

    private static String guessMime(String path) {
        String low = path.toLowerCase(Locale.US);
        if (low.endsWith(".html")) return "text/html";
        if (low.endsWith(".js")) return "application/javascript";
        if (low.endsWith(".css")) return "text/css";
        if (low.endsWith(".json")) return "application/json";
        if (low.endsWith(".png")) return "image/png";
        if (low.endsWith(".jpg") || low.endsWith(".jpeg")) return "image/jpeg";
        if (low.endsWith(".svg")) return "image/svg+xml";
        if (low.endsWith(".webp")) return "image/webp";
        return "application/octet-stream";
    }

    private void applySystemBars(final boolean isLight) {
        runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    Window w = getWindow();
                    w.addFlags(WindowManager.LayoutParams.FLAG_DRAWS_SYSTEM_BAR_BACKGROUNDS);
                    int bg = Color.parseColor(isLight ? "#F5F5F7" : "#111113");
                    int nav = Color.parseColor(isLight ? "#FFFFFF" : "#151518");
                    if (Build.VERSION.SDK_INT >= 21) {
                        w.setStatusBarColor(bg);
                        w.setNavigationBarColor(nav);
                    }
                    if (_webView != null) _webView.setBackgroundColor(bg);
                    View decor = w.getDecorView();
                    if (Build.VERSION.SDK_INT >= 30) {
                        WindowInsetsController ic = decor.getWindowInsetsController();
                        if (ic != null) {
                            int mask = WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS | WindowInsetsController.APPEARANCE_LIGHT_NAVIGATION_BARS;
                            ic.setSystemBarsAppearance(isLight ? mask : 0, mask);
                        }
                    } else if (Build.VERSION.SDK_INT >= 23) {
                        int flags = decor.getSystemUiVisibility();
                        if (isLight) {
                            flags |= View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR;
                            if (Build.VERSION.SDK_INT >= 26) flags |= View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR;
                        } else {
                            flags &= ~View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR;
                            if (Build.VERSION.SDK_INT >= 26) flags &= ~View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR;
                        }
                        decor.setSystemUiVisibility(flags);
                    }
                } catch (Throwable ignored) {}
            }
        });
    }

    @Override
    protected void onStop() {
        super.onStop();
        try {
            if (_webView != null) {
                _webView.evaluateJavascript("if(window.LumiApp&&window.LumiApp.onBackground){window.LumiApp.onBackground();}", null);
            }
            _telemetry.saveSessionSummaryOnStop();
        } catch (Throwable ignored) {}
    }

    @Override
    public void onBackPressed() {
        if (_webView == null) {
            super.onBackPressed();
            return;
        }
        _webView.evaluateJavascript("(window.LumiApp&&window.LumiApp.handleBack)?window.LumiApp.handleBack():false", new ValueCallback<String>() {
            @Override
            public void onReceiveValue(String value) {
                if (!"true".equals(value)) {
                    runOnUiThread(new Runnable() {
                        @Override
                        public void run() {
                            finish();
                        }
                    });
                }
            }
        });
    }

    @Override
    protected void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (resultCode != RESULT_OK || data == null || data.getData() == null) return;
        Uri uri = data.getData();

        if (requestCode == REQ_PICK_IMAGE) {
            try {
                InputStream is = getContentResolver().openInputStream(uri);
                Bitmap bmp = BitmapFactory.decodeStream(is);
                if (is != null) is.close();
                if (bmp == null) return;
                int maxSide = 1280;
                int bw = bmp.getWidth();
                int bh = bmp.getHeight();
                if (bw > maxSide || bh > maxSide) {
                    float scale = Math.min((float) maxSide / bw, (float) maxSide / bh);
                    bmp = Bitmap.createScaledBitmap(bmp, Math.max(1, Math.round(bw * scale)), Math.max(1, Math.round(bh * scale)), true);
                }
                ByteArrayOutputStream baos = new ByteArrayOutputStream();
                bmp.compress(Bitmap.CompressFormat.JPEG, 82, baos);
                String dataUrl = "data:image/jpeg;base64," + Base64.encodeToString(baos.toByteArray(), Base64.NO_WRAP);
                callJs("window.LumiApp && window.LumiApp.onPhotoPicked(" + quoteJs(dataUrl) + ")");
            } catch (Throwable t) {
                _telemetry.recordAction("photo_pick", false, 0, t.getClass().getSimpleName());
            }
        } else if (requestCode == REQ_IMPORT_FILE) {
            try {
                InputStream is = getContentResolver().openInputStream(uri);
                BufferedReader br = new BufferedReader(new InputStreamReader(is, "UTF-8"));
                StringBuilder sb = new StringBuilder();
                String ln;
                while ((ln = br.readLine()) != null) {
                    if (sb.length() > 0) sb.append('\n');
                    sb.append(ln);
                }
                br.close();
                callJs("window.LumiApp && window.LumiApp.onFileImported(" + quoteJs(sb.toString()) + ")");
            } catch (Throwable t) {
                _telemetry.recordAction("file_import", false, 0, t.getClass().getSimpleName());
            }
        }
    }

    private void callJs(final String js) {
        runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (_webView != null) _webView.evaluateJavascript(js, null);
            }
        });
    }

    private static String quoteJs(String s) {
        if (s == null) return "\"\"";
        StringBuilder sb = new StringBuilder(s.length() + 16);
        sb.append('"');
        for (int i = 0; i < s.length(); i++) {
            char c = s.charAt(i);
            if (c == '\\') sb.append("\\\\");
            else if (c == '"') sb.append("\\\"");
            else if (c == '\n') sb.append("\\n");
            else if (c == '\r') sb.append("\\r");
            else if (c == '\t') sb.append("\\t");
            else if (c == '\u2028') sb.append("\\u2028");
            else if (c == '\u2029') sb.append("\\u2029");
            else sb.append(c);
        }
        sb.append('"');
        return sb.toString();
    }

    private void writeAtomic(File target, String content) throws Exception {
        File tmp = new File(target.getParentFile(), target.getName() + ".tmp");
        FileOutputStream fos = new FileOutputStream(tmp, false);
        fos.write(content.getBytes("UTF-8"));
        fos.flush();
        fos.close();
        if (target.exists()) target.delete();
        tmp.renameTo(target);
    }

    private String readText(File f) {
        if (!f.exists()) return "";
        try {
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
        } catch (Throwable t) {
            return "";
        }
    }

    private String sanitizeFileName(String name) {
        if (name == null || name.length() == 0) return "luminote-export.txt";
        String cleaned = name.replaceAll("[^a-zA-Z0-9._-]", "_");
        if (cleaned.length() > 64) cleaned = cleaned.substring(0, 64);
        if (cleaned.length() == 0) cleaned = "luminote-export.txt";
        return cleaned;
    }

    private final class LumiBridge {
        @JavascriptInterface
        public String getAppVersion() { return _appVersion; }

        @JavascriptInterface
        public String getDeviceLang() {
            String l = Locale.getDefault().getLanguage();
            return "ru".equalsIgnoreCase(l) ? "ru" : "en";
        }

        @JavascriptInterface
        public String loadStore() { return readText(_storeFile); }

        @JavascriptInterface
        public boolean saveStore(String json) {
            try { writeAtomic(_storeFile, json != null ? json : "{}"); return true; }
            catch (Throwable t) { return false; }
        }

        @JavascriptInterface
        public String loadSettings() { return readText(_settingsFile); }

        @JavascriptInterface
        public boolean saveSettings(String json) {
            try { writeAtomic(_settingsFile, json != null ? json : "{}"); return true; }
            catch (Throwable t) { return false; }
        }

        @JavascriptInterface
        public void setThemeBars(boolean isLight) { applySystemBars(isLight); }

        @JavascriptInterface
        public void copyText(final String text) {
            runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    try {
                        ClipboardManager cm = (ClipboardManager) getSystemService(Context.CLIPBOARD_SERVICE);
                        if (cm != null) cm.setPrimaryClip(ClipData.newPlainText("LumiNote", text != null ? text : ""));
                    } catch (Throwable ignored) {}
                }
            });
        }

        @JavascriptInterface
        public void pickPhoto() {
            runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    try {
                        Intent i = new Intent(Intent.ACTION_OPEN_DOCUMENT);
                        i.addCategory(Intent.CATEGORY_OPENABLE);
                        i.setType("image/*");
                        startActivityForResult(i, REQ_PICK_IMAGE);
                    } catch (Throwable ignored) {}
                }
            });
        }

        @JavascriptInterface
        public void importFile() {
            runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    try {
                        Intent i = new Intent(Intent.ACTION_OPEN_DOCUMENT);
                        i.addCategory(Intent.CATEGORY_OPENABLE);
                        i.setType("*/*");
                        startActivityForResult(i, REQ_IMPORT_FILE);
                    } catch (Throwable ignored) {}
                }
            });
        }

        @JavascriptInterface
        public boolean shareTextFile(String fileName, String content, String mime) {
            try {
                if (!_exportsDir.exists()) _exportsDir.mkdirs();
                File out = new File(_exportsDir, sanitizeFileName(fileName));
                writeAtomic(out, content != null ? content : "");
                Uri uri = LumiFileProvider.uriForExportFile(out);
                Intent share = new Intent(Intent.ACTION_SEND);
                share.setType(mime != null && mime.length() > 0 ? mime : "text/plain");
                share.putExtra(Intent.EXTRA_STREAM, uri);
                share.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
                startActivity(Intent.createChooser(share, fileName));
                return true;
            } catch (Throwable t) {
                return false;
            }
        }

        @JavascriptInterface
        public boolean shareImageBase64(String fileName, String dataUrl) {
            try {
                if (dataUrl == null) return false;
                int comma = dataUrl.indexOf(',');
                String b64 = comma >= 0 ? dataUrl.substring(comma + 1) : dataUrl;
                byte[] bytes = Base64.decode(b64, Base64.DEFAULT);
                if (!_exportsDir.exists()) _exportsDir.mkdirs();
                File out = new File(_exportsDir, sanitizeFileName(fileName));
                FileOutputStream fos = new FileOutputStream(out, false);
                fos.write(bytes);
                fos.close();
                Uri uri = LumiFileProvider.uriForExportFile(out);
                Intent share = new Intent(Intent.ACTION_SEND);
                share.setType("image/png");
                share.putExtra(Intent.EXTRA_STREAM, uri);
                share.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
                startActivity(Intent.createChooser(share, fileName));
                return true;
            } catch (Throwable t) {
                return false;
            }
        }

        @JavascriptInterface
        public void openExternalUrl(String url) {
            if (url == null) return;
            if (!url.startsWith("https://") && !url.startsWith("http://")) return;
            try { startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(url))); }
            catch (Throwable ignored) {}
        }

        @JavascriptInterface
        public void checkUpdates() {
            new Thread(new Runnable() {
                @Override
                public void run() {
                    HttpURLConnection conn = null;
                    try {
                        String u = MANIFEST_URL + "?t=" + System.currentTimeMillis();
                        conn = (HttpURLConnection) new URL(u).openConnection();
                        conn.setConnectTimeout(7000);
                        conn.setReadTimeout(7000);
                        conn.setRequestProperty("Cache-Control", "no-cache");
                        conn.setRequestProperty("User-Agent", "LumiNote-Android/" + _appVersion);
                        BufferedReader br = new BufferedReader(new InputStreamReader(conn.getInputStream(), "UTF-8"));
                        StringBuilder sb = new StringBuilder();
                        String ln;
                        while ((ln = br.readLine()) != null) sb.append(ln);
                        br.close();
                        callJs("window.LumiApp && window.LumiApp.onManifestLoaded(" + quoteJs(sb.toString()) + ", null)");
                    } catch (Throwable t) {
                        callJs("window.LumiApp && window.LumiApp.onManifestLoaded(null, " + quoteJs(t.getMessage()) + ")");
                    } finally {
                        if (conn != null) try { conn.disconnect(); } catch (Throwable ignored) {}
                    }
                }
            }).start();
        }

        @JavascriptInterface
        public void telemetryInit(boolean optIn, String installId, String lang) {
            _telemetry.init(optIn, installId, lang);
        }

        @JavascriptInterface
        public String telemetrySetEnabled(boolean optIn) {
            return _telemetry.setEnabled(optIn);
        }

        @JavascriptInterface
        public void telemetrySetLang(String lang) {
            _telemetry.setLang(lang);
        }

        @JavascriptInterface
        public void telemetrySetContext(String ctxJson) {
            _telemetry.setContextJson(ctxJson);
        }

        @JavascriptInterface
        public void telemetryRecordAction(String action, boolean ok, long durationMs, String detail) {
            _telemetry.recordAction(action, ok, durationMs, detail);
        }

        @JavascriptInterface
        public void telemetryTrackEvent(String eventType, String action, long durationMs, boolean ok) {
            _telemetry.trackEventAsync(eventType, action, null, durationMs, ok);
        }

        @JavascriptInterface
        public String telemetryPreviewJson() {
            return _telemetry.buildSamplePreviewJson();
        }

        @JavascriptInterface
        public String telemetryGetActionLog() {
            return _telemetry.getActionLogText();
        }

        @JavascriptInterface
        public void telemetrySendLogs(final String action) {
            new Thread(new Runnable() {
                @Override
                public void run() {
                    final boolean ok = _telemetry.sendActionLogNow(action);
                    callJs("window.LumiApp && window.LumiApp.onLogsSent(" + ok + ")");
                }
            }).start();
        }
    }
}
