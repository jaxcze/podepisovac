"""Zabali slozku s balickem do zipu tak, aby byl uvnitr jeden korenovy adresar Podepisovac/.

Pouziti: python zip_vydani.py <slozka-s-balickem> <vysledny.zip>   (vola vydani.ps1)
"""
import os
import sys
import zipfile

zdroj, cil = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(cil, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for slozka, _, soubory in os.walk(zdroj):
        for s in sorted(soubory):
            cesta = os.path.join(slozka, s)
            z.write(cesta, "Podepisovac/" + os.path.relpath(cesta, zdroj).replace(os.sep, "/"))
