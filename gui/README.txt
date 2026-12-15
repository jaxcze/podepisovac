Podepisování PDF - eObčanka
============================

Co to je
--------
Nástroj pro podepsání a ověření PDF dokumentu elektronickým podpisem:
- kvalifikovaný podpis přes eObčanku (čipovou kartu ve čtečce),
- nebo zaručený podpis ze souboru .p12.

Nevyžaduje instalaci ničeho dalšího (Python, .NET apod.) - stačí spustit.

Instalace a spuštění
--------------------
Program je ke stažení dvěma způsoby:
- Instalační program Podepisovac-Setup.exe: spusť ho a postupuj podle průvodce.
  Ve výchozím stavu se program nainstaluje jen pro tebe do
  %LOCALAPPDATA%\Programs\Podepisovac a nepotřebuje práva správce. Na úvodní otázce
  lze zvolit instalaci pro všechny uživatele do Program Files, Windows se pak zeptají
  na souhlas správce. Program je pak ve Start menu (stačí napsat Podepisovač), mezi
  nainstalovanými aplikacemi ve Windows a jde tam i odinstalovat. Zástupce na ploše
  se vytvoří, jen když ho v průvodci zaškrtneš.
- Přenosná verze Podepisovac.zip: rozbal ji do libovolné složky a spusť soubor
  Podepisovac.exe (dvojklikem, nebo Enterem po označení v Průzkumníku). Nic se
  neinstaluje a nevytváří se zástupci.

Pozor: všechny soubory ve složce (Podepisovac.exe, pyhanko-standalone.exe,
pyhanko-list-certs.exe, složka "ca") musí zůstat pohromadě ve stejné složce -
nepřesouvej ani nekopíruj jen samotné Podepisovac.exe zvlášť.

Nabídka a klávesové zkratky
----------------------------
V hlavním okně je nahoře řádek nabídek (Alt otevře nabídku, dál se ovládá
šipkami a Enterem):
- Soubor: Podepsat PDF (Ctrl+P), Připravit podpisová pole (Ctrl+R),
  Ověřit podpis (Ctrl+O), Konec.
- Nástroje: Zjistit čtečku a kartu znovu (F5), Otevřít složku s protokolem chyb.
- Nápověda: Nápověda (F1), Zkopírovat informace pro podporu, O aplikaci.
Klávesa F1 otevře tuhle nápovědu i v oknech Podepsat PDF a Ověřit podpis.
Když něco nefunguje, použij Nápověda > Zkopírovat informace pro podporu a text
vlož do zprávy (Ctrl+V), obsahuje verze a cestu k protokolu chyb.

Podepsání kvalifikovaným podpisem (eObčanka)
---------------------------------------------
1. Zasuň eObčanku do čtečky připojené k počítači.
2. Spusť Podepisovac.exe - na úvodní obrazovce by se měla sama zobrazit
   nalezená čtečka, karta a certifikát (může to pár vteřin trvat).
3. Klikni na "Podepsat PDF...".
4. Zvol typ podpisu "Kvalifikovaný podpis (eObčanka)" (je přednastavený).
5. Vyber vstupní PDF a kam se má uložit podepsaná verze.
6. V nabídce "Kam podpis umístit" vyber umístění podpisu (viz níže).
7. Certifikát se po otevření okna hledá sám a doplní se, pokud je na kartě jediný
   platný. Pokud se nedoplnil (karta není ve čtečce, nebo je víc platných
   certifikátů), klikni na "Najít certifikát" a vyber ho ze seznamu.
8. Zadej PIN karty.
9. Klikni na "Podepsat".

Průběh podepisování: během práce zůstává fokus na poli "Stav" dole v okně a
čtečka obrazovky oznamuje, v jakém kroku aplikace je (kontrola umístění,
podepisování, ověření hotového podpisu) a po každých 15 sekundách, že stále
pracuje. Okno s dotazem na QPIN aplikace pozná, oznámí ho a přenese do popředí,
takže ho nemusíte hledat. Během práce nejde okno zavřít, tlačítko Zavřít to
jen oznámí a fokus zůstane na poli Stav. Po skončení se fokus vrátí na tlačítko
Podepsat a pole Stav ukáže výsledek.

