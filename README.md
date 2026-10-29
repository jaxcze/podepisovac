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

## Licence

MIT, viz soubor `LICENSE`. Do vydávaného balíčku se kopíruje `gui/LICENSE.txt` (obsahuje i licenci pyHanko).
