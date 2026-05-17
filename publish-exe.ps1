# Genere UN SEUL fichier GVAL.CarLoc.exe a envoyer (.NET inclus).
# Usage : .\publish-exe.ps1
# Sortie : dist\GVAL.CarLoc.exe

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$out = Join-Path $root "dist"

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Path $out | Out-Null

Write-Host "Publication en cours..." -ForegroundColor Cyan
dotnet publish (Join-Path $root "src\GVAL.CarLoc\GVAL.CarLoc.csproj") `
    -c Release `
    -p:PortableExe=true `
    -o $out

$exe = Join-Path $out "GVAL.CarLoc.exe"
if (-not (Test-Path $exe)) {
    Write-Host "Erreur : GVAL.CarLoc.exe introuvable." -ForegroundColor Red
    exit 1
}

Get-ChildItem $out -File | Where-Object { $_.Name -ne "GVAL.CarLoc.exe" } | Remove-Item -Force

$sizeMb = [math]::Round((Get-Item $exe).Length / 1MB, 1)
Write-Host ""
Write-Host "Termine." -ForegroundColor Green
Write-Host "Fichier a envoyer : $exe"
Write-Host "Taille : $sizeMb Mo"
Write-Host "Sur l autre PC : demarrer MySQL/WAMP puis double-clic sur l exe."
