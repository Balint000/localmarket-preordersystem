using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace localmarket_preordersystem.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Bemutató adatok a (meglévő vagy üres) adatbázisba. Csak hozzáad: a meglévő felhasználókat, árusokat, termékeket
    /// e-mail cím / név alapján felismeri és újrahasználja, nem írja felül; a stand csak akkor jár, ha szabad.
    /// A dátumok a migráció futásának napjához igazodnak (Europe/Budapest): az elmúlt két piacnap lezárt rendelései
    /// és a következő piacnap élő rendelései, a teljes, visszadátumozott auditnaplóval. A demó termékek heti
    /// készletfoglalását és a demó idősávok foglaltságát a végén a rendelésekből számolja újra (domain-szabály szerint).
    ///
    /// Tartalom: 2 piac, 22 árus (20 jóváhagyott, 1 függő, 1 elutasított), 39 termék (12 képpel, a fájlokat az API
    /// induláskor másolja a képtárba: DemoImages), 8 vevő, ~175 rendelés minden állapotban. Minden demófiók jelszava:
    /// Customer123! (a vevo@localmarket.test-é is, ha a migráció hozza létre). A részletek: docs/DEMO_DATA.md.
    /// A Down a demófiókokat és minden hozzájuk tartozó adatot töröl (a vevo@ fiók és a kategóriák megmaradnak).
    /// </summary>
    public partial class SeedDemoData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(UpSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(DownSql);
        }

        // Generálva: az adatsorok (árusok, termékek, rendelések és azok állapotlépései) rögzítettek, a napok és az
        // időpontok futáskor számolódnak. A jelszó-hash a PasswordHasher formátuma (PBKDF2-SHA256, 210 000 kör).
        private const string UpSql = """
CREATE OR REPLACE FUNCTION pg_temp.demo_qty(v numeric) RETURNS text LANGUAGE sql IMMUTABLE AS
$f$ SELECT replace(trim(trailing '.' FROM trim(trailing '0' FROM v::text)), '.', ',') $f$;
CREATE OR REPLACE FUNCTION pg_temp.demo_unit(u text) RETURNS text LANGUAGE sql IMMUTABLE AS
$f$ SELECT CASE u WHEN 'Piece' THEN 'db' WHEN 'Kilogram' THEN 'kg' WHEN 'Gram' THEN 'g' WHEN 'Litre' THEN 'l' WHEN 'Millilitre' THEN 'ml'
    WHEN 'Decagram' THEN 'dkg' WHEN 'Bundle' THEN 'csomag' WHEN 'Box' THEN 'doboz' WHEN 'Pack' THEN 'tálca/csomag' WHEN 'Bottle' THEN 'üveg'
    WHEN 'Jar' THEN 'befőttes üveg' WHEN 'Bunch' THEN 'csokor' WHEN 'Tray' THEN 'tálca' ELSE u END $f$;

DO $demo$
DECLARE
    v_tz        constant text := 'Europe/Budapest';
    v_now       constant timestamptz := now();
    v_today     constant date := (now() AT TIME ZONE 'Europe/Budapest')::date;
    v_hash      constant text := 'v1.210000.bG9jYWxtYXJrZXQtZGVtbw==.JVXHloCJ5hadcNSpStUU/ZLrhZtHJTZo1XL/lE18zOk=';
    v_layout    constant jsonb := '{"columns":14,"rows":8,"stalls":[{"number":1,"x":1,"y":1,"width":2,"height":2,"label":null},{"number":2,"x":3,"y":1,"width":2,"height":2,"label":null},{"number":3,"x":5,"y":1,"width":2,"height":2,"label":null},{"number":4,"x":7,"y":1,"width":2,"height":2,"label":null},{"number":5,"x":9,"y":1,"width":2,"height":2,"label":null},{"number":6,"x":11,"y":1,"width":2,"height":2,"label":null},{"number":7,"x":1,"y":5,"width":2,"height":2,"label":null},{"number":8,"x":3,"y":5,"width":2,"height":2,"label":null},{"number":9,"x":5,"y":5,"width":2,"height":2,"label":null},{"number":10,"x":7,"y":5,"width":2,"height":2,"label":null},{"number":11,"x":9,"y":5,"width":2,"height":2,"label":null},{"number":12,"x":11,"y":5,"width":2,"height":2,"label":null}]}';
    v_admin     int;
    v_m1        int;
    v_m2        int;
    v_dow1      int;
    v_m2_new    boolean := false;
    r           record;
    s           record;
    v_id        int;
    v_order     int;
    v_ts        timestamptz;
    v_items     jsonb;
    v_total     numeric;
BEGIN
    -- Bemutató adatok a meglévő adatbázishoz: csak hozzáad, a meglévő adatot nem módosítja (kivéve a demó
    -- termékek heti készletének foglalását és a demó idősávok foglaltságát, amit a rendelésekből újraszámol).
    -- A dátumok a futás napjához igazodnak: az elmúlt két piacnap (lezárt rendelések) és a következő.

    SELECT "Id" INTO v_admin FROM "Users" WHERE "Role" = 'Admin' ORDER BY "Id" LIMIT 1;

    -- ---- piacok ----
    SELECT "Id" INTO v_m1 FROM "Markets" WHERE "Name" = 'Városi Termelői Piac' ORDER BY "Id" LIMIT 1;
    IF v_m1 IS NULL THEN
        SELECT "Id" INTO v_m1 FROM "Markets" WHERE "Name" <> 'Győri Termelői Piac' ORDER BY "Id" LIMIT 1;
    END IF;
    IF v_m1 IS NULL THEN
        INSERT INTO "Markets" ("Name", "Address", "IsActive", "Latitude", "Longitude", "OpensAt", "ClosesAt", "OpeningDays", "Layout")
        VALUES ('Városi Termelői Piac', 'Fő tér 1', true, 46.8417, 16.8416, '07:00', '13:00', ARRAY[6], v_layout)
        RETURNING "Id" INTO v_m1;
    END IF;
    SELECT "Id" INTO v_m2 FROM "Markets" WHERE "Name" = 'Győri Termelői Piac' ORDER BY "Id" LIMIT 1;
    IF v_m2 IS NULL THEN
        INSERT INTO "Markets" ("Name", "Address", "IsActive", "Latitude", "Longitude", "OpensAt", "ClosesAt", "OpeningDays", "Layout")
        VALUES ('Győri Termelői Piac', 'Széchenyi tér 9.', true, 47.6875, 17.6504, '07:00', '13:00', ARRAY[3], v_layout)
        RETURNING "Id" INTO v_m2;
        v_m2_new := true;
    END IF;
    -- az 1. piac napja: szombat, ha nyitva van akkor, különben az első nyitvatartási napja
    SELECT CASE WHEN 6 = ANY("OpeningDays") OR cardinality("OpeningDays") = 0 THEN 6 ELSE "OpeningDays"[1] END
      INTO v_dow1 FROM "Markets" WHERE "Id" = v_m1;

    CREATE TEMP TABLE demo_day (market int, kind text, day date) ON COMMIT DROP;
    INSERT INTO demo_day
    SELECT m.mk, k.kind,
           CASE k.kind
               WHEN 'n'  THEN v_today + (CASE WHEN (m.dow - extract(dow FROM v_today)::int + 7) % 7 = 0 THEN 7 ELSE (m.dow - extract(dow FROM v_today)::int + 7) % 7 END)
               WHEN 'p1' THEN v_today - (CASE WHEN (extract(dow FROM v_today)::int - m.dow + 7) % 7 = 0 THEN 7 ELSE (extract(dow FROM v_today)::int - m.dow + 7) % 7 END)
               ELSE           v_today - (CASE WHEN (extract(dow FROM v_today)::int - m.dow + 7) % 7 = 0 THEN 7 ELSE (extract(dow FROM v_today)::int - m.dow + 7) % 7 END) - 7
           END
    FROM (VALUES (1, v_dow1), (2, 3)) AS m(mk, dow), (VALUES ('p2'), ('p1'), ('n')) AS k(kind);

    CREATE TEMP TABLE demo_created (kind text, ref text) ON COMMIT DROP;
    CREATE TEMP TABLE demo_log (at timestamptz, actor int, action text, entity text, entity_id int, old jsonb, new jsonb) ON COMMIT DROP;
    IF v_m2_new THEN
        INSERT INTO demo_log VALUES (((v_today - 35) + time '09:00') AT TIME ZONE v_tz, v_admin, 'MarketCreated', 'Market', v_m2, NULL,
            '{"Name":"Győri Termelői Piac","Address":"Széchenyi tér 9.","OpeningDays":["Wednesday"],"OpensAt":"07:00:00","ClosesAt":"13:00:00","Latitude":47.6875,"Longitude":17.6504,"IsActive":true}');
    END IF;

    -- ---- kategóriák ----
    FOR r IN SELECT * FROM (VALUES
('Zöldség', 'Friss, helyi zöldségek'),
('Gyümölcs', 'Szezonális gyümölcsök'),
('Pékáru', 'Kenyér, péksütemények'),
('Tejtermék', 'Sajtok, tejföl, joghurt'),
('Hús és felvágott', 'Helyi termelők húskészítményei'),
('Méz és lekvár', 'Méz, lekvárok, szörpök'),
('Italok', 'Házi üdítők, borok, pálinkák'),
('Tojás és baromfi', 'Szabad tartású tojás, baromfi'),
('Befőtt és savanyúság', 'Házi eltevések, savanyúságok'),
('Fűszer és tea', 'Szárított fűszerek, gyógyteák'),
('Gomba', 'Friss és szárított gombák'),
('Édesség', 'Házi sütemények, aprósütemények'),
('Kézműves termékek', 'Szappan, gyertya, kerámia'),
('Palánta és virág', 'Palánták, koszorúk, cserepes növények'),
('Hal', 'Helyi halastavak termékei')
    ) AS c(name, descr) LOOP
        IF NOT EXISTS (SELECT 1 FROM "Categories" WHERE "Name" = r.name) THEN
            INSERT INTO "Categories" ("Name", "Description") VALUES (r.name, r.descr) RETURNING "Id" INTO v_id;
            INSERT INTO demo_log VALUES (((v_today - 35) + time '09:30') AT TIME ZONE v_tz, v_admin, 'CategoryCreated', 'Category', v_id, NULL,
                jsonb_build_object('Name', r.name, 'Description', r.descr));
        END IF;
    END LOOP;

    -- ---- felhasználók (jelszó: Customer123!) ----
    CREATE TEMP TABLE demo_user (email text, first text, last text, phone text, role text, days int, market int, producer_name text) ON COMMIT DROP;
    INSERT INTO demo_user VALUES
('vevo@localmarket.test', 'Teszt', 'Vevő', '+3612345679', 'Customer', 34, 0, null),
('varga.anna@localmarket.test', 'Anna', 'Varga', '+36 70 221 3401', 'Customer', 33, 0, null),
('szucs.bence@localmarket.test', 'Bence', 'Szűcs', '+36 70 221 3402', 'Customer', 32, 0, null),
('tamas.zsofia@localmarket.test', 'Zsófia', 'Tamás', '+36 70 221 3403', 'Customer', 31, 0, null),
('molnar.kristof@localmarket.test', 'Kristóf', 'Molnár', '+36 70 221 3404', 'Customer', 30, 0, null),
('fodor.lilla@localmarket.test', 'Lilla', 'Fodor', '+36 70 221 3405', 'Customer', 29, 0, null),
('kelemen.dora@localmarket.test', 'Dóra', 'Kelemen', '+36 70 221 3406', 'Customer', 28, 0, null),
('biro.gergely@localmarket.test', 'Gergely', 'Bíró', '+36 70 221 3407', 'Customer', 27, 0, null),
('kovacs.gazdasag@localmarket.test', 'Péter', 'Kovács', '+36 30 412 5501', 'Producer', 35, 1, 'Kovács Gazdaság'),
('szabo.pekseg@localmarket.test', 'Anna', 'Szabó', '+36 30 412 5502', 'Producer', 35, 1, 'Szabó Pékség'),
('nagy.sajt@localmarket.test', 'Gábor', 'Nagy', '+36 30 412 5503', 'Producer', 35, 1, 'Nagy Sajtműhely'),
('toth.meheszet@localmarket.test', 'Katalin', 'Tóth', '+36 30 412 5504', 'Producer', 35, 1, 'Tóth Méhészet'),
('farkas.tanya@localmarket.test', 'István', 'Farkas', '+36 30 412 5505', 'Producer', 35, 1, 'Farkas Tanya'),
('horvath.gyumolcsos@localmarket.test', 'Éva', 'Horváth', '+36 30 412 5506', 'Producer', 35, 1, 'Horváth Gyümölcsös'),
('balogh.gomba@localmarket.test', 'László', 'Balogh', '+36 30 412 5507', 'Producer', 35, 1, 'Balogh Gombakert'),
('lakatos.savanyusag@localmarket.test', 'Mária', 'Lakatos', '+36 30 412 5508', 'Producer', 35, 1, 'Lakatos Savanyúság'),
('pal.biokert@localmarket.test', 'Dávid', 'Pál', '+36 20 518 7701', 'Producer', 35, 2, 'Pál Biokert'),
('varga.pekmuhely@localmarket.test', 'Judit', 'Varga', '+36 20 518 7702', 'Producer', 35, 2, 'Varga Pékműhely'),
('kiss.kecske@localmarket.test', 'Tamás', 'Kiss', '+36 20 518 7703', 'Producer', 35, 2, 'Kiss Kecskesajt'),
('fekete.halasto@localmarket.test', 'Zoltán', 'Fekete', '+36 20 518 7704', 'Producer', 35, 2, 'Fekete Halastó'),
('simon.szolo@localmarket.test', 'Erzsébet', 'Simon', '+36 20 518 7705', 'Producer', 35, 2, 'Simon Szőlőbirtok'),
('molnar.tanya@localmarket.test', 'János', 'Molnár', '+36 20 518 7706', 'Producer', 35, 2, 'Molnár Tanya'),
('papp.fuszerkert@localmarket.test', 'Ildikó', 'Papp', '+36 20 518 7707', 'Producer', 35, 2, 'Papp Fűszerkert'),
('szucs.edesseg@localmarket.test', 'Réka', 'Szűcs', '+36 20 518 7708', 'Producer', 35, 2, 'Szűcs Édességműhely'),
('horvath.kezmuves@localmarket.test', 'Nóra', 'Horváth', '+36 20 518 7709', 'Producer', 35, 2, 'Horváth Kézműves Műhely'),
('gal.kerteszet@localmarket.test', 'Sándor', 'Gál', '+36 20 518 7710', 'Producer', 35, 2, 'Gál Kertészet'),
('olah.gyumolcs@localmarket.test', 'Beáta', 'Oláh', '+36 20 518 7711', 'Producer', 35, 2, 'Oláh Gyümölcsös'),
('racz.zoldseg@localmarket.test', 'Ferenc', 'Rácz', '+36 20 518 7712', 'Producer', 35, 2, 'Rácz Zöldségeskert'),
('bakos.boraszat@localmarket.test', 'Bálint', 'Bakos', '+36 30 412 5599', 'Producer', 1, 1, 'Bakos Borászat'),
('vass.kereskedes@localmarket.test', 'Gyula', 'Vass', '+36 20 518 7799', 'Producer', 7, 2, 'Vass Kereskedés');
    FOR r IN SELECT * FROM demo_user LOOP
        IF NOT EXISTS (SELECT 1 FROM "Users" WHERE "Email" = r.email) THEN
            v_ts := ((v_today - r.days) + time '18:00' + make_interval(mins => length(r.email))) AT TIME ZONE v_tz;
            INSERT INTO "Users" ("CreatedAt", "Email", "FirstName", "IsActive", "LastName", "PasswordHash", "PhoneNumber", "Role")
            VALUES (v_ts, r.email, r.first, true, r.last, v_hash, r.phone, r.role) RETURNING "Id" INTO v_id;
            INSERT INTO demo_created VALUES ('user', r.email);
            INSERT INTO demo_log VALUES (v_ts, v_id, 'UserRegistered', 'User', v_id, NULL,
                jsonb_build_object('LastName', r.last, 'FirstName', r.first, 'Email', r.email, 'PhoneNumber', r.phone, 'Role', r.role));
        END IF;
    END LOOP;

    -- ---- árusok (a meglévő árusprofilt megtartja; a standot csak akkor kapja meg, ha az szabad) ----
    CREATE TEMP TABLE demo_producer (email text, market int, name text, stall int, status text, reason text, idx int, id int) ON COMMIT DROP;
    INSERT INTO demo_producer (email, market, name, stall, status, reason, idx) VALUES
('kovacs.gazdasag@localmarket.test', 1, 'Kovács Gazdaság', 1, 'Approved', NULL, 0),
('szabo.pekseg@localmarket.test', 1, 'Szabó Pékség', 2, 'Approved', NULL, 1),
('nagy.sajt@localmarket.test', 1, 'Nagy Sajtműhely', 3, 'Approved', NULL, 2),
('toth.meheszet@localmarket.test', 1, 'Tóth Méhészet', 4, 'Approved', NULL, 3),
('farkas.tanya@localmarket.test', 1, 'Farkas Tanya', 5, 'Approved', NULL, 4),
('horvath.gyumolcsos@localmarket.test', 1, 'Horváth Gyümölcsös', 6, 'Approved', NULL, 5),
('balogh.gomba@localmarket.test', 1, 'Balogh Gombakert', 7, 'Approved', NULL, 6),
('lakatos.savanyusag@localmarket.test', 1, 'Lakatos Savanyúság', 8, 'Approved', NULL, 7),
('pal.biokert@localmarket.test', 2, 'Pál Biokert', 1, 'Approved', NULL, 8),
('varga.pekmuhely@localmarket.test', 2, 'Varga Pékműhely', 2, 'Approved', NULL, 9),
('kiss.kecske@localmarket.test', 2, 'Kiss Kecskesajt', 3, 'Approved', NULL, 10),
('fekete.halasto@localmarket.test', 2, 'Fekete Halastó', 4, 'Approved', NULL, 11),
('simon.szolo@localmarket.test', 2, 'Simon Szőlőbirtok', 5, 'Approved', NULL, 12),
('molnar.tanya@localmarket.test', 2, 'Molnár Tanya', 6, 'Approved', NULL, 13),
('papp.fuszerkert@localmarket.test', 2, 'Papp Fűszerkert', 7, 'Approved', NULL, 14),
('szucs.edesseg@localmarket.test', 2, 'Szűcs Édességműhely', 8, 'Approved', NULL, 15),
('horvath.kezmuves@localmarket.test', 2, 'Horváth Kézműves Műhely', 9, 'Approved', NULL, 16),
('gal.kerteszet@localmarket.test', 2, 'Gál Kertészet', 10, 'Approved', NULL, 17),
('olah.gyumolcs@localmarket.test', 2, 'Oláh Gyümölcsös', 11, 'Approved', NULL, 18),
('racz.zoldseg@localmarket.test', 2, 'Rácz Zöldségeskert', 0, 'Approved', NULL, 19),
('bakos.boraszat@localmarket.test', 1, 'Bakos Borászat', 0, 'Pending', NULL, 20),
('vass.kereskedes@localmarket.test', 2, 'Vass Kereskedés', 0, 'Rejected', 'Viszonteladó, nem saját termést árusít.', 21);
    FOR r IN SELECT p.*, u."Id" AS user_id, u."ProducerId" AS existing, u."CreatedAt" AS registered, du.days
             FROM demo_producer p JOIN "Users" u ON u."Email" = p.email JOIN demo_user du ON du.email = p.email ORDER BY p.idx LOOP
        IF r.existing IS NOT NULL THEN
            UPDATE demo_producer SET id = r.existing WHERE email = r.email;
            CONTINUE;
        END IF;
        INSERT INTO "Producers" ("MarketId", "Name", "RegisteredAt", "RejectionReason", "StallNumber", "Status")
        VALUES (CASE r.market WHEN 1 THEN v_m1 ELSE v_m2 END, r.name, r.registered, r.reason,
                CASE WHEN r.stall > 0 AND NOT EXISTS (SELECT 1 FROM "Producers" x WHERE x."MarketId" = CASE r.market WHEN 1 THEN v_m1 ELSE v_m2 END AND x."StallNumber" = r.stall)
                     THEN r.stall ELSE 0 END,
                r.status)
        RETURNING "Id" INTO v_id;
        UPDATE "Users" SET "ProducerId" = v_id WHERE "Id" = r.user_id;
        UPDATE demo_producer SET id = v_id WHERE email = r.email;
        INSERT INTO demo_created VALUES ('producer', r.email);
        INSERT INTO demo_log VALUES (r.registered, r.user_id, 'ProducerRegistered', 'Producer', v_id, NULL,
            jsonb_build_object('Name', r.name, 'Market', (SELECT "Name" FROM "Markets" WHERE "Id" = CASE r.market WHEN 1 THEN v_m1 ELSE v_m2 END),
                               'StallNumber', (SELECT "StallNumber" FROM "Producers" WHERE "Id" = v_id), 'Status', 'Pending'));
        IF r.status = 'Approved' THEN
            INSERT INTO demo_log VALUES (r.registered + interval '1 day', v_admin, 'ProducerApproved', 'Producer', v_id,
                '{"Status":"Pending"}', '{"Status":"Approved"}');
        ELSIF r.status = 'Rejected' THEN
            INSERT INTO demo_log VALUES (r.registered + interval '1 day', v_admin, 'ProducerRejected', 'Producer', v_id,
                '{"Status":"Pending"}', jsonb_build_object('Status', 'Rejected', 'Reason', r.reason));
        END IF;
    END LOOP;
    -- két, a naplóban is látható profilmódosítás (név- és telefonszám-változás)
    IF EXISTS (SELECT 1 FROM demo_created WHERE kind = 'producer' AND ref = 'varga.pekmuhely@localmarket.test') THEN
        INSERT INTO demo_log SELECT ((v_today - 31) + time '08:10') AT TIME ZONE v_tz, u."Id", 'ProducerUpdated', 'Producer', u."ProducerId",
            '{"Name":"Varga Pékség"}', '{"Name":"Varga Pékműhely"}' FROM "Users" u WHERE u."Email" = 'varga.pekmuhely@localmarket.test';
    END IF;
    IF EXISTS (SELECT 1 FROM demo_created WHERE kind = 'user' AND ref = 'kovacs.gazdasag@localmarket.test') THEN
        INSERT INTO demo_log SELECT ((v_today - 29) + time '19:20') AT TIME ZONE v_tz, u."Id", 'UserProfileUpdated', 'User', u."Id",
            '{"PhoneNumber":"+36 30 999 1234"}', jsonb_build_object('PhoneNumber', u."PhoneNumber") FROM "Users" u WHERE u."Email" = 'kovacs.gazdasag@localmarket.test';
    END IF;

    -- ---- termékek, kategória, kép, heti kínálat ----
    CREATE TEMP TABLE demo_product (producer_email text, name text, descr text, category text, allergies int[], qty numeric, unit text, price numeric, image text, pidx int, id int) ON COMMIT DROP;
    INSERT INTO demo_product (producer_email, name, descr, category, allergies, qty, unit, price, image, pidx) VALUES
('kovacs.gazdasag@localmarket.test', 'Paradicsom', 'Fűtött fóliasátorból, fürtös', 'Zöldség', ARRAY[]::int[], 40, 'Kilogram', 1290, 'demo-paradicsom.webp', 0),
('kovacs.gazdasag@localmarket.test', 'Burgonya', 'Sárga húsú, főzni és sütni', 'Zöldség', ARRAY[]::int[], 120, 'Kilogram', 350, NULL, 0),
('kovacs.gazdasag@localmarket.test', 'Sütőtök', 'Nagydobosi, édes húsú', 'Zöldség', ARRAY[]::int[], 60, 'Kilogram', 450, 'demo-sutotok.webp', 0),
('szabo.pekseg@localmarket.test', 'Kovászos kenyér', '1 kg-os, kézzel formázott, kemencében sült', 'Pékáru', ARRAY[1]::int[], 30, 'Piece', 1400, 'demo-kenyer.webp', 1),
('szabo.pekseg@localmarket.test', 'Sajtos pogácsa', '10 db-os csomag', 'Pékáru', ARRAY[1,7,3]::int[], 20, 'Pack', 1800, NULL, 1),
('nagy.sajt@localmarket.test', 'Trappista sajt', 'Félkemény, 2 hónapig érlelt', 'Tejtermék', ARRAY[7]::int[], 15, 'Kilogram', 4200, 'demo-sajt.webp', 2),
('nagy.sajt@localmarket.test', 'Natúr joghurt', '500 ml-es üvegben', 'Tejtermék', ARRAY[7]::int[], 25, 'Bottle', 700, NULL, 2),
('toth.meheszet@localmarket.test', 'Akácméz', '500 g-os üveg, saját pergetés', 'Méz és lekvár', ARRAY[]::int[], 40, 'Jar', 3200, 'demo-mez.webp', 3),
('toth.meheszet@localmarket.test', 'Meggylekvár', 'Házi, 300 g, hozzáadott cukor nélkül', 'Méz és lekvár', ARRAY[]::int[], 30, 'Jar', 1500, NULL, 3),
('farkas.tanya@localmarket.test', 'Szabad tartású tojás', '10 db-os doboz, M-es méret', 'Tojás és baromfi', ARRAY[3]::int[], 40, 'Box', 1100, 'demo-tojas.webp', 4),
('farkas.tanya@localmarket.test', 'Házi kolbász', 'Füstölt, vékony, csípős', 'Hús és felvágott', ARRAY[]::int[], 15, 'Kilogram', 4800, NULL, 4),
('horvath.gyumolcsos@localmarket.test', 'Alma', 'Jonagold, vegyszermentes', 'Gyümölcs', ARRAY[]::int[], 80, 'Kilogram', 450, 'demo-alma.webp', 5),
('horvath.gyumolcsos@localmarket.test', 'Körte', 'Téli körte, kemény húsú', 'Gyümölcs', ARRAY[]::int[], 40, 'Kilogram', 650, NULL, 5),
('balogh.gomba@localmarket.test', 'Csiperkegomba', 'Frissen szedett, barna', 'Gomba', ARRAY[]::int[], 15, 'Kilogram', 1800, 'demo-gomba.webp', 6),
('lakatos.savanyusag@localmarket.test', 'Csemegeuborka', 'Ecetes, 720 ml-es üveg', 'Befőtt és savanyúság', ARRAY[10]::int[], 35, 'Jar', 1300, NULL, 7),
('lakatos.savanyusag@localmarket.test', 'Savanyú káposzta', 'Hordóban erjesztett', 'Befőtt és savanyúság', ARRAY[]::int[], 20, 'Kilogram', 900, NULL, 7),
('pal.biokert@localmarket.test', 'Sárgarépa', 'Hosszú, édes, földes', 'Zöldség', ARRAY[]::int[], 35, 'Kilogram', 450, NULL, 8),
('pal.biokert@localmarket.test', 'Téli kelkáposzta', 'Fodros levelű', 'Zöldség', ARRAY[]::int[], 30, 'Kilogram', 600, NULL, 8),
('varga.pekmuhely@localmarket.test', 'Teljes kiőrlésű kenyér', '0,5 kg-os, magvas', 'Pékáru', ARRAY[1,11]::int[], 25, 'Piece', 1100, NULL, 9),
('varga.pekmuhely@localmarket.test', 'Vajas kifli', '6 db-os csomag', 'Pékáru', ARRAY[1,7]::int[], 25, 'Pack', 1500, NULL, 9),
('kiss.kecske@localmarket.test', 'Kecskesajt', 'Friss, natúr, krémes', 'Tejtermék', ARRAY[7]::int[], 12, 'Kilogram', 5200, 'demo-kecskesajt.webp', 10),
('kiss.kecske@localmarket.test', 'Kefir', '1 l-es üvegben', 'Tejtermék', ARRAY[7]::int[], 20, 'Bottle', 900, NULL, 10),
('fekete.halasto@localmarket.test', 'Pisztráng', 'Frissen fogott, egészben, tisztítva', 'Hal', ARRAY[4]::int[], 12, 'Kilogram', 3800, 'demo-pisztrang.webp', 11),
('simon.szolo@localmarket.test', 'Almalé', '100%-os, szűretlen, 1 l', 'Italok', ARRAY[]::int[], 30, 'Bottle', 900, NULL, 12),
('simon.szolo@localmarket.test', 'Bodzaszörp', 'Házi, 0,5 l', 'Italok', ARRAY[]::int[], 30, 'Bottle', 1100, NULL, 12),
('molnar.tanya@localmarket.test', 'Egész csirke', 'Szabad tartású, kb. 1,8 kg', 'Tojás és baromfi', ARRAY[]::int[], 12, 'Piece', 4500, NULL, 13),
('molnar.tanya@localmarket.test', 'Füstölt sonka', 'Szeletelve, vákuumcsomagolva', 'Hús és felvágott', ARRAY[]::int[], 10, 'Kilogram', 5200, NULL, 13),
('papp.fuszerkert@localmarket.test', 'Szárított oregánó', '20 g-os zacskó', 'Fűszer és tea', ARRAY[]::int[], 50, 'Pack', 800, NULL, 14),
('papp.fuszerkert@localmarket.test', 'Gyógytea keverék', 'Menta és citromfű, 50 g', 'Fűszer és tea', ARRAY[]::int[], 40, 'Pack', 1200, NULL, 14),
('szucs.edesseg@localmarket.test', 'Mézes puszedli', '20 db-os csomag', 'Édesség', ARRAY[1,3]::int[], 18, 'Pack', 2000, NULL, 15),
('szucs.edesseg@localmarket.test', 'Almás pite', 'Egész tepsi, házi', 'Édesség', ARRAY[1,3,7]::int[], 10, 'Piece', 3200, NULL, 15),
('horvath.kezmuves@localmarket.test', 'Levendulás szappan', 'Hidegen sajtolt, kézzel vágott', 'Kézműves termékek', ARRAY[]::int[], 40, 'Piece', 1400, 'demo-szappan.webp', 16),
('horvath.kezmuves@localmarket.test', 'Méhviasz gyertya', 'Kézzel öntött', 'Kézműves termékek', ARRAY[]::int[], 30, 'Piece', 2200, NULL, 16),
('gal.kerteszet@localmarket.test', 'Adventi koszorú', 'Friss fenyőből, 4 gyertyával', 'Palánta és virág', ARRAY[]::int[], 15, 'Piece', 6500, 'demo-koszoru.webp', 17),
('gal.kerteszet@localmarket.test', 'Fűszernövény cserépben', 'Bazsalikom vagy petrezselyem', 'Palánta és virág', ARRAY[]::int[], 25, 'Piece', 1200, NULL, 17),
('olah.gyumolcs@localmarket.test', 'Szilvalekvár', 'Házi, 300 g', 'Méz és lekvár', ARRAY[]::int[], 30, 'Jar', 1400, NULL, 18),
('olah.gyumolcs@localmarket.test', 'Dió', 'Héjas, idei termés', 'Gyümölcs', ARRAY[8]::int[], 25, 'Kilogram', 1600, NULL, 18),
('racz.zoldseg@localmarket.test', 'Fejes saláta', 'Fóliás, friss', 'Zöldség', ARRAY[]::int[], 40, 'Piece', 450, NULL, 19),
('racz.zoldseg@localmarket.test', 'Cékla', 'Sütni, salátába', 'Zöldség', ARRAY[]::int[], 30, 'Kilogram', 500, NULL, 19);
    FOR r IN SELECT dp.*, p.id AS producer_id, p.market, pu."Id" AS owner FROM demo_product dp
             JOIN demo_producer p ON p.email = dp.producer_email JOIN "Users" pu ON pu."Email" = dp.producer_email LOOP
        SELECT "Id" INTO v_id FROM "Products" WHERE "ProducerId" = r.producer_id AND "Name" = r.name AND NOT "IsArchived" ORDER BY "Id" LIMIT 1;
        IF v_id IS NULL THEN
            v_ts := ((v_today - 33) + time '07:00' + make_interval(mins => r.pidx * 6)) AT TIME ZONE v_tz;
            INSERT INTO "Products" ("CreatedAt", "Description", "ImageFileName", "IsArchived", "Name", "ProducerId", "Allergies")
            VALUES (v_ts, r.descr, r.image, false, r.name, r.producer_id, r.allergies) RETURNING "Id" INTO v_id;
            INSERT INTO demo_created VALUES ('product', r.producer_email || '|' || r.name);
            INSERT INTO demo_log VALUES (v_ts, r.owner, 'ProductCreated', 'Product', v_id, NULL,
                jsonb_build_object('Name', r.name, 'Description', r.descr, 'Categories', jsonb_build_array(r.category),
                    'Allergies', (SELECT coalesce(jsonb_agg(CASE a WHEN 1 THEN 'Gluten' WHEN 3 THEN 'Eggs' WHEN 4 THEN 'Fish' WHEN 7 THEN 'Milk'
                        WHEN 8 THEN 'Nuts' WHEN 10 THEN 'Mustard' WHEN 11 THEN 'Sesame' ELSE a::text END ORDER BY a), '[]'::jsonb) FROM unnest(r.allergies) a)));
        ELSIF r.image IS NOT NULL THEN
            UPDATE "Products" SET "ImageFileName" = r.image WHERE "Id" = v_id AND "ImageFileName" IS NULL;
        END IF;
        UPDATE demo_product SET id = v_id WHERE producer_email = r.producer_email AND name = r.name;
        INSERT INTO "ProductCategories" ("CategoryId", "ProductId")
        SELECT c."Id", v_id FROM "Categories" c WHERE c."Name" = r.category
          AND NOT EXISTS (SELECT 1 FROM "ProductCategories" pc WHERE pc."ProductId" = v_id AND pc."CategoryId" = c."Id");
        FOR s IN SELECT d.kind, d.day, d.day - (extract(isodow FROM d.day)::int - 1) AS week FROM demo_day d WHERE d.market = r.market LOOP
            IF NOT EXISTS (SELECT 1 FROM "ProductStocks" WHERE "ProductId" = v_id AND "WeekStartDate" = s.week) THEN
                INSERT INTO "ProductStocks" ("LastUpdated", "ProductId", "Quantity", "ReservedQuantity", "Unit", "UnitPrice", "WeekStartDate")
                VALUES (v_now, v_id, r.qty, 0, r.unit, r.price, s.week);
                IF s.kind = 'n' THEN
                    v_ts := least(((s.week - 2) + time '18:00' + make_interval(mins => r.pidx * 3)) AT TIME ZONE v_tz, v_now - interval '30 minutes');
                    INSERT INTO demo_log VALUES (v_ts, r.owner, 'WeeklyStockCreated', 'Product', v_id, NULL,
                        jsonb_build_object('Week', to_char(s.week, 'YYYY-MM-DD'), 'Quantity', r.qty, 'Unit', r.unit, 'UnitPrice', r.price));
                END IF;
            END IF;
        END LOOP;
    END LOOP;

    -- ---- átvételi idősávok: a jóváhagyott demó árusoknak piacnaponként 8–10 és 10–12 ----
    INSERT INTO "PickupSlots" ("BookedCount", "Capacity", "Date", "EndTime", "ProducerId", "StartTime")
    SELECT 0, 10, d.day, t.e, p.id, t.s
    FROM demo_producer p JOIN "Producers" x ON x."Id" = p.id AND x."Status" = 'Approved'
    JOIN demo_day d ON d.market = p.market
    CROSS JOIN (VALUES (time '08:00', time '10:00'), (time '10:00', time '12:00')) AS t(s, e)
    WHERE NOT EXISTS (SELECT 1 FROM "PickupSlots" ps WHERE ps."ProducerId" = p.id AND ps."Date" = d.day AND ps."StartTime" = t.s AND ps."EndTime" = t.e);

    -- ---- rendelések: végső állapot, tételek, fizetés és a teljes állapottörténet a naplóban ----
    CREATE TEMP TABLE demo_order (key int, customer text, producer text, day_kind text, slot int, status text, method text, pay text, note text, reason text) ON COMMIT DROP;
    INSERT INTO demo_order VALUES
(1, 'vevo@localmarket.test', 'kovacs.gazdasag@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(2, 'vevo@localmarket.test', 'toth.meheszet@localmarket.test', 'p2', 1, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(3, 'vevo@localmarket.test', 'szabo.pekseg@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', 'A pogácsa nem volt friss, kemény volt. | Döntés: Az árus elismerte, a pogácsát átvettnek tekintjük, a következő vásárláskor kompenzál.', NULL),
(4, 'vevo@localmarket.test', 'horvath.gyumolcsos@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(5, 'vevo@localmarket.test', 'lakatos.savanyusag@localmarket.test', 'p1', 1, 'Disputed', 'BankTransfer', 'Completed', 'Az egyik üveg teteje nem zárt rendesen, megromlott a tartalma.', NULL),
(6, 'vevo@localmarket.test', 'balogh.gomba@localmarket.test', 'p1', 1, 'NotPickedUp', 'Cash', 'Pending', NULL, NULL),
(7, 'vevo@localmarket.test', 'farkas.tanya@localmarket.test', 'p1', 0, 'Expired', 'Card', 'Cancelled', NULL, NULL),
(8, 'vevo@localmarket.test', 'kovacs.gazdasag@localmarket.test', 'n', 0, 'Pending', 'Card', 'Pending', NULL, NULL),
(9, 'vevo@localmarket.test', 'szabo.pekseg@localmarket.test', 'n', 0, 'Accepted', 'Cash', 'Pending', NULL, NULL),
(10, 'vevo@localmarket.test', 'nagy.sajt@localmarket.test', 'n', 1, 'PartiallyFulfilled', 'BankTransfer', 'Pending', NULL, NULL),
(11, 'vevo@localmarket.test', 'toth.meheszet@localmarket.test', 'n', 0, 'Ready', 'Card', 'Pending', NULL, NULL),
(12, 'vevo@localmarket.test', 'horvath.gyumolcsos@localmarket.test', 'n', 1, 'Cancelled', 'Cash', 'Cancelled', NULL, NULL),
(13, 'vevo@localmarket.test', 'balogh.gomba@localmarket.test', 'n', 0, 'Cancelled', 'Card', 'Cancelled', NULL, 'A hideg miatt idén elmarad a heti szedés, elnézést kérek.'),
(14, 'vevo@localmarket.test', 'farkas.tanya@localmarket.test', 'n', 1, 'Rejected', 'Cash', 'Cancelled', NULL, 'A kolbász erre a hétre elfogyott.'),
(15, 'varga.anna@localmarket.test', 'kiss.kecske@localmarket.test', 'p1', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(16, 'varga.anna@localmarket.test', 'fekete.halasto@localmarket.test', 'p1', 0, 'Disputed', 'Cash', 'Completed', 'A hal nem volt tisztítva, pedig úgy rendeltem.', NULL),
(17, 'varga.anna@localmarket.test', 'pal.biokert@localmarket.test', 'n', 0, 'Pending', 'Cash', 'Pending', NULL, NULL),
(18, 'varga.anna@localmarket.test', 'varga.pekmuhely@localmarket.test', 'n', 1, 'Accepted', 'BankTransfer', 'Pending', NULL, NULL),
(19, 'varga.anna@localmarket.test', 'simon.szolo@localmarket.test', 'n', 0, 'PartiallyFulfilled', 'Cash', 'Pending', NULL, NULL),
(20, 'szucs.bence@localmarket.test', 'kovacs.gazdasag@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(21, 'molnar.kristof@localmarket.test', 'kovacs.gazdasag@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(22, 'molnar.kristof@localmarket.test', 'kovacs.gazdasag@localmarket.test', 'p2', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(23, 'tamas.zsofia@localmarket.test', 'kovacs.gazdasag@localmarket.test', 'p1', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(24, 'szucs.bence@localmarket.test', 'kovacs.gazdasag@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(25, 'varga.anna@localmarket.test', 'kovacs.gazdasag@localmarket.test', 'n', 1, 'Accepted', 'BankTransfer', 'Pending', NULL, NULL),
(26, 'molnar.kristof@localmarket.test', 'kovacs.gazdasag@localmarket.test', 'n', 1, 'Pending', 'Card', 'Pending', NULL, NULL),
(27, 'kelemen.dora@localmarket.test', 'szabo.pekseg@localmarket.test', 'p2', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(28, 'fodor.lilla@localmarket.test', 'szabo.pekseg@localmarket.test', 'p2', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(29, 'kelemen.dora@localmarket.test', 'szabo.pekseg@localmarket.test', 'p2', 1, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(30, 'kelemen.dora@localmarket.test', 'szabo.pekseg@localmarket.test', 'p1', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(31, 'biro.gergely@localmarket.test', 'szabo.pekseg@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(32, 'kelemen.dora@localmarket.test', 'szabo.pekseg@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(33, 'varga.anna@localmarket.test', 'szabo.pekseg@localmarket.test', 'n', 1, 'Pending', 'Cash', 'Pending', NULL, NULL),
(34, 'fodor.lilla@localmarket.test', 'szabo.pekseg@localmarket.test', 'n', 0, 'Pending', 'Cash', 'Pending', NULL, NULL),
(35, 'fodor.lilla@localmarket.test', 'nagy.sajt@localmarket.test', 'p2', 1, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(36, 'fodor.lilla@localmarket.test', 'nagy.sajt@localmarket.test', 'p2', 0, 'Rejected', 'BankTransfer', 'Cancelled', NULL, 'Erre a napra elfogyott a készlet.'),
(37, 'szucs.bence@localmarket.test', 'nagy.sajt@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(38, 'varga.anna@localmarket.test', 'nagy.sajt@localmarket.test', 'p2', 1, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(39, 'szucs.bence@localmarket.test', 'nagy.sajt@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(40, 'varga.anna@localmarket.test', 'nagy.sajt@localmarket.test', 'p1', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(41, 'molnar.kristof@localmarket.test', 'nagy.sajt@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(42, 'kelemen.dora@localmarket.test', 'nagy.sajt@localmarket.test', 'p1', 0, 'Rejected', 'Card', 'Cancelled', NULL, 'Erre a napra elfogyott a készlet.'),
(43, 'szucs.bence@localmarket.test', 'toth.meheszet@localmarket.test', 'p2', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(44, 'molnar.kristof@localmarket.test', 'toth.meheszet@localmarket.test', 'p2', 1, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(45, 'tamas.zsofia@localmarket.test', 'toth.meheszet@localmarket.test', 'p2', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(46, 'szucs.bence@localmarket.test', 'toth.meheszet@localmarket.test', 'p1', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(47, 'varga.anna@localmarket.test', 'toth.meheszet@localmarket.test', 'p1', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(48, 'molnar.kristof@localmarket.test', 'toth.meheszet@localmarket.test', 'n', 1, 'Pending', 'Cash', 'Pending', NULL, NULL),
(49, 'kelemen.dora@localmarket.test', 'toth.meheszet@localmarket.test', 'n', 0, 'Pending', 'Cash', 'Pending', NULL, NULL),
(50, 'szucs.bence@localmarket.test', 'farkas.tanya@localmarket.test', 'p2', 0, 'Rejected', 'Cash', 'Cancelled', NULL, 'Erre a napra elfogyott a készlet.'),
(51, 'molnar.kristof@localmarket.test', 'farkas.tanya@localmarket.test', 'p2', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(52, 'kelemen.dora@localmarket.test', 'farkas.tanya@localmarket.test', 'p1', 0, 'Rejected', 'Cash', 'Cancelled', NULL, 'Erre a napra elfogyott a készlet.'),
(53, 'szucs.bence@localmarket.test', 'farkas.tanya@localmarket.test', 'p1', 1, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(54, 'varga.anna@localmarket.test', 'farkas.tanya@localmarket.test', 'p1', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(55, 'kelemen.dora@localmarket.test', 'farkas.tanya@localmarket.test', 'n', 1, 'Pending', 'Cash', 'Pending', NULL, NULL),
(56, 'varga.anna@localmarket.test', 'horvath.gyumolcsos@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(57, 'fodor.lilla@localmarket.test', 'horvath.gyumolcsos@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(58, 'fodor.lilla@localmarket.test', 'horvath.gyumolcsos@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(59, 'tamas.zsofia@localmarket.test', 'horvath.gyumolcsos@localmarket.test', 'p1', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(60, 'biro.gergely@localmarket.test', 'horvath.gyumolcsos@localmarket.test', 'p1', 1, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(61, 'varga.anna@localmarket.test', 'balogh.gomba@localmarket.test', 'p2', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(62, 'varga.anna@localmarket.test', 'balogh.gomba@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(63, 'biro.gergely@localmarket.test', 'balogh.gomba@localmarket.test', 'p2', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(64, 'molnar.kristof@localmarket.test', 'balogh.gomba@localmarket.test', 'p2', 1, 'Expired', 'Cash', 'Cancelled', NULL, NULL),
(65, 'kelemen.dora@localmarket.test', 'balogh.gomba@localmarket.test', 'p2', 1, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(66, 'biro.gergely@localmarket.test', 'balogh.gomba@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(67, 'molnar.kristof@localmarket.test', 'balogh.gomba@localmarket.test', 'p1', 1, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(68, 'kelemen.dora@localmarket.test', 'balogh.gomba@localmarket.test', 'p1', 1, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(69, 'varga.anna@localmarket.test', 'balogh.gomba@localmarket.test', 'p1', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(70, 'szucs.bence@localmarket.test', 'balogh.gomba@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(71, 'tamas.zsofia@localmarket.test', 'lakatos.savanyusag@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(72, 'szucs.bence@localmarket.test', 'lakatos.savanyusag@localmarket.test', 'p2', 1, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(73, 'varga.anna@localmarket.test', 'lakatos.savanyusag@localmarket.test', 'p2', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(74, 'fodor.lilla@localmarket.test', 'lakatos.savanyusag@localmarket.test', 'p1', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(75, 'kelemen.dora@localmarket.test', 'lakatos.savanyusag@localmarket.test', 'p1', 1, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(76, 'fodor.lilla@localmarket.test', 'lakatos.savanyusag@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(77, 'biro.gergely@localmarket.test', 'lakatos.savanyusag@localmarket.test', 'p1', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(78, 'kelemen.dora@localmarket.test', 'pal.biokert@localmarket.test', 'p2', 1, 'NotPickedUp', 'Cash', 'Pending', NULL, NULL),
(79, 'varga.anna@localmarket.test', 'pal.biokert@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(80, 'kelemen.dora@localmarket.test', 'pal.biokert@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(81, 'biro.gergely@localmarket.test', 'pal.biokert@localmarket.test', 'p1', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(82, 'molnar.kristof@localmarket.test', 'pal.biokert@localmarket.test', 'n', 1, 'Accepted', 'Cash', 'Pending', NULL, NULL),
(83, 'molnar.kristof@localmarket.test', 'pal.biokert@localmarket.test', 'n', 1, 'Pending', 'Cash', 'Pending', NULL, NULL),
(84, 'molnar.kristof@localmarket.test', 'varga.pekmuhely@localmarket.test', 'p2', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(85, 'kelemen.dora@localmarket.test', 'varga.pekmuhely@localmarket.test', 'p2', 1, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(86, 'tamas.zsofia@localmarket.test', 'varga.pekmuhely@localmarket.test', 'p1', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(87, 'kelemen.dora@localmarket.test', 'varga.pekmuhely@localmarket.test', 'p1', 1, 'Expired', 'Cash', 'Cancelled', NULL, NULL),
(88, 'molnar.kristof@localmarket.test', 'kiss.kecske@localmarket.test', 'p2', 0, 'Rejected', 'Cash', 'Cancelled', NULL, 'Erre a napra elfogyott a készlet.'),
(89, 'fodor.lilla@localmarket.test', 'kiss.kecske@localmarket.test', 'p2', 0, 'NotPickedUp', 'BankTransfer', 'Pending', NULL, NULL),
(90, 'fodor.lilla@localmarket.test', 'kiss.kecske@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(91, 'kelemen.dora@localmarket.test', 'kiss.kecske@localmarket.test', 'p2', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(92, 'molnar.kristof@localmarket.test', 'kiss.kecske@localmarket.test', 'p1', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(93, 'kelemen.dora@localmarket.test', 'kiss.kecske@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(94, 'tamas.zsofia@localmarket.test', 'kiss.kecske@localmarket.test', 'p1', 1, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(95, 'varga.anna@localmarket.test', 'kiss.kecske@localmarket.test', 'p1', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(96, 'tamas.zsofia@localmarket.test', 'kiss.kecske@localmarket.test', 'n', 1, 'Pending', 'Card', 'Pending', NULL, NULL),
(97, 'molnar.kristof@localmarket.test', 'kiss.kecske@localmarket.test', 'n', 0, 'Pending', 'Cash', 'Pending', NULL, NULL),
(98, 'varga.anna@localmarket.test', 'fekete.halasto@localmarket.test', 'p2', 0, 'NotPickedUp', 'Card', 'Pending', NULL, NULL),
(99, 'kelemen.dora@localmarket.test', 'fekete.halasto@localmarket.test', 'p2', 0, 'Rejected', 'Cash', 'Cancelled', NULL, 'Erre a napra elfogyott a készlet.'),
(100, 'kelemen.dora@localmarket.test', 'fekete.halasto@localmarket.test', 'p2', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(101, 'fodor.lilla@localmarket.test', 'fekete.halasto@localmarket.test', 'p1', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(102, 'tamas.zsofia@localmarket.test', 'fekete.halasto@localmarket.test', 'p1', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(103, 'szucs.bence@localmarket.test', 'fekete.halasto@localmarket.test', 'n', 1, 'Accepted', 'Cash', 'Pending', NULL, NULL),
(104, 'kelemen.dora@localmarket.test', 'fekete.halasto@localmarket.test', 'n', 0, 'Pending', 'BankTransfer', 'Pending', NULL, NULL),
(105, 'biro.gergely@localmarket.test', 'simon.szolo@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(106, 'molnar.kristof@localmarket.test', 'simon.szolo@localmarket.test', 'p2', 0, 'Expired', 'BankTransfer', 'Cancelled', NULL, NULL),
(107, 'biro.gergely@localmarket.test', 'simon.szolo@localmarket.test', 'p2', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(108, 'molnar.kristof@localmarket.test', 'simon.szolo@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(109, 'tamas.zsofia@localmarket.test', 'simon.szolo@localmarket.test', 'p2', 1, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(110, 'fodor.lilla@localmarket.test', 'simon.szolo@localmarket.test', 'p1', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(111, 'fodor.lilla@localmarket.test', 'simon.szolo@localmarket.test', 'p1', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(112, 'molnar.kristof@localmarket.test', 'simon.szolo@localmarket.test', 'p1', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(113, 'molnar.kristof@localmarket.test', 'simon.szolo@localmarket.test', 'p1', 1, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(114, 'kelemen.dora@localmarket.test', 'simon.szolo@localmarket.test', 'n', 0, 'Pending', 'BankTransfer', 'Pending', NULL, NULL),
(115, 'fodor.lilla@localmarket.test', 'simon.szolo@localmarket.test', 'n', 0, 'Accepted', 'Card', 'Pending', NULL, NULL),
(116, 'tamas.zsofia@localmarket.test', 'molnar.tanya@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(117, 'varga.anna@localmarket.test', 'molnar.tanya@localmarket.test', 'p2', 1, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(118, 'molnar.kristof@localmarket.test', 'molnar.tanya@localmarket.test', 'p1', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(119, 'fodor.lilla@localmarket.test', 'molnar.tanya@localmarket.test', 'p1', 1, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(120, 'biro.gergely@localmarket.test', 'molnar.tanya@localmarket.test', 'p1', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(121, 'kelemen.dora@localmarket.test', 'molnar.tanya@localmarket.test', 'p1', 1, 'NotPickedUp', 'Card', 'Pending', NULL, NULL),
(122, 'fodor.lilla@localmarket.test', 'molnar.tanya@localmarket.test', 'n', 1, 'Pending', 'Cash', 'Pending', NULL, NULL),
(123, 'tamas.zsofia@localmarket.test', 'papp.fuszerkert@localmarket.test', 'p2', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(124, 'szucs.bence@localmarket.test', 'papp.fuszerkert@localmarket.test', 'p2', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(125, 'kelemen.dora@localmarket.test', 'papp.fuszerkert@localmarket.test', 'p2', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(126, 'tamas.zsofia@localmarket.test', 'papp.fuszerkert@localmarket.test', 'p2', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(127, 'varga.anna@localmarket.test', 'papp.fuszerkert@localmarket.test', 'p2', 0, 'Rejected', 'BankTransfer', 'Cancelled', NULL, 'Erre a napra elfogyott a készlet.'),
(128, 'varga.anna@localmarket.test', 'papp.fuszerkert@localmarket.test', 'p1', 1, 'Expired', 'Cash', 'Cancelled', NULL, NULL),
(129, 'szucs.bence@localmarket.test', 'papp.fuszerkert@localmarket.test', 'p1', 1, 'Expired', 'BankTransfer', 'Cancelled', NULL, NULL),
(130, 'szucs.bence@localmarket.test', 'papp.fuszerkert@localmarket.test', 'p1', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(131, 'fodor.lilla@localmarket.test', 'papp.fuszerkert@localmarket.test', 'p1', 0, 'NotPickedUp', 'BankTransfer', 'Pending', NULL, NULL),
(132, 'biro.gergely@localmarket.test', 'papp.fuszerkert@localmarket.test', 'p1', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(133, 'szucs.bence@localmarket.test', 'szucs.edesseg@localmarket.test', 'p2', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(134, 'biro.gergely@localmarket.test', 'szucs.edesseg@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(135, 'kelemen.dora@localmarket.test', 'szucs.edesseg@localmarket.test', 'p2', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(136, 'tamas.zsofia@localmarket.test', 'szucs.edesseg@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(137, 'molnar.kristof@localmarket.test', 'szucs.edesseg@localmarket.test', 'p1', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(138, 'varga.anna@localmarket.test', 'szucs.edesseg@localmarket.test', 'p1', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(139, 'kelemen.dora@localmarket.test', 'horvath.kezmuves@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(140, 'molnar.kristof@localmarket.test', 'horvath.kezmuves@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(141, 'kelemen.dora@localmarket.test', 'horvath.kezmuves@localmarket.test', 'p1', 0, 'Expired', 'Cash', 'Cancelled', NULL, NULL),
(142, 'szucs.bence@localmarket.test', 'horvath.kezmuves@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(143, 'szucs.bence@localmarket.test', 'horvath.kezmuves@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(144, 'molnar.kristof@localmarket.test', 'horvath.kezmuves@localmarket.test', 'n', 0, 'Pending', 'Cash', 'Pending', NULL, NULL),
(145, 'biro.gergely@localmarket.test', 'gal.kerteszet@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(146, 'varga.anna@localmarket.test', 'gal.kerteszet@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(147, 'biro.gergely@localmarket.test', 'gal.kerteszet@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(148, 'varga.anna@localmarket.test', 'gal.kerteszet@localmarket.test', 'p1', 0, 'NotPickedUp', 'BankTransfer', 'Pending', NULL, NULL),
(149, 'tamas.zsofia@localmarket.test', 'gal.kerteszet@localmarket.test', 'p1', 0, 'NotPickedUp', 'Cash', 'Pending', NULL, NULL),
(150, 'tamas.zsofia@localmarket.test', 'gal.kerteszet@localmarket.test', 'p1', 1, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(151, 'tamas.zsofia@localmarket.test', 'gal.kerteszet@localmarket.test', 'p1', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(152, 'kelemen.dora@localmarket.test', 'gal.kerteszet@localmarket.test', 'n', 0, 'Accepted', 'BankTransfer', 'Pending', NULL, NULL),
(153, 'fodor.lilla@localmarket.test', 'olah.gyumolcs@localmarket.test', 'p2', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(154, 'varga.anna@localmarket.test', 'olah.gyumolcs@localmarket.test', 'p2', 1, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(155, 'molnar.kristof@localmarket.test', 'olah.gyumolcs@localmarket.test', 'p2', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(156, 'fodor.lilla@localmarket.test', 'olah.gyumolcs@localmarket.test', 'p2', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(157, 'varga.anna@localmarket.test', 'olah.gyumolcs@localmarket.test', 'p2', 0, 'NotPickedUp', 'BankTransfer', 'Pending', NULL, NULL),
(158, 'kelemen.dora@localmarket.test', 'olah.gyumolcs@localmarket.test', 'p1', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(159, 'kelemen.dora@localmarket.test', 'olah.gyumolcs@localmarket.test', 'p1', 0, 'Expired', 'Cash', 'Cancelled', NULL, NULL),
(160, 'fodor.lilla@localmarket.test', 'olah.gyumolcs@localmarket.test', 'p1', 1, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(161, 'molnar.kristof@localmarket.test', 'olah.gyumolcs@localmarket.test', 'p1', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(162, 'szucs.bence@localmarket.test', 'olah.gyumolcs@localmarket.test', 'p1', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(163, 'fodor.lilla@localmarket.test', 'olah.gyumolcs@localmarket.test', 'n', 0, 'Accepted', 'BankTransfer', 'Pending', NULL, NULL),
(164, 'fodor.lilla@localmarket.test', 'olah.gyumolcs@localmarket.test', 'n', 1, 'Pending', 'Card', 'Pending', NULL, NULL),
(165, 'biro.gergely@localmarket.test', 'racz.zoldseg@localmarket.test', 'p2', 0, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(166, 'varga.anna@localmarket.test', 'racz.zoldseg@localmarket.test', 'p2', 1, 'NotPickedUp', 'Cash', 'Pending', NULL, NULL),
(167, 'molnar.kristof@localmarket.test', 'racz.zoldseg@localmarket.test', 'p2', 0, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(168, 'biro.gergely@localmarket.test', 'racz.zoldseg@localmarket.test', 'p2', 1, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(169, 'molnar.kristof@localmarket.test', 'racz.zoldseg@localmarket.test', 'p1', 1, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(170, 'kelemen.dora@localmarket.test', 'racz.zoldseg@localmarket.test', 'p1', 1, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(171, 'tamas.zsofia@localmarket.test', 'racz.zoldseg@localmarket.test', 'p1', 0, 'PickedUp', 'Card', 'Completed', NULL, NULL),
(172, 'szucs.bence@localmarket.test', 'racz.zoldseg@localmarket.test', 'p1', 1, 'PickedUp', 'BankTransfer', 'Completed', NULL, NULL),
(173, 'fodor.lilla@localmarket.test', 'racz.zoldseg@localmarket.test', 'p1', 1, 'PickedUp', 'Cash', 'Completed', NULL, NULL),
(174, 'szucs.bence@localmarket.test', 'racz.zoldseg@localmarket.test', 'n', 0, 'Pending', 'Cash', 'Pending', NULL, NULL),
(175, 'fodor.lilla@localmarket.test', 'racz.zoldseg@localmarket.test', 'n', 1, 'Accepted', 'BankTransfer', 'Pending', NULL, NULL);
    CREATE TEMP TABLE demo_item (key int, product text, qty numeric, fulfilled numeric, status text) ON COMMIT DROP;
    INSERT INTO demo_item VALUES
(1, 'Burgonya', 5, 5, 'Fulfilled'),
(1, 'Sütőtök', 2.5, 2.5, 'Fulfilled'),
(2, 'Akácméz', 2, 2, 'Fulfilled'),
(3, 'Sajtos pogácsa', 1, 1, 'Fulfilled'),
(3, 'Kovászos kenyér', 1, 1, 'Fulfilled'),
(4, 'Alma', 3, 3, 'Fulfilled'),
(4, 'Körte', 1.5, 1.5, 'Fulfilled'),
(5, 'Csemegeuborka', 2, 2, 'Fulfilled'),
(5, 'Savanyú káposzta', 1, 1, 'Fulfilled'),
(6, 'Csiperkegomba', 1, 1, 'Fulfilled'),
(7, 'Házi kolbász', 1, 1, 'Pending'),
(8, 'Paradicsom', 2, 2, 'Pending'),
(8, 'Sütőtök', 3, 3, 'Pending'),
(9, 'Kovászos kenyér', 1, 1, 'Fulfilled'),
(9, 'Sajtos pogácsa', 2, 2, 'Fulfilled'),
(10, 'Trappista sajt', 2, 1, 'PartiallyFulfilled'),
(10, 'Natúr joghurt', 3, 3, 'Fulfilled'),
(11, 'Akácméz', 1, 1, 'Fulfilled'),
(11, 'Meggylekvár', 2, 2, 'Fulfilled'),
(12, 'Alma', 4, 4, 'Pending'),
(13, 'Csiperkegomba', 2, 2, 'Fulfilled'),
(14, 'Házi kolbász', 2, 2, 'Pending'),
(15, 'Kecskesajt', 1, 1, 'Fulfilled'),
(15, 'Kefir', 2, 2, 'Fulfilled'),
(16, 'Pisztráng', 1.5, 1.5, 'Fulfilled'),
(17, 'Sárgarépa', 2, 2, 'Pending'),
(17, 'Téli kelkáposzta', 1, 1, 'Pending'),
(18, 'Teljes kiőrlésű kenyér', 1, 1, 'Fulfilled'),
(18, 'Vajas kifli', 2, 2, 'Fulfilled'),
(19, 'Almalé', 4, 3, 'PartiallyFulfilled'),
(19, 'Bodzaszörp', 2, 2, 'Fulfilled'),
(20, 'Burgonya', 3.0, 3.0, 'Fulfilled'),
(21, 'Sütőtök', 1.5, 1.5, 'Fulfilled'),
(21, 'Paradicsom', 2.5, 2.5, 'Fulfilled'),
(22, 'Burgonya', 3.0, 3.0, 'Fulfilled'),
(23, 'Burgonya', 2.0, 2.0, 'Fulfilled'),
(23, 'Paradicsom', 2.0, 2.0, 'Fulfilled'),
(24, 'Sütőtök', 2.5, 2.5, 'Fulfilled'),
(24, 'Paradicsom', 2.5, 2.5, 'Fulfilled'),
(25, 'Burgonya', 2.0, 2.0, 'Fulfilled'),
(25, 'Paradicsom', 1.5, 1.5, 'Fulfilled'),
(26, 'Sütőtök', 0.5, 0.5, 'Pending'),
(26, 'Paradicsom', 1.5, 1.5, 'Pending'),
(27, 'Kovászos kenyér', 2, 2, 'Fulfilled'),
(27, 'Sajtos pogácsa', 1, 1, 'Fulfilled'),
(28, 'Sajtos pogácsa', 3, 3, 'Fulfilled'),
(29, 'Kovászos kenyér', 3, 3, 'Fulfilled'),
(29, 'Sajtos pogácsa', 1, 1, 'Fulfilled'),
(30, 'Sajtos pogácsa', 3, 3, 'Fulfilled'),
(30, 'Kovászos kenyér', 1, 1, 'Fulfilled'),
(31, 'Sajtos pogácsa', 3, 3, 'Fulfilled'),
(31, 'Kovászos kenyér', 3, 3, 'Fulfilled'),
(32, 'Kovászos kenyér', 3, 3, 'Fulfilled'),
(33, 'Kovászos kenyér', 3, 3, 'Pending'),
(34, 'Kovászos kenyér', 1, 1, 'Pending'),
(35, 'Trappista sajt', 2.5, 2.5, 'Fulfilled'),
(35, 'Natúr joghurt', 1, 1, 'Fulfilled'),
(36, 'Trappista sajt', 1.5, 1.5, 'Pending'),
(36, 'Natúr joghurt', 2, 2, 'Pending'),
(37, 'Natúr joghurt', 2, 2, 'Fulfilled'),
(38, 'Natúr joghurt', 2, 2, 'Fulfilled'),
(38, 'Trappista sajt', 1.0, 1.0, 'Fulfilled'),
(39, 'Natúr joghurt', 1, 1, 'Fulfilled'),
(39, 'Trappista sajt', 2.5, 2.5, 'Fulfilled'),
(40, 'Trappista sajt', 1.0, 1.0, 'Fulfilled'),
(40, 'Natúr joghurt', 3, 3, 'Fulfilled'),
(41, 'Natúr joghurt', 1, 1, 'Fulfilled'),
(42, 'Natúr joghurt', 3, 3, 'Pending'),
(43, 'Meggylekvár', 1, 1, 'Fulfilled'),
(43, 'Akácméz', 1, 1, 'Fulfilled'),
(44, 'Akácméz', 2, 2, 'Fulfilled'),
(45, 'Meggylekvár', 1, 1, 'Fulfilled'),
(46, 'Meggylekvár', 1, 1, 'Fulfilled'),
(47, 'Meggylekvár', 3, 3, 'Fulfilled'),
(47, 'Akácméz', 2, 2, 'Fulfilled'),
(48, 'Meggylekvár', 2, 2, 'Pending'),
(49, 'Meggylekvár', 2, 2, 'Pending'),
(49, 'Akácméz', 3, 3, 'Pending'),
(50, 'Szabad tartású tojás', 3, 3, 'Pending'),
(50, 'Házi kolbász', 2.5, 2.5, 'Pending'),
(51, 'Házi kolbász', 1.5, 1.5, 'Fulfilled'),
(52, 'Szabad tartású tojás', 3, 3, 'Pending'),
(53, 'Házi kolbász', 1.0, 1.0, 'Fulfilled'),
(54, 'Szabad tartású tojás', 1, 1, 'Fulfilled'),
(54, 'Házi kolbász', 1.0, 1.0, 'Fulfilled'),
(55, 'Házi kolbász', 1.5, 1.5, 'Pending'),
(55, 'Szabad tartású tojás', 2, 2, 'Pending'),
(56, 'Körte', 1.0, 1.0, 'Fulfilled'),
(57, 'Körte', 3.0, 3.0, 'Fulfilled'),
(58, 'Körte', 1.0, 1.0, 'Fulfilled'),
(58, 'Alma', 3.0, 3.0, 'Fulfilled'),
(59, 'Körte', 3.0, 3.0, 'Fulfilled'),
(60, 'Alma', 1.0, 1.0, 'Fulfilled'),
(60, 'Körte', 0.5, 0.5, 'Fulfilled'),
(61, 'Csiperkegomba', 2.5, 2.5, 'Fulfilled'),
(62, 'Csiperkegomba', 2.5, 2.5, 'Fulfilled'),
(63, 'Csiperkegomba', 2.0, 2.0, 'Fulfilled'),
(64, 'Csiperkegomba', 2.5, 2.5, 'Pending'),
(65, 'Csiperkegomba', 2.0, 2.0, 'Fulfilled'),
(66, 'Csiperkegomba', 0.5, 0.5, 'Fulfilled'),
(67, 'Csiperkegomba', 2.0, 2.0, 'Fulfilled'),
(68, 'Csiperkegomba', 0.5, 0.5, 'Fulfilled'),
(69, 'Csiperkegomba', 3.0, 3.0, 'Fulfilled'),
(70, 'Csiperkegomba', 2.5, 2.5, 'Fulfilled'),
(71, 'Savanyú káposzta', 3.0, 3.0, 'Fulfilled'),
(71, 'Csemegeuborka', 1, 1, 'Fulfilled'),
(72, 'Savanyú káposzta', 2.0, 2.0, 'Fulfilled'),
(72, 'Csemegeuborka', 1, 1, 'Fulfilled'),
(73, 'Savanyú káposzta', 1.0, 1.0, 'Fulfilled'),
(73, 'Csemegeuborka', 1, 1, 'Fulfilled'),
(74, 'Savanyú káposzta', 1.5, 1.5, 'Fulfilled'),
(75, 'Savanyú káposzta', 2.0, 2.0, 'Fulfilled'),
(76, 'Csemegeuborka', 2, 2, 'Fulfilled'),
(77, 'Savanyú káposzta', 1.5, 1.5, 'Fulfilled'),
(77, 'Csemegeuborka', 2, 2, 'Fulfilled'),
(78, 'Sárgarépa', 2.0, 2.0, 'Fulfilled'),
(78, 'Téli kelkáposzta', 1.0, 1.0, 'Fulfilled'),
(79, 'Téli kelkáposzta', 1.0, 1.0, 'Fulfilled'),
(80, 'Sárgarépa', 3.0, 3.0, 'Fulfilled'),
(81, 'Téli kelkáposzta', 0.5, 0.5, 'Fulfilled'),
(82, 'Téli kelkáposzta', 0.5, 0.5, 'Fulfilled'),
(83, 'Sárgarépa', 0.5, 0.5, 'Pending'),
(83, 'Téli kelkáposzta', 2.0, 2.0, 'Pending'),
(84, 'Vajas kifli', 2, 2, 'Fulfilled'),
(84, 'Teljes kiőrlésű kenyér', 1, 1, 'Fulfilled'),
(85, 'Teljes kiőrlésű kenyér', 1, 1, 'Fulfilled'),
(86, 'Vajas kifli', 1, 1, 'Fulfilled'),
(87, 'Vajas kifli', 2, 2, 'Pending'),
(88, 'Kefir', 1, 1, 'Pending'),
(88, 'Kecskesajt', 0.5, 0.5, 'Pending'),
(89, 'Kecskesajt', 3.0, 3.0, 'Fulfilled'),
(89, 'Kefir', 3, 3, 'Fulfilled'),
(90, 'Kefir', 1, 1, 'Fulfilled'),
(90, 'Kecskesajt', 0.5, 0.5, 'Fulfilled'),
(91, 'Kefir', 3, 3, 'Fulfilled'),
(92, 'Kefir', 1, 1, 'Fulfilled'),
(92, 'Kecskesajt', 0.5, 0.5, 'Fulfilled'),
(93, 'Kefir', 3, 3, 'Fulfilled'),
(94, 'Kefir', 2, 2, 'Fulfilled'),
(94, 'Kecskesajt', 0.5, 0.5, 'Fulfilled'),
(95, 'Kecskesajt', 2.0, 2.0, 'Fulfilled'),
(95, 'Kefir', 3, 3, 'Fulfilled'),
(96, 'Kecskesajt', 2.5, 2.5, 'Pending'),
(96, 'Kefir', 3, 3, 'Pending'),
(97, 'Kefir', 2, 2, 'Pending'),
(97, 'Kecskesajt', 1.5, 1.5, 'Pending'),
(98, 'Pisztráng', 1.0, 1.0, 'Fulfilled'),
(99, 'Pisztráng', 2.0, 2.0, 'Pending'),
(100, 'Pisztráng', 1.5, 1.5, 'Fulfilled'),
(101, 'Pisztráng', 1.5, 1.5, 'Fulfilled'),
(102, 'Pisztráng', 2.0, 2.0, 'Fulfilled'),
(103, 'Pisztráng', 1.5, 1.5, 'Fulfilled'),
(104, 'Pisztráng', 2.5, 2.5, 'Pending'),
(105, 'Almalé', 2, 2, 'Fulfilled'),
(105, 'Bodzaszörp', 2, 2, 'Fulfilled'),
(106, 'Almalé', 3, 3, 'Pending'),
(107, 'Bodzaszörp', 3, 3, 'Fulfilled'),
(108, 'Almalé', 3, 3, 'Fulfilled'),
(109, 'Almalé', 3, 3, 'Fulfilled'),
(110, 'Almalé', 3, 3, 'Fulfilled'),
(110, 'Bodzaszörp', 3, 3, 'Fulfilled'),
(111, 'Bodzaszörp', 3, 3, 'Fulfilled'),
(112, 'Almalé', 1, 1, 'Fulfilled'),
(112, 'Bodzaszörp', 2, 2, 'Fulfilled'),
(113, 'Bodzaszörp', 1, 1, 'Fulfilled'),
(113, 'Almalé', 2, 2, 'Fulfilled'),
(114, 'Bodzaszörp', 1, 1, 'Pending'),
(115, 'Almalé', 2, 2, 'Fulfilled'),
(116, 'Egész csirke', 3, 3, 'Fulfilled'),
(116, 'Füstölt sonka', 2.0, 2.0, 'Fulfilled'),
(117, 'Füstölt sonka', 3.0, 3.0, 'Fulfilled'),
(118, 'Egész csirke', 1, 1, 'Fulfilled'),
(119, 'Füstölt sonka', 1.5, 1.5, 'Fulfilled'),
(119, 'Egész csirke', 1, 1, 'Fulfilled'),
(120, 'Egész csirke', 3, 3, 'Fulfilled'),
(121, 'Egész csirke', 1, 1, 'Fulfilled'),
(121, 'Füstölt sonka', 2.5, 2.5, 'Fulfilled'),
(122, 'Egész csirke', 2, 2, 'Pending'),
(123, 'Gyógytea keverék', 2, 2, 'Fulfilled'),
(123, 'Szárított oregánó', 2, 2, 'Fulfilled'),
(124, 'Szárított oregánó', 2, 2, 'Fulfilled'),
(124, 'Gyógytea keverék', 1, 1, 'Fulfilled'),
(125, 'Szárított oregánó', 2, 2, 'Fulfilled'),
(126, 'Gyógytea keverék', 2, 2, 'Fulfilled'),
(127, 'Szárított oregánó', 2, 2, 'Pending'),
(128, 'Szárított oregánó', 2, 2, 'Pending'),
(129, 'Szárított oregánó', 1, 1, 'Pending'),
(129, 'Gyógytea keverék', 3, 3, 'Pending'),
(130, 'Gyógytea keverék', 3, 3, 'Fulfilled'),
(131, 'Szárított oregánó', 1, 1, 'Fulfilled'),
(132, 'Szárított oregánó', 1, 1, 'Fulfilled'),
(133, 'Almás pite', 2, 2, 'Fulfilled'),
(134, 'Almás pite', 1, 1, 'Fulfilled'),
(134, 'Mézes puszedli', 3, 3, 'Fulfilled'),
(135, 'Almás pite', 3, 3, 'Fulfilled'),
(135, 'Mézes puszedli', 2, 2, 'Fulfilled'),
(136, 'Mézes puszedli', 1, 1, 'Fulfilled'),
(137, 'Almás pite', 1, 1, 'Fulfilled'),
(138, 'Almás pite', 1, 1, 'Fulfilled'),
(139, 'Levendulás szappan', 1, 1, 'Fulfilled'),
(140, 'Levendulás szappan', 3, 3, 'Fulfilled'),
(141, 'Levendulás szappan', 1, 1, 'Pending'),
(142, 'Levendulás szappan', 3, 3, 'Fulfilled'),
(143, 'Levendulás szappan', 1, 1, 'Fulfilled'),
(144, 'Levendulás szappan', 1, 1, 'Pending'),
(145, 'Adventi koszorú', 2, 2, 'Fulfilled'),
(145, 'Fűszernövény cserépben', 1, 1, 'Fulfilled'),
(146, 'Adventi koszorú', 2, 2, 'Fulfilled'),
(146, 'Fűszernövény cserépben', 2, 2, 'Fulfilled'),
(147, 'Fűszernövény cserépben', 2, 2, 'Fulfilled'),
(147, 'Adventi koszorú', 1, 1, 'Fulfilled'),
(148, 'Adventi koszorú', 1, 1, 'Fulfilled'),
(149, 'Adventi koszorú', 3, 3, 'Fulfilled'),
(149, 'Fűszernövény cserépben', 1, 1, 'Fulfilled'),
(150, 'Fűszernövény cserépben', 1, 1, 'Fulfilled'),
(150, 'Adventi koszorú', 2, 2, 'Fulfilled'),
(151, 'Fűszernövény cserépben', 1, 1, 'Fulfilled'),
(152, 'Fűszernövény cserépben', 1, 1, 'Fulfilled'),
(152, 'Adventi koszorú', 3, 3, 'Fulfilled'),
(153, 'Dió', 2.0, 2.0, 'Fulfilled'),
(153, 'Szilvalekvár', 3, 3, 'Fulfilled'),
(154, 'Szilvalekvár', 3, 3, 'Fulfilled'),
(155, 'Szilvalekvár', 1, 1, 'Fulfilled'),
(156, 'Szilvalekvár', 1, 1, 'Fulfilled'),
(156, 'Dió', 0.5, 0.5, 'Fulfilled'),
(157, 'Szilvalekvár', 1, 1, 'Fulfilled'),
(157, 'Dió', 3.0, 3.0, 'Fulfilled'),
(158, 'Dió', 3.0, 3.0, 'Fulfilled'),
(158, 'Szilvalekvár', 1, 1, 'Fulfilled'),
(159, 'Dió', 2.5, 2.5, 'Pending'),
(160, 'Dió', 0.5, 0.5, 'Fulfilled'),
(160, 'Szilvalekvár', 3, 3, 'Fulfilled'),
(161, 'Dió', 2.5, 2.5, 'Fulfilled'),
(161, 'Szilvalekvár', 3, 3, 'Fulfilled'),
(162, 'Szilvalekvár', 1, 1, 'Fulfilled'),
(163, 'Dió', 1.0, 1.0, 'Fulfilled'),
(164, 'Dió', 1.5, 1.5, 'Pending'),
(164, 'Szilvalekvár', 2, 2, 'Pending'),
(165, 'Cékla', 0.5, 0.5, 'Fulfilled'),
(165, 'Fejes saláta', 3, 3, 'Fulfilled'),
(166, 'Cékla', 2.0, 2.0, 'Fulfilled'),
(166, 'Fejes saláta', 2, 2, 'Fulfilled'),
(167, 'Cékla', 3.0, 3.0, 'Fulfilled'),
(168, 'Cékla', 1.0, 1.0, 'Fulfilled'),
(168, 'Fejes saláta', 1, 1, 'Fulfilled'),
(169, 'Cékla', 3.0, 3.0, 'Fulfilled'),
(169, 'Fejes saláta', 1, 1, 'Fulfilled'),
(170, 'Cékla', 2.5, 2.5, 'Fulfilled'),
(171, 'Cékla', 2.0, 2.0, 'Fulfilled'),
(172, 'Cékla', 1.0, 1.0, 'Fulfilled'),
(173, 'Cékla', 1.0, 1.0, 'Fulfilled'),
(173, 'Fejes saláta', 1, 1, 'Fulfilled'),
(174, 'Fejes saláta', 1, 1, 'Pending'),
(175, 'Fejes saláta', 1, 1, 'Fulfilled'),
(175, 'Cékla', 2.0, 2.0, 'Fulfilled');
    CREATE TEMP TABLE demo_step (key int, seq int, action text, old jsonb, new jsonb, actor text, mode text, dday int, minute int, partial boolean) ON COMMIT DROP;
    INSERT INTO demo_step VALUES
(1, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1077, false),
(1, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 737, false),
(1, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(1, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 519, false),
(2, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1054, false),
(2, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 553, false),
(2, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(2, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 616, false),
(3, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1244, false),
(3, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 853, false),
(3, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(3, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 524, false),
(3, 5, 'OrderDisputed', '{"Status":"PickedUp"}', '{"Status":"Disputed","DisputeNote":"A pogácsa nem volt friss, kemény volt."}', 'c', 'd', 0, 900, false),
(3, 6, 'DisputeResolved', '{"Status":"Disputed"}', '{"Status":"PickedUp","DisputeNote":"A pogácsa nem volt friss, kemény volt. | Döntés: Az árus elismerte, a pogácsát átvettnek tekintjük, a következő vásárláskor kompenzál."}', 'a', 'd', 1, 600, false),
(4, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1277, false),
(4, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 957, false),
(4, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(4, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 501, false),
(5, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1045, false),
(5, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 458, false),
(5, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(5, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 662, false),
(5, 5, 'OrderDisputed', '{"Status":"PickedUp"}', '{"Status":"Disputed","DisputeNote":"Az egyik üveg teteje nem zárt rendesen, megromlott a tartalma."}', 'c', 'd', 0, 900, false),
(6, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1288, false),
(6, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1345, false),
(6, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(6, 4, 'OrderNotPickedUp', '{"Status":"Ready"}', '{"Status":"NotPickedUp"}', 's', 'd', 0, 750, false),
(7, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1195, false),
(7, 2, 'OrderExpired', '{"Status":"Pending"}', '{"Status":"Expired"}', 'x', 'd', 0, 605, false),
(8, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 4107, false),
(9, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 2068, false),
(9, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'n', 0, 1925, false),
(10, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 3849, false),
(10, 2, 'OrderPartiallyFulfilled', '{"Status":"Pending"}', '{"Status":"PartiallyFulfilled"}', 's', 'n', 0, 3452, true),
(11, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 809, false),
(11, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'n', 0, 742, false),
(11, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'n', 0, 417, false),
(12, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 1694, false),
(12, 2, 'OrderCancelled', '{"Status":"Pending"}', '{"Status":"Cancelled","CancelledBy":"Customer","Reason":null}', 'c', 'n', 0, 1374, false),
(13, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 3368, false),
(13, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'n', 0, 1772, false),
(13, 3, 'OrderCancelled', '{"Status":"Accepted"}', '{"Status":"Cancelled","CancelledBy":"Producer","Reason":"A hideg miatt idén elmarad a heti szedés, elnézést kérek."}', 's', 'n', 0, 1141, false),
(14, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 2253, false),
(14, 2, 'OrderRejected', '{"Status":"Pending"}', '{"Status":"Rejected","RejectionReason":"A kolbász erre a hétre elfogyott."}', 's', 'n', 0, 2079, false),
(15, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1226, false),
(15, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1246, false),
(15, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(15, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 513, false),
(16, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1251, false),
(16, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 648, false),
(16, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(16, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 537, false),
(16, 5, 'OrderDisputed', '{"Status":"PickedUp"}', '{"Status":"Disputed","DisputeNote":"A hal nem volt tisztítva, pedig úgy rendeltem."}', 'c', 'd', 0, 900, false),
(17, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 1957, false),
(18, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 4310, false),
(18, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'n', 0, 3073, false),
(19, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 2510, false),
(19, 2, 'OrderPartiallyFulfilled', '{"Status":"Pending"}', '{"Status":"PartiallyFulfilled"}', 's', 'n', 0, 2335, true),
(20, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1093, false),
(20, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 611, false),
(20, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(20, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 487, false),
(21, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1220, false),
(21, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 783, false),
(21, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(21, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 529, false),
(22, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1086, false),
(22, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1165, false),
(22, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(22, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 570, false),
(23, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1130, false),
(23, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1171, false),
(23, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(23, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 526, false),
(24, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1051, false),
(24, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1108, false),
(24, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(24, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 493, false),
(25, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 2879, false),
(25, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'n', 0, 2838, false),
(26, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 2322, false),
(27, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1199, false),
(27, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 752, false),
(27, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(27, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 652, false),
(28, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1308, false),
(28, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 750, false),
(28, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(28, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 701, false),
(29, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1032, false),
(29, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 547, false),
(29, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(29, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 634, false),
(30, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1048, false),
(30, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1013, false),
(30, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(30, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 628, false),
(31, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1031, false),
(31, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 887, false),
(31, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(31, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 505, false),
(32, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1222, false),
(32, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 938, false),
(32, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(32, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 494, false),
(33, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 2781, false),
(34, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 1127, false),
(35, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1149, false),
(35, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 831, false),
(35, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(35, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 645, false),
(36, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1158, false),
(36, 2, 'OrderRejected', '{"Status":"Pending"}', '{"Status":"Rejected","RejectionReason":"Erre a napra elfogyott a készlet."}', 's', 'd', -2, 1257, false),
(37, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1296, false),
(37, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1360, false),
(37, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(37, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 533, false),
(38, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1101, false),
(38, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 852, false),
(38, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(38, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 631, false),
(39, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1161, false),
(39, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 870, false),
(39, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(39, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 578, false),
(40, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1089, false),
(40, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1014, false),
(40, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(40, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 518, false),
(41, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1213, false),
(41, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 865, false),
(41, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(41, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 487, false),
(42, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1029, false),
(42, 2, 'OrderRejected', '{"Status":"Pending"}', '{"Status":"Rejected","RejectionReason":"Erre a napra elfogyott a készlet."}', 's', 'd', -4, 1179, false),
(43, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1273, false),
(43, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 717, false),
(43, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(43, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 535, false),
(44, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1020, false),
(44, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1072, false),
(44, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(44, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 606, false),
(45, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1235, false),
(45, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 651, false),
(45, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(45, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 617, false),
(46, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1147, false),
(46, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 481, false),
(46, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(46, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 642, false),
(47, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1272, false),
(47, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1313, false),
(47, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(47, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 548, false),
(48, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 2733, false),
(49, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 706, false),
(50, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1088, false),
(50, 2, 'OrderRejected', '{"Status":"Pending"}', '{"Status":"Rejected","RejectionReason":"Erre a napra elfogyott a készlet."}', 's', 'd', -3, 1253, false),
(51, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1131, false),
(51, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 437, false),
(51, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(51, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 617, false),
(52, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1222, false),
(52, 2, 'OrderRejected', '{"Status":"Pending"}', '{"Status":"Rejected","RejectionReason":"Erre a napra elfogyott a készlet."}', 's', 'd', -4, 1318, false),
(53, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1178, false),
(53, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 484, false),
(53, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(53, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 618, false),
(54, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1115, false),
(54, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1181, false),
(54, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(54, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 670, false),
(55, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 362, false),
(56, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1279, false),
(56, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 939, false),
(56, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(56, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 571, false),
(57, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1022, false),
(57, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 548, false),
(57, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(57, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 502, false),
(58, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1104, false),
(58, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 697, false),
(58, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(58, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 511, false),
(59, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1179, false),
(59, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 488, false),
(59, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(59, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 540, false),
(60, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1051, false),
(60, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1134, false),
(60, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(60, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 669, false),
(61, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1294, false),
(61, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 487, false),
(61, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(61, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 589, false),
(62, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1205, false),
(62, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 980, false),
(62, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(62, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 590, false),
(63, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1124, false),
(63, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 671, false),
(63, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(63, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 504, false),
(64, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1262, false),
(64, 2, 'OrderExpired', '{"Status":"Pending"}', '{"Status":"Expired"}', 'x', 'd', 0, 725, false),
(65, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1269, false),
(65, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 985, false),
(65, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(65, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 691, false),
(66, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1264, false),
(66, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 454, false),
(66, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(66, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 511, false),
(67, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1065, false),
(67, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 586, false),
(67, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(67, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 618, false),
(68, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1157, false),
(68, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 954, false),
(68, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(68, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 638, false),
(69, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1304, false),
(69, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 557, false),
(69, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(69, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 571, false),
(70, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1300, false),
(70, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1339, false),
(70, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(70, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 486, false),
(71, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1159, false),
(71, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1217, false),
(71, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(71, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 552, false),
(72, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1029, false),
(72, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 969, false),
(72, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(72, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 681, false),
(73, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1102, false),
(73, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 445, false),
(73, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(73, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 637, false),
(74, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1191, false),
(74, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1235, false),
(74, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(74, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 553, false),
(75, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1241, false),
(75, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1261, false),
(75, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(75, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 659, false),
(76, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1314, false),
(76, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 976, false),
(76, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(76, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 527, false),
(77, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1298, false),
(77, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 784, false),
(77, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(77, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 636, false),
(78, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1244, false),
(78, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 776, false),
(78, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(78, 4, 'OrderNotPickedUp', '{"Status":"Ready"}', '{"Status":"NotPickedUp"}', 's', 'd', 0, 750, false),
(79, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1270, false),
(79, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 582, false),
(79, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(79, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 539, false),
(80, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1174, false),
(80, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 783, false),
(80, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(80, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 486, false),
(81, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1298, false),
(81, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 700, false),
(81, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(81, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 532, false),
(82, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 2179, false),
(82, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'n', 0, 1152, false),
(83, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 3825, false),
(84, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1168, false),
(84, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 988, false),
(84, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(84, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 528, false),
(85, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1268, false),
(85, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 633, false),
(85, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(85, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 633, false),
(86, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1198, false),
(86, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 743, false),
(86, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(86, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 517, false),
(87, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1090, false),
(87, 2, 'OrderExpired', '{"Status":"Pending"}', '{"Status":"Expired"}', 'x', 'd', 0, 725, false),
(88, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1119, false),
(88, 2, 'OrderRejected', '{"Status":"Pending"}', '{"Status":"Rejected","RejectionReason":"Erre a napra elfogyott a készlet."}', 's', 'd', -4, 1218, false),
(89, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1227, false),
(89, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 439, false),
(89, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(89, 4, 'OrderNotPickedUp', '{"Status":"Ready"}', '{"Status":"NotPickedUp"}', 's', 'd', 0, 630, false),
(90, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1291, false),
(90, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1007, false),
(90, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(90, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 570, false),
(91, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1026, false),
(91, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 786, false),
(91, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(91, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 549, false),
(92, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1085, false),
(92, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1107, false),
(92, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(92, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 650, false),
(93, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1152, false),
(93, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1217, false),
(93, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(93, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 541, false),
(94, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1077, false),
(94, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 732, false),
(94, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(94, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 673, false),
(95, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1147, false),
(95, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 994, false),
(95, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(95, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 692, false),
(96, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 3494, false),
(97, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 3700, false),
(98, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1270, false),
(98, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 458, false),
(98, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(98, 4, 'OrderNotPickedUp', '{"Status":"Ready"}', '{"Status":"NotPickedUp"}', 's', 'd', 0, 630, false),
(99, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1262, false),
(99, 2, 'OrderRejected', '{"Status":"Pending"}', '{"Status":"Rejected","RejectionReason":"Erre a napra elfogyott a készlet."}', 's', 'd', -3, 1347, false),
(100, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1204, false),
(100, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1293, false),
(100, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(100, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 570, false),
(101, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1304, false),
(101, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1325, false),
(101, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(101, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 556, false),
(102, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1022, false),
(102, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 967, false),
(102, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(102, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 556, false),
(103, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 636, false),
(103, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'n', 0, 485, false),
(104, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 2477, false),
(105, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1133, false),
(105, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 785, false),
(105, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(105, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 548, false),
(106, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1225, false),
(106, 2, 'OrderExpired', '{"Status":"Pending"}', '{"Status":"Expired"}', 'x', 'd', 0, 605, false),
(107, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1191, false),
(107, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 960, false),
(107, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(107, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 685, false),
(108, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1245, false),
(108, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 747, false),
(108, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(108, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 501, false),
(109, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1122, false),
(109, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1154, false),
(109, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(109, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 675, false),
(110, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1192, false),
(110, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 631, false),
(110, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(110, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 656, false),
(111, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1090, false),
(111, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 650, false),
(111, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(111, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 589, false),
(112, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1121, false),
(112, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 754, false),
(112, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(112, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 621, false),
(113, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1116, false),
(113, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1167, false),
(113, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(113, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 661, false),
(114, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 1452, false),
(115, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 1179, false),
(115, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'n', 0, 747, false),
(116, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1078, false),
(116, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 628, false),
(116, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(116, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 522, false),
(117, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1036, false),
(117, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1018, false),
(117, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(117, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 637, false),
(118, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1262, false),
(118, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 713, false),
(118, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(118, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 611, false),
(119, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1144, false),
(119, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1016, false),
(119, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(119, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 642, false),
(120, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1224, false),
(120, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 947, false),
(120, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(120, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 682, false),
(121, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1177, false),
(121, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 557, false),
(121, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(121, 4, 'OrderNotPickedUp', '{"Status":"Ready"}', '{"Status":"NotPickedUp"}', 's', 'd', 0, 750, false),
(122, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 3703, false),
(123, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1122, false),
(123, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1015, false),
(123, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(123, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 669, false),
(124, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1051, false),
(124, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 501, false),
(124, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(124, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 545, false),
(125, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1132, false),
(125, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 915, false),
(125, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(125, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 493, false),
(126, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1094, false),
(126, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1142, false),
(126, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(126, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 560, false),
(127, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1197, false),
(127, 2, 'OrderRejected', '{"Status":"Pending"}', '{"Status":"Rejected","RejectionReason":"Erre a napra elfogyott a készlet."}', 's', 'd', -1, 1287, false),
(128, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1043, false),
(128, 2, 'OrderExpired', '{"Status":"Pending"}', '{"Status":"Expired"}', 'x', 'd', 0, 725, false),
(129, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1032, false),
(129, 2, 'OrderExpired', '{"Status":"Pending"}', '{"Status":"Expired"}', 'x', 'd', 0, 725, false),
(130, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1217, false),
(130, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 450, false),
(130, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(130, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 688, false),
(131, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1111, false),
(131, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 960, false),
(131, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(131, 4, 'OrderNotPickedUp', '{"Status":"Ready"}', '{"Status":"NotPickedUp"}', 's', 'd', 0, 630, false),
(132, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1225, false),
(132, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 948, false),
(132, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(132, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 530, false),
(133, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1188, false),
(133, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 896, false),
(133, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(133, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 587, false),
(134, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1061, false),
(134, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1107, false),
(134, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(134, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 538, false),
(135, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1261, false),
(135, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 422, false),
(135, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(135, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 530, false),
(136, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1109, false),
(136, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 549, false),
(136, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(136, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 573, false),
(137, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1135, false),
(137, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1164, false),
(137, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(137, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 535, false),
(138, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1315, false),
(138, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 793, false),
(138, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(138, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 610, false),
(139, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1024, false),
(139, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 717, false),
(139, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(139, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 575, false),
(140, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1131, false),
(140, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 633, false),
(140, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(140, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 590, false),
(141, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1187, false),
(141, 2, 'OrderExpired', '{"Status":"Pending"}', '{"Status":"Expired"}', 'x', 'd', 0, 605, false),
(142, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1203, false),
(142, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 799, false),
(142, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(142, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 488, false),
(143, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1061, false),
(143, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 526, false),
(143, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(143, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 487, false),
(144, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 1204, false),
(145, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1182, false),
(145, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 423, false),
(145, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(145, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 565, false),
(146, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1097, false),
(146, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 844, false),
(146, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(146, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 512, false),
(147, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1132, false),
(147, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 746, false),
(147, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(147, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 511, false),
(148, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1174, false),
(148, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 985, false),
(148, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(148, 4, 'OrderNotPickedUp', '{"Status":"Ready"}', '{"Status":"NotPickedUp"}', 's', 'd', 0, 630, false),
(149, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1104, false),
(149, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1177, false),
(149, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(149, 4, 'OrderNotPickedUp', '{"Status":"Ready"}', '{"Status":"NotPickedUp"}', 's', 'd', 0, 630, false),
(150, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1122, false),
(150, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 629, false),
(150, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(150, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 710, false),
(151, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1274, false),
(151, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 473, false),
(151, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(151, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 551, false),
(152, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 2994, false),
(152, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'n', 0, 2862, false),
(153, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1236, false),
(153, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 866, false),
(153, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(153, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 632, false),
(154, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1227, false),
(154, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 939, false),
(154, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(154, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 687, false),
(155, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1202, false),
(155, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 611, false),
(155, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(155, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 571, false),
(156, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1108, false),
(156, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 575, false),
(156, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(156, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 682, false),
(157, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1225, false),
(157, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1285, false),
(157, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(157, 4, 'OrderNotPickedUp', '{"Status":"Ready"}', '{"Status":"NotPickedUp"}', 's', 'd', 0, 630, false),
(158, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1082, false),
(158, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 816, false),
(158, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(158, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 574, false),
(159, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1045, false),
(159, 2, 'OrderExpired', '{"Status":"Pending"}', '{"Status":"Expired"}', 'x', 'd', 0, 605, false),
(160, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1054, false),
(160, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 690, false),
(160, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(160, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 689, false),
(161, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1036, false),
(161, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 569, false),
(161, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(161, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 557, false),
(162, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1304, false),
(162, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 431, false),
(162, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(162, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 486, false),
(163, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 1955, false),
(163, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'n', 0, 1754, false),
(164, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 3435, false),
(165, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -2, 1221, false),
(165, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 735, false),
(165, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(165, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 538, false),
(166, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1252, false),
(166, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 574, false),
(166, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(166, 4, 'OrderNotPickedUp', '{"Status":"Ready"}', '{"Status":"NotPickedUp"}', 's', 'd', 0, 750, false),
(167, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1166, false),
(167, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 865, false),
(167, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(167, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 558, false),
(168, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1283, false),
(168, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 692, false),
(168, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(168, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 644, false),
(169, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -3, 1209, false),
(169, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 971, false),
(169, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(169, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 695, false),
(170, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -4, 1171, false),
(170, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 760, false),
(170, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(170, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 704, false),
(171, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1084, false),
(171, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1136, false),
(171, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(171, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 521, false),
(172, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1117, false),
(172, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1170, false),
(172, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(172, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 640, false),
(173, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'd', -1, 1074, false),
(173, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'd', -1, 1124, false),
(173, 3, 'OrderReady', '{"Status":"Accepted"}', '{"Status":"Ready"}', 's', 'd', 0, 420, false),
(173, 4, 'OrderPickedUp', '{"Status":"Ready"}', '{"Status":"PickedUp"}', 's', 'd', 0, 704, false),
(174, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 1488, false),
(175, 1, 'OrderPlaced', NULL, '{"Status":"Pending"}', 'c', 'n', 0, 3614, false),
(175, 2, 'OrderAccepted', '{"Status":"Pending"}', '{"Status":"Accepted"}', 's', 'n', 0, 3457, false);

    FOR r IN SELECT o.*, u."Id" AS customer_id, p.id AS producer_id, p.market, pu."Id" AS seller_id, d.day,
                    ps."Id" AS slot_id, ps."StartTime" AS slot_start, ps."EndTime" AS slot_end, pr."Name" AS producer_name
             FROM demo_order o
             JOIN "Users" u ON u."Email" = o.customer
             JOIN demo_producer p ON p.email = o.producer
             JOIN "Users" pu ON pu."Email" = o.producer
             JOIN "Producers" pr ON pr."Id" = p.id
             JOIN demo_day d ON d.market = p.market AND d.kind = o.day_kind
             JOIN "PickupSlots" ps ON ps."ProducerId" = p.id AND ps."Date" = d.day
                                  AND ps."StartTime" = CASE o.slot WHEN 0 THEN time '08:00' ELSE time '10:00' END
                                  AND ps."EndTime" = CASE o.slot WHEN 0 THEN time '10:00' ELSE time '12:00' END
             ORDER BY o.key LOOP
        -- a lépések időpontja: piacnaphoz képest (d) vagy a mostani időponthoz képest visszafelé (n)
        CREATE TEMP TABLE IF NOT EXISTS demo_ts (seq int, at timestamptz) ON COMMIT DROP;
        TRUNCATE demo_ts;
        INSERT INTO demo_ts
        SELECT st.seq, CASE st.mode WHEN 'n' THEN v_now - make_interval(mins => st.minute)
                                     ELSE least(((r.day + st.dday) + make_interval(mins => st.minute)) AT TIME ZONE v_tz, v_now - make_interval(mins => 10 - st.seq)) END
        FROM demo_step st WHERE st.key = r.key;

        SELECT at INTO v_ts FROM demo_ts WHERE seq = 1;
        INSERT INTO "Orders" ("CreatedAt", "DisputeNote", "PickupSlotId", "ProducerId", "RejectionReason", "Status", "UserId")
        VALUES (v_ts, r.note, r.slot_id, r.producer_id, r.reason, r.status, r.customer_id) RETURNING "Id" INTO v_order;

        INSERT INTO "OrderItems" ("FulfilledQuantity", "OrderId", "ProductId", "ProductName", "Quantity", "Status", "Unit", "UnitPrice")
        SELECT i.fulfilled, v_order, dp.id, pr."Name", i.qty, i.status, st."Unit", st."UnitPrice"
        FROM demo_item i
        JOIN demo_product dp ON dp.producer_email = r.producer AND dp.name = i.product
        JOIN "Products" pr ON pr."Id" = dp.id
        JOIN "ProductStocks" st ON st."ProductId" = dp.id AND st."WeekStartDate" = r.day - (extract(isodow FROM r.day)::int - 1)
        WHERE i.key = r.key;

        SELECT sum("UnitPrice" * "FulfilledQuantity") INTO v_total FROM "OrderItems" WHERE "OrderId" = v_order;
        INSERT INTO "Payments" ("Amount", "Date", "Method", "OrderId", "Status") VALUES (v_total, v_ts, r.method, v_order, r.pay);

        FOR s IN SELECT st.*, t.at FROM demo_step st JOIN demo_ts t ON t.seq = st.seq WHERE st.key = r.key ORDER BY st.seq LOOP
            IF s.action = 'OrderPlaced' THEN
                SELECT jsonb_agg(oi."ProductName" || ': ' || pg_temp.demo_qty(oi."Quantity") || ' ' || pg_temp.demo_unit(oi."Unit") ORDER BY oi."ProductName"),
                       sum(oi."UnitPrice" * oi."Quantity")
                  INTO v_items, v_total FROM "OrderItems" oi WHERE oi."OrderId" = v_order;
                INSERT INTO demo_log VALUES (s.at, r.customer_id, s.action, 'Order', v_order, NULL,
                    jsonb_build_object('Status', 'Pending', 'Producer', r.producer_name, 'PickupDate', to_char(r.day, 'YYYY-MM-DD'),
                        'PickupTime', to_char(r.slot_start, 'HH24:MI') || '–' || to_char(r.slot_end, 'HH24:MI'),
                        'Items', v_items, 'TotalAmount', v_total, 'PaymentMethod', r.method));
            ELSIF s.partial THEN
                INSERT INTO demo_log
                SELECT s.at, r.seller_id, s.action, 'Order', v_order,
                       s.old || jsonb_build_object('Items', jsonb_agg(oi."ProductName" || ': ' || pg_temp.demo_qty(oi."Quantity") || ' ' || pg_temp.demo_unit(oi."Unit") ORDER BY oi."ProductName"),
                                                   'TotalAmount', sum(oi."UnitPrice" * oi."Quantity")),
                       s.new || jsonb_build_object('Items', jsonb_agg(oi."ProductName" || ': ' ||
                                    CASE WHEN oi."FulfilledQuantity" = oi."Quantity" THEN pg_temp.demo_qty(oi."Quantity")
                                         ELSE pg_temp.demo_qty(oi."FulfilledQuantity") || ' / ' || pg_temp.demo_qty(oi."Quantity") END
                                    || ' ' || pg_temp.demo_unit(oi."Unit") ORDER BY oi."ProductName"),
                                                   'TotalAmount', sum(oi."UnitPrice" * oi."FulfilledQuantity"))
                FROM "OrderItems" oi WHERE oi."OrderId" = v_order;
            ELSE
                INSERT INTO demo_log VALUES (s.at, CASE s.actor WHEN 'c' THEN r.customer_id WHEN 's' THEN r.seller_id WHEN 'a' THEN v_admin ELSE NULL END,
                    s.action, 'Order', v_order, s.old, s.new);
            END IF;
        END LOOP;
    END LOOP;

    -- ---- foglaltság újraszámolása: a lefoglalt készlet és az idősáv-helyek a rendelésekből (domain-szabály szerint
    --      a lemondott, elutasított és lejárt rendelés már nem foglal) ----
    UPDATE "ProductStocks" st SET "ReservedQuantity" = x.reserved, "Quantity" = greatest(st."Quantity", x.reserved)
    FROM (SELECT st2."Id", coalesce(sum(oi."FulfilledQuantity") FILTER (WHERE o."Status" NOT IN ('Cancelled', 'Rejected', 'Expired')), 0) AS reserved
          FROM "ProductStocks" st2
          JOIN demo_product dp ON dp.id = st2."ProductId"
          LEFT JOIN "OrderItems" oi ON oi."ProductId" = st2."ProductId"
          LEFT JOIN "Orders" o ON o."Id" = oi."OrderId"
          LEFT JOIN "PickupSlots" ps ON ps."Id" = o."PickupSlotId"
          WHERE ps."Id" IS NULL OR ps."Date" - (extract(isodow FROM ps."Date")::int - 1) = st2."WeekStartDate"
          GROUP BY st2."Id") x
    WHERE st."Id" = x."Id";

    UPDATE "PickupSlots" ps SET "BookedCount" = x.booked, "Capacity" = greatest(ps."Capacity", x.booked)
    FROM (SELECT ps2."Id", count(o."Id") FILTER (WHERE o."Status" NOT IN ('Cancelled', 'Rejected', 'Expired')) AS booked
          FROM "PickupSlots" ps2 JOIN demo_producer p ON p.id = ps2."ProducerId"
          LEFT JOIN "Orders" o ON o."PickupSlotId" = ps2."Id"
          GROUP BY ps2."Id") x
    WHERE ps."Id" = x."Id";

    -- ---- kosár a bemutató vevőnek ----
    IF NOT EXISTS (SELECT 1 FROM "Carts" c JOIN "Users" u ON u."Id" = c."UserId" WHERE u."Email" = 'vevo@localmarket.test') THEN
        INSERT INTO "Carts" ("UserId") SELECT "Id" FROM "Users" WHERE "Email" = 'vevo@localmarket.test' RETURNING "Id" INTO v_id;
        INSERT INTO "CartItems" ("CartId", "ProductId", "Quantity", "UnitPriceSnapshot")
        SELECT v_id, dp.id, 1, dp.price FROM demo_product dp WHERE dp.name IN ('Kovászos kenyér', 'Szabad tartású tojás');
    END IF;

    -- ---- utólagos állapotok: archivált termék (volt rendelése) és letiltott fiók ----
    FOR r IN SELECT dp.id, pu."Id" AS owner FROM demo_product dp JOIN "Users" pu ON pu."Email" = dp.producer_email
             WHERE dp.name = 'Körte' AND EXISTS (SELECT 1 FROM demo_created c WHERE c.kind = 'product' AND c.ref = dp.producer_email || '|Körte') LOOP
        UPDATE "Products" SET "IsArchived" = true WHERE "Id" = r.id;
        INSERT INTO demo_log VALUES (least(((v_today - 2) + time '16:00') AT TIME ZONE v_tz, v_now - interval '20 minutes'), r.owner, 'ProductArchived', 'Product', r.id,
            '{"Name":"Körte"}', '{"Archived":true,"CancelledOrders":[],"Reason":"Elfogyott a téli körte, jövő ősszel újra."}');
    END LOOP;
    IF EXISTS (SELECT 1 FROM demo_created WHERE kind = 'user' AND ref = 'biro.gergely@localmarket.test') THEN
        UPDATE "Users" SET "IsActive" = false WHERE "Email" = 'biro.gergely@localmarket.test' RETURNING "Id" INTO v_id;
        INSERT INTO demo_log VALUES (least(((v_today - 3) + time '10:00') AT TIME ZONE v_tz, v_now - interval '15 minutes'), v_admin, 'UserDeactivated', 'User', v_id,
            '{"IsActive":true}', '{"IsActive":false}');
    END IF;

    INSERT INTO "AuditLogs" ("Action", "CreatedAt", "EntityId", "EntityName", "NewValue", "OldValue", "UserId")
    SELECT action, at, entity_id, entity, new, old, actor FROM demo_log ORDER BY at;
END
$demo$;
""";

        private const string DownSql = """
DO $demo$
DECLARE
    v_emails constant text[] := ARRAY['varga.anna@localmarket.test', 'szucs.bence@localmarket.test', 'tamas.zsofia@localmarket.test', 'molnar.kristof@localmarket.test', 'fodor.lilla@localmarket.test', 'kelemen.dora@localmarket.test', 'biro.gergely@localmarket.test', 'kovacs.gazdasag@localmarket.test', 'szabo.pekseg@localmarket.test', 'nagy.sajt@localmarket.test', 'toth.meheszet@localmarket.test', 'farkas.tanya@localmarket.test', 'horvath.gyumolcsos@localmarket.test', 'balogh.gomba@localmarket.test', 'lakatos.savanyusag@localmarket.test', 'pal.biokert@localmarket.test', 'varga.pekmuhely@localmarket.test', 'kiss.kecske@localmarket.test', 'fekete.halasto@localmarket.test', 'simon.szolo@localmarket.test', 'molnar.tanya@localmarket.test', 'papp.fuszerkert@localmarket.test', 'szucs.edesseg@localmarket.test', 'horvath.kezmuves@localmarket.test', 'gal.kerteszet@localmarket.test', 'olah.gyumolcs@localmarket.test', 'racz.zoldseg@localmarket.test', 'bakos.boraszat@localmarket.test', 'vass.kereskedes@localmarket.test'];
BEGIN
    -- A demó árusok és vevők adatainak törlése (a vevo@localmarket.test fiók megmarad, csak a demó rendelései
    -- és a kosara törlődnek). A naplóból a hozzájuk tartozó bejegyzések is kikerülnek.
    CREATE TEMP TABLE demo_users ON COMMIT DROP AS SELECT "Id", "ProducerId" FROM "Users" WHERE "Email" = ANY(v_emails);
    CREATE TEMP TABLE demo_producers ON COMMIT DROP AS SELECT "ProducerId" AS id FROM demo_users WHERE "ProducerId" IS NOT NULL;
    CREATE TEMP TABLE demo_products ON COMMIT DROP AS SELECT "Id" AS id FROM "Products" WHERE "ProducerId" IN (SELECT id FROM demo_producers);
    CREATE TEMP TABLE demo_orders ON COMMIT DROP AS
        SELECT o."Id" AS id FROM "Orders" o JOIN "PickupSlots" ps ON ps."Id" = o."PickupSlotId"
        WHERE ps."ProducerId" IN (SELECT id FROM demo_producers) OR o."UserId" IN (SELECT "Id" FROM demo_users);

    DELETE FROM "AuditLogs" WHERE ("EntityName" = 'Order' AND "EntityId" IN (SELECT id FROM demo_orders))
        OR ("EntityName" = 'Product' AND "EntityId" IN (SELECT id FROM demo_products))
        OR ("EntityName" = 'Producer' AND "EntityId" IN (SELECT id FROM demo_producers))
        OR ("EntityName" = 'User' AND "EntityId" IN (SELECT "Id" FROM demo_users));
    DELETE FROM "Orders" WHERE "Id" IN (SELECT id FROM demo_orders);
    DELETE FROM "CartItems" WHERE "ProductId" IN (SELECT id FROM demo_products);
    DELETE FROM "CartItems" WHERE "CartId" IN (SELECT c."Id" FROM "Carts" c JOIN "Users" u ON u."Id" = c."UserId" WHERE u."Email" = 'vevo@localmarket.test');
    DELETE FROM "Carts" WHERE "UserId" IN (SELECT "Id" FROM demo_users);
    -- ha más (nem demó) rendelés is hivatkozik egy demó termékre, az árus és a terméke megmarad
    DELETE FROM "Products" p WHERE p."Id" IN (SELECT id FROM demo_products)
        AND NOT EXISTS (SELECT 1 FROM "OrderItems" oi WHERE oi."ProductId" = p."Id");
    DELETE FROM "PickupSlots" ps WHERE ps."ProducerId" IN (SELECT id FROM demo_producers)
        AND NOT EXISTS (SELECT 1 FROM "Orders" o WHERE o."PickupSlotId" = ps."Id");
    DELETE FROM "Users" u WHERE u."Id" IN (SELECT "Id" FROM demo_users)
        AND NOT EXISTS (SELECT 1 FROM "Orders" o WHERE o."UserId" = u."Id")
        AND NOT EXISTS (SELECT 1 FROM "Products" p WHERE p."ProducerId" = u."ProducerId");
    DELETE FROM "Producers" pr WHERE pr."Id" IN (SELECT id FROM demo_producers)
        AND NOT EXISTS (SELECT 1 FROM "Users" u WHERE u."ProducerId" = pr."Id");
    DELETE FROM "Markets" m WHERE m."Name" = 'Győri Termelői Piac' AND NOT EXISTS (SELECT 1 FROM "Producers" p WHERE p."MarketId" = m."Id");
    DELETE FROM "AuditLogs" WHERE "EntityName" = 'Market' AND "Action" = 'MarketCreated' AND "EntityId" NOT IN (SELECT "Id" FROM "Markets");
END
$demo$;
""";
    }
}
