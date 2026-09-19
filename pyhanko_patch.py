def apply():
    try:
        from pyhanko.pdf_utils.font import opentype
    except ImportError:
        return

    akumulator = opentype.GlyphAccumulator
    puvodni_init = akumulator.__init__
    puvodni_sirka = akumulator._get_cid_and_width

    def init(self, *args, **kwargs):
        puvodni_init(self, *args, **kwargs)
        skutecne = self.units_per_em
        if skutecne and skutecne != 1000:
            self._skutecne_upem = skutecne
            self.hb_font.scale = (1000, 1000)
            self.units_per_em = 1000

    def cid_a_sirka(self, glyph_id):
        videno = glyph_id in self._glyphs
        cid, sirka = puvodni_sirka(self, glyph_id)
        skutecne = getattr(self, '_skutecne_upem', None)
        if skutecne and not videno:
            sirka = round(sirka * 1000 / skutecne)
            self._glyphs[glyph_id] = (cid, sirka)
        return cid, sirka

    akumulator.__init__ = init
    akumulator._get_cid_and_width = cid_a_sirka


def apply_eutl():
    try:
        import asyncio

        import aiohttp
        from aiohttp import ClientTimeout
        from pyhanko.sign.validation.qualified import eutl_fetch
    except ImportError:
        return

    async def stahnout(uri, client):
        prodleva = eutl_fetch.FETCH_BASE_DELAY_SECONDS
        posledni_chyba = None
        for pokus in range(eutl_fetch.FETCH_TRIES):
            try:
                odpoved = await client.get(
                    uri,
                    headers=(('Accept', '*/*'),),
                    raise_for_status=True,
                    timeout=ClientTimeout(total=60, sock_read=15),
                )
                return await odpoved.text()
            except aiohttp.ClientError as e:
                if isinstance(e, aiohttp.ClientResponseError) and e.status < 500:
                    raise
                posledni_chyba = e
                if pokus < eutl_fetch.FETCH_TRIES - 1:
                    await asyncio.sleep(prodleva)
                    prodleva *= 2
        raise posledni_chyba

    eutl_fetch._get = stahnout


def apply_rotace():
    try:
        from pyhanko.pdf_utils import generic
        from pyhanko.pdf_utils.layout import BoxConstraints
        from pyhanko.sign.signers import cms_embedder
    except ImportError:
        return

    puvodni_apply = cms_embedder.SigAppearanceSetup.apply

    def otoceni_stranky(anotace):
        try:
            uzel = anotace.get('/P')
            while uzel is not None:
                uzel = uzel.get_object() if hasattr(uzel, 'get_object') else uzel
                if '/Rotate' in uzel:
                    hodnota = uzel['/Rotate']
                    hodnota = hodnota.get_object() if hasattr(hodnota, 'get_object') else hodnota
                    return int(hodnota) % 360
                uzel = uzel.get('/Parent')
        except Exception:
            return 0
        return 0

    matice = {
        90: (0, 1, -1, 0, 0, 0),
        180: (-1, 0, 0, -1, 0, 0),
        270: (0, -1, 1, 0, 0, 0),
    }

    def apply(self, sig_annot, writer):
        otoceni = otoceni_stranky(sig_annot)
        if otoceni not in matice:
            return puvodni_apply(self, sig_annot, writer)

        w, h = cms_embedder.annot_width_height(sig_annot)
        if not (w and h):
            return puvodni_apply(self, sig_annot, writer)

        if otoceni in (90, 270):
            box = BoxConstraints(width=h, height=w)
        else:
            box = BoxConstraints(width=w, height=h)
        razitko = self._appearance_stamp(writer, box)
        if razitko:
            razitko.apply_appearance(sig_annot)
            xobj = sig_annot['/AP']['/N']
            xobj = xobj.get_object() if hasattr(xobj, 'get_object') else xobj
            xobj['/Matrix'] = generic.ArrayObject(
                [generic.NumberObject(c) for c in matice[otoceni]]
            )
            writer.update_container(sig_annot)

    cms_embedder.SigAppearanceSetup.apply = apply
