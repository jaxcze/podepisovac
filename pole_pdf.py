import sys

from pyhanko.pdf_utils import generic
from pyhanko.pdf_utils.reader import PdfFileReader
from pyhanko.sign.fields import enumerate_sig_fields

OKRAJ = 36.0
SIRKA_PODPISU = 200.0
VYSKA_PODPISU = 60.0

SVISLE = ("nahore", "stred", "dole")
VODOROVNE = ("vlevo", "stred", "vpravo")


def _cislo(obj):
    return float(obj.get_object() if hasattr(obj, "get_object") else obj)


def _dedicne(page, klic):
    node = page
    while node is not None:
        node = node.get_object() if hasattr(node, "get_object") else node
        if klic in node:
            return node[klic]
        node = node.get("/Parent")
    return None


def _box(pole):
    if pole is None:
        return None
    hodnoty = [_cislo(v) for v in pole.get_object()]
    x0, y0, x1, y1 = hodnoty
    return min(x0, x1), min(y0, y1), max(x0, x1), max(y0, y1)


def _viditelna_oblast(page):
    media = _box(_dedicne(page, "/MediaBox")) or (0.0, 0.0, 612.0, 792.0)
    crop = _box(_dedicne(page, "/CropBox"))
    if crop is None:
        return media
    return (
        max(media[0], crop[0]),
        max(media[1], crop[1]),
        min(media[2], crop[2]),
        min(media[3], crop[3]),
    )


def _otoceni(page):
    hodnota = _dedicne(page, "/Rotate")
    if hodnota is None:
        return 0
    return int(_cislo(hodnota)) % 360


def _strany(reader):
    vysledek = []
    uzel = reader.root["/Pages"]

    def projit(node):
        node = node.get_object()
        if node.get("/Type") == "/Pages" or "/Kids" in node:
            for kid in node["/Kids"]:
                projit(kid)
        else:
            vysledek.append(node)

    projit(uzel)
    return vysledek


def _reference(obj):
    ref = getattr(obj, "reference", None)
    return (ref.idnum, ref.generation) if ref is not None else None


def _otevrit(cesta):
    with open(cesta, "rb") as f:
        data = f.read()
    import io

    reader = PdfFileReader(io.BytesIO(data), strict=False)
    if reader.encrypted:
        reader.decrypt(b"")
    return reader


def vypis_pole(cesta):
    reader = _otevrit(cesta)
    strany = _strany(reader)

    kde_je_anotace = {}
    for index, strana in enumerate(strany):
        anotace = strana.get("/Annots")
        if anotace is None:
            continue
        for a in anotace.get_object():
            klic = _reference(a)
            if klic is not None:
                kde_je_anotace[klic] = index

    print(f"STRANKY\t{len(strany)}")

    certifikace = None
    for _, hodnota, _ in enumerate_sig_fields(reader, filled_status=True):
        try:
            podpis = hodnota.get_object() if hasattr(hodnota, "get_object") else hodnota
            for odkaz in podpis.get("/Reference") or []:
                odkaz = odkaz.get_object() if hasattr(odkaz, "get_object") else odkaz
                if odkaz.get("/TransformMethod") == "/DocMDP":
                    parametry = odkaz.get("/TransformParams") or {}
                    parametry = parametry.get_object() if hasattr(parametry, "get_object") else parametry
                    uroven = int(parametry.get("/P", 2))
                    certifikace = uroven if certifikace is None else min(certifikace, uroven)
        except Exception:
            continue
    if certifikace is not None:
        print(f"CERTIFIKACE\t{certifikace}")

    for jmeno, hodnota, ref in enumerate_sig_fields(reader):
        pole = ref.get_object()
        widget = pole
        if "/Rect" not in widget and "/Kids" in widget:
            widget = widget["/Kids"][0].get_object()

        rect = _box(widget.get("/Rect"))
        strana = None
        if "/P" in widget:
            klic_strany = _reference(widget["/P"])
            for i, s in enumerate(strany):
                if _reference(s) == klic_strany and klic_strany is not None:
                    strana = i + 1
                    break
        if strana is None:
            klic = _reference(ref)
            if klic in kde_je_anotace:
                strana = kde_je_anotace[klic] + 1
        if strana is None and "/Kids" in pole:
            klic = _reference(pole["/Kids"][0])
            if klic in kde_je_anotace:
                strana = kde_je_anotace[klic] + 1

        stav = "PODEPSANE" if hodnota is not None else "PRAZDNE"
        viditelne = rect is not None and (rect[2] - rect[0]) > 1 and (rect[3] - rect[1]) > 1
        rect_text = f"{rect[0]:.2f},{rect[1]:.2f},{rect[2]:.2f},{rect[3]:.2f}" if rect else ""
        print(f"POLE\t{jmeno}\t{stav}\t{strana or 0}\t{'ANO' if viditelne else 'NE'}\t{rect_text}")
    return 0


