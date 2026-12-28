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
        "Полноценное визуальное древо мыслей: точечный холст, кривые Безье со стрелками, неограниченное число схем и уровней в заметке, быстрые кнопки «+ ветка» (Tab) и «+ сосед» (Enter), цвета веток, зум/панорамирование, экспорт PNG и полноэкранный режим",
        "Нативное перетаскивание 1:1 без задержек (DragMove) + GPU-эффект воронки Funnel Warp на открытие, сворачивание и разворот + корректный разворот на текущем мониторе",
        "Крупная чистка багов и UX: автоадаптация цвета текста RTF при смене Светлой/Тёмной темы, правый клик на карточках заметок, баннер Корзины, приоритеты и редактирование задач, исправлена светлая тема в Рисунке и Записи голоса, перешифрование аудио в сейфе",
        "Установщик LumiNoteSetup.exe переводит интерфейс на месте без сброса пути и прогресса, а учёт версий переведён на единый файл VERSION (формат X.Y)"
    )
    notes_en = @(
        "Full visual Mind Map canvas: dot-grid background, smooth Bezier curves with arrowheads, unlimited diagrams & depth per note, floating + child (Tab) & + sibling (Enter) pills, branch colors, pan/zoom, PNG export & fullscreen canvas",
        "Zero-lag 1:1 native window dragging (DragMove) + GPU Funnel Warp on open, minimize & restore + multi-monitor WorkArea maximize",
        "Major bugfix & UX pass: automatic RTF text ink adaptation when toggling Light/Dark themes, right-click note context menus, Trash action banner, task priorities & inline editing, Light theme contrast fixes in Sketch/Voice dialogs, and vault audio re-encryption",
        "LumiNoteSetup.exe now translates in place without resetting folder path or progress, and versioning is driven by a single VERSION file (X.Y format)"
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
    $setupRefs "$root\src\VersionInfo.g.cs" "$root\src\FunnelWindowAnimator.cs" "$root\src\Setup\SetupProgram.cs"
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
