$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$androidDir = Join-Path $root "android"
$distDir = Join-Path $root "dist"
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

# Read single source of truth VERSION (X.Y)
$vFile = Join-Path $root "VERSION"
if (!(Test-Path $vFile)) { throw "VERSION file missing." }
$Version = (Get-Content $vFile -Raw -Encoding UTF8).Trim()
if ($Version -notmatch '^(\d+)\.(\d)$') { throw "VERSION must be in X.Y format (got '$Version')." }
$verMajor = [int]$Matches[1]
$verMinor = [int]$Matches[2]
$verCode = ($verMajor * 10) + $verMinor

# Locate JDK (javac, java, keytool)
$jdkCandidates = @(
    $env:JAVA_HOME,
    "C:\Program Files\Eclipse Adoptium\jdk-21.0.13.10002-hotspot",
    "C:\Program Files\Eclipse Adoptium\jdk-17.0.21.10002-hotspot"
)
$jdk = $null
foreach ($c in $jdkCandidates) {
    if ($c -and (Test-Path (Join-Path $c "bin\javac.exe"))) { $jdk = $c; break }
}
if (!$jdk) {
    $jc = Get-Command javac -ErrorAction SilentlyContinue
    if ($jc) { $jdk = Split-Path -Parent (Split-Path -Parent $jc.Source) }
}
if (!$jdk) { throw "JDK (javac/java/keytool) not found." }
$java = Join-Path $jdk "bin\java.exe"
$javac = Join-Path $jdk "bin\javac.exe"
$keytool = Join-Path $jdk "bin\keytool.exe"

# Locate or download Build-Tools 35 + Platform API 34 (reuse existing cached tools if present)
$sharedBt = Join-Path $env:LOCALAPPDATA "ApkForgeToolchain\build-tools-35\android-15"
$sharedPl = Join-Path $env:LOCALAPPDATA "ApkForgeToolchain\platform-34\android-34"
$ownRoot = Join-Path $env:LOCALAPPDATA "LumiNoteToolchain"
New-Item -ItemType Directory -Force $ownRoot, $distDir | Out-Null

if ((Test-Path "$sharedBt\aapt2.exe") -and (Test-Path "$sharedPl\android.jar")) {
    $bt = $sharedBt
    $androidJar = "$sharedPl\android.jar"
    Write-Host "[0/6] Reusing cached Build-Tools 35 & Platform API 34." -ForegroundColor DarkGray
} else {
    $bt = Join-Path $ownRoot "build-tools-35\android-15"
    $pl = Join-Path $ownRoot "platform-34\android-34"
    $androidJar = "$pl\android.jar"
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    if (!(Test-Path "$bt\aapt2.exe")) {
        Write-Host "[0/6] Downloading Android Build-Tools 35 (~60 MB)..." -ForegroundColor Cyan
        $btZip = Join-Path $ownRoot "bt35.zip"
        Invoke-WebRequest -UseBasicParsing -Uri "https://dl.google.com/android/repository/build-tools_r35_windows.zip" -OutFile $btZip
        Expand-Archive -Force -Path $btZip -DestinationPath (Join-Path $ownRoot "build-tools-35")
        Remove-Item $btZip -Force
    }
    if (!(Test-Path $androidJar)) {
        Write-Host "[0/6] Downloading Android Platform API 34 (~60 MB)..." -ForegroundColor Cyan
        $plZip = Join-Path $ownRoot "p34.zip"
        Invoke-WebRequest -UseBasicParsing -Uri "https://dl.google.com/android/repository/platform-34-ext7_r02.zip" -OutFile $plZip
        Expand-Archive -Force -Path $plZip -DestinationPath (Join-Path $ownRoot "platform-34")
        Remove-Item $plZip -Force
    }
}

$aapt2 = Join-Path $bt "aapt2.exe"
$zipalign = Join-Path $bt "zipalign.exe"
$d8Jar = Join-Path $bt "lib\d8.jar"
$apksignerJar = Join-Path $bt "lib\apksigner.jar"

# Step 1: Runtime JS smoke-test in Node.js vm (catches TDZ, ReferenceError, missing DOM IDs, alert/confirm/prompt!)
Write-Host "[1/6] Running Android WebView JS runtime smoke-test..." -ForegroundColor Cyan
$wwwHtml = Join-Path $androidDir "assets\www\index.html"
$smokeJs = Join-Path $ownRoot "smoke_check.js"
$nodeTest = @'
const fs = require('fs');
const vm = require('vm');
const html = fs.readFileSync(process.argv[2], 'utf8');

