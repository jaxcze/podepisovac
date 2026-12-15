# Pripravi soubory k vydani z hotoveho balicku (slozka Podepisovac-RRMMDD z aktualizovat.ps1):
#   Podepisovac.zip        prenosna verze (rozbalit a spustit)
#   Podepisovac-Setup.exe  instalacni program (Start menu, Program Files nebo slozka uzivatele, odinstalace)
# Vse se ulozi do slozky <balicek>-vydani. Nazvy souboru se nemeni, aby fungovaly odkazy
# https://github.com/jaxcze/podepisovac/releases/latest/download/Podepisovac.zip a .../Podepisovac-Setup.exe
#
#   .\vydani.ps1 -Balicek .\Podepisovac-261215

param(
    [Parameter(Mandatory)][string]$Balicek,
    [string]$Iscc = ''
)

$ErrorActionPreference = 'Stop'
$Balicek = (Resolve-Path $Balicek).Path
$koren = $PSScriptRoot
$verze = ([xml](Get-Content (Join-Path $koren 'gui\Podepisovac.csproj') -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $verze) { throw 'V gui\Podepisovac.csproj chybi <Version>.' }

foreach ($soubor in 'Podepisovac.exe', 'pyhanko-standalone.exe', 'pyhanko-list-certs.exe', 'README.txt', 'LICENSE.txt', 'THIRD-PARTY-NOTICES.txt', 'ca') {
    if (-not (Test-Path (Join-Path $Balicek $soubor))) { throw "V balicku chybi $soubor" }
}
$skutecna = (Get-Item (Join-Path $Balicek 'Podepisovac.exe')).VersionInfo.FileVersion
if ($skutecna -ne "$verze.0") { throw "Podepisovac.exe ma verzi $skutecna, csproj uvadi $verze. Sestavte balicek znovu." }

if (-not $Iscc) {
    $hledat = @(
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")
    $Iscc = $hledat | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $Iscc) { throw 'Inno Setup (ISCC.exe) nebyl nalezen. Nainstalujte Inno Setup 6 nebo zadejte -Iscc.' }

$vystup = "$Balicek-vydani"
New-Item -ItemType Directory -Force $vystup | Out-Null
Remove-Item (Join-Path $vystup 'Podepisovac.zip'), (Join-Path $vystup 'Podepisovac-Setup.exe') -ErrorAction SilentlyContinue

Write-Host "== Zip (prenosna verze) $verze"
& python (Join-Path $koren 'zip_vydani.py') $Balicek (Join-Path $vystup 'Podepisovac.zip')
if ($LASTEXITCODE -ne 0) { throw 'Vytvoreni zipu selhalo.' }

Write-Host "== Instalacni program $verze"
& $Iscc "/DVerze=$verze" "/DZdroj=$Balicek" "/DVystup=$vystup" (Join-Path $koren 'instalator\Podepisovac.iss')
if ($LASTEXITCODE -ne 0) { throw 'Sestaveni instalacniho programu selhalo.' }

Write-Host "`nHotovo, soubory k vydani jsou ve slozce: $vystup"
Get-ChildItem $vystup | ForEach-Object { '  {0}  {1:N0} B  SHA256 {2}' -f $_.Name, $_.Length, (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower() }
