$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $root "dist"
$appExe = Join-Path $dist "LumiNote.exe"
$setupExe = Join-Path $dist "LumiNoteSetup.exe"
$manifestPath = Join-Path $root "docs\manifest.json"

if (!(Test-Path $appExe) -or !(Test-Path $setupExe)) {
    throw "Build artifacts missing. Run build.ps1 first."
}

Write-Host "=== [1/5] LumiNote.exe CryptoVault + Localization + Scrubbing Self-Test ===" -ForegroundColor Cyan
$selfOut = & $appExe --self-test | Out-String
if ($LASTEXITCODE -ne 0) { throw "LumiNote --self-test failed (exit $LASTEXITCODE): $selfOut" }
Write-Host "  PASS: $selfOut" -ForegroundColor Green

Write-Host "=== [2/5] Setup Safety Scanner: Protect user media/docs/subfolders/unknown + Clean obsolete ===" -ForegroundColor Cyan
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

    Write-Host "=== [3/5] SHA-256 Tamper Rejection Test ===" -ForegroundColor Cyan
    $shaOut = & $setupExe --test-verify-sha | Out-String
    if ($LASTEXITCODE -ne 0 -or $shaOut -notmatch "SHA_REJECT_OK") { throw "SHA-256 tamper rejection test failed." }
    Write-Host "  PASS: Tampered binary rejected by SHA-256 verifier." -ForegroundColor Green

    Write-Host "=== [4/5] Real Install Test + User File Preservation ===" -ForegroundColor Cyan
    $instOut = & $setupExe --test-install $tmpDir --lang ru | Out-String
    if ($LASTEXITCODE -ne 0 -or $instOut -notmatch "TEST_INSTALL_OK") { throw "Test install failed: $instOut" }

    if (!(Test-Path "$tmpDir\LumiNote.exe")) { throw "LumiNote.exe was not installed." }
    if (!(Test-Path "$tmpDir\icon.ico")) { throw "icon.ico was not copied." }
    foreach ($mustSurvive in @("vacation.mp4", "family.jpg", "podcast.mp3", "report.pdf", "ideas.txt", "backup.zip", "mystery.customext", "MyPersonalFolder\secret.docx")) {
        if (!(Test-Path "$tmpDir\$mustSurvive")) { throw "FAIL: User file deleted during install: $mustSurvive" }
    }
    foreach ($mustBeGone in @("LumiNote.exe.old", "LumiNote.pdb", "download.luminote.part", "cache.luminote.tmp", "LumiNote_090.exe")) {
        if (Test-Path "$tmpDir\$mustBeGone") { throw "FAIL: Obsolete file survived install: $mustBeGone" }
    }
    Write-Host "  PASS: Clean install preserved every user file & subfolder and removed all obsolete artifacts." -ForegroundColor Green

    Write-Host "=== [5/5] Rescan Idempotency Test ===" -ForegroundColor Cyan
    $rescanJson = & $setupExe --test-scan $tmpDir --test-manifest $manifestPath | Out-String
    $rescan = $rescanJson | ConvertFrom-Json
    if ($rescan.upToDate -ne 1 -or $rescan.toUpdate -ne 0 -or $rescan.obsolete.Count -ne 0) {
        throw "FAIL: Rescan not idempotent: $rescanJson"
    }
    Write-Host "  PASS: Rescan reports 1 up-to-date, 0 to update, 0 obsolete." -ForegroundColor Green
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

Write-Host "ALL UPDATER & SECURITY TESTS PASSED!" -ForegroundColor Green
