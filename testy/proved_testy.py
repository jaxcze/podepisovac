"""Automatické kontroly podpisového nástroje (pyhanko-standalone.exe).

Spuštění:  python testy/proved_testy.py --exe dist/pyhanko-standalone.exe [--sit]
           python testy/proved_testy.py --certy      (jen kontrola platnosti přibalených certifikátů)

Vytvoří si vlastní testovací PDF a certifikát v dočasné složce, podepíše je přes zadaný exe
(stejnými parametry jako aplikace) a ověří, že podpisy jsou v pořádku. Kód konce je 0 jen
když všechno prošlo. Volba --sit přidá kontroly, které potřebují internet.
"""
import argparse
import datetime
import os
import re
import shutil
import subprocess
import sys
import tempfile

ZAKLAD = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT = "C:/Windows/Fonts/arial.ttf"

vysledky = []


def zaznam(nazev, ok, podrobnosti=""):
    vysledky.append((nazev, ok))
    print(("  OK     " if ok else "  CHYBA  ") + nazev)
    if not ok and podrobnosti:
        for radek in str(podrobnosti).strip().splitlines()[-12:]:
            print("           " + radek)


def spust(exe, argumenty):
    p = subprocess.run([exe] + argumenty, capture_output=True, text=True, encoding="utf-8", errors="replace")
    return p.returncode, p.stdout + p.stderr


def kontrola_ca():
    """Vypíše platnost přibalených certifikátů PostSignum ze složky gui/ca."""
    from cryptography import x509

    slozka = os.path.join(ZAKLAD, "gui", "ca")
    ok = True
    for nazev in sorted(os.listdir(slozka)):
        if not nazev.lower().endswith(".pem"):
            continue
        with open(os.path.join(slozka, nazev), "rb") as f:
            cert = x509.load_pem_x509_certificate(f.read())
        do = cert.not_valid_after_utc
        zbyva = (do - datetime.datetime.now(datetime.timezone.utc)).days
        problem = zbyva < 365
        ok = ok and not problem
        print(f"  {'POZOR ' if problem else 'OK    '} {nazev}: platí do {do:%d. %m. %Y} (zbývá {zbyva} dní)")
    return ok


def priprav_data(pracovni):
    from cryptography import x509
    from cryptography.hazmat.primitives import hashes, serialization
    from cryptography.hazmat.primitives.asymmetric import rsa
    from cryptography.hazmat.primitives.serialization import pkcs12
    from cryptography.x509.oid import NameOID
    from pyhanko.pdf_utils import generic
    from pyhanko.pdf_utils.writer import PageObject, PdfFileWriter
    from pyhanko.sign.fields import SigFieldSpec, append_signature_field

    def nove_pdf(stran, media=(0, 0, 595, 842)):
        w = PdfFileWriter()
        for _ in range(stran):
            w.insert_page(PageObject(contents=w.add_object(generic.StreamObject(stream_data=b"")), media_box=media))
        return w

    def uloz(w, nazev):
        with open(os.path.join(pracovni, nazev), "wb") as f:
            w.write(f)

    uloz(nove_pdf(2), "plain.pdf")

    w = nove_pdf(3)
    append_signature_field(w, SigFieldSpec("Podpis1", on_page=1, box=(100, 100, 300, 160)))
    uloz(w, "pole.pdf")

    w = nove_pdf(1, media=(0, 0, 842, 595))
    w.root["/Pages"]["/Kids"][0].get_object()["/Rotate"] = generic.NumberObject(90)
    uloz(w, "otocene.pdf")

    klic = rsa.generate_private_key(public_exponent=65537, key_size=2048)
    jmeno = x509.Name([x509.NameAttribute(NameOID.COMMON_NAME, "Žluťoučký Kůň Příšerně")])
    cert = (
        x509.CertificateBuilder().subject_name(jmeno).issuer_name(jmeno)
        .public_key(klic.public_key()).serial_number(x509.random_serial_number())
        .not_valid_before(datetime.datetime(2020, 1, 1)).not_valid_after(datetime.datetime(2045, 1, 1))
        .add_extension(x509.BasicConstraints(ca=True, path_length=None), critical=True)
        .sign(klic, hashes.SHA256())
    )
    with open(os.path.join(pracovni, "test.p12"), "wb") as f:
        f.write(pkcs12.serialize_key_and_certificates(b"t", klic, cert, None, serialization.BestAvailableEncryption(b"heslo")))
    with open(os.path.join(pracovni, "test.pem"), "wb") as f:
        f.write(cert.public_bytes(serialization.Encoding.PEM))
    with open(os.path.join(pracovni, "heslo.txt"), "w") as f:
        f.write("heslo\n")

    with open(os.path.join(pracovni, "styl.yml"), "w", encoding="utf-8") as f:
        f.write(
            "stamp-styles:\n  podepisovac:\n    type: text\n    border-width: 1\n"
            '    stamp-text: "Podepsal(a): %(signer)s\\nDůvod: Ověření příběhů žluťoučkého koně"\n'
            "    text-box-style:\n"
            f'      font: "{FONT}"\n      font-size: 9\n      leading: 11\n'
        )


