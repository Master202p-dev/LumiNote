param(
    [switch]$RegenIcons
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
$csc = "$fw\csc.exe"
$dist = Join-Path $root "dist"
$buildDir = Join-Path $root "build"
$docsDir = Join-Path $root "docs"
$assetsDir = Join-Path $docsDir "assets"

# Read single source of truth VERSION (strictly X.Y)
$vFile = Join-Path $root "VERSION"
if (!(Test-Path $vFile)) { throw "VERSION file missing in repo root." }
$Version = (Get-Content $vFile -Raw -Encoding UTF8).Trim()
if ($Version -notmatch '^\d+\.\d$') { throw "VERSION must be in X.Y format (got '$Version')." }
$asmVer = "$Version.0.0"

New-Item -ItemType Directory -Force $dist, $buildDir, $assetsDir | Out-Null
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

# 0. Generate src/VersionInfo.g.cs from VERSION
$verCs = @"
using System.Reflection;

[assembly: AssemblyVersion("$asmVer")]
[assembly: AssemblyFileVersion("$asmVer")]

namespace LumiNote
{
    public static class VersionInfo
    {
        public const string Current = "$Version";
    }
}
"@
$verCsPath = Join-Path $root "src\VersionInfo.g.cs"
[System.IO.File]::WriteAllText($verCsPath, $verCs, $utf8NoBom)

# 1. Generate icons if missing or forced
if ($RegenIcons -or !(Test-Path "$buildDir\icon.ico") -or !(Test-Path "$buildDir\setup.ico") -or !(Test-Path "$assetsDir\icon.png")) {
    Write-Host "[1/5] Generating icons..." -ForegroundColor Cyan
    $iconExe = Join-Path $dist "IconGen.exe"
    & $csc /nologo /target:exe /out:$iconExe /r:System.Drawing.dll "$root\src\IconGen.cs"
    if ($LASTEXITCODE -ne 0) { throw "IconGen compilation failed." }
    & $iconExe $root
    if ($LASTEXITCODE -ne 0) { throw "IconGen execution failed." }
    Remove-Item $iconExe -Force -ErrorAction SilentlyContinue
} else {
    Write-Host "[1/5] Icons already present." -ForegroundColor DarkGray
}

# 2. Build LumiNote.exe (WPF .NET 4.x, strictly C# 5)
Write-Host "[2/5] Compiling LumiNote.exe v$Version..." -ForegroundColor Cyan
$appExe = Join-Path $dist "LumiNote.exe"
$refs = @(
    "/r:$wpf\WindowsBase.dll",
    "/r:$wpf\PresentationCore.dll",
    "/r:$wpf\PresentationFramework.dll",
    "/r:$fw\System.Xaml.dll",
    "/r:$fw\System.Drawing.dll",
    "/r:$fw\System.Windows.Forms.dll",
    "/r:$fw\System.Web.Extensions.dll",
    "/r:$fw\System.IO.Compression.dll",
    "/r:$fw\System.IO.Compression.FileSystem.dll",
    "/r:$fw\System.Security.dll",
    "/r:$fw\System.Xml.dll",
    "/r:$fw\System.Core.dll"
)
$sources = @(
    "$root\src\AssemblyInfo.cs",
    "$root\src\VersionInfo.g.cs",
    "$root\src\Lang.cs",
    "$root\src\Models.cs",
    "$root\src\CryptoVault.cs",
    "$root\src\Win32Helper.cs",
    "$root\src\FunnelWindowAnimator.cs",
    "$root\src\UpdateEngine.cs",
    "$root\src\Storage.cs",
    "$root\src\Dialogs.cs",
    "$root\src\MindMapCanvas.cs",
    "$root\src\RichFeatures.cs",
    "$root\src\MainWindow.cs",
    "$root\src\Program.cs"
)

& $csc /nologo /target:winexe /optimize+ /platform:anycpu /utf8output `
    /out:$appExe `
    /win32icon:"$buildDir\icon.ico" `
    /win32manifest:"$buildDir\app.manifest" `
    "/resource:$buildDir\icon.ico,icon.ico" `
    $refs $sources
if ($LASTEXITCODE -ne 0) { throw "LumiNote.exe compilation failed." }

$appSha = (Get-FileHash -Path $appExe -Algorithm SHA256).Hash.ToLowerInvariant()
$appSize = (Get-Item $appExe).Length
Write-Host "  -> LumiNote.exe: $appSize bytes | SHA-256: $appSha" -ForegroundColor Green

# 3. Write interim manifest.json (needed to embed inside LumiNoteSetup.exe)
Write-Host "[3/5] Generating docs/manifest.json..." -ForegroundColor Cyan
$releasedDate = (Get-Date).ToString("yyyy-MM-dd")
$manifestObj = [ordered]@{
    app = "LumiNote"
    version = $Version
    released = $releasedDate
    siteUrl = "https://Master202p-dev.github.io/LumiNote/"
    repoUrl = "https://github.com/Master202p-dev/LumiNote"
    installerUrl = "https://github.com/Master202p-dev/LumiNote/releases/download/v$Version/LumiNoteSetup.exe"
    installerSize = 0
    installerSha256 = ""
    notes = @(
        "Полностью переработанная кнопка обновлений в Настройках: 6 честных состояний, загрузка manifest.json без кэша (TLS 1.2), проверка тегов vX.Y и SHA-256 до скачивания, проверка свободного места, кнопка «Отмена» с мгновенным Abort() и очисткой .part",
        "Атомарный установщик-апдейтер без смешивания версий: ожидание завершения старого процесса (--pid), полная подготовка в .staging-vX.Y, атомарная подмена SwapWithRollback с полным откатом при сбое и проверка FileVersionInfo итогового .exe",
        "Исправлен баг с фоновым процессом в Диспетчере задач: закрытие окна теперь полностью завершает процесс по умолчанию (сворачивание в трей — опционально в Настройках), а повторный запуск всегда пробуждает и выводит существующее окно на передний план"
    )
    notes_en = @(
        "Rebuilt in-app Updates button in Settings: 6 clean states, no-cache TLS 1.2 manifest fetch, strict vX.Y tag & SHA-256 validation before download, free disk space check, and live Cancel button with instant Abort() and .part cleanup",
        "Atomic staging & rollback updater (zero version mixing): waits for exiting --pid, verifies 100% of files inside .staging-vX.Y, swaps atomically via SwapWithRollback with full rollback on error, and verifies final FileVersionInfo",
        "Fixed lingering Task Manager process bug: closing the window exits cleanly by default (tray mode is opt-in in Settings), and launching LumiNote again always wakes and brings an existing/minimized window straight to the front"
    )
    files = @(
        [ordered]@{
            name = "LumiNote.exe"
            sha256 = $appSha
            size = $appSize
            url = "https://github.com/Master202p-dev/LumiNote/releases/download/v$Version/LumiNote.exe"
            required = $true
        }
    )
    obsoleteFiles = @(
        "LumiNote.exe.old", "LumiNote.pdb", "LumiNote_old.exe", "update.tmp", "LumiNote.tmp"
    )
    obsoletePatterns = @(
        "LumiNote_*.exe", "*.luminote.tmp", "*.luminote.part", "*.luminote.bak"
    )
}

$manifestPath = Join-Path $docsDir "manifest.json"
[System.IO.File]::WriteAllText($manifestPath, ($manifestObj | ConvertTo-Json -Depth 6), $utf8NoBom)

# 4. Build LumiNoteSetup.exe embedding LumiNote.exe, icon.ico, manifest.json
Write-Host "[4/5] Compiling LumiNoteSetup.exe..." -ForegroundColor Cyan
$setupExe = Join-Path $dist "LumiNoteSetup.exe"
$setupRefs = @(
    "/r:$wpf\WindowsBase.dll",
    "/r:$wpf\PresentationCore.dll",
    "/r:$wpf\PresentationFramework.dll",
    "/r:$fw\System.Xaml.dll",
    "/r:$fw\System.Drawing.dll",
    "/r:$fw\System.Windows.Forms.dll",
    "/r:$fw\System.Web.Extensions.dll",
    "/r:$fw\System.Core.dll"
)
& $csc /nologo /target:winexe /optimize+ /platform:anycpu /utf8output `
    /out:$setupExe `
    /win32icon:"$buildDir\setup.ico" `
    /win32manifest:"$buildDir\app.manifest" `
    "/resource:$appExe,LumiNote.exe" `
    "/resource:$buildDir\icon.ico,icon.ico" `
    "/resource:$manifestPath,manifest.json" `
    $setupRefs "$root\src\VersionInfo.g.cs" "$root\src\FunnelWindowAnimator.cs" "$root\src\UpdateEngine.cs" "$root\src\Setup\SetupProgram.cs"
if ($LASTEXITCODE -ne 0) { throw "LumiNoteSetup.exe compilation failed." }

$setupSha = (Get-FileHash -Path $setupExe -Algorithm SHA256).Hash.ToLowerInvariant()
$setupSize = (Get-Item $setupExe).Length
Write-Host "  -> LumiNoteSetup.exe: $setupSize bytes | SHA-256: $setupSha" -ForegroundColor Green

# 5. Update manifest.json with final installer size & SHA-256
Write-Host "[5/5] Finalizing docs/manifest.json with installer SHA-256..." -ForegroundColor Cyan
$manifestObj.installerSize = $setupSize
$manifestObj.installerSha256 = $setupSha
[System.IO.File]::WriteAllText($manifestPath, ($manifestObj | ConvertTo-Json -Depth 6), $utf8NoBom)

Write-Host "BUILD COMPLETE! Artifacts in dist\ and manifest in docs\manifest.json (v$Version)." -ForegroundColor Green
