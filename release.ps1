param(
    [string]$Version = "2.1.0",
    [string]$RepoName = "LumiNote",
    [switch]$SkipBuild,
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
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
    & powershell -NoProfile -ExecutionPolicy Bypass -File "$root\build.ps1" -Version $Version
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
    "README.md",
    "README.en.md",
    "CHANGELOG.md",
    "CHANGELOG.en.md",
    "RELEASE_MANUAL.md",
    "build.ps1",
    "test-updater.ps1",
    "release.ps1",
    "build/app.manifest",
    "build/icon.ico",
    "build/setup.ico",
    "src/AssemblyInfo.cs",
    "src/IconGen.cs",
    "src/Lang.cs",
    "src/Models.cs",
    "src/CryptoVault.cs",
    "src/Win32Helper.cs",
    "src/SmoothWindowPhysics.cs",
    "src/Storage.cs",
    "src/Dialogs.cs",
    "src/RichFeatures.cs",
    "src/MainWindow.cs",
    "src/Program.cs",
    "src/Setup/SetupProgram.cs",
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
        description = "LumiNote — Clean native glass notes, checklists, reminders & AES-256 private vault for Windows"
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
    message = "Release v${Version}: LumiNote (144+ FPS glass notes for Windows, RU+EN)"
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

# 6. Create/Update Bilingual GitHub Release vX.Y.Z
$notesTmp = [System.IO.Path]::GetTempFileName()
$bilingualNotes = @'
### Русский

**LumiNote v__VER__** — быстрые и чистые заметки для Windows с единым янтарным акцентом, светлой («Бумага») и тёмной темами, физикой Spring Follow 144+ FPS и стеклянными кнопками Glass Circles.

- 🌐 **Сайт и влог обновлений:** https://master202p-dev.github.io/__REPO__/
- 📜 **История изменений:** [CHANGELOG.md](https://github.com/__OWNER__/__REPO__/blob/main/CHANGELOG.md)
- ⚡ **Лёгкий нативный WPF:** `LumiNote.exe` (~470 КБ), `LumiNoteSetup.exe` (~725 КБ), без прав администратора (UAC)
- ✨ **Новое в v__VER__:** снят лимит 60 FPS (≥ 144 Гц), физика перетаскивания Spring Follow (субшаг 1/240 с, 0% CPU в покое), векторные кнопки Glass Circles (28×28 px) справа во всех окнах, концентрический сегмент RU | EN в шапке установщика (перенос выбора языка главного окна в Настройки с автоопределением языка системы), 5-фазный пружинный отклик кнопок с Pointer Spotlight и редакционный влог обновлений на сайте
- 🔐 **Приватный сейф «Скрытые»:** AES-256-CBC + HMAC-SHA256 и PBKDF2 (50 000 итераций)
- 📦 **Перенос и бэкап:** полный `.zip`-архив, экспорт в `.txt` / `.md` / `.html` и папка облачной синхронизации
- 🛡 **SHA-256 проверен:** все файлы в релизе сверяются умным установщиком

---

### English

**LumiNote v__VER__** — clean, fast native notes app for Windows with a single amber accent, Light Paper & Dark Graphite themes, 144+ FPS Spring Follow physics, and vector Glass Circles window controls.

- 🌐 **Website & Devlog:** https://master202p-dev.github.io/__REPO__/?lang=en
- 📜 **Changelog:** [CHANGELOG.en.md](https://github.com/__OWNER__/__REPO__/blob/main/CHANGELOG.en.md)
- ⚡ **Featherweight native WPF:** `LumiNote.exe` (~470 KB), `LumiNoteSetup.exe` (~725 KB), zero UAC required
- ✨ **New in v__VER__:** lifted 60 FPS cap (≥ 144 Hz), damped Spring Follow dragging (1/240 s substep, 0% idle CPU), right-aligned vector Glass Circles (28×28 px) across all windows, concentric 28 px glass RU | EN segment in the installer header (language switcher moved into Settings in the main app with OS culture auto-detection), 5-phase spring button feedback with Pointer Spotlight, and a clean editorial devlog on the website
- 🔐 **Private Hidden Vault:** AES-256-CBC + HMAC-SHA256 with PBKDF2 (50,000 iterations)
- 📦 **Transfer & backup:** full `.zip` archive, `.txt` / `.md` / `.html` export, and cloud sync folder mirror
- 🛡 **SHA-256 verified:** every release binary is verified by the smart installer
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
    $manAsset = Join-Path $root "docs\manifest.json"

    if (!$relExists) {
        Write-Host "Creating GitHub Release v$Version..." -ForegroundColor Cyan
        & $gh release create "v$Version" $setupAsset $appAsset $manAsset -R "$owner/$RepoName" --title "LumiNote v$Version" --notes-file $notesTmp
        if ($LASTEXITCODE -ne 0) { throw "gh release create failed." }
    } else {
        Write-Host "Updating GitHub Release v$Version..." -ForegroundColor Cyan
        & $gh release edit "v$Version" -R "$owner/$RepoName" --title "LumiNote v$Version" --notes-file $notesTmp
        if ($LASTEXITCODE -ne 0) { throw "gh release edit failed." }
        & $gh release upload "v$Version" $setupAsset $appAsset $manAsset -R "$owner/$RepoName" --clobber
        if ($LASTEXITCODE -ne 0) { throw "gh release upload failed." }
    }
}
finally {
    Remove-Item $notesTmp -Force -ErrorAction SilentlyContinue
}

Write-Host "RELEASE PUBLISHED! Site: https://master202p-dev.github.io/$RepoName/" -ForegroundColor Green
