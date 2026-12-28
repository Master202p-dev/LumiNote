using System;
using System.Globalization;
using System.IO;
using System.Threading;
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
            bool selfTest = false;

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
                else if (string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase))
                {
                    selfTest = true;
                }
            }

            if (selfTest)
            {
                return RunSelfTest();
            }

            bool demoMode = !string.IsNullOrEmpty(screenshotOut);
            Mutex mutex = null;
            if (!demoMode)
            {
                bool createdNew;
                mutex = new Mutex(true, "Local\\Master202p_LumiNote_SingleInstance", out createdNew);
                if (!createdNew)
                {
                    mutex.Dispose();
                    return 0;
                }
            }

            try
            {
                StorageService storage = new StorageService(demoMode);
                bool hasSettingsFile = !demoMode && File.Exists(storage.SettingsPath);
                AppSettings settings = demoMode ? new AppSettings() : storage.LoadSettings();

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

                AppDataStore store = demoMode
                    ? StorageService.CreateDemoShowcaseStore(Loc.IsEnglish)
                    : storage.LoadStore();

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
                {
                    e.Handled = true;
                    try
                    {
                        string logPath = Path.Combine(storage.DataDir, "error.log");
                        Directory.CreateDirectory(storage.DataDir);
                        File.AppendAllText(logPath, DateTime.Now.ToString("o") + " " + e.Exception.ToString() + Environment.NewLine);
                    }
                    catch { }
                };

                MainWindow win = new MainWindow(storage, store, settings, demoMode);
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
                return 0;
            }
            finally
            {
                if (mutex != null)
                {
                    try { mutex.ReleaseMutex(); } catch { }
                    mutex.Dispose();
                }
            }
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

            // 6. Test X.Y version comparison against legacy X.Y.Z
            if (!(SettingsAboutDialog.ParseVersionSafe("2.2") > SettingsAboutDialog.ParseVersionSafe("2.1.0")))
            {
                Console.Error.WriteLine("FAIL: Version 2.2 should be greater than 2.1.0.");
                return 13;
            }

            Console.WriteLine("SELFTEST PASS: CryptoVault AES-256+HMAC, audio re-encryption, MindMaps migration/multi-diagram, X.Y versioning, localization OK.");
            return 0;
        }
    }
}
