import sys
import unicodedata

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
        popis = ""
        for kandidat in (pole, widget):
            try:
                tu = kandidat.get("/TU")
                if tu is not None:
                    popis = " ".join(str(tu).split())
                    break
            except Exception:
                pass
        print(f"POLE\t{jmeno}\t{stav}\t{strana or 0}\t{'ANO' if viditelne else 'NE'}\t{rect_text}\t{popis}")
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


MEZERA_U_TEXTU = 6.0
SMERY = ("nad", "pod", "vlevo", "vpravo")
NEJVIC_NALEZU = 40


def _normalizuj(text):
    """Malá písmena bez diakritiky. Vrací normalizovaný text a pro každý jeho znak index původního znaku."""
    znaky = []
    mapa = []
    for i, ch in enumerate(text):
        for c in unicodedata.normalize("NFKD", ch):
            if not unicodedata.combining(c):
                znaky.append(c.casefold())
                mapa.append(i)
    return "".join(znaky), mapa


def _ctm_pdfminer(rot, media):
    x0, y0, x1, y1 = media
    if rot == 90:
        return (0, -1, 1, 0, -y0, x1)
    if rot == 180:
        return (-1, 0, 0, -1, x1, y1)
    if rot == 270:
        return (0, 1, -1, 0, y1, -x0)
    return (1, 0, 0, 1, -x0, -y0)


def _pouzit_ctm(c, x, y):
    a, b, cc, d, e, f = c
    return a * x + cc * y + e, b * x + d * y + f


def _radky_stranky(rozlozeni):
    from pdfminer.layout import LTTextLine

    def projit(objekt):
        if isinstance(objekt, LTTextLine):
            yield objekt
        elif hasattr(objekt, "__iter__"):
            for potomek in objekt:
                yield from projit(potomek)

    return list(projit(rozlozeni))


def najdi_text(cesta, hledany):
    """Najde text v PDF a vypíše řádky NALEZ. Obdélník je v bodech zobrazené (otočené) viditelné stránky od levého dolního rohu."""
    from pdfminer.high_level import extract_pages
    from pdfminer.layout import LAParams, LTChar

    hledany = " ".join(hledany.split())
    if not hledany:
        raise ValueError("Není zadaný hledaný text.")
    dotaz, _ = _normalizuj(hledany)

    reader = _otevrit(cesta)
    strany = _strany(reader)

    nalezy = []
    celkem = 0
    for cislo, rozlozeni in enumerate(extract_pages(cesta, laparams=LAParams(line_margin=0.3, detect_vertical=True)), 1):
        if cislo > len(strany):
            break
        page = strany[cislo - 1]
        media = _box(_dedicne(page, "/MediaBox")) or (0.0, 0.0, 612.0, 792.0)
        rot = _otoceni(page)
        vx0, vy0, vx1, vy1 = _viditelna_oblast(page)
        ctm = _ctm_pdfminer(rot, media)
        rohy = [_pouzit_ctm(ctm, vx0, vy0), _pouzit_ctm(ctm, vx1, vy1)]
        ox = min(r[0] for r in rohy)
        oy = min(r[1] for r in rohy)

        radky = _radky_stranky(rozlozeni)
        radky.sort(key=lambda r: (-round(r.y1), r.x0))

        for index, radek in enumerate(radky):
            znaky = []
            for objekt in radek:
                if isinstance(objekt, LTChar):
                    znaky.append((objekt.get_text(), (objekt.x0, objekt.y0, objekt.x1, objekt.y1)))
                else:
                    text = getattr(objekt, "get_text", lambda: "")()
                    znaky.append((" " if text.strip() == "" else text, None))
            text_radku = "".join(z[0] for z in znaky)
            normalizovany, mapa = _normalizuj(text_radku)

            hledej_od = 0
            while True:
                pozice = normalizovany.find(dotaz, hledej_od)
                if pozice < 0:
                    break
                hledej_od = pozice + max(len(dotaz), 1)
                puvodni = {mapa[k] for k in range(pozice, pozice + len(dotaz))}
                boxy = [znaky[i][1] for i in puvodni if i < len(znaky) and znaky[i][1] is not None]
                if not boxy:
                    continue
                x0 = min(b[0] for b in boxy) - ox
                y0 = min(b[1] for b in boxy) - oy
                x1 = max(b[2] for b in boxy) - ox
                y1 = max(b[3] for b in boxy) - oy
                celkem += 1
                if len(nalezy) < NEJVIC_NALEZU:
                    predchozi = radky[index - 1].get_text().strip() if index > 0 else ""
                    nalezy.append((cislo, x0, y0, x1, y1, predchozi, radek.get_text().strip()))

    def cisti(t):
        return " ".join(t.split())[:90]

    for cislo, x0, y0, x1, y1, predchozi, radek in nalezy:
        print(f"NALEZ\t{cislo}\t{x0:.2f},{y0:.2f},{x1:.2f},{y1:.2f}\t{cisti(predchozi)}\t{cisti(radek)}")
    print(f"NALEZ_CELKEM\t{celkem}")
    return 0


