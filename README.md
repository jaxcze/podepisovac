# Podepisovač

Aplikace pro podepisování a ověřování PDF (eObčanka / PostSignum, případně soubor .p12).
Okno je WinForms (.NET 10), podpisy dělá pyHanko zabalený do `pyhanko-standalone.exe`.
Návod pro uživatele je v `gui/README.txt`.

## Sestavení (Windows)

1. `python -m PyInstaller --noconfirm pyhanko-standalone.spec` (vznikne `dist/pyhanko-standalone.exe`)
2. V `gui`: `dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o ..\Podepisovac-RRMMDD`
3. Smazat `Podepisovac.pdb`, zkopírovat `gui/README.txt`.

## Aktualizace nástrojů

`.\aktualizovat.ps1` jen ukáže novější verze knihoven, `.\aktualizovat.ps1 -Provest` aktualizuje,
sestaví, spustí `testy/proved_testy.py` a vytvoří nový balíček (při selhání vrátí původní verze).

## Struktura

- `gui/` – aplikace v C#
- `spustit.py`, `pyhanko_patch.py`, `pole_pdf.py`, `list_certs.py` – pomocný nástroj a úpravy pyHanko
- `testy/` – automatické kontroly podepisování

## Vydání a aktualizace

Hotový balíček se nahrává jako `Podepisovac.zip` do releasu na GitHubu (tag `vRRRR.M.D`, stejné číslo jako `<Version>` v `gui/Podepisovac.csproj`).
Do releasu patří i instalační program `Podepisovac-Setup.exe` (Inno Setup, skript `instalator/Podepisovac.iss`). Oba soubory vytvoří `.\vydani.ps1 -Balicek .\Podepisovac-RRMMDD`. Názvy souborů se nemění, aby fungovaly odkazy `releases/latest/download/Podepisovac.zip` a `releases/latest/download/Podepisovac-Setup.exe`. Aplikace v nabídce Nápověda umí zkontrolovat nový release, stáhnout ho a nainstalovat (viz `gui/README.txt`).

## Licence

MIT, viz soubor `LICENSE`. Do vydávaného balíčku se kopíruje `gui/LICENSE.txt` (obsahuje i licenci pyHanko) a `gui/THIRD-PARTY-NOTICES.txt` (licence ostatních knihoven v pomocných nástrojích, vzniká skriptem `licence_tretich_stran.py` při `aktualizovat.ps1 -Provest`).
