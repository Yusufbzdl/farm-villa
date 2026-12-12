$ErrorActionPreference = "Stop"

$env:DOTNET_ROOT = "$env:LOCALAPPDATA\Microsoft\dotnet"
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"

$root = Split-Path -Parent $PSScriptRoot
& "$PSScriptRoot\build_all.ps1"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$godot = Get-ChildItem -Path "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono*" -Filter "Godot_v4.7.2-stable_mono_win64_console.exe" -Recurse | Select-Object -First 1 -ExpandProperty FullName
$exportDir = "$root\export\android"
New-Item -ItemType Directory -Force $exportDir | Out-Null

Write-Host "Exporting Android APK build to $exportDir\FarmVilla.apk ..."
& $godot --headless --path "$root\src\FarmVilla.GameClient" --export-release "Android" "../../export/android/FarmVilla.apk"
if ($LASTEXITCODE -ne 0) {
    Write-Warning "Godot Android Export Templates or Android SDK may not be configured yet. Check Godot Editor -> Editor Settings -> Export -> Android."
}