def vypocti_box_u_textu(cesta, strana, x0, y0, x1, y1, smer, sirka=None, vyska=None, zarovnani=None):
    if smer not in SMERY:
        raise ValueError("Neznámý směr, použij nad, pod, vlevo nebo vpravo.")
    bocni = smer in ("vlevo", "vpravo")
    if zarovnani is None:
        zarovnani = "stred" if bocni else "vlevo"
    if zarovnani not in (("stred", "nahore", "dole") if bocni else ("vlevo", "stred", "vpravo")):
        raise ValueError("Neznámé zarovnání.")
    cislo, zobr = _zobrazeni(cesta, strana)
    dw, dh = zobr[5], zobr[6]

    w = min(sirka or SIRKA_PODPISU, dw)
    h = min(vyska or VYSKA_PODPISU, dh)
    stred_y = (y0 + y1) / 2

    stred_x = (x0 + x1) / 2
    if smer in ("pod", "nad"):
        dx = {"vlevo": x0, "stred": stred_x - w / 2, "vpravo": x1 - w}[zarovnani]
        dy = y0 - MEZERA_U_TEXTU - h if smer == "pod" else y1 + MEZERA_U_TEXTU
    else:
        dy = {"stred": stred_y - h / 2, "nahore": y1 - h, "dole": y0}[zarovnani]
        dx = x1 + MEZERA_U_TEXTU if smer == "vpravo" else x0 - MEZERA_U_TEXTU - w

    dx = min(max(dx, 0.0), dw - w)
    dy = min(max(dy, 0.0), dh - h)

    print(f"BOX\t{cislo}\t{_do_prostoru_stranky(zobr, dx, dy, w, h)}\t{_podily(dw, dh, dx, dy, w, h)}")
    return 0


