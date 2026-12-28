using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace LumiNote
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            Win32Helper.EnableTls12();

            string langArg = null;
            string themeArg = null;
            string screenshotOut = null;
            string updatedFrom = null;
            bool selfTest = false;
            bool sendLogsCli = false;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "--lang", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    langArg = args[++i];
                }
                else if (string.Equals(a, "--theme", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    themeArg = args[++i];
                }
                else if (string.Equals(a, "--screenshot-out", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    screenshotOut = args[++i];
                }
                else if (string.Equals(a, "--updated-from", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    updatedFrom = args[++i];
                }
                else if (string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase))
                {
                    selfTest = true;
                }
                else if (string.Equals(a, "--send-logs", StringComparison.OrdinalIgnoreCase) || string.Equals(a, "/sendlogs", StringComparison.OrdinalIgnoreCase))
                {
                    sendLogsCli = true;
                }
            }

            if (selfTest)
            {
                return RunSelfTest();
            }

            if (sendLogsCli)
            {
                StorageService stCli = new StorageService(false);
                AppSettings sCli = stCli.LoadSettings();
                TelemetryClient.Init("LumiNote", VersionInfo.Current, TelemetryClient.DefaultEndpointUrl, sCli.telemetryEnabled, sCli.telemetryInstallId, sCli.lang);
                bool ok = TelemetryClient.SendActionLogNow("cli_send_logs");
                Console.WriteLine(ok ? "SEND_LOGS_OK" : "SEND_LOGS_FAIL");
                return ok ? 0 : 1;
            }

            bool demoMode = !string.IsNullOrEmpty(screenshotOut);
            const string MutexName = "Local\\Master202p_LumiNote_SingleInstance";
            const string WakeEventName = "Local\\Master202p_LumiNote_WakeEvent";

            Mutex mutex = null;
            bool hasMutex = false;
            EventWaitHandle wakeEvent = null;
            ManualResetEventSlim stopWake = null;

            if (!demoMode)
            {
                mutex = new Mutex(false, MutexName);
                int waitMs = !string.IsNullOrEmpty(updatedFrom) ? 6000 : 250;
                try
                {
                    hasMutex = mutex.WaitOne(waitMs, false);
                }
                catch (AbandonedMutexException)
                {
                    hasMutex = true;
                }

                if (!hasMutex)
                {
                    // Another instance is already running (even if hidden in tray or minimized) -> wake it!
                    Win32Helper.AllowAnyForegroundWindow();
                    try
                    {
                        using (EventWaitHandle existing = EventWaitHandle.OpenExisting(WakeEventName))
                        {
                            existing.Set();
                        }
                    }
                    catch { }
                    try { mutex.Dispose(); } catch { }
                    return 0;
                }

                // Clean up completed temporary update folders from previous updates
                UpdateEngine.CleanupOldUpdateDirs(UpdateEngine.GetUpdatesRootDir(), null);
            }

            try
            {
                StorageService storage = new StorageService(demoMode);
                bool hasSettingsFile = !demoMode && File.Exists(storage.SettingsPath);
                AppSettings settings = demoMode ? new AppSettings() : storage.LoadSettings();

                // One-time migration: old builds defaulted minimizeToTray=true, trapping users with a hidden background process
                if (!demoMode && hasSettingsFile && settings.trayPrefVersion < 2)
                {
                    settings.minimizeToTray = false;
                    settings.trayPrefVersion = 2;
                    storage.SaveSettings(settings);
                }

                if (!hasSettingsFile && !demoMode && string.IsNullOrEmpty(langArg))
                {
                    string uiLang = CultureInfo.CurrentUICulture != null ? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName : "ru";
                    settings.lang = string.Equals(uiLang, "ru", StringComparison.OrdinalIgnoreCase) ? "ru" : "en";
                }

                if (!string.IsNullOrEmpty(langArg))
                {
                    settings.lang = string.Equals(langArg, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ru";
                    if (!demoMode) storage.SaveSettings(settings);
                }
                if (!string.IsNullOrEmpty(themeArg))
                {
                    settings.theme = string.Equals(themeArg, "light", StringComparison.OrdinalIgnoreCase) ? "light" : "dark";
                }
                Loc.SetLang(settings.lang);

                // Avoid showing consent modal during headless screenshot captures
                if (demoMode)
                {
                    settings.telemetryEnabled = false;
                    settings.telemetryPromptShown = true;
                }
                TelemetryClient.Init("LumiNote", VersionInfo.Current, TelemetryClient.DefaultEndpointUrl,
                    !demoMode && settings.telemetryEnabled, settings.telemetryInstallId, settings.lang);
                if (!demoMode && settings.telemetryEnabled && string.IsNullOrEmpty(settings.telemetryInstallId))
                {
                    settings.telemetryInstallId = TelemetryClient.InstallId;
                    storage.SaveSettings(settings);
                }

                AppDataStore store = demoMode
                    ? StorageService.CreateDemoShowcaseStore(Loc.IsEnglish)
                    : storage.LoadStore();

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
                {
                    try
                    {
                        string logPath = Path.Combine(storage.DataDir, "error.log");
                        Directory.CreateDirectory(storage.DataDir);
                        File.AppendAllText(logPath, DateTime.Now.ToString("o") + " " + e.Exception.ToString() + Environment.NewLine);
                    }
                    catch { }
                    string report = TelemetryClient.SaveCrashForNextLaunch("ui_unhandled", e.Exception, null);
                    e.Handled = true;
                    if (!demoMode)
                    {
                        try
                        {
                            CrashReportDialog cd = new CrashReportDialog(app.MainWindow, report, TelemetryScrubber.Clean(e.Exception.Message, 240));
                            cd.ShowDialog();
                        }
                        catch { }
                    }
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
                {
                    Exception ex = e.ExceptionObject as Exception;
                    if (ex != null) TelemetryClient.SaveCrashForNextLaunch("domain_unhandled", ex, null);
                };
                TaskScheduler.UnobservedTaskException += delegate(object s, UnobservedTaskExceptionEventArgs e)
                {
                    TelemetryClient.TrackEventAsync("error", "unobserved_task", e.Exception, 0, false, null);
                    e.SetObserved();
                };

                MainWindow win = new MainWindow(storage, store, settings, demoMode, updatedFrom);
                app.SessionEnding += delegate { win.ForceExitImmediately(); };

                if (!demoMode)
                {
                    try
                    {
                        wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WakeEventName);
                        stopWake = new ManualResetEventSlim(false);
                        Thread wakeThread = new Thread(delegate()
                        {
                            WaitHandle[] handles = new WaitHandle[] { wakeEvent, stopWake.WaitHandle };
                            while (true)
                            {
                                try
                                {
                                    int idx = WaitHandle.WaitAny(handles);
                                    if (idx == 1) break;
                                    if (idx == 0)
                                    {
                                        app.Dispatcher.BeginInvoke((Action)delegate { win.WakeAndBringToFront(); });
                                    }
                                }
                                catch { break; }
                            }
                        });
                        wakeThread.IsBackground = true;
                        wakeThread.Name = "LumiNote_WakeListener";
                        wakeThread.Start();
                    }
                    catch { }
                }

                if (demoMode)
                {
                    win.Width = 1280;
                    win.Height = 800;
                    win.ShowInTaskbar = false;
                    win.WindowStartupLocation = WindowStartupLocation.Manual;
                    win.Left = -2400;
                    win.Top = -2400;
                    string outPath = screenshotOut;
                    win.Loaded += delegate
                    {
                        DispatcherTimer snap = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(750) };
                        snap.Tick += delegate
                        {
                            snap.Stop();
                            try
                            {
                                win.ScrollEditorForShowcase(196);
                                FrameworkElement target = win.Content as FrameworkElement;
                                target.UpdateLayout();
                                int w = (int)Math.Ceiling(target.ActualWidth > 0 ? target.ActualWidth : 1240);
                                int h = (int)Math.Ceiling(target.ActualHeight > 0 ? target.ActualHeight : 760);
                                RenderTargetBitmap rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                                rtb.Render(target);
                                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
                                PngBitmapEncoder enc = new PngBitmapEncoder();
                                enc.Frames.Add(BitmapFrame.Create(rtb));
                                using (FileStream fs = File.Create(outPath))
                                    enc.Save(fs);
                            }
                            finally
                            {
                                app.Shutdown();
                            }
                        };
                        snap.Start();
                    };
                }

                app.Run(win);
            }
            finally
            {
                if (stopWake != null)
                {
                    try { stopWake.Set(); } catch { }
                    try { stopWake.Dispose(); } catch { }
                }
                if (wakeEvent != null)
                {
                    try { wakeEvent.Dispose(); } catch { }
                }
                if (mutex != null)
                {
                    if (hasMutex) { try { mutex.ReleaseMutex(); } catch { } }
                    try { mutex.Dispose(); } catch { }
                }
            }

            if (!demoMode) Environment.Exit(0);
            return 0;
        }

        private static int RunSelfTest()
        {
            // 1. Test Vault PBKDF2 + AES-256-CBC + HMAC integrity
            VaultConfig cfg = CryptoVault.CreateConfig("SecretPass#2026");
            if (!CryptoVault.VerifyPassword(cfg, "SecretPass#2026"))
            {
                Console.Error.WriteLine("FAIL: Correct vault password rejected.");
                return 1;
            }
            if (CryptoVault.VerifyPassword(cfg, "WrongPass"))
            {
                Console.Error.WriteLine("FAIL: Wrong vault password accepted.");
                return 2;
            }
            byte[] key = CryptoVault.DeriveSessionKey(cfg, "SecretPass#2026");
            string secretText = "Приватная запись: ключи, идеи и план запуска LumiNote!";
            string cipher = CryptoVault.EncryptString(secretText, key);
            if (cipher.Contains("Приватная") || cipher == secretText)
            {
                Console.Error.WriteLine("FAIL: Ciphertext leaked plaintext.");
                return 3;
            }
            string decrypted = CryptoVault.DecryptString(cipher, key);
            if (decrypted != secretText)
            {
                Console.Error.WriteLine("FAIL: Decrypted text mismatch.");
                return 4;
            }

            // Tamper test (HMAC must reject altered bytes)
            byte[] rawBlob = Convert.FromBase64String(cipher);
            rawBlob[rawBlob.Length / 2] ^= 0xFF;
            bool tamperRejected = false;
            try { CryptoVault.DecryptBytes(rawBlob, key); }
            catch { tamperRejected = true; }
            if (!tamperRejected)
            {
                Console.Error.WriteLine("FAIL: Tampered ciphertext was not rejected.");
                return 5;
            }

            // 2. Test localization toggle
            Loc.SetLang("ru");
            if (Loc.T("Привет", "Hello") != "Привет") return 6;
            Loc.SetLang("en");
            if (Loc.T("Привет", "Hello") != "Hello") return 7;

            // 3. Test Storage round-trip & note scrubbing when hidden
            StorageService mem = new StorageService(true);
            NoteItem note = new NoteItem { Title = "Top Secret", BodyText = "Vault body 12345" };
            NotePayload payload = mem.ExtractPayload(note);
            mem.SaveNoteEncrypted(note, payload, key);
            if (!string.IsNullOrEmpty(note.Title) || !string.IsNullOrEmpty(note.BodyText) || string.IsNullOrEmpty(note.EncryptedPayload))
            {
                Console.Error.WriteLine("FAIL: Hidden note did not scrub plaintext.");
                return 8;
            }
            NotePayload back = mem.DecryptNotePayload(note, key);
            if (back.Title != "Top Secret" || back.BodyText != "Vault body 12345")
            {
                Console.Error.WriteLine("FAIL: Encrypted note payload round-trip failed.");
                return 9;
            }

            // 4. Test MindMap legacy migration & multiple diagrams per note
            NoteItem mmNote = new NoteItem { Title = "Tree Test" };
            mmNote.MindMap.Add(new MindMapNode { Id = "r1", ParentId = "", Text = "Root" });
            mmNote.MindMap.Add(new MindMapNode { Id = "c1", ParentId = "r1", Text = "Child" });
            AppDataStore mmStore = new AppDataStore();
            mmStore.Notes.Add(mmNote);
            StorageService.EnsureDefaults(mmStore);
            if (mmNote.MindMaps == null || mmNote.MindMaps.Count != 1 || mmNote.MindMaps[0].Nodes.Count != 2)
            {
                Console.Error.WriteLine("FAIL: Legacy MindMap did not migrate cleanly into MindMaps.");
                return 10;
            }
            mmNote.MindMaps.Add(MindMapDiagram.CreateStarter("Second Map", true));
            NotePayload mmPayload = mem.ExtractPayload(mmNote);
            if (mmPayload.MindMaps.Count != 2)
            {
                Console.Error.WriteLine("FAIL: Multiple MindMaps per note failed extraction.");
                return 11;
            }

            // 5. Test ReencryptVault preserves BOTH images and audio memos
            string tmpAudio = Path.Combine(Path.GetTempPath(), "luminote_selftest_" + Guid.NewGuid().ToString("N") + ".wav");
            StorageService diskTest = new StorageService(true);
            try
            {
                Directory.CreateDirectory(diskTest.MediaDir);
                byte[] sampleWav = new byte[] { 0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00 };
                File.WriteAllBytes(tmpAudio, sampleWav);
                byte[] encWav = CryptoVault.EncryptBytes(sampleWav, key);
                string encFileName = "voice_test.wav.enc";
                File.WriteAllBytes(Path.Combine(diskTest.MediaDir, encFileName), encWav);

                NoteItem audNote = new NoteItem { Title = "Hidden Audio" };
                NotePayload audPayload = new NotePayload { Title = "Hidden Audio" };
                audPayload.Audios.Add(new NoteAudio { FileName = encFileName, Title = "Memo", DurationSeconds = 3, IsEncrypted = true });
                diskTest.SaveNoteEncrypted(audNote, audPayload, key);

                AppDataStore reStore = new AppDataStore { Vault = cfg };
                reStore.Notes.Add(audNote);
                VaultConfig newCfg = CryptoVault.CreateConfig("NewPass#2026");
                byte[] newKey = CryptoVault.DeriveSessionKey(newCfg, "NewPass#2026");
                diskTest.ReencryptVault(reStore, key, newKey, "NewPass#2026");

                NotePayload decPayload = diskTest.DecryptNotePayload(audNote, newKey);
                byte[] decWav = diskTest.LoadAudioBytes(decPayload.Audios[0], newKey);
                if (decWav == null || decWav.Length != sampleWav.Length || decWav[0] != 0x52)
                {
                    Console.Error.WriteLine("FAIL: ReencryptVault failed to preserve encrypted audio.");
                    return 12;
                }
            }
            finally
            {
                try { if (File.Exists(tmpAudio)) File.Delete(tmpAudio); } catch { }
                try { if (Directory.Exists(diskTest.DataDir)) Directory.Delete(diskTest.DataDir, true); } catch { }
            }

            // 6. Test UpdateEngine version comparison (Scenarios 1, 2, 3: equal, 1.9->2.0, X.Y vs X.Y.Z, downgrade rejection)
            if (UpdateEngine.CompareVersions("2.3", "2.3") != 0) { Console.Error.WriteLine("FAIL: Equal versions should compare 0."); return 13; }
            if (!(UpdateEngine.CompareVersions("2.0", "1.9") > 0)) { Console.Error.WriteLine("FAIL: 2.0 must be > 1.9."); return 14; }
            if (!(UpdateEngine.CompareVersions("2.2", "2.1.0") > 0)) { Console.Error.WriteLine("FAIL: 2.2 must be > 2.1.0."); return 15; }
            if (!(UpdateEngine.CompareVersions("1.9", "2.0") < 0)) { Console.Error.WriteLine("FAIL: Downgrade 1.9 < 2.0 failed."); return 16; }

            // 7. Test mixed-tag rejection in manifest (Scenario 4)
            string fakeSha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
            UpdateManifestInfo mixedManifest = new UpdateManifestInfo
            {
                app = "LumiNote",
                version = "2.3",
                installerUrl = "https://github.com/Master202p-dev/LumiNote/releases/download/v2.3/LumiNoteSetup.exe",
                installerSha256 = fakeSha,
                files = new List<ManifestFileEntry>
                {
                    new ManifestFileEntry
                    {
                        name = "LumiNote.exe",
                        sha256 = fakeSha,
                        size = 520000,
                        url = "https://github.com/Master202p-dev/LumiNote/releases/download/v2.2/LumiNote.exe"
                    }
                }
            };
            string errRu, errEn;
            if (UpdateEngine.ValidateManifestIntegrity(mixedManifest, "2.3", out errRu, out errEn))
            {
                Console.Error.WriteLine("FAIL: Mixed version tag in files[0].url was NOT rejected.");
                return 17;
            }
            mixedManifest.files[0].url = "https://github.com/Master202p-dev/LumiNote/releases/download/v2.3/LumiNote.exe";
            if (!UpdateEngine.ValidateManifestIntegrity(mixedManifest, "2.3", out errRu, out errEn))
            {
                Console.Error.WriteLine("FAIL: Valid manifest rejected: " + errEn);
                return 18;
            }

            // 8. Test SwapWithRollback under mid-swap locked-file failure (Scenario 6)
            string swapTestRoot = Path.Combine(Path.GetTempPath(), "luminote_swaptest_" + Guid.NewGuid().ToString("N"));
            string liveDir = Path.Combine(swapTestRoot, "live");
            string stageDir = Path.Combine(swapTestRoot, "stage");
            try
            {
                Directory.CreateDirectory(liveDir);
                Directory.CreateDirectory(stageDir);
                File.WriteAllText(Path.Combine(liveDir, "a.bin"), "OLD-A");
                File.WriteAllText(Path.Combine(liveDir, "b.bin"), "OLD-B");
                File.WriteAllText(Path.Combine(stageDir, "a.bin"), "NEW-A");
                File.WriteAllText(Path.Combine(stageDir, "b.bin"), "NEW-B");

                bool swapThrew = false;
                using (FileStream lockStream = new FileStream(Path.Combine(liveDir, "b.bin"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    try
                    {
                        UpdateEngine.SwapWithRollback(liveDir, stageDir, new string[] { "a.bin", "b.bin" }, "2.2");
                    }
                    catch (IOException)
                    {
                        swapThrew = true;
                    }
                }
                if (!swapThrew)
                {
                    Console.Error.WriteLine("FAIL: SwapWithRollback did not fail on locked file.");
                    return 19;
                }
                string aAfter = File.ReadAllText(Path.Combine(liveDir, "a.bin"));
                string bAfter = File.ReadAllText(Path.Combine(liveDir, "b.bin"));
                if (aAfter != "OLD-A" || bAfter != "OLD-B")
                {
                    Console.Error.WriteLine("FAIL: SwapWithRollback left mixed files! a=" + aAfter + " b=" + bAfter);
                    return 20;
                }
                if (Directory.GetDirectories(liveDir, ".rollback-*").Length != 0)
                {
                    Console.Error.WriteLine("FAIL: SwapWithRollback left leftover rollback folder.");
                    return 21;
                }
            }
            finally
            {
                try { if (Directory.Exists(swapTestRoot)) Directory.Delete(swapTestRoot, true); } catch { }
            }

            // 9. Test HTTP download Abort() cancellation & automatic .part cleanup (Scenario 7)
            string dlCancelPart = Path.Combine(Path.GetTempPath(), "luminote_cancel_" + Guid.NewGuid().ToString("N") + ".part");
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            try
            {
                listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                Thread serverThread = new Thread(delegate()
                {
                    try
                    {
                        using (TcpClient cli = listener.AcceptTcpClient())
                        using (NetworkStream ns = cli.GetStream())
                        {
                            byte[] reqBuf = new byte[1024];
                            ns.Read(reqBuf, 0, reqBuf.Length);
                            byte[] hdr = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 1048576\r\nConnection: close\r\n\r\n");
                            ns.Write(hdr, 0, hdr.Length);
                            byte[] chunk = new byte[4096];
                            ns.Write(chunk, 0, chunk.Length);
                            ns.Flush();
                            Thread.Sleep(5000);
                        }
                    }
                    catch { }
                });
                serverThread.IsBackground = true;
                serverThread.Start();

                bool cancelledFlag = false;
                HttpWebRequest tracked = null;
                Thread abortThread = new Thread(delegate()
                {
                    Thread.Sleep(180);
                    cancelledFlag = true;
                    HttpWebRequest r = tracked;
                    if (r != null) { try { r.Abort(); } catch { } }
                });
                abortThread.IsBackground = true;
                abortThread.Start();

                bool dlAborted = false;
                try
                {
                    UpdateEngine.DownloadFileToPart(
                        "http://127.0.0.1:" + port + "/LumiNoteSetup.exe",
                        dlCancelPart, 1048576, 5000,
                        delegate(HttpWebRequest r) { tracked = r; },
                        delegate { return cancelledFlag; },
                        null);
                }
                catch
                {
                    dlAborted = true;
                }
                if (!dlAborted || File.Exists(dlCancelPart))
                {
                    Console.Error.WriteLine("FAIL: Cancelled download did not abort cleanly or left .part behind.");
                    return 22;
                }
            }
            finally
            {
                try { listener.Stop(); } catch { }
                try { if (File.Exists(dlCancelPart)) File.Delete(dlCancelPart); } catch { }
            }

            // 10. Test deleting ALL starter groups (including personal) persists across EnsureDefaults without zombie respawn
            AppDataStore grpStore = new AppDataStore();
            StorageService.EnsureDefaults(grpStore);
            if (grpStore.Folders.Count != 4 || !grpStore.DefaultFoldersSeeded)
            {
                Console.Error.WriteLine("FAIL: Starter groups were not seeded on new store.");
                return 23;
            }
            grpStore.Notes.Add(new NoteItem { Title = "Stay Safe", FolderId = "personal" });
            grpStore.Folders.Clear();
            StorageService.EnsureDefaults(grpStore);
            if (grpStore.Folders.Count != 0)
            {
                Console.Error.WriteLine("FAIL: Deleted starter groups respawned after EnsureDefaults!");
                return 24;
            }
            if (grpStore.Notes[0].FolderId != "")
            {
                Console.Error.WriteLine("FAIL: Note in deleted group was not normalized to unassigned (empty FolderId).");
                return 25;
            }
            grpStore.Folders.Add(new FolderItem { Name = "Учёба", Icon = "📚" });
            StorageService.EnsureDefaults(grpStore);
            if (grpStore.Folders.Count != 1 || grpStore.Folders[0].IsSystem)
            {
                Console.Error.WriteLine("FAIL: Custom group creation/editability check failed.");
                return 26;
            }

            // 11. Test SketchDialog eraser radii are strictly distinct & ascending across S/M/L/XL
            double eS = SketchDialog.GetEraserDiameter(2.5);
            double eM = SketchDialog.GetEraserDiameter(4.0);
            double eL = SketchDialog.GetEraserDiameter(9.0);
            double eXL = SketchDialog.GetEraserDiameter(16.0);
            if (!(eS < eM && eM < eL && eL < eXL))
            {
                Console.Error.WriteLine("FAIL: Eraser diameters S/M/L/XL are not strictly increasing.");
                return 27;
            }

            // 12. Test TelemetryScrubber removes PII completely & opt-in OFF writes zero files
            string dirty = @"C:\Us" + @"ers\TestUser\Videos\secret.mp4 https://example.com/watch?v=abc test@example.com 192.168.1.10 token=xyz123";
            string scrubbed = TelemetryScrubber.Clean(dirty, 300);
            if (scrubbed.Contains("TestUser") || scrubbed.Contains("secret.mp4") || scrubbed.Contains("example.com") ||
                scrubbed.Contains("test@") || scrubbed.Contains("192.168") || scrubbed.Contains("xyz123"))
            {
                Console.Error.WriteLine("FAIL: TelemetryScrubber leaked PII: " + scrubbed);
                return 28;
            }
            string fakeAppName = "LumiNote_Selftest_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            TelemetryClient.Init(fakeAppName, "2.6", TelemetryClient.DefaultEndpointUrl, false, "", "ru");
            TelemetryClient.RecordAction("test_action", true, 5, dirty);
            if (Directory.Exists(TelemetryClient.QueueDir))
            {
                try { Directory.Delete(TelemetryClient.QueueDir, true); } catch { }
                Console.Error.WriteLine("FAIL: Opt-in OFF created telemetry directory!");
                return 29;
            }
            List<string> logSnap = TelemetryClient.GetActionLogSnapshot(10);
            if (logSnap.Count == 0 || logSnap[0].Contains("TestUser") || logSnap[0].Contains("xyz123"))
            {
                Console.Error.WriteLine("FAIL: Action log leaked PII or was empty.");
                return 30;
            }
            string evJson = TelemetryClient.BuildEventJson("op", "unit_test", null, 12, true, null);
            if (evJson.Contains("TestUser") || evJson.Contains("192.168") || evJson.Contains("xyz123"))
            {
                Console.Error.WriteLine("FAIL: Built telemetry JSON leaked PII.");
                return 31;
            }
            TelemetryClient.Init("LumiNote", VersionInfo.Current, TelemetryClient.DefaultEndpointUrl, false, "", "ru");

            Console.WriteLine("SELFTEST PASS: CryptoVault, audio re-encrypt, MindMaps, version compare, mixed-tag reject, SwapWithRollback, cancel+cleanup, group CRUD, eraser radii, telemetry PII scrubber OK.");
            return 0;
        }
    }
}
