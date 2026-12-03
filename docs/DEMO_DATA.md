# Demó mintaadatok

A bemutató adatokat egy EF Core migráció tölti be: `Infrastructure/Persistence/Migrations/20261203150000_SeedDemoData.cs`. Az API induláskor lefuttatja a még nem alkalmazott migrációkat (`MigrateAsync`), így a **meglévő konténerek adatbázisába is bekerülnek** a következő indításkor, adatvesztés nélkül:

```bash
docker compose up -d --build api      # az új image-ben benne van a migráció és a képek
docker compose logs -f api            # "Applying migration '20261203150000_SeedDemoData'"
```

Kézzel (futó API nélkül): `dotnet ef database update --project localmarket-preordersystem.Infrastructure --startup-project localmarket-preordersystem.api`.
Visszavonás: `dotnet ef database update 20261128170000_AddMarketLayout ...` (a Down törli a demófiókokat és a hozzájuk tartozó adatokat).

## Hogyan illeszkedik a meglévő adatokhoz

- **Csak hozzáad.** A meglévő felhasználót (e-mail), árusprofilt, terméket (árus + név), kategóriát (név), heti kínálatot és idősávot felismeri és újrahasználja, nem írja felül. Így a korábbi demóadatok (pl. Kovács Gazdaság paradicsoma) is a helyükön maradnak.
- **Stand:** a demó árus csak akkor kapja meg a tervezett standot, ha azon a piacon még senki nem áll ott; különben „nincs kiosztva” (a piacvezető osztja ki).
- **Foglaltság:** a demó termékek heti készletfoglalását és a demó árusok idősávjainak foglaltságát a végén a rendelésekből számolja újra (a lemondott, elutasított és lejárt rendelés nem foglal). Ha egy korábbi heti készlet kisebb a lefoglaltnál, a mennyiséget megemeli, hogy az adatbázis-megszorítás teljesüljön.
- **Dátumok:** a migráció futásának napjához igazodnak (Europe/Budapest): az elmúlt két piacnap (lezárt rendelések) és a következő piacnap (élő rendelések). Az auditnapló bejegyzései a valós idővonal szerint vissza vannak dátumozva.
- **Képek:** a termékek `demo-*.webp` képekre hivatkoznak; az API induláskor a `DemoData/images` mappából a képtárba másolja őket, ha még nincsenek ott (`Extensions/DemoImages.cs`).
- A migráció minden környezetben lefut (a migrációk nem tudnak a környezetről). Éles adatbázisra szánt telepítésnél ezt a migrációt el kell hagyni.

## Fiókok

Minden demófiók jelszava: `Customer123!`. A `vevo@localmarket.test` fiókot a migráció csak akkor hozza létre (ezzel a jelszóval), ha még nem létezik; a piacvezetőt (`admin@localmarket.test`) nem hozza létre, a meglévőt használja a naplóban végrehajtóként.

| Szerep | E-mail | Mit mutat |
|---|---|---|
| Piacvezető | `admin@localmarket.test` (`Seed:AdminPassword`, alapból `Admin123!`) | 1 jóváhagyásra váró és 1 elutasított árus, 2 nyitott vita, riportok két hét forgalmával, kitöltött auditnapló |
| Vásárló (bemutató) | `vevo@localmarket.test` | Rendelés minden állapotban (lásd lent), 2 tétel a kosárban |
| Vásárló | `varga.anna@localmarket.test` | A győri piac rendelései (átvett, vitatott, függő, elfogadott, részben teljesített) |
| Vásárlók | `szucs.bence@`, `tamas.zsofia@`, `molnar.kristof@`, `fodor.lilla@`, `kelemen.dora@` (`…@localmarket.test`) | Korábbi vásárlások |
| Letiltott vásárló | `biro.gergely@localmarket.test` | Nem tud belépni (a piacvezető letiltotta) |
| Árus (városi piac, szombat) | `kovacs.gazdasag@`, `szabo.pekseg@`, `nagy.sajt@`, `toth.meheszet@`, `farkas.tanya@`, `horvath.gyumolcsos@`, `balogh.gomba@`, `lakatos.savanyusag@` | 1–8. stand |
| Árus (győri piac, szerda) | `pal.biokert@`, `varga.pekmuhely@`, `kiss.kecske@`, `fekete.halasto@`, `simon.szolo@`, `molnar.tanya@`, `papp.fuszerkert@`, `szucs.edesseg@`, `horvath.kezmuves@`, `gal.kerteszet@`, `olah.gyumolcs@`, `racz.zoldseg@` | 1–11. stand; a Rácz Zöldségeskertnek nincs standja |
| Függő árus | `bakos.boraszat@localmarket.test` | Jóváhagyásra vár |
| Elutasított árus | `vass.kereskedes@localmarket.test` | Elutasítva, indoklással |

## Piacok, termékek

| Piac | Nyitva | Standok |
|---|---|---|
| Városi Termelői Piac (Fő tér 1) | szombat 7–13 | 1–8 a demó árusoké (ha szabad volt), a többi szabad |
| Győri Termelői Piac (Széchenyi tér 9.) | szerda 7–13 | 12 stand, 1–11 kiosztva |

39 termék 15 kategóriában (téli kínálat), allergénekkel; 12-nek van képe (paradicsom, sütőtök, kovászos kenyér, trappista sajt, akácméz, tojás, alma, csiperkegomba, kecskesajt, pisztráng, levendulás szappan, adventi koszorú). A Körte archivált (volt rendelése, ezért nem törlődött, csak eltűnt a kínálatból). Minden demó termékhez van heti kínálat az elmúlt két és a következő piacnap hetére; a jóváhagyott demó árusoknak piacnaponként két idősávjuk van (8–10 és 10–12, 10 fős kapacitással).

## Rendelések

Kb. 175 rendelés: az elmúlt két piacnapon zömmel átvett, néhány nem átvett, lejárt és elutasított; a következő piacnapra függő és elfogadott rendelések. A riportok (top termékek, árusi forgalom, lemondási arány, át nem vett rendelések) az elmúlt két hétre adnak értelmes képet, a Termékeim oldal maradék-visszajelzése a lezárt hetekre mutat adatot.

A `vevo@localmarket.test` rendelései egy helyen mutatják az összes állapotot:

| Mikor | Állapot |
|---|---|
| két hete | átvett (2), vitatott, majd a piacvezető által lezárt |
| múlt héten | átvett, vitatott (nyitott vita), nem jött el, lejárt (az árus nem igazolta vissza) |
| következő piacnap | függő, elfogadott, részben teljesített, átvehető, vevő által lemondott, árus által lemondott (indoklással), elutasított |

## Auditnapló

A migráció a valós idővonal szerint visszadátumozott naplóbejegyzéseket is ír, ugyanabban a formában, mint az alkalmazás: regisztrációk, árus-jóváhagyás és -elutasítás, a győri piac és az új kategóriák létrehozása, termékek és heti kínálat, minden rendelési állapotváltás a végrehajtóval (vevő, árus, piacvezető vagy automatikus folyamat), egy árus-átnevezés, egy telefonszám-módosítás, a termék archiválása és a fiók letiltása.
