$ErrorActionPreference = "Stop"

$env:DOTNET_ROOT = "$env:LOCALAPPDATA\Microsoft\dotnet"
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"

$root = Split-Path -Parent $PSScriptRoot
& "$PSScriptRoot\build_all.ps1"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$godot = Get-ChildItem -Path "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono*" -Filter "Godot_v4.7.2-stable_mono_win64_console.exe" -Recurse | Select-Object -First 1 -ExpandProperty FullName
$exportDir = "$root\export\pc"
New-Item -ItemType Directory -Force $exportDir | Out-Null

Write-Host "Exporting Windows Desktop build to $exportDir\FarmVilla.exe ..."
& $godot --headless --path "$root\src\FarmVilla.GameClient" --export-release "Windows Desktop" "../../export/pc/FarmVilla.exe"
if ($LASTEXITCODE -ne 0) {
    Write-Warning "Godot Export Templates may not be installed yet. Open Godot Editor -> Manage Export Templates to install 4.7.2.stable.mono templates."
}
