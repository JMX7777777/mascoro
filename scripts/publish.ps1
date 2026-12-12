# Baut Mascoro für Windows: dotnet publish (self-contained) + KI-Modell + Tesseract → Inno-Setup-Installer.
# Aufruf:  powershell -ExecutionPolicy Bypass -File scripts\publish.ps1 [-Runtimes win-x64,win-arm64] [-SkipInstaller]
# Braucht: .NET SDK (global.json), Inno Setup 6 (ISCC.exe), Tesseract mit deutschen Sprachdaten, KI-Modell (scripts\download-models.ps1).
# Ergebnis: artifacts\installer\Mascoro-<Version>-windows-<arch>-setup.exe
param(
    [string[]] $Runtimes = @('win-x64', 'win-arm64'),
    [switch] $SkipInstaller
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$project = Join-Path $repo 'src\Mascoro.UI\Mascoro.UI.csproj'
$dotnet = if (Get-Command dotnet -ErrorAction SilentlyContinue) { 'dotnet' } else { Join-Path $env:ProgramFiles 'dotnet\dotnet.exe' }

# Einzige Versionsquelle: <Version> in Directory.Build.props (hier über das UI-Projekt gelesen)
$version = (& $dotnet msbuild $project -getProperty:Version).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Version nicht lesbar: '$version'" }
Write-Host "Mascoro $version"

# KI-Modell (geprüft per SHA-256 im Download-Skript)
$modelDir = if ($env:MASCORO_MODEL_DIR) { $env:MASCORO_MODEL_DIR } else { Join-Path $env:LOCALAPPDATA 'Mascoro\models\ner-mbert-hrl' }
& (Join-Path $PSScriptRoot 'download-models.ps1')

# Tesseract: Programm + Bibliotheken + Sprachdaten deu/eng/osd (ohne Trainingswerkzeuge und Dokumentation)
$tesseract = if ($env:MASCORO_TESSERACT_DIR) { $env:MASCORO_TESSERACT_DIR } else { Join-Path $env:ProgramFiles 'Tesseract-OCR' }
foreach ($needed in @('tesseract.exe', 'tessdata\deu.traineddata', 'tessdata\eng.traineddata', 'tessdata\osd.traineddata')) {
    if (-not (Test-Path (Join-Path $tesseract $needed))) { throw "Tesseract unvollständig: $needed fehlt in $tesseract" }
}

$iscc = @(
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $SkipInstaller -and -not $iscc) { throw 'Inno Setup 6 nicht gefunden (winget install JRSoftware.InnoSetup).' }

$installerDir = Join-Path $repo 'artifacts\installer'
New-Item -ItemType Directory -Force -Path $installerDir | Out-Null

foreach ($rid in $Runtimes) {
    $out = Join-Path $repo "artifacts\publish\$rid"
    if (Test-Path $out) { Remove-Item $out -Recurse -Force }
    & $dotnet publish $project -c Release -r $rid --self-contained -p:DebugType=None -p:DebugSymbols=false -o (Join-Path $out 'app')
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish $rid fehlgeschlagen" }

    $models = Join-Path $out 'models\ner-mbert-hrl'
    New-Item -ItemType Directory -Force -Path $models | Out-Null
    Copy-Item (Join-Path $modelDir '*') $models

    $tess = Join-Path $out 'tesseract'
    New-Item -ItemType Directory -Force -Path (Join-Path $tess 'tessdata') | Out-Null
    Copy-Item (Join-Path $tesseract 'tesseract.exe'), (Join-Path $tesseract '*.dll') $tess
    foreach ($lang in @('deu', 'eng', 'osd')) { Copy-Item (Join-Path $tesseract "tessdata\$lang.traineddata") (Join-Path $tess 'tessdata') }
    if (Test-Path (Join-Path $tesseract 'tessdata\configs')) { Copy-Item (Join-Path $tesseract 'tessdata\configs') (Join-Path $tess 'tessdata') -Recurse }

    if ($SkipInstaller) { continue }
    $arch = $rid.Substring(4)
    $allowed = if ($arch -eq 'arm64') { 'arm64' } else { 'x64compatible' }
    $template = Get-Content (Join-Path $repo 'installer\windows\Mascoro.iss') -Raw -Encoding UTF8
    $script = $template.Replace('{VERSION}', $version).Replace('{ARCHALLOWED}', $allowed).Replace('{ARCH}', $arch).
        Replace('{SOURCE}', $out).Replace('{REPO}', $repo).Replace('{OUTPUT}', $installerDir)
    $generated = Join-Path $out 'Mascoro.iss'
    [IO.File]::WriteAllText($generated, $script, (New-Object Text.UTF8Encoding $true))
    & $iscc /Q $generated
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup $rid fehlgeschlagen" }
}
Get-ChildItem $installerDir | ForEach-Object { '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower(), $_.Name }
