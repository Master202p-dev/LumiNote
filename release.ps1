param(
    [string]$RepoName = "LumiNote",
    [switch]$SkipBuild,
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$vFile = Join-Path $root "VERSION"
if (!(Test-Path $vFile)) { throw "VERSION file missing in repo root." }
$Version = (Get-Content $vFile -Raw -Encoding UTF8).Trim()
if ($Version -notmatch '^\d+\.\d$') { throw "VERSION must be in X.Y format (got '$Version')." }

$owner = "Master202p-dev"
$authorName = "Master202p"
$authorEmail = "366976373+Master202p-dev@users.noreply.github.com"
$gh = Join-Path $env:USERPROFILE ".gemini\config\plugins\github\skills\github\scripts\gh.cmd"
if (!(Test-Path $gh)) {
    $cmd = Get-Command gh -ErrorAction SilentlyContinue
    if ($cmd) { $gh = $cmd.Source } else { throw "GitHub CLI (gh) not found." }
}

function Invoke-GhJson {
    param([string]$Method, [string]$Endpoint, [object]$BodyObj)
    $tmp = [System.IO.Path]::GetTempFileName()
    try {
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        $json = $BodyObj | ConvertTo-Json -Depth 10 -Compress
        [System.IO.File]::WriteAllText($tmp, $json, $utf8NoBom)
        $out = & $gh api -X $Method $Endpoint --input $tmp 2>&1
        if ($LASTEXITCODE -ne 0) {
            throw "gh api $Method $Endpoint failed: $($out | Out-String)"
        }
        return ($out | Out-String | ConvertFrom-Json)
    }
    finally {
        Remove-Item $tmp -Force -ErrorAction SilentlyContinue
    }
}

# 1. Build & Tests
if (!$SkipBuild) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File "$root\build.ps1"
    if ($LASTEXITCODE -ne 0) { throw "build.ps1 failed." }
}
if (!$SkipTests) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File "$root\test-updater.ps1"
    if ($LASTEXITCODE -ne 0) { throw "test-updater.ps1 failed." }
}

# 2. Strict whitelist of public repo files (NEVER includes internal profiles, dist/, backup/, scratch/, *.exe)
$whitelist = @(
    ".gitignore",
    "LICENSE",
    "VERSION",
    "bump-version.ps1",
    "README.md",
    "README.en.md",
    "CHANGELOG.md",
    "CHANGELOG.en.md",
    "RELEASE_MANUAL.md",
    "build.ps1",
    "build-android.ps1",
    "test-updater.ps1",
    "release.ps1",
    "build/app.manifest",
    "build/icon.ico",
    "build/setup.ico",
    "src/AssemblyInfo.cs",
    "src/VersionInfo.g.cs",
    "src/IconGen.cs",
    "src/Lang.cs",
    "src/Models.cs",
    "src/CryptoVault.cs",
    "src/Win32Helper.cs",
    "src/FunnelWindowAnimator.cs",
    "src/UpdateEngine.cs",
    "src/TelemetryScrubber.cs",
    "src/TelemetryClient.cs",
    "src/Storage.cs",
    "src/Dialogs.cs",
    "src/MindMapCanvas.cs",
    "src/RichFeatures.cs",
    "src/MainWindow.cs",
    "src/Program.cs",
    "src/Setup/SetupProgram.cs",
    "android/AndroidManifest.xml",
    "android/res/values/styles.xml",
    "android/src/com/master202p/luminote/TelemetryClient.java",
    "android/src/com/master202p/luminote/LumiFileProvider.java",
    "android/src/com/master202p/luminote/MainActivity.java",
    "android/assets/www/index.html",
    "docs/index.html",
    "docs/manifest.json",
    "docs/changelog.json",
    "docs/assets/icon.png",
    "docs/assets/preview-app.png",
    "docs/assets/preview-app-en.png",
    "docs/assets/preview-app-light.png"
)