if (/\b(?:window\.)?(?:alert|confirm|prompt)\s*\(/.test(html.replace(/<!--[\s\S]*?-->/g, '').replace(/\/\/.*$/gm, ''))) {
  console.error('FAIL: Forbidden browser dialog (alert/confirm/prompt) detected in Android HTML!');
  process.exit(1);
}

const ids = new Set();
for (const m of html.matchAll(/\bid="([^"]+)"/g)) ids.add(m[1]);
const scriptMatch = html.match(/<script>([\s\S]*?)<\/script>/);
if (!scriptMatch) { console.error('FAIL: No <script> tag found.'); process.exit(2); }
const code = scriptMatch[1];

const missingIds = [];
for (const m of code.matchAll(/\$\(\s*"([^"]+)"\s*\)/g)) {
  if (!ids.has(m[1])) missingIds.push(m[1]);
}
if (missingIds.length) {
  console.error('FAIL: Missing DOM IDs referenced via $("..."):', missingIds);
  process.exit(3);
}

const makeEl = (id) => ({
  id, value: '', textContent: '', innerHTML: '', className: '', style: {}, tagName: 'DIV',
  classList: { _s: new Set(), add(c){this._s.add(c);}, remove(c){this._s.delete(c);}, contains(c){return this._s.has(c);}, toggle(c, force){ const on = force !== undefined ? !!force : !this._s.has(c); if (on) this._s.add(c); else this._s.delete(c); return on; } },
  appendChild(){}, removeChild(){}, querySelector(){return makeEl('q');}, querySelectorAll(){return [makeEl('q0'), makeEl('q1')];},
  setAttribute(){}, getAttribute(){return '';}, getContext(){ return { fillStyle:'', strokeStyle:'', lineWidth:1, lineCap:'', lineJoin:'', globalAlpha:1, fillRect(){}, clearRect(){}, beginPath(){}, moveTo(){}, lineTo(){}, arc(){}, stroke(){}, fill(){}, strokeRect(){}, save(){}, restore(){}, drawImage(){} }; },
  getBoundingClientRect(){ return { left:0, top:0, width:360, height:640 }; },
  addEventListener(){},
  toDataURL(){ return 'data:image/png;base64,AA=='; }, setPointerCapture(){}, focus(){}, select(){},
  clientWidth: 360, clientHeight: 640
});
const els = new Map();
const doc = {
  documentElement: { lang: 'ru', setAttribute(){} },
  getElementById(id) {
    if (!ids.has(id)) throw new Error('DOM ID not found at runtime: ' + id);
    if (!els.has(id)) {
      const el = makeEl(id);
      if (id.endsWith('Modal') || id === 'editorView' || id === 'edDrawPane') el.classList.add('hidden');
      els.set(id, el);
    }
    return els.get(id);
  },
  createElement(tag) { return makeEl(tag); },
  createElementNS(ns, tag) { return makeEl(tag); },
  addEventListener(){}
};
const ctx = {
  window: null, document: doc, console, Math, Date, JSON, Set, Map, Array, Object, String, Number, Boolean, Promise, RegExp, Error, parseInt, encodeURIComponent,
  btoa: (s) => Buffer.from(s, 'binary').toString('base64'),
  atob: (s) => Buffer.from(s, 'base64').toString('binary'),
  setTimeout: () => 1, clearTimeout: () => {},
  localStorage: { _m: {}, getItem(k){return this._m[k]||null;}, setItem(k,v){this._m[k]=v;} },
  XMLSerializer: class { serializeToString(){ return '<svg/>'; } },
  Image: class {}
};
ctx.window = ctx;
ctx.window.crypto = { getRandomValues: (a) => a };
vm.createContext(ctx);
vm.runInContext(code, ctx);
if (!ctx.window.LumiApp || typeof ctx.window.LumiApp.handleBack !== 'function') {
  console.error('FAIL: window.LumiApp.handleBack missing after boot.');
  process.exit(4);
}
// Verify modal z-index layering (child modals strictly above base 80 modals!)
const zOf = (sel) => {
  const re = new RegExp(sel.replace(/[.*+?^${}()|[\]\\]/g, '\\$&') + '\\s*\\{[^}]*z-index:\\s*(\\d+)');
  const m = html.match(re);
  return m ? parseInt(m[1], 10) : -1;
};
const zBase = zOf('.modal-bg');
const zConsent = zOf('#consentModal');
const zPrompt = zOf('#promptModal, #confirmModal');
const zJson = zOf('#jsonModal');
if (!(zBase > 0 && zConsent > zBase && zPrompt > zConsent && zJson > zConsent)) {
  console.error('FAIL: Bad modal z-index hierarchy:', { zBase, zConsent, zPrompt, zJson });
  process.exit(5);
}
// Exercise Mind Map node lifecycle (open -> add child -> add sibling -> edit -> delete)
vm.runInContext(`
  closeModal("consentModal");
  if (store.notes.length === 0) createNewNote();
  selectedNoteId = store.notes[0].id;
  store.notes[0].mindMaps = [{ id: "mm_t", title: "Test", nodes: [{ id: "r", parentId: "", text: "Root", color: "#FF9F0A", collapsed: false }] }];
  openMindMap("mm_t");
  openMmEdit("child");
  $("mmEditInp").value = "Child A";
  commitMmEdit();
  if (store.notes[0].mindMaps[0].nodes.length !== 2) throw new Error("MindMap add child failed");
  openMmEdit("sibling");
  $("mmEditInp").value = "Child B";
  commitMmEdit();
  if (store.notes[0].mindMaps[0].nodes.length !== 3) throw new Error("MindMap add sibling failed");
  openMmEdit("edit");
  $("mmEditInp").value = "Child B2";
  commitMmEdit();
  const edited = store.notes[0].mindMaps[0].nodes.find(x => x.id === mmSelectedId);
  if (!edited || edited.text !== "Child B2") throw new Error("MindMap edit failed");
  openMmEdit("child");
  if (!window.LumiApp.handleBack()) throw new Error("handleBack did not close mmEditDock");
  $("mmDelNodeBtn").onclick();
  if (store.notes[0].mindMaps[0].nodes.length !== 2) throw new Error("MindMap delete failed");
  // Exercise Block Editor text-splitting & reorder + Inline Drawing tab
  const bn = { id: "blk_test", title: "T", body: "Hello world", checklist: [], tags: [], images: [], mindMaps: [], blocks: [] };
  store.notes.unshift(bn);
  selectedNoteId = bn.id;
  ensureNoteBlocks(bn);
  if (bn.blocks.length !== 1 || bn.blocks[0].text !== "Hello world") throw new Error("ensureNoteBlocks failed: " + bn.blocks.length);
  edActiveBlockId = bn.blocks[0].id;
  edActiveCursor = { start: 5, end: 6 };
  insertBlockAtCursor({ id: "img_mid", type: "image", dataUrl: "data:image/png;base64,AA==", isDrawing: true, strokes: [] });
  if (bn.blocks.length !== 3 || bn.blocks[0].text !== "Hello" || bn.blocks[1].id !== "img_mid" || bn.blocks[2].text !== "world") {
    throw new Error("Text split insert failed: " + JSON.stringify(bn.blocks.map(b => [b.type, b.text || b.id])));
  }
  moveBlock(1, 0);
  if (bn.blocks[0].id !== "img_mid") throw new Error("moveBlock failed");
  syncNoteLegacyFromBlocks(bn);
  if (bn.body !== "Hello\\n\\nworld") throw new Error("syncNoteLegacyFromBlocks body mismatch: " + bn.body);
  // Verify standalone Sketch Pad modal opens & Back closes it cleanly
  closeModal("mindMapModal");
  $("editorView").classList.remove("hidden");
  openSketchModal();
  if ($("sketchModal").classList.contains("hidden")) throw new Error("sketchModal failed to open");
  if (!window.LumiApp.handleBack()) throw new Error("handleBack did not close sketchModal");
  if (!$("sketchModal").classList.contains("hidden")) throw new Error("sketchModal stayed open after Back");
`, ctx);
console.log('ANDROID_JS_SMOKE_OK: ' + ids.size + ' DOM IDs checked, z-index OK (' + [zBase,zConsent,zPrompt,zJson].join('<') + '), MindMap CRUD + Block Split/Move + SketchModal OK, 0 TDZ/ReferenceError, 0 alert/confirm/prompt.');
'@
[System.IO.File]::WriteAllText($smokeJs, $nodeTest, $utf8NoBom)
& node $smokeJs $wwwHtml
if ($LASTEXITCODE -ne 0) { throw "Android JS smoke-test failed!" }
Remove-Item $smokeJs -Force -ErrorAction SilentlyContinue

# Step 2: Generate 5-density launcher icons from docs/assets/icon.png
Write-Host "[2/6] Generating 5-density Android launcher icons..." -ForegroundColor Cyan
$srcIconPath = Join-Path $root "docs\assets\icon.png"
$srcBmp = [System.Drawing.Bitmap]::FromFile($srcIconPath)
$densities = @{ "mipmap-mdpi" = 48; "mipmap-hdpi" = 72; "mipmap-xhdpi" = 96; "mipmap-xxhdpi" = 144; "mipmap-xxxhdpi" = 192 }
foreach ($k in $densities.Keys) {
    $sz = $densities[$k]
    $dDir = Join-Path $androidDir "res\$k"
    New-Item -ItemType Directory -Force $dDir | Out-Null
    $bmp = New-Object System.Drawing.Bitmap($sz, $sz)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.DrawImage($srcBmp, 0, 0, $sz, $sz)
    $g.Dispose()
    $bmp.Save((Join-Path $dDir "ic_launcher.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}
$srcBmp.Dispose()

# Sync versionCode / versionName in AndroidManifest.xml
$manifestPath = Join-Path $androidDir "AndroidManifest.xml"
$manXml = [System.IO.File]::ReadAllText($manifestPath, $utf8NoBom)
$manXml = [regex]::Replace($manXml, 'android:versionCode="\d+"', ('android:versionCode="{0}"' -f $verCode))
$manXml = [regex]::Replace($manXml, 'android:versionName="[^"]+"', ('android:versionName="{0}"' -f $Version))
[System.IO.File]::WriteAllText($manifestPath, $manXml, $utf8NoBom)

# Step 3: Clean build staging dir & compile resources (STRICTLY NO -A flag on Windows!)
Write-Host "[3/6] Running aapt2 compile & link (v$Version / code $verCode)..." -ForegroundColor Cyan
$work = Join-Path $ownRoot "build-work"
if (Test-Path $work) { Remove-Item -Recurse -Force $work }
New-Item -ItemType Directory -Force "$work\classes", "$work\dex" | Out-Null

$resZip = Join-Path $work "res.zip"
$unalignedApk = Join-Path $work "unaligned.apk"
& $aapt2 compile --dir (Join-Path $androidDir "res") -o $resZip
if ($LASTEXITCODE -ne 0) { throw "aapt2 compile failed." }

& $aapt2 link -I $androidJar --manifest $manifestPath --min-sdk-version 24 --target-sdk-version 34 --auto-add-overlay -o $unalignedApk $resZip
if ($LASTEXITCODE -ne 0) { throw "aapt2 link failed." }

# Step 4: Compile Java (--release 8) & DEX (d8 Build-Tools 35+)
Write-Host "[4/6] Compiling Java & generating classes.dex..." -ForegroundColor Cyan
$javaFiles = Get-ChildItem -Recurse -Filter "*.java" (Join-Path $androidDir "src") | Select-Object -ExpandProperty FullName
& $javac --release 8 -encoding UTF-8 -cp $androidJar -d "$work\classes" $javaFiles
if ($LASTEXITCODE -ne 0) { throw "javac failed." }

$classFiles = Get-ChildItem -Recurse -Filter "*.class" "$work\classes" | Select-Object -ExpandProperty FullName
& $java -cp $d8Jar com.android.tools.r8.D8 --release --min-api 24 --lib $androidJar --output "$work\dex" $classFiles
if ($LASTEXITCODE -ne 0) { throw "d8 failed." }

# Step 5: Pack classes.dex & assets/* with POSIX '/' slashes (STORED for binary media!)
Write-Host "[5/6] Packing POSIX-safe APK & asserting 0 backslashes..." -ForegroundColor Cyan
$zip = [System.IO.Compression.ZipFile]::Open($unalignedApk, [System.IO.Compression.ZipArchiveMode]::Update)
try {
    $dexPath = Join-Path $work "dex\classes.dex"
    $null = [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $dexPath, "classes.dex", [System.IO.Compression.CompressionLevel]::Optimal)

    $assetsRoot = Join-Path $androidDir "assets"
    Get-ChildItem -Recurse -File $assetsRoot | ForEach-Object {
        $rel = $_.FullName.Substring($assetsRoot.Length + 1).Replace('\', '/')
        $entryName = "assets/$rel"
        $ext = $_.Extension.ToLowerInvariant()
        $level = if (@('.png','.jpg','.jpeg','.webp','.mp3','.ogg','.mp4','.apk') -contains $ext) {
            [System.IO.Compression.CompressionLevel]::NoCompression
        } else {
            [System.IO.Compression.CompressionLevel]::Optimal
        }
        $null = [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $_.FullName, $entryName, $level)
    }
} finally {
    $zip.Dispose()
}

# Assert 0 backslashes inside ZIP entries (prevents Bug #1: Not Found!)
$checkZip = [System.IO.Compression.ZipFile]::OpenRead($unalignedApk)
try {
    $bad = @($checkZip.Entries | Where-Object { $_.FullName.Contains('\') })
    if ($bad.Count -gt 0) { throw "Backslash path found inside APK: $($bad.FullName -join ', ')" }
    $hasIndex = ($checkZip.Entries | Where-Object { $_.FullName -eq 'assets/www/index.html' }).Count -eq 1
    if (!$hasIndex) { throw "assets/www/index.html missing from APK!" }
} finally {
    $checkZip.Dispose()
}

# Step 6: zipalign BEFORE signing -> apksigner v1+v2+v3 -> verify!
Write-Host "[6/6] Zipaligning, signing (v1+v2+v3) & verifying APK..." -ForegroundColor Cyan
$alignedApk = Join-Path $work "aligned.apk"
& $zipalign -f -p 4 $unalignedApk $alignedApk
if ($LASTEXITCODE -ne 0) { throw "zipalign failed." }

# Dedicated signing keystore stored STRICTLY outside Git
$keystore = Join-Path $ownRoot "luminote-release.p12"
$ksPassFile = Join-Path $ownRoot "luminote-release.pass"
if (!(Test-Path $keystore)) {
    $rndPass = [Guid]::NewGuid().ToString("N") + "Ln!"
    [System.IO.File]::WriteAllText($ksPassFile, $rndPass, $utf8NoBom)
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    & $keytool -genkeypair -v -keystore $keystore -storetype PKCS12 -alias luminote `
        -keyalg RSA -keysize 2048 -validity 10000 `
        -storepass $rndPass -keypass $rndPass `
        -dname "CN=LumiNote, O=Master202p, C=RU" *> $null
    $ktCode = $LASTEXITCODE
    $ErrorActionPreference = $prevEap
    if ($ktCode -ne 0) { throw "keytool keystore generation failed." }
}
$ksPass = (Get-Content -Raw -Encoding UTF8 $ksPassFile).Trim()

$finalApk = Join-Path $distDir "LumiNote.apk"
if (Test-Path $finalApk) { Remove-Item $finalApk -Force }
& $java -jar $apksignerJar sign --ks $keystore --ks-type PKCS12 --ks-key-alias luminote `
    --ks-pass "pass:$ksPass" --key-pass "pass:$ksPass" `
    --v1-signing-enabled true --v2-signing-enabled true --v3-signing-enabled true `
    --out $finalApk $alignedApk
if ($LASTEXITCODE -ne 0) { throw "apksigner sign failed." }

& $java -jar $apksignerJar verify --verbose --min-sdk-version 24 $finalApk
if ($LASTEXITCODE -ne 0) { throw "apksigner verify failed." }

$badging = & $aapt2 dump badging $finalApk 2>&1 | Select-Object -First 4
Write-Host ("  -> " + ($badging -join "`n  -> ")) -ForegroundColor DarkGray

$apkSha = (Get-FileHash -Path $finalApk -Algorithm SHA256).Hash.ToLowerInvariant()
$apkSize = (Get-Item $finalApk).Length

# Update docs/manifest.json with androidUrl / androidSize / androidSha256 (if manifest exists)
$docManifestPath = Join-Path $root "docs\manifest.json"
if (Test-Path $docManifestPath) {
    $mObj = Get-Content -Raw -Encoding UTF8 $docManifestPath | ConvertFrom-Json
    $androidUrl = "https://github.com/Master202p-dev/LumiNote/releases/download/v$Version/LumiNote.apk"
    $mObj | Add-Member -Force -NotePropertyName "androidUrl" -NotePropertyValue $androidUrl
    $mObj | Add-Member -Force -NotePropertyName "androidSize" -NotePropertyValue $apkSize
    $mObj | Add-Member -Force -NotePropertyName "androidSha256" -NotePropertyValue $apkSha
    [System.IO.File]::WriteAllText($docManifestPath, ($mObj | ConvertTo-Json -Depth 6), $utf8NoBom)
}

Write-Host ("BUILD ANDROID COMPLETE! dist\LumiNote.apk: {0} bytes | SHA-256: {1}" -f $apkSize, $apkSha) -ForegroundColor Green
