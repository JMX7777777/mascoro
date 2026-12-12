# Lädt das KI-Erkennungsmodell (Phase 8) einmalig herunter und prüft jede Datei per SHA-256.
# Ziel: %LOCALAPPDATA%\Mascoro\models\ner-mbert-hrl. Die App selbst lädt nie etwas aus dem Internet.
# Prüfsummen = src/Mascoro.Infrastructure/Semantic/NerModelFiles.cs
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$revision = '263e82c06569c8c2ac46238a7ae5107598934234'
$base = "https://huggingface.co/Xenova/bert-base-multilingual-cased-ner-hrl/resolve/$revision"
$target = if ($env:MASCORO_MODEL_DIR) { $env:MASCORO_MODEL_DIR } else { Join-Path $env:LOCALAPPDATA 'Mascoro\models\ner-mbert-hrl' }

$files = @(
    @{ Source = 'onnx/model_quantized.onnx'; Sha256 = '5b65139844be260b624a2a13782b01d122e613d64ce16ed0ba4d82e0b816f1a9' },
    @{ Source = 'vocab.txt'; Sha256 = 'fe0fda7c425b48c516fc8f160d594c8022a0808447475c1a7c6d6479763f310c' },
    @{ Source = 'config.json'; Sha256 = '7aa891abae067f95a40f5e2005b3de44824a083f256802934a993d301ec25076' }
)

New-Item -ItemType Directory -Force -Path $target | Out-Null
foreach ($f in $files) {
    $name = Split-Path $f.Source -Leaf
    $file = Join-Path $target $name
    if ((Test-Path $file) -and ((Get-FileHash $file -Algorithm SHA256).Hash -eq $f.Sha256)) {
        Write-Host "vorhanden: $name"
        continue
    }
    Write-Host "lade: $name"
    Invoke-WebRequest -Uri "$base/$($f.Source)" -OutFile "$file.part" -UseBasicParsing
    $actual = (Get-FileHash "$file.part" -Algorithm SHA256).Hash
    if ($actual -ne $f.Sha256) {
        Remove-Item "$file.part" -Force
        throw "Prüfsumme von $name stimmt nicht ($actual) - Datei verworfen."
    }
    Move-Item -Force "$file.part" $file
}
Write-Host "Modell bereit: $target"
