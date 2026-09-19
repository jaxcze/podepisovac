import sys

import pkcs11


def main() -> int:
    lib_path = sys.argv[1] if len(sys.argv) > 1 else r"C:\Windows\System32\eop2v1czep11.dll"

    try:
        lib = pkcs11.lib(lib_path)
    except Exception as e:
        print(f"CHYBA: nepodarilo se nacist PKCS#11 modul {lib_path}: {e}", file=sys.stderr)
        return 1

    found_any = False
    for slot in lib.get_slots():
        try:
            token = slot.get_token()
        except Exception:
            continue

        reader = (getattr(slot, "slot_description", "") or "").strip()
        token_label = (token.label or "").strip()
        print(f"CTECKA\t{reader}")
        print(f"KARTA\t{token_label}")

        try:
            session = token.open()
        except Exception as e:
            print(f"CHYBA: nepodarilo se otevrit token '{token_label}': {e}", file=sys.stderr)
            continue

        try:
            for obj in session.get_objects({pkcs11.Attribute.CLASS: pkcs11.ObjectClass.CERTIFICATE}):
                label = obj[pkcs11.Attribute.LABEL]
                print(f"CERT\t{label}")
                found_any = True
        finally:
            session.close()

    if not found_any:
        print("CHYBA: na karte nebyl nalezen zadny certifikat.", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main())