Podepsání zaručeným podpisem (.p12 soubor)
--------------------------------------------
1. Klikni na "Podepsat PDF..." a zvol "Zaručený podpis (.p12 soubor)".
2. Vyber vstupní PDF, kam uložit výstup, soubor .p12 a zadej k němu heslo.
3. V nabídce "Kam podpis umístit" vyber umístění podpisu (viz níže).
4. Klikni na "Podepsat".

Kam se podpis v dokumentu umístí
---------------------------------
Nabídka "Kam podpis umístit" se po výběru vstupního PDF sama doplní:
- Existující pole - pokud PDF obsahuje prázdná podpisová pole, nabídnou se
  (se jménem a číslem strany) a první z nich je předvybrané.
- Neviditelný podpis - podpis se do dokumentu přidá, ale na stránce není vidět.
  Je předvybraný, pokud dokument žádné prázdné pole nemá.
- Nové pole - hotové polohy: poslední strana dole vpravo / uprostřed / vlevo,
  první strana dole vpravo nebo nahoře vpravo.
- Vlastní umístění - zvolíš číslo strany a polohu (nahoře / uprostřed / dole
  a vlevo / uprostřed / vpravo).
- Vybrat na náhledu stránky - hlavně pro slabozraké. Tlačítkem "Otevřít
  náhled stránky" se otevře okno s velkým náhledem. Polohu podpisu vybereš
  kliknutím myší, nebo klávesnicí: na náhled se přepni klávesou Tab a šipkami
  posouvej rámeček podpisu (Shift = větší krok, Ctrl = jemnější krok).
  PageUp a PageDown mění stranu, plus a mínus mění přiblížení. Enter polohu
  potvrdí, Esc okno zavře bez změny. Odečítač oznamuje aktuální polohu.
  Enter jen uloží vybranou polohu a vrátí tě do okna Podepsat PDF. Dokument
  se podepíše až tlačítkem "Podepsat".
- Podle textu v dokumentu - hlavně pro nevidomé, nemusíš nic zaměřovat.
  Zadej hledaný text, například Podpis, a stiskni Enter nebo tlačítko Najít.
  Program vypíše nalezené výskyty i s okolním textem, takže poznáš, který
  z nich myslíš (najde i slova s jinou velikostí písmen a bez diakritiky).
  Šipkami vyber správný, ve volbě "Kam vzhledem k textu" zvol, jestli má
  podpis být pod textem, nad ním, vpravo nebo vlevo, a podepiš. Funguje jen
  u PDF, které obsahuje text. U naskenovaných dokumentů se nic nenajde,
  použij výběr na náhledu.
Výběr v nabídce "Kam podpis umístit" z klávesnice: když je seznam zavřený, šipky mění
položku a nabídka pod ním se hned přizpůsobí, fokus zůstane na seznamu. Když seznam
rozbalíte (Alt+šipka dolů), šipky jen vybírají a nic se nemění. Až po potvrzení
klávesou Enter se seznam sbalí, nabídka se přizpůsobí, fokus přejde na její první
prvek (číslo strany, tlačítko Otevřít náhled stránky nebo pole Hledaný text)
a čtečka to oznámí. Esc seznam sbalí beze změny.
Podpis, který už v dokumentu je, zůstane beze změny - další podpis se přidá vedle něj.

