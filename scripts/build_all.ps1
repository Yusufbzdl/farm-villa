$ErrorActionPreference = "Stop"

$env:DOTNET_ROOT = "$env:LOCALAPPDATA\Microsoft\dotnet"
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"

$root = Split-Path -Parent $PSScriptRoot
Write-Host "=== 1. Syncing JSON Data Contracts ==="
Copy-Item "$root\data\*.json" "$root\src\FarmVilla.GameClient\assets\data\" -Force

Write-Host "=== 2. Building FarmVilla.sln ==="
dotnet build "$root\FarmVilla.sln"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "=== 3. Running 30 Automated Tests ==="
dotnet test "$root\tests\FarmVilla.Tests\FarmVilla.Tests.csproj" --no-build
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "=== 4. Verifying Godot 4.7.2 Mono Scene Load ==="
$godot = Get-ChildItem -Path "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono*" -Filter "Godot_v4.7.2-stable_mono_win64_console.exe" -Recurse | Select-Object -First 1 -ExpandProperty FullName
if ($godot) {
    & $godot --path "$root\src\FarmVilla.GameClient" --quit-after 3
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

Write-Host "=== ALL CHECKS PASSED ==="
