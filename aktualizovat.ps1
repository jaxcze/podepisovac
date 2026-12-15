# Aktualizace vnitrnich nastroju Podepisovace (pyHanko a dalsi knihovny) s automatickou kontrolou.
#
#   .\aktualizovat.ps1                  jen zjisti, co ma novou verzi (nic nemeni)
#   .\aktualizovat.ps1 -Provest         aktualizuje, znovu sestavi, otestuje a vytvori novy balicek
#   .\aktualizovat.ps1 -Provest -Sit    totez a navic otestuje i casove razitko (potrebuje internet)
#
# Novy balicek se ulozi do slozky Podepisovac-RRMMDD (rok, mesic, den); pokud uz dnes existuje,
# pripoji se -2, -3 atd., takze se nic nepřepíše. Jinou slozku lze zadat parametrem -Vystup.
# Pri selhani kontrol se puvodni verze knihoven vrati a nic se neprepise.

param(
    [switch]$Provest,
    [switch]$Sit,
    [string]$Vystup = ''
)

$ErrorActionPreference = 'Stop'
if (-not $Vystup) {
    $zaklad = Join-Path $PSScriptRoot ('Podepisovac-' + (Get-Date -Format 'yyMMdd'))
    $Vystup = $zaklad
    for ($i = 2; Test-Path $Vystup; $i++) { $Vystup = "$zaklad-$i" }
}
Set-Location $PSScriptRoot
$env:PYTHONIOENCODING = 'utf-8'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$knihovny = @('pyHanko', 'pyhanko-cli', 'pyhanko-certvalidator', 'pyinstaller', 'pyinstaller-hooks-contrib',
              'uharfbuzz', 'python-pkcs11', 'fonttools', 'signxml', 'xsdata', 'aiohttp', 'lxml', 'platformdirs', 'cryptography', 'pdfminer.six')

function Krok($text) { Write-Host "`n== $text" -ForegroundColor Cyan }

function Spust-Python {
    param([string[]]$Argumenty)
    # Poznamky na chybovem vystupu (napr. [notice] od pipu) nejsou chyba, rozhoduje jen navratovy kod.
    $puvodni = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & python @Argumenty } finally { $ErrorActionPreference = $puvodni }
    if ($LASTEXITCODE -ne 0) { throw "Prikaz selhal: python $($Argumenty -join ' ')" }
}

$dotnet = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'
if (-not (Test-Path $dotnet)) { $dotnet = 'dotnet' }

Krok 'Nainstalovane verze a novejsi verze'
$zastarale = @{}
try {
    $json = & python -m pip --disable-pip-version-check list --outdated --format=json 2>$null | ConvertFrom-Json
    foreach ($z in $json) { $zastarale[$z.name.ToLower()] = $z }
} catch { Write-Warning 'Nepodarilo se zjistit novejsi verze (chybi internet?).' }

$instalovane = @{}
foreach ($r in (& python -m pip --disable-pip-version-check list --format=json | ConvertFrom-Json)) { $instalovane[$r.name.ToLower()] = $r.version }

$mamAktualizovat = $false
foreach ($k in $knihovny) {
    $klic = $k.ToLower()
    $ted = $instalovane[$klic]
    if (-not $ted) { Write-Host ("  {0,-28} neni nainstalovano" -f $k) -ForegroundColor Yellow; continue }
    if ($zastarale.ContainsKey($klic)) {
        $mamAktualizovat = $true
        Write-Host ("  {0,-28} {1}  ->  {2}" -f $k, $ted, $zastarale[$klic].latest_version) -ForegroundColor Yellow
    } else {
        Write-Host ("  {0,-28} {1}  (aktualni)" -f $k, $ted)
    }
}
Write-Host ("  {0,-28} {1}" -f '.NET SDK', (& $dotnet --version))
Write-Host '  (.NET SDK se neaktualizuje automaticky. Novou verzi je potreba nainstalovat rucne.)'

Krok 'Platnost pribalenych certifikatu PostSignum'
& python (Join-Path $PSScriptRoot 'testy\proved_testy.py') --certy
if ($LASTEXITCODE -ne 0) { Write-Warning 'Nektery certifikat brzy vyprsi, pripravte novy do slozky gui\ca.' }

if (-not $Provest) {
    Write-Host "`nNic se nezmenilo. Pro provedeni aktualizace spust: .\aktualizovat.ps1 -Provest" -ForegroundColor Green
    if (-not $mamAktualizovat) { Write-Host 'Vsechny sledovane knihovny jsou aktualni.' }
    return
}

