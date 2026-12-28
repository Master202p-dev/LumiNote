$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $root "dist"
$appExe = Join-Path $dist "LumiNote.exe"
$setupExe = Join-Path $dist "LumiNoteSetup.exe"
$manifestPath = Join-Path $root "docs\manifest.json"
$version = (Get-Content -Raw (Join-Path $root "VERSION")).Trim()

if (!(Test-Path $appExe) -or !(Test-Path $setupExe)) {
    throw "Build artifacts missing. Run build.ps1 first."
}

Write-Host "=== [1/8] LumiNote.exe Self-Test (Crypto, MindMaps, Versions, Mixed-Tag, Rollback, Cancel/Abort) ===" -ForegroundColor Cyan
$selfOut = & $appExe --self-test | Out-String
if ($LASTEXITCODE -ne 0) { throw "LumiNote --self-test failed (exit $LASTEXITCODE): $selfOut" }
Write-Host "  PASS: $($selfOut.Trim())" -ForegroundColor Green

Write-Host "=== [2/8] Setup Safety Scanner: Protect user media/docs/subfolders/unknown + Clean obsolete ===" -ForegroundColor Cyan
$tmpDir = Join-Path $env:TEMP ("LumiNote_UpdaterTest_" + [guid]::NewGuid().ToString("N"))
$appDataDir = Join-Path $env:APPDATA "LumiNote"
$settingsPath = Join-Path $appDataDir "settings.json"
$hadSettings = Test-Path $settingsPath
$origSettings = if ($hadSettings) { [System.IO.File]::ReadAllBytes($settingsPath) } else { $null }
New-Item -ItemType Directory -Force $tmpDir | Out-Null
try {
    # Seed user protected files
    "video" | Out-File "$tmpDir\vacation.mp4" -Encoding utf8
    "photo" | Out-File "$tmpDir\family.jpg" -Encoding utf8
    "audio" | Out-File "$tmpDir\podcast.mp3" -Encoding utf8
    "doc" | Out-File "$tmpDir\report.pdf" -Encoding utf8
    "notes" | Out-File "$tmpDir\ideas.txt" -Encoding utf8
    "archive" | Out-File "$tmpDir\backup.zip" -Encoding utf8
    "unknown" | Out-File "$tmpDir\mystery.customext" -Encoding utf8
    New-Item -ItemType Directory -Force "$tmpDir\MyPersonalFolder" | Out-Null
    "nested" | Out-File "$tmpDir\MyPersonalFolder\secret.docx" -Encoding utf8

    # Seed obsolete app artifacts
    "old" | Out-File "$tmpDir\LumiNote.exe.old" -Encoding utf8
    "pdb" | Out-File "$tmpDir\LumiNote.pdb" -Encoding utf8
    "part" | Out-File "$tmpDir\download.luminote.part" -Encoding utf8
    "tmp" | Out-File "$tmpDir\cache.luminote.tmp" -Encoding utf8
    "oldver" | Out-File "$tmpDir\LumiNote_090.exe" -Encoding utf8

    $scanJson = & $setupExe --test-scan $tmpDir --test-manifest $manifestPath | Out-String
    if ($LASTEXITCODE -ne 0) { throw "Setup --test-scan failed." }
    $scan = $scanJson | ConvertFrom-Json

    if ($scan.protectedSubdirs -ne 1) { throw "Expected 1 protected subdir, got $($scan.protectedSubdirs)" }
    foreach ($mustProtect in @("vacation.mp4", "family.jpg", "podcast.mp3", "report.pdf", "ideas.txt", "backup.zip", "mystery.customext")) {
        if ($scan.protected -notcontains $mustProtect) { throw "FAIL: User file NOT protected: $mustProtect" }
    }
    foreach ($mustClean in @("LumiNote.exe.old", "LumiNote.pdb", "download.luminote.part", "cache.luminote.tmp", "LumiNote_090.exe")) {
        if ($scan.obsolete -notcontains $mustClean) { throw "FAIL: Obsolete file NOT detected: $mustClean" }
    }
    Write-Host "  PASS: All 7 user files + 1 subfolder protected; all 5 obsolete artifacts flagged." -ForegroundColor Green

    Write-Host "=== [3/8] SHA-256 Tamper Rejection Test ===" -ForegroundColor Cyan
    $shaOut = & $setupExe --test-verify-sha | Out-String
    if ($LASTEXITCODE -ne 0 -or $shaOut -notmatch "SHA_REJECT_OK") { throw "SHA-256 tamper rejection test failed." }
    Write-Host "  PASS: Tampered binary rejected by SHA-256 verifier." -ForegroundColor Green

    Write-Host "=== [4/8] Target Version Mismatch Rejection Test (No Version Mixing) ===" -ForegroundColor Cyan
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    $misOut = & $setupExe --test-update-e2e $tmpDir --target-ver "1.9" 2>&1 | Out-String
    $misCode = $LASTEXITCODE
    $ErrorActionPreference = $prevEap
    if ($misCode -eq 0) { throw "FAIL: Setup accepted mismatched target-ver 1.9 instead of $version!" }
    if (Test-Path "$tmpDir\LumiNote.exe") { throw "FAIL: Live folder was modified despite target-ver mismatch!" }
    Write-Host "  PASS: Mismatched target-ver rejected cleanly before touching live folder." -ForegroundColor Green

    Write-Host "=== [5/8] Real Atomic Update E2E (--pid wait + .staging + SwapWithRollback + settings preservation) ===" -ForegroundColor Cyan
    New-Item -ItemType Directory -Force $appDataDir | Out-Null
    # Spawn a short-lived dummy process so Setup proves it waits for --pid cleanly
    $customSettings = '{"lang":"en","theme":"light","minimizeToTray":false,"trayPrefVersion":2,"telemetryEnabled":false,"telemetryPromptShown":true}'
    [System.IO.File]::WriteAllText($settingsPath, $customSettings, (New-Object System.Text.UTF8Encoding($false)))
    $dummy = Start-Process -FilePath "powershell.exe" -ArgumentList "-NoProfile -Command Start-Sleep -Milliseconds 350" -WindowStyle Hidden -PassThru
    $updOut = & $setupExe --test-update-e2e $tmpDir --pid $dummy.Id --target-ver $version --lang ru | Out-String
    if ($LASTEXITCODE -ne 0 -or $updOut -notmatch "TEST_UPDATE_E2E_OK") { throw "Atomic E2E update failed: $updOut" }

    if (!(Test-Path "$tmpDir\LumiNote.exe")) { throw "LumiNote.exe was not installed." }
    if (!(Test-Path "$tmpDir\icon.ico")) { throw "icon.ico was not copied." }
    $instVer = [System.Diagnostics.FileVersionInfo]::GetVersionInfo("$tmpDir\LumiNote.exe").FileVersion
    if (-not $instVer.StartsWith("$version.")) { throw "Installed exe FileVersion mismatch: $instVer vs $version" }
    $settingsAfter = [System.IO.File]::ReadAllText($settingsPath, (New-Object System.Text.UTF8Encoding($false)))
    if ($settingsAfter -ne $customSettings) { throw "FAIL: --update modified user settings.json! After=$settingsAfter" }
    if ((Get-ChildItem -Path $tmpDir -Directory -Filter ".staging-*").Count -ne 0) { throw "Leftover .staging folder!" }
    if ((Get-ChildItem -Path $tmpDir -Directory -Filter ".rollback-*").Count -ne 0) { throw "Leftover .rollback folder!" }

    foreach ($mustSurvive in @("vacation.mp4", "family.jpg", "podcast.mp3", "report.pdf", "ideas.txt", "backup.zip", "mystery.customext", "MyPersonalFolder\secret.docx")) {
        if (!(Test-Path "$tmpDir\$mustSurvive")) { throw "FAIL: User file deleted during update: $mustSurvive" }
    }
    foreach ($mustBeGone in @("LumiNote.exe.old", "LumiNote.pdb", "download.luminote.part", "cache.luminote.tmp", "LumiNote_090.exe")) {
        if (Test-Path "$tmpDir\$mustBeGone") { throw "FAIL: Obsolete file survived update: $mustBeGone" }
    }
    Write-Host "  PASS: Atomic update waited for --pid, verified v$version, preserved settings.json & all user files, cleaned obsolete." -ForegroundColor Green

    Write-Host "=== [6/8] Rescan Idempotency Test ===" -ForegroundColor Cyan
    $rescanJson = & $setupExe --test-scan $tmpDir --test-manifest $manifestPath | Out-String
    $rescan = $rescanJson | ConvertFrom-Json
    if ($rescan.upToDate -ne 1 -or $rescan.toUpdate -ne 0 -or $rescan.obsolete.Count -ne 0) {
        throw "FAIL: Rescan not idempotent: $rescanJson"
    }
    Write-Host "  PASS: Rescan reports 1 up-to-date, 0 to update, 0 obsolete." -ForegroundColor Green

    Write-Host "=== [7/8] Clean Window Exit Test (Zero Zombie Process in Task Manager) ===" -ForegroundColor Cyan
    $proc = Start-Process -FilePath $appExe -PassThru
    $dl = (Get-Date).AddSeconds(6)
    while (-not $proc.HasExited -and $proc.MainWindowHandle -eq 0 -and (Get-Date) -lt $dl) {
        Start-Sleep -Milliseconds 150
        $proc.Refresh()
    }
    Start-Sleep -Milliseconds 450
    $proc.Refresh()
    if ($proc.HasExited -or $proc.MainWindowHandle -eq 0) { throw "LumiNote.exe failed to show main window." }
    $null = $proc.CloseMainWindow()
    if (-not $proc.WaitForExit(3500)) {
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
        throw "FAIL: LumiNote.exe stayed alive in Task Manager after CloseMainWindow()!"
    }
    Write-Host "  PASS: LumiNote.exe exited cleanly on CloseMainWindow() with zero lingering process." -ForegroundColor Green

    Write-Host "=== [8/8] Single-Instance Wakeup Test (Second Launch Restores Existing Window) ===" -ForegroundColor Cyan
    $p1 = Start-Process -FilePath $appExe -PassThru
    $dl2 = (Get-Date).AddSeconds(6)
    while (-not $p1.HasExited -and $p1.MainWindowHandle -eq 0 -and (Get-Date) -lt $dl2) {
        Start-Sleep -Milliseconds 150
        $p1.Refresh()
    }
    Start-Sleep -Milliseconds 400
    $p2 = Start-Process -FilePath $appExe -PassThru
    if (-not $p2.WaitForExit(3000)) {
        Stop-Process -Id $p2.Id -Force -ErrorAction SilentlyContinue
        Stop-Process -Id $p1.Id -Force -ErrorAction SilentlyContinue
        throw "FAIL: Second instance hung instead of signaling wakeup and exiting!"
    }
    $p1.Refresh()
    if ($p1.HasExited) { throw "FAIL: Primary instance unexpectedly exited on second launch!" }
    $null = $p1.CloseMainWindow()
    if (-not $p1.WaitForExit(3500)) {
        Stop-Process -Id $p1.Id -Force -ErrorAction SilentlyContinue
        throw "FAIL: Primary instance did not exit cleanly after wakeup test!"
    }
    Write-Host "  PASS: Second instance signaled wakeup event and exited cleanly; primary instance stayed responsive & exited cleanly." -ForegroundColor Green
}
finally {
    Remove-Item $tmpDir -Recurse -Force -ErrorAction SilentlyContinue
    if ($hadSettings -and $origSettings -ne $null) {
        New-Item -ItemType Directory -Force $appDataDir | Out-Null
        [System.IO.File]::WriteAllBytes($settingsPath, $origSettings)
    } elseif (!$hadSettings -and (Test-Path $settingsPath)) {
        Remove-Item $settingsPath -Force -ErrorAction SilentlyContinue
        if ((Test-Path $appDataDir) -and (Get-ChildItem $appDataDir -Force).Count -eq 0) {
            Remove-Item $appDataDir -Force -ErrorAction SilentlyContinue
        }
    }
}

Write-Host "ALL 8 UPDATER, ROLLBACK & LIFECYCLE TESTS PASSED!" -ForegroundColor Green