Příprava podpisových polí pro ostatní
--------------------------------------
Na úvodní obrazovce klikni na "Připravit podpisová pole..." (nebo Ctrl+R),
nebo v okně "Podepsat PDF" zvol nahoře "Jen připravit podpisová pole (nepodepisovat)".
Vyber PDF, umístění pole (hotové polohy, výběr na náhledu, podle textu nebo
vlastní umístění), zadej popis pole, například "Podpis smluvní strany A",
a stiskni "Přidat pole". Popis přečte odečítač a uvidí ho i ten, kdo bude
podepisovat, v seznamu polí. Technický název pole se z popisu vytvoří sám.
Každé pole potřebuje jiný popis. Dokument se uloží i s prázdným polem
a další pole přidáš stejně. Pole je zapsané i ve struktuře dokumentu,
takže ho odečítač přečte s tímto popisem. Hotový soubor pak můžou podepsat
ostatní přes "Existující pole".

Co aplikace před podepsáním a po něm hlídá
-------------------------------------------
- Překrytí: pokud by razítko překrylo text nebo obrázek na stránce, nebo jiné
  podpisové pole, aplikace na to upozorní a nabídne nejbližší volné místo.
  Překrytí jiného podpisového pole nepovolí vůbec.
- Certifikovaný dokument: pokud dokument obsahuje certifikační podpis autora,
  aplikace to zjistí hned po výběru PDF a v nabídce "Kam podpis umístit" nechá
  jen to, co dokument nezneplatní: prázdná podpisová pole, která autor připravil,
  a neviditelný podpis. Nové viditelné razítko na libovolném místě stránky by
  autorův podpis zneplatnilo, proto se nenabízí. Pod nabídkou je vždy napsáno,
  proč je nabídka taková. Pokud certifikace nedovoluje žádné změny, nabídka je
  prázdná a dokument podepsat nejde. Běžné podpisy dalších stran certifikovaný
  dokument nijak neruší.
- Kontrola hotového souboru: po podepsání se výsledek ještě zkontroluje, jestli
  jsou všechny podpisy v dokumentu (i dřívější) v pořádku. Pokud ne, hotový
  soubor se neuloží a původní dokument zůstane beze změny.

Okno "Podepsat PDF" má tři karty (mezi kartami se přepíná Ctrl+Tab):
- Podpis - soubory, umístění, důvod a místo, certifikát a PIN.
- Vzhled razítka - co má být na razítku napsané (jméno, datum, důvod, místo,
  vlastní text), velikost písma a případně obrázek na pozadí (například
  naskenovaný podpis nebo logo). Pod nastavením je vidět, jak bude text vypadat.
  Tato karta se použije jen u viditelného podpisu.
- Časové razítko a platnost - viz další oddíl.

Časové razítko a dlouhodobá platnost
-------------------------------------
Na kartě "Časové razítko a platnost" zvolíš, jak dlouho půjde podpis ověřit:
- Základní podpis - bez časového razítka, funguje bez internetu.
- S časovým razítkem - přidá spolehlivý údaj o čase podpisu. Na server časových
  razítek se posílá jen otisk dokumentu, ne dokument samotný.
- Dlouhodobá platnost - navíc se do podpisu vloží informace o platnosti
  certifikátů, takže podpis půjde ověřit i po vypršení certifikátu.
- Dlouhodobá platnost s obnovou razítka - pro dokumenty, které se mají uchovat
  na velmi dlouho.
Všechny varianty kromě základní potřebují při podepisování internet. Nabízí se
bezplatný server DigiCert (nekvalifikované razítko), případně zadáš adresu
vlastního serveru časových razítek. Kvalifikované razítko bývá placená služba.

Ověření podpisu
----------------
1. Na úvodní obrazovce klikni na "Ověřit podpis...".
2. Vyber podepsaný PDF soubor.
3. V poli "Komu věřit" zvol, podle čeho se mají posuzovat certifikáty:
   - PostSignum a certifikáty Windows - funguje bez internetu. Věří se
     přibaleným certifikátům PostSignum a běžným kořenovým certifikátům
     Windows (kvůli časovým razítkům od serverů jako DigiCert).
   - Důvěryhodný seznam ČR - ověří i podpisy od jiných českých poskytovatelů,
     stáhne aktuální seznam z internetu.
   - Důvěryhodné seznamy celé EU - totéž pro celou EU, trvá to déle.
   U seznamů EU se časová razítka od neevropských serverů (například DigiCert)
   nepovažují za důvěryhodná, takže takový podpis může vyjít jako neplatný.