Krok 'Zaloha stavajicich verzi'
$zaloha = Join-Path $PSScriptRoot ("verze-pred-aktualizaci-{0:yyyyMMdd-HHmmss}.txt" -f (Get-Date))
& python -m pip freeze | Set-Content -Encoding utf8 $zaloha
Write-Host "  Ulozeno do $zaloha (slouzi i k vraceni zpet)"

function Vrat-Zpet {
    Write-Warning 'Vracim puvodni verze knihoven.'
    & python -m pip --disable-pip-version-check install --quiet -r $zaloha
}

try {
    Krok 'Aktualizace knihoven'
    Spust-Python (@('-m', 'pip', 'install', '--upgrade') + $knihovny)

    Krok 'Sestaveni pomocneho nastroje (pyhanko-standalone.exe), trva pár minut'
    $nove = Join-Path $PSScriptRoot 'dist-nove'
    Spust-Python @('-m', 'PyInstaller', '--noconfirm', '--distpath', $nove, '--workpath', (Join-Path $PSScriptRoot 'build-nove'), 'pyhanko-standalone.spec')

    Krok 'Sestaveni nastroje pro vypis certifikatu (pyhanko-list-certs.exe)'
    Spust-Python @('-m', 'PyInstaller', '--noconfirm', '--onefile', '--console', '--name', 'pyhanko-list-certs', '--hidden-import', 'cffi',
        '--distpath', $nove, '--workpath', (Join-Path $PSScriptRoot 'build-nove-certy'), '--specpath', (Join-Path $PSScriptRoot 'build-nove-certy'), 'list_certs.py')

    Krok 'Automaticke kontroly noveho nastroje'
    $testArg = @((Join-Path $PSScriptRoot 'testy\proved_testy.py'), '--exe', (Join-Path $nove 'pyhanko-standalone.exe'))
    if ($Sit) { $testArg += '--sit' }
    Spust-Python $testArg
} catch {
    Write-Host "`nAKTUALIZACE SELHALA: $($_.Exception.Message)" -ForegroundColor Red
    Vrat-Zpet
    Write-Host 'Puvodni stav zustal, nic nebylo nahrazeno. Podrobnosti jsou vyse.' -ForegroundColor Red
    exit 1
}

Krok 'Kontroly prosly, nahrazuji pomocny nastroj'
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
if (Test-Path (Join-Path $dist 'pyhanko-standalone.exe')) {
    Copy-Item (Join-Path $dist 'pyhanko-standalone.exe') (Join-Path $dist 'pyhanko-standalone.exe.predchozi') -Force
}
Copy-Item (Join-Path $nove 'pyhanko-standalone.exe') (Join-Path $dist 'pyhanko-standalone.exe') -Force
if (Test-Path (Join-Path $dist 'pyhanko-list-certs.exe')) {
    Copy-Item (Join-Path $dist 'pyhanko-list-certs.exe') (Join-Path $dist 'pyhanko-list-certs.exe.predchozi') -Force
}
Copy-Item (Join-Path $nove 'pyhanko-list-certs.exe') (Join-Path $dist 'pyhanko-list-certs.exe') -Force
Remove-Item -Recurse -Force $nove, (Join-Path $PSScriptRoot 'build-nove'), (Join-Path $PSScriptRoot 'build-nove-certy') -ErrorAction SilentlyContinue

Krok 'Licence knihoven ve vlastnich nastrojich (gui\THIRD-PARTY-NOTICES.txt)'
Spust-Python @((Join-Path $PSScriptRoot 'licence_tretich_stran.py'))

Krok "Sestaveni aplikace do slozky $Vystup"
Push-Location (Join-Path $PSScriptRoot 'gui')
try {
    $puvodni = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'   # zpravy na chybovem vystupu nejsou chyba, rozhoduje navratovy kod
    try { & $dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o $Vystup }
    finally { $ErrorActionPreference = $puvodni }
    if ($LASTEXITCODE -ne 0) { throw 'Sestaveni aplikace selhalo.' }
    Remove-Item (Join-Path $Vystup 'Podepisovac.pdb') -ErrorAction SilentlyContinue
    Copy-Item README.txt $Vystup -Force
} finally { Pop-Location }

Krok 'Kontrola hotoveho balicku'
Spust-Python @((Join-Path $PSScriptRoot 'testy\proved_testy.py'), '--exe', (Join-Path $Vystup 'pyhanko-standalone.exe'))

Write-Host "`nHotovo. Novy balicek je ve slozce: $Vystup" -ForegroundColor Green
Write-Host "Puvodni verze knihoven jsou zapsany v: $zaloha"
