param(
    [Parameter(Mandatory = $true)][string]$ModelDirectory,
    [string]$PythonExe = "py",
    [switch]$UseExistingEnvironment
)
$ErrorActionPreference = "Stop"
$voiceRoot = [IO.Path]::GetFullPath($PSScriptRoot)
$modelRoot = (Resolve-Path -LiteralPath $ModelDirectory).Path
foreach ($name in @("model.int8.onnx", "tokens.txt")) {
    if (-not (Test-Path -LiteralPath (Join-Path $modelRoot $name))) { throw "Missing model file: $name" }
}
$runtimeBase = [IO.Path]::GetFullPath((Join-Path $voiceRoot "runtime"))
$workRoot = [IO.Path]::GetFullPath((Join-Path $voiceRoot ".build"))
foreach ($target in @($runtimeBase, $workRoot)) {
    if (-not $target.StartsWith($voiceRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Generated output must stay inside Tools/Voice"
    }
}
New-Item -ItemType Directory -Path $workRoot -Force | Out-Null
# Cache model inputs before PyInstaller replaces its generated output folder.
# This also preserves the model when rebuilding from the bundled model directory.
$modelCache = Join-Path $workRoot "model-input"
New-Item -ItemType Directory -Path $modelCache -Force | Out-Null
foreach ($name in @("model.int8.onnx", "tokens.txt", "LICENSE", "README.md")) {
    $source = Join-Path $modelRoot $name
    $target = Join-Path $modelCache $name
    if ((Test-Path -LiteralPath $source) -and ([IO.Path]::GetFullPath($source) -ne [IO.Path]::GetFullPath($target))) {
        Copy-Item -LiteralPath $source -Destination $target -Force
    }
}
$modelRoot = $modelCache
$ignoreFile = Join-Path $voiceRoot ".gitignore"
foreach ($rule in @(".venv/", "__pycache__/", "*.pyc", "runtime/", ".build/", "models/")) {
    $existing = if (Test-Path -LiteralPath $ignoreFile) { Get-Content -LiteralPath $ignoreFile } else { @() }
    if ($existing -notcontains $rule) { Add-Content -LiteralPath $ignoreFile -Value $rule -Encoding UTF8 }
}
if ($UseExistingEnvironment) {
    $voicePython = (Get-Command $PythonExe -ErrorAction Stop).Source
} else {
    $venv = Join-Path $voiceRoot ".venv"
    $voicePython = Join-Path $venv "Scripts/python.exe"
    if (-not (Test-Path -LiteralPath $voicePython)) {
        if ($PythonExe -eq "py") { & py -3.13 -m venv $venv }
        else { & $PythonExe -m venv $venv }
        if ($LASTEXITCODE -ne 0) { throw "Could not create Python environment" }
    }
}
& $voicePython -m pip install -r (Join-Path $voiceRoot "requirements-build.txt")
if ($LASTEXITCODE -ne 0) { throw "Dependency installation failed" }
$pyArgs = @("-m", "PyInstaller", "--noconfirm", "--onedir", "--console", "--noupx",
    "--name", "VoiceRuntime", "--distpath", $runtimeBase, "--workpath", $workRoot,
    "--specpath", $workRoot, "--collect-all", "sherpa_onnx", "--collect-all", "numpy",
    "--collect-all", "sounddevice", "--collect-all", "_sounddevice_data",
    "--hidden-import", "_cffi_backend", "--exclude-module", "av", (Join-Path $voiceRoot "voice_runtime.py"))
& $voicePython @pyArgs
if ($LASTEXITCODE -ne 0) { throw "Voice executable packaging failed" }
$bundle = Join-Path $runtimeBase "VoiceRuntime"
$models = Join-Path $bundle "model"
New-Item -ItemType Directory -Path $models -Force | Out-Null
foreach ($name in @("model.int8.onnx", "tokens.txt", "LICENSE", "README.md")) {
    $source = Join-Path $modelRoot $name
    if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination (Join-Path $models $name) -Force }
}
$runtimeExe = Join-Path $bundle "VoiceRuntime.exe"
& $runtimeExe --model $models --check --log-file (Join-Path $workRoot "package-check.log")
if ($LASTEXITCODE -ne 0) { throw "Packaged executable check failed. See .build/package-check.log" }
@{ format = 1; platform = "windows-x64"; entry = "VoiceRuntime.exe"; model = "model" } |
    ConvertTo-Json | Set-Content -LiteralPath (Join-Path $bundle "runtime-manifest.json") -Encoding UTF8
Write-Host "READY: $bundle"
Write-Host "The model/native-library check passed. Microphone speech must still be tested in Unity."