def podepis(exe, pracovni, vstup, vystup, pole, styl=True, extra=None):
    arg = []
    if styl:
        arg += ["--config", os.path.join(pracovni, "styl.yml")]
    arg += ["sign", "addsig", "--field", pole]
    if styl:
        arg += ["--style-name", "podepisovac"]
    arg += extra or []
    arg += [
        "pkcs12", "--passfile", os.path.join(pracovni, "heslo.txt"),
        os.path.join(pracovni, vstup), os.path.join(pracovni, vystup), os.path.join(pracovni, "test.p12"),
    ]
    return spust(exe, arg)


def over(exe, pracovni, soubor, ocekavano_podpisu):
    kod, text = spust(exe, [
        "sign", "validate", "--pretty-print", "--trust", os.path.join(pracovni, "test.pem"),
        os.path.join(pracovni, soubor),
    ])
    bloky = [b for b in re.split(r"(?m)^(?=Field \d+:)", text) if b.startswith("Field ")]
    if len(bloky) != ocekavano_podpisu:
        return False, f"Očekáváno podpisů: {ocekavano_podpisu}, nalezeno: {len(bloky)}\n{text}"
    for b in bloky:
        if "cryptographically sound" not in b or "incompatible with" in b or "illegitimate" in b:
            return False, text
    return True, text


def hlavni_testy(exe, pracovni, sit):
    kod, text = spust(exe, ["--version"])
    zaznam("Nástroj se spustí a hlásí verzi: " + text.strip(), kod == 0, text)
    zaznam("Výstup nástroje neobsahuje varování knihoven", "Warning" not in text, text)

    certy_exe = os.path.join(os.path.dirname(exe), "pyhanko-list-certs.exe")
    if os.path.exists(certy_exe):
        kod, text = spust(certy_exe, [os.path.join(pracovni, "neexistuje.dll")])
        zaznam("Nástroj pro výpis certifikátů se spustí a ohlásí chybu u neexistujícího modulu",
               kod == 1 and "nepodarilo se nacist PKCS#11 modul" in text and "Traceback" not in text, text)

    kod, text = spust(exe, ["podepisovac-pole", os.path.join(pracovni, "pole.pdf")])
    zaznam("Výpis podpisových polí", kod == 0 and "Podpis1" in text and "PRAZDNE" in text, text)

    kod, text = spust(exe, ["podepisovac-pole", "--box", os.path.join(pracovni, "otocene.pdf"), "1", "dole", "vpravo"])
    zaznam("Výpočet polohy razítka na otočené stránce", kod == 0 and "BOX" in text, text)

    kod, text = podepis(exe, pracovni, "plain.pdf", "a.pdf", "1/300,50,560,120/Podpis1")
    ok, t = over(exe, pracovni, "a.pdf", 1) if kod == 0 else (False, text)
    zaznam("Viditelné razítko s diakritikou a vlastním písmem", kod == 0 and ok, t)

    kod, text = podepis(exe, pracovni, "a.pdf", "b.pdf", "Podpis2", styl=False)
    ok, t = over(exe, pracovni, "b.pdf", 2) if kod == 0 else (False, text)
    zaznam("Druhý (neviditelný) podpis nezneplatní první", kod == 0 and ok, t)

    kod, text = podepis(exe, pracovni, "b.pdf", "c.pdf", "2/50,50,300,110/Podpis3")
    ok, t = over(exe, pracovni, "c.pdf", 3) if kod == 0 else (False, text)
    zaznam("Třetí (viditelný) podpis nezneplatní předchozí", kod == 0 and ok, t)

    kod, text = podepis(exe, pracovni, "pole.pdf", "d.pdf", "Podpis1")
    ok, t = over(exe, pracovni, "d.pdf", 1) if kod == 0 else (False, text)
    zaznam("Podpis do existujícího prázdného pole", kod == 0 and ok, t)

    kod, text = podepis(exe, pracovni, "otocene.pdf", "e.pdf", "1/500,30,800,100/Podpis1")
    ok, t = over(exe, pracovni, "e.pdf", 1) if kod == 0 else (False, text)
    zaznam("Razítko na otočené stránce", kod == 0 and ok, t)

    if sit:
        kod, text = podepis(exe, pracovni, "plain.pdf", "f.pdf", "Podpis1", styl=False,
                            extra=["--use-pades", "--timestamp-url", "http://timestamp.digicert.com"])
        ok, t = over(exe, pracovni, "f.pdf", 1) if kod == 0 else (False, text)
        zaznam("Časové razítko (DigiCert, potřebuje internet)", kod == 0 and ok, t)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", default=os.path.join(ZAKLAD, "dist", "pyhanko-standalone.exe"))
    ap.add_argument("--sit", action="store_true", help="přidat kontroly, které potřebují internet")
    ap.add_argument("--certy", action="store_true", help="jen zkontrolovat platnost přibalených certifikátů")
    a = ap.parse_args()

    if a.certy:
        sys.exit(0 if kontrola_ca() else 1)

    exe = os.path.abspath(a.exe)
    if not os.path.exists(exe):
        print("Nástroj nenalezen: " + exe)
        sys.exit(2)

    pracovni = tempfile.mkdtemp(prefix="podepisovac-testy-")
    try:
        print("Testovaný nástroj: " + exe)
        priprav_data(pracovni)
        hlavni_testy(exe, pracovni, a.sit)
    finally:
        shutil.rmtree(pracovni, ignore_errors=True)

    chyb = sum(1 for _, ok in vysledky if not ok)
    print(f"\nHotovo: {len(vysledky) - chyb} z {len(vysledky)} kontrol v pořádku.")
    sys.exit(1 if chyb else 0)


if __name__ == "__main__":
    main()
