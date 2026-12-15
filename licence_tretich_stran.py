"""Vytvori gui/THIRD-PARTY-NOTICES.txt: seznam knihoven zabalenych v pomocnych nastrojich
(pyhanko-standalone.exe, pyhanko-list-certs.exe) i s jejich licencnimi texty.

Seznam se zjistuje primo z hotovych exe (ktere moduly a soubory obsahuji) a licencni texty se berou
z metadat nainstalovanych knihoven, takze vzdy odpovidaji skutecne zabalenym verzim.

Spusteni:  python licence_tretich_stran.py [--exe dist/pyhanko-standalone.exe --exe dist/pyhanko-list-certs.exe]
"""
import argparse
import importlib.metadata as md
import os
import sys
import tempfile

from PyInstaller.archive.readers import CArchiveReader, ZlibArchiveReader

ZAKLAD = os.path.dirname(os.path.abspath(__file__))
VYSTUP = os.path.join(ZAKLAD, "gui", "THIRD-PARTY-NOTICES.txt")
VYCHOZI_EXE = [os.path.join(ZAKLAD, "dist", "pyhanko-standalone.exe"),
               os.path.join(ZAKLAD, "dist", "pyhanko-list-certs.exe")]
# Soubory v metadatech, ktere jsou licencnimi texty
LICENCNI_JMENA = ("license", "licence", "copying", "notice", "copyright")
# pyHanko je uveden v LICENSE.txt vlastni licenci, tady se nezdvojuje
VYNECHAT = {"pyhanko"}


def moduly_v_exe(cesta):
    nazvy = set()
    ar = CArchiveReader(cesta)
    for jmeno, (_ofs, _dlen, _ulen, _flag, typ) in ar.toc.items():
        if typ == "z":
            data = ar.extract(jmeno)
            tmp = tempfile.mktemp(suffix=".pyz")
            with open(tmp, "wb") as f:
                f.write(data if isinstance(data, bytes) else data[1])
            try:
                nazvy |= {k.split(".")[0] for k in ZlibArchiveReader(tmp).toc}
            finally:
                os.remove(tmp)
        elif typ in ("b", "x", "d"):
            nazvy.add(jmeno.replace("\\", "/").split("/")[0].split(".")[0])
    return nazvy


def licencni_texty(dist):
    texty = []
    for f in dist.files or []:
        zakladni = os.path.basename(str(f)).lower()
        if zakladni.startswith(LICENCNI_JMENA) and ".dist-info" in str(f):
            try:
                with open(f.locate(), encoding="utf-8", errors="replace") as soubor:
                    text = soubor.read().strip()
            except Exception:
                continue
            if text and text not in [t for _, t in texty]:
                texty.append((os.path.basename(str(f)), text))
    return texty


def licence_vyraz(meta):
    vyraz = meta.get("License-Expression") or ""
    if not vyraz:
        vyraz = (meta.get("License") or "").strip()
        if len(vyraz) > 80 or "\n" in vyraz:
            vyraz = ""
    if not vyraz:
        klasifikatory = [c.split("::")[-1].strip() for c in meta.get_all("Classifier") or [] if c.startswith("License ::")]
        vyraz = ", ".join(k for k in klasifikatory if k != "OSI Approved")
    return vyraz or "viz licenční text níže"


def adresa(meta):
    if meta.get("Home-page"):
        return meta["Home-page"]
    for r in meta.get_all("Project-URL") or []:
        return r.split(",", 1)[-1].strip()
    return ""


def python_licence():
    import sysconfig
    for slozka in (sysconfig.get_paths()["stdlib"], os.path.dirname(sys.executable)):
        for jmeno in ("LICENSE.txt", "LICENSE"):
            cesta = os.path.join(slozka, jmeno)
            if os.path.exists(cesta):
                with open(cesta, encoding="utf-8", errors="replace") as f:
                    return f.read().strip()
    return ""


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", action="append")
    a = ap.parse_args()
    exe_seznam = [os.path.abspath(e) for e in (a.exe or VYCHOZI_EXE)]

    moduly = set()
    for e in exe_seznam:
        if not os.path.exists(e):
            print("Nenalezeno: " + e)
            return 2
        moduly |= moduly_v_exe(e)

    mapa = md.packages_distributions()
    jmena = {d for m in moduly for d in mapa.get(m, [])}
    distribuce = []
    for jmeno in sorted(jmena, key=str.lower):
        if jmeno.lower().replace("_", "-") in VYNECHAT:
            continue
        distribuce.append(md.distribution(jmeno))

    radky = []
    radky.append("Součásti třetích stran")
    radky.append("=" * 78)
    radky.append("")
    radky.append("Pomocné nástroje pyhanko-standalone.exe a pyhanko-list-certs.exe obsahují jazyk Python")
    radky.append("a níže uvedené knihovny. Každá se šíří pod vlastní licencí, jejíž text následuje.")
    radky.append("Seznam byl vytvořen automaticky z obsahu těchto nástrojů (skript licence_tretich_stran.py).")
    radky.append("Licence samotné aplikace Podepisovač a knihovny pyHanko je v souboru LICENSE.txt.")
    radky.append("")
    radky.append("Přehled")
    radky.append("-" * 78)
    radky.append("Python  (PSF-2.0)")
    for d in distribuce:
        radky.append(f"{d.metadata['Name']} {d.version}  ({licence_vyraz(d.metadata)})")
    radky.append("")

    def blok(nazev, verze, vyraz, url, texty):
        radky.append("")
        radky.append("=" * 78)
        radky.append(f"{nazev} {verze}".strip())
        radky.append("=" * 78)
        radky.append(f"Licence: {vyraz}")
        if url:
            radky.append(f"Adresa: {url}")
        for jmeno, text in texty:
            radky.append("")
            radky.append(f"--- {jmeno} ---")
            radky.append(text)

    py = python_licence()
    blok("Python", sys.version.split()[0], "PSF-2.0", "https://www.python.org/", [("LICENSE", py)] if py else [])
    for d in distribuce:
        m = d.metadata
        blok(m["Name"], d.version, licence_vyraz(m), adresa(m), licencni_texty(d))

    text = "\r\n".join(radky).replace("\r\r", "\r") + "\r\n"
    text = text.replace("\r\n", "\n").replace("\n", "\r\n")
    with open(VYSTUP, "w", encoding="utf-8-sig", newline="") as f:
        f.write(text)
    bez = [d.metadata["Name"] for d in distribuce if not licencni_texty(d)]
    print(f"Zapsáno {VYSTUP}: {len(distribuce)} knihoven + Python, {len(text) // 1024} kB.")
    if bez:
        print("Bez licenčního souboru v metadatech (uvedena jen licence a adresa): " + ", ".join(bez))
    return 0


if __name__ == "__main__":
    sys.exit(main())