def _zobrazeni(cesta, strana):
    reader = _otevrit(cesta)
    strany = _strany(reader)
    if not strany:
        raise ValueError("PDF neobsahuje žádné stránky.")
    cislo = len(strany) if strana == "posledni" else int(strana)
    if not 1 <= cislo <= len(strany):
        raise ValueError(f"Stránka {cislo} neexistuje, dokument má {len(strany)} stran.")

    page = strany[cislo - 1]
    x0, y0, x1, y1 = _viditelna_oblast(page)
    vw, vh = x1 - x0, y1 - y0
    rot = _otoceni(page)
    dw, dh = (vh, vw) if rot in (90, 270) else (vw, vh)
    return cislo, (x0, y0, vw, vh, rot, dw, dh)


def _do_prostoru_stranky(zobr, dx, dy, w, h):
    x0, y0, vw, vh, rot, _, _ = zobr

    def bod(px, py):
        if rot == 0:
            return px, py
        if rot == 90:
            return vw - py, px
        if rot == 180:
            return vw - px, vh - py
        return py, vh - px

    body = [bod(dx, dy), bod(dx + w, dy + h)]
    ux0 = x0 + min(b[0] for b in body)
    ux1 = x0 + max(b[0] for b in body)
    uy0 = y0 + min(b[1] for b in body)
    uy1 = y0 + max(b[1] for b in body)
    return f"{round(ux0)},{round(uy0)},{round(ux1)},{round(uy1)}"


def _podily(dw, dh, dx, dy, w, h):
    """Obdelnik jako podily zobrazene stranky od leveho horniho rohu: x0,y0,x1,y1."""
    return f"{dx / dw:.5f},{1 - (dy + h) / dh:.5f},{(dx + w) / dw:.5f},{1 - dy / dh:.5f}"


def vypocti_box(cesta, strana, svisle, vodorovne, sirka=None, vyska=None):
    if svisle not in SVISLE or vodorovne not in VODOROVNE:
        raise ValueError("Neznámé umístění.")
    cislo, zobr = _zobrazeni(cesta, strana)
    dw, dh = zobr[5], zobr[6]

    w = min(sirka or SIRKA_PODPISU, max(dw - 2 * OKRAJ, 20.0))
    h = min(vyska or VYSKA_PODPISU, max(dh - 2 * OKRAJ, 10.0))

    if vodorovne == "vlevo":
        dx = OKRAJ
    elif vodorovne == "stred":
        dx = (dw - w) / 2
    else:
        dx = dw - OKRAJ - w
    if svisle == "nahore":
        dy = dh - OKRAJ - h
    elif svisle == "stred":
        dy = (dh - h) / 2
    else:
        dy = OKRAJ

    print(f"BOX\t{cislo}\t{_do_prostoru_stranky(zobr, dx, dy, w, h)}\t{_podily(dw, dh, dx, dy, w, h)}")
    return 0


def vypocti_box_z_bodu(cesta, strana, podil_x, podil_y, sirka=None, vyska=None):
    """podil_x, podil_y: stred podpisu jako podil sirky/vysky zobrazene stranky, od leveho horniho rohu."""
    cislo, zobr = _zobrazeni(cesta, strana)
    dw, dh = zobr[5], zobr[6]

    w = min(sirka or SIRKA_PODPISU, dw)
    h = min(vyska or VYSKA_PODPISU, dh)

    stred_x = min(max(podil_x, 0.0), 1.0) * dw
    stred_y = (1.0 - min(max(podil_y, 0.0), 1.0)) * dh
    dx = min(max(stred_x - w / 2, 0.0), dw - w)
    dy = min(max(stred_y - h / 2, 0.0), dh - h)

    print(f"BOX\t{cislo}\t{_do_prostoru_stranky(zobr, dx, dy, w, h)}\t{_podily(dw, dh, dx, dy, w, h)}")
    return 0


def _volitelna_velikost(argv, od):
    if len(argv) == od:
        return None, None
    if len(argv) == od + 2:
        return float(argv[od]), float(argv[od + 1])
    raise ValueError("Velikost podpisu se zadává jako dvojice SIRKA VYSKA.")


def main(argv):
    try:
        if len(argv) >= 1 and argv[0] == "--box":
            if len(argv) not in (5, 7):
                raise ValueError("Použití: --box PDF STRANA SVISLE VODOROVNE [SIRKA VYSKA]")
            sirka, vyska = _volitelna_velikost(argv, 5)
            return vypocti_box(argv[1], argv[2], argv[3], argv[4], sirka, vyska)
        if len(argv) >= 1 and argv[0] == "--box-bod":
            if len(argv) not in (5, 7):
                raise ValueError("Použití: --box-bod PDF STRANA PODIL_X PODIL_Y [SIRKA VYSKA]")
            sirka, vyska = _volitelna_velikost(argv, 5)
            return vypocti_box_z_bodu(argv[1], argv[2], float(argv[3]), float(argv[4]), sirka, vyska)
        if len(argv) != 1:
            raise ValueError("Použití: podepisovac-pole PDF")
        return vypis_pole(argv[0])
    except Exception as e:
        print(f"CHYBA: {e}", file=sys.stderr)
        return 1