def pridej_pole(vstup, vystup, strana, box, jmeno, popis):
    """Přidá do PDF prázdné podpisové pole s popisem. Je-li dokument označkovaný, zapíše pole i do struktury,
    aby ho odečítač četl s alternativním textem. Vstup a výstup mohou být stejný soubor."""
    import io

    from pyhanko.pdf_utils.incremental_writer import IncrementalPdfFileWriter
    from pyhanko.sign.fields import SigFieldSpec, append_signature_field

    cislo = int(strana)
    x1, y1, x2, y2 = (float(v) for v in box.split(","))
    if not jmeno.strip():
        raise ValueError("Název pole nesmí být prázdný.")

    with open(vstup, "rb") as f:
        data = f.read()

    def zapsat(strict):
        w = IncrementalPdfFileWriter(io.BytesIO(data), strict=strict)
        stavajici = set()
        af = w.root.get("/AcroForm")
        if af is not None:
            af = af.get_object() if hasattr(af, "get_object") else af
            for ref in af.get("/Fields", []):
                try:
                    stavajici.add(str(ref.get_object().get("/T")))
                except Exception:
                    pass
        if jmeno in stavajici:
            raise ValueError(f"Pole s názvem {jmeno} už v dokumentu je.")

        append_signature_field(
            w, SigFieldSpec(jmeno, on_page=cislo - 1, box=(x1, y1, x2, y2), readable_field_name=popis))
        pole = w.root["/AcroForm"]["/Fields"]
        widget_ref = pole.raw_get(len(pole) - 1)
        widget = widget_ref.get_object()
        widget["/Contents"] = generic.TextStringObject(popis)
        w.mark_update(widget_ref)
        oznackovano = False

        try:
            if "/StructTreeRoot" in w.root:
                st_ref = w.root.raw_get("/StructTreeRoot")
                st = st_ref.get_object()
                doc_ref = st["/K"].raw_get(0)
                doc = doc_ref.get_object()
                pt_raw = st.raw_get("/ParentTree")
                pt = pt_raw.get_object()
                if "/Nums" in pt and "/K" in doc:
                    page_ref = widget.raw_get("/P")
                    n = int(st["/ParentTreeNextKey"])
                    elem = generic.DictionaryObject({
                        generic.pdf_name("/Type"): generic.pdf_name("/StructElem"),
                        generic.pdf_name("/S"): generic.pdf_name("/Form"),
                        generic.pdf_name("/P"): doc_ref,
                        generic.pdf_name("/Pg"): page_ref,
                        generic.pdf_name("/Alt"): generic.TextStringObject(popis),
                        generic.pdf_name("/K"): generic.DictionaryObject({
                            generic.pdf_name("/Type"): generic.pdf_name("/OBJR"),
                            generic.pdf_name("/Obj"): widget_ref,
                            generic.pdf_name("/Pg"): page_ref,
                        }),
                    })
                    elem_ref = w.add_object(elem)
                    doc["/K"].append(elem_ref)
                    widget["/StructParent"] = generic.NumberObject(n)
                    w.mark_update(widget_ref)
                    pt["/Nums"].append(generic.NumberObject(n))
                    pt["/Nums"].append(elem_ref)
                    st["/ParentTreeNextKey"] = generic.NumberObject(n + 1)
                    w.mark_update(doc_ref)
                    if isinstance(pt_raw, generic.IndirectObject):
                        w.mark_update(pt_raw)
                    w.mark_update(st_ref)
                    oznackovano = True
        except Exception as e:
            print(f"UPOZORNENI\tPole nebylo zapsáno do struktury dokumentu: {e}", file=sys.stderr)

        out = io.BytesIO()
        w.write(out)
        return out.getvalue(), oznackovano

    try:
        vysledek, oznackovano = zapsat(True)
    except Exception as e:
        if "hybrid" not in str(e).lower():
            raise
        vysledek, oznackovano = zapsat(False)

    with open(vystup, "wb") as f:
        f.write(vysledek)
    print(f"PRIDANO\t{jmeno}\t{'OZNACKOVANO' if oznackovano else 'BEZ_STRUKTURY'}")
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
        if len(argv) >= 1 and argv[0] == "--pridej-pole":
            if len(argv) != 7:
                raise ValueError("Použití: --pridej-pole VSTUP VYSTUP STRANA X1,Y1,X2,Y2 JMENO POPIS")
            return pridej_pole(argv[1], argv[2], argv[3], argv[4], argv[5], argv[6])
        if len(argv) >= 1 and argv[0] == "--najdi-text":
            if len(argv) != 3:
                raise ValueError("Použití: --najdi-text PDF HLEDANY_TEXT")
            return najdi_text(argv[1], argv[2])
        if len(argv) >= 1 and argv[0] == "--box-u-textu":
            zbytek = list(argv[8:])
            zarovnani = None
            if zbytek and not zbytek[-1].replace(".", "", 1).replace("-", "", 1).isdigit():
                zarovnani = zbytek.pop()
            if len(argv) < 8 or len(zbytek) not in (0, 2):
                raise ValueError("Použití: --box-u-textu PDF STRANA X0 Y0 X1 Y1 SMER [SIRKA VYSKA] [ZAROVNANI]")
            sirka, vyska = (float(zbytek[0]), float(zbytek[1])) if zbytek else (None, None)
            return vypocti_box_u_textu(
                argv[1], argv[2], float(argv[3]), float(argv[4]), float(argv[5]), float(argv[6]), argv[7],
                sirka, vyska, zarovnani)
        if len(argv) != 1:
            raise ValueError("Použití: podepisovac-pole PDF")
        return vypis_pole(argv[0])
    except Exception as e:
        print(f"CHYBA: {e}", file=sys.stderr)
        return 1