4. Klikni na "Ověřit".
5. Podrobný výsledek se zobrazí v okně dole, dá se zkopírovat tlačítkem
   "Zkopírovat výsledek".

Kontakt
-------
Nabídka Nápověda > Kontaktovat autora otevře v prohlížeči kontaktní formulář
https://www.janbalak.name/kontakt/. Když něco nefunguje, předtím použij Nápověda >
Zkopírovat informace pro podporu a text vlož do zprávy (Ctrl+V).

Nová verze
----------
Novou verzi najdeš v nabídce Nápověda > Zkontrolovat novou verzi. Program se zeptá
GitHubu na poslední zveřejněnou verzi a porovná ji s tou, kterou máš. Posílá se jen
běžný dotaz, žádné údaje o tobě ani o dokumentech.
Když je novější verze, okno ti řekne, co je nového, a nabídne tlačítka:
- Stáhnout a nainstalovat - program stáhne novou verzi z GitHubu, zkontroluje velikost
  a kontrolní součet, zavře se, nahradí soubory a spustí novou verzi. U programu
  nainstalovaného instalátorem se stáhne instalační program a spustí se bez oken
  (u instalace pro všechny uživatele se Windows zeptají na souhlas správce). U
  přenosné verze se přepíšou soubory ve složce s programem, ostatní soubory ve
  složce zůstanou. Po spuštění se ozve okno, že aktualizace proběhla. Stahování lze
  zrušit, pak se nic nezmění.
- Otevřít stránku s novinkami - otevře stránku releasu v prohlížeči.
- Později.
Kontrolu při každém spuštění zapneš v nabídce Nástroje > Kontrolovat novou verzi při
spuštění. Je ve výchozím stavu vypnutá. Když je zapnutá a nová verze není, program
nic neoznamuje, hlásí se jen s novou verzí. Nastavení je v tvém profilu Windows
(%APPDATA%\Podepisovac\nastaveni.json), takže přežije aktualizaci.
U přenosné verze musí jít zapisovat do složky s programem. Když ne (například
Program Files), nainstaluj program instalačním programem, nebo stáhni balíček ručně.

Časté problémy
---------------
- "Nástroj pyhanko-standalone.exe nebyl nalezen vedle této aplikace" -
  chybí soubory ze složky, viz "Spuštění" výše.
- Čtečka/karta se nenajde - zkontroluj, že je eObčanka zasunutá, a zkus
  na úvodní obrazovce tlačítko "Zjistit znovu".
- Na kartě je víc certifikátů (například po obnově starý a nový) - aplikace
  nabízí jen ty, kterým ještě neskončila platnost. Prošlé certifikáty
  vynechá a napíše, že je vynechala. Pokud je platných víc, nabídne je v
  seznamu, vyberte šipkami a potvrďte klávesou Enter. Pokud má karta jen prošlé
  certifikáty, upozorní na to a podepsat nejde, je potřeba certifikát
  obnovit nebo zřídit nový.
- Při podepisování kvalifikovaným podpisem (eObčanka) se může objevit
  samostatné okno s dotazem na "PKCS#11 signing PIN" - to NENÍ stejný
  kód jako "PIN karty" v aplikaci. Zadej do něj svůj QPIN (podpisový
  PIN eObčanky - je to jiný kód než běžný PIN, nastavuje se taky
  v aplikaci "eObčanka - Správce karty").


Licence
-------
Podepisovač je otevřený software pod licencí MIT, volně ho lze používat, kopírovat
i upravovat. Bez záruky. Plné znění licence a licence součástí třetích stran (pyHanko)
je v souboru LICENSE.txt. Seznam knihoven uvnitř pomocných nástrojů
s jejich licencemi je v souboru THIRD-PARTY-NOTICES.txt.