foreach ($rel in $whitelist) {
    $full = Join-Path $root ($rel -replace '/', '\')
    if (!(Test-Path $full)) { throw "Whitelisted file missing: $rel" }
}

# 3. Create public repo if missing
$prevEap = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
& $gh api "repos/$owner/$RepoName" *> $null
$repoExists = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = $prevEap

if (!$repoExists) {
    Write-Host "Creating public repository $owner/$RepoName..." -ForegroundColor Cyan
    $null = Invoke-GhJson -Method "POST" -Endpoint "user/repos" -BodyObj ([ordered]@{
        name = $RepoName
        description = "LumiNote — Clean native glass notes, visual mind maps, checklists, reminders & AES-256 private vault for Windows"
        homepage = "https://master202p-dev.github.io/$RepoName/"
        private = $false
        auto_init = $true
    })
    Start-Sleep -Seconds 2
} else {
    Write-Host "Repository $owner/$RepoName already exists." -ForegroundColor DarkGray
}

# 4. Atomic Git Data API commit from anonymous author Master202p
Write-Host "Fetching heads/main..." -ForegroundColor Cyan
$refInfo = & $gh api "repos/$owner/$RepoName/git/ref/heads/main" | Out-String | ConvertFrom-Json
$parentSha = $refInfo.object.sha

Write-Host "Uploading $($whitelist.Count) blobs..." -ForegroundColor Cyan
$treeItems = New-Object System.Collections.ArrayList
foreach ($rel in $whitelist) {
    $full = Join-Path $root ($rel -replace '/', '\')
    $bytes = [System.IO.File]::ReadAllBytes($full)
    $b64 = [System.Convert]::ToBase64String($bytes)
    $blobResp = Invoke-GhJson -Method "POST" -Endpoint "repos/$owner/$RepoName/git/blobs" -BodyObj ([ordered]@{
        content = $b64
        encoding = "base64"
    })
    $null = $treeItems.Add([ordered]@{
        path = $rel
        mode = "100644"
        type = "blob"
        sha = $blobResp.sha
    })
}

Write-Host "Creating tree & commit..." -ForegroundColor Cyan
$treeResp = Invoke-GhJson -Method "POST" -Endpoint "repos/$owner/$RepoName/git/trees" -BodyObj ([ordered]@{
    tree = $treeItems
})

$parents = New-Object System.Collections.ArrayList
$null = $parents.Add($parentSha)
$commitResp = Invoke-GhJson -Method "POST" -Endpoint "repos/$owner/$RepoName/git/commits" -BodyObj ([ordered]@{
    message = "Release v${Version}: LumiNote (Windows + Android APK, Opt-In diagnostics, all-tools sketch preview, block editor & Mind Map fixes)"
    tree = $treeResp.sha
    parents = $parents
    author = [ordered]@{ name = $authorName; email = $authorEmail }
    committer = [ordered]@{ name = $authorName; email = $authorEmail }
})

$null = Invoke-GhJson -Method "PATCH" -Endpoint "repos/$owner/$RepoName/git/refs/heads/main" -BodyObj ([ordered]@{
    sha = $commitResp.sha
    force = $false
})
Write-Host "  -> Pushed commit $($commitResp.sha)" -ForegroundColor Green

# 5. Enable GitHub Pages (main / /docs)
Write-Host "Configuring GitHub Pages (main / /docs)..." -ForegroundColor Cyan
$prevEap = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
& $gh api "repos/$owner/$RepoName/pages" *> $null
$pagesExists = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = $prevEap

$pagesMethod = if ($pagesExists) { "PUT" } else { "POST" }
$null = Invoke-GhJson -Method $pagesMethod -Endpoint "repos/$owner/$RepoName/pages" -BodyObj ([ordered]@{
    source = [ordered]@{ branch = "main"; path = "/docs" }
})
Write-Host "  -> GitHub Pages configured." -ForegroundColor Green

# 6. Create/Update Bilingual GitHub Release vX.Y
$notesTmp = [System.IO.Path]::GetTempFileName()
$bilingualNotes = @'
### Русский

**LumiNote v__VER__** — быстрые и чистые заметки для Windows и Android с интерактивным древом мыслей, блочным редактором, светлой («Бумага») и тёмной темами, нативным перетаскиванием 1:1 и GPU-воронкой Funnel Warp.

- 🌐 **Сайт и влог обновлений:** https://master202p-dev.github.io/__REPO__/
- 📜 **История изменений:** [CHANGELOG.md](https://github.com/__OWNER__/__REPO__/blob/main/CHANGELOG.md)
- ⚡ **Windows (нативный WPF):** `LumiNote.exe` (~577 КБ), `LumiNoteSetup.exe` (~880 КБ), без прав администратора (UAC)
- 📱 **Android 7–16+ (API 24–34):** `LumiNote.apk` (~137 КБ, подпись v2+v3) — светлая/тёмная темы, RU/EN, группы (создание/удаление любых кроме «Все», «Скрытые», «Корзина»), сейф AES-256-GCM, фото и экспорт
- ✨ **Блочный редактор на Android:** вставка фото, рисунков, списков, древа и цветных фон-блоков прямо в середину текста (автоматически делит текст по курсору) + перетаскивание блоков за `⋮⋮` и кнопки `↑↓`
- 🧠 **Обновлённое «Древо мыслей» на Android:** исправлено перекрытие модальных окон (`z-index`), добавлена удобная нижняя панель под большой палец, инлайн-редактор текста, плавающие `+` рядом с узлом, автоширина узлов, автовыравнивание (`⊞`) и зум двумя пальцами
- 🎨 **Живой предпросмотр всех инструментов в «Рисунке» (Windows + Android):** Перо, Маркер, Линия, Рамка и Ластик показывают точный размер, цвет и контрастный контур под тему холста
- 🛡 **Анонимная диагностика (строго Opt-In):** выключена по умолчанию; окно согласия, тумблер и просмотр JSON в Настройках, журнал действий, `/sendlogs` и `--send-logs`. Без текстов заметок, путей, ссылок и личных данных

---

### English

**LumiNote v__VER__** — clean, fast native notes app for Windows & Android featuring a reorderable block editor, visual Mind Map canvas, Light Paper & Dark Graphite themes, 1:1 native dragging, and GPU Funnel Warp.

- 🌐 **Website & Devlog:** https://master202p-dev.github.io/__REPO__/?lang=en
- 📜 **Changelog:** [CHANGELOG.en.md](https://github.com/__OWNER__/__REPO__/blob/main/CHANGELOG.en.md)
- ⚡ **Windows (native WPF):** `LumiNote.exe` (~577 KB), `LumiNoteSetup.exe` (~880 KB), zero UAC required
- 📱 **Android 7–16+ (API 24–34):** `LumiNote.apk` (~137 KB, signed v2+v3) — Light/Dark themes, RU/EN, full group CRUD (except All, Hidden & Trash), AES-256-GCM vault, photos & export
- ✨ **Block Editor on Android:** insert photos, sketches, checklists, Mind Maps, and color cards right in the middle of text (automatically splits text at cursor) + drag blocks via `⋮⋮` or `↑↓` buttons
- 🧠 **Upgraded Mind Map on Android:** fixed modal `z-index` layering, added thumb-friendly bottom dock, inline text editor, floating `+` pills beside the selected node, auto-sized nodes, auto-fit (`⊞`), and 2-finger pinch-to-zoom
- 🎨 **All-Tools Live Preview in Sketch Pad (Windows + Android):** Pen, Marker, Line, Box, and Eraser display an exact-diameter, color- and theme-adaptive preview ring
- 🛡 **Anonymous Diagnostics (strictly Opt-In):** OFF by default; consent prompt, Settings toggle with JSON preview, action log viewer, `/sendlogs` & `--send-logs`. Zero note contents, paths, URLs, or personal data
'@.Replace('__VER__', $Version).Replace('__REPO__', $RepoName).Replace('__OWNER__', $owner)

try {
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($notesTmp, $bilingualNotes, $utf8NoBom)

    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    & $gh release view "v$Version" -R "$owner/$RepoName" *> $null
    $relExists = ($LASTEXITCODE -eq 0)
    $ErrorActionPreference = $prevEap

    $setupAsset = Join-Path $root "dist\LumiNoteSetup.exe"
    $appAsset = Join-Path $root "dist\LumiNote.exe"
    $apkAsset = Join-Path $root "dist\LumiNote.apk"
    $manAsset = Join-Path $root "docs\manifest.json"
    if (!(Test-Path $apkAsset)) { throw "dist\LumiNote.apk missing. Run build-android.ps1 first." }

    if (!$relExists) {
        Write-Host "Creating GitHub Release v$Version..." -ForegroundColor Cyan
        & $gh release create "v$Version" $setupAsset $appAsset $apkAsset $manAsset -R "$owner/$RepoName" --title "LumiNote v$Version" --notes-file $notesTmp
        if ($LASTEXITCODE -ne 0) { throw "gh release create failed." }
    } else {
        Write-Host "Updating GitHub Release v$Version..." -ForegroundColor Cyan
        & $gh release edit "v$Version" -R "$owner/$RepoName" --title "LumiNote v$Version" --notes-file $notesTmp
        if ($LASTEXITCODE -ne 0) { throw "gh release edit failed." }
        & $gh release upload "v$Version" $setupAsset $appAsset $apkAsset $manAsset -R "$owner/$RepoName" --clobber
        if ($LASTEXITCODE -ne 0) { throw "gh release upload failed." }
    }
}
finally {
    Remove-Item $notesTmp -Force -ErrorAction SilentlyContinue
}

Write-Host "RELEASE PUBLISHED! Site: https://master202p-dev.github.io/$RepoName/" -ForegroundColor Green
