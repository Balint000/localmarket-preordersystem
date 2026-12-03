-- LocalMarket demo seed
-- Idempotens: többször futtatható.
-- Futtatás: psql -d localmarket -f scripts/seed-demo.sql

BEGIN;

-- 1. Felhasználók
INSERT INTO "Users" ("Id", "FirstName", "LastName", "Email", "PasswordHash", "Role", "PhoneNumber", "IsBlocked", "CreatedAt")
VALUES
  ('11111111-1111-1111-1111-111111111111', 'Piac', 'Vezető', 'admin@localmarket.test', 'SEED_ADMIN_PASSWORD_HASH', 'Admin', '+3612345678', false, NOW()),
  ('22222222-2222-2222-2222-222222222222', 'Teszt', 'Vevő', 'vevo@localmarket.test', 'SEED_CUSTOMER_PASSWORD_HASH', 'Customer', '+3612345679', false, NOW()),
  ('33333333-3333-3333-3333-333333333333', 'Zöldséges', 'Kovács', 'zoldseges@localmarket.test', 'SEED_PRODUCER_PASSWORD_HASH', 'Producer', '+36301112233', false, NOW()),
  ('44444444-4444-4444-4444-444444444444', 'Pék', 'Nagy', 'pek@localmarket.test', 'SEED_PRODUCER_PASSWORD_HASH', 'Producer', '+36302223344', false, NOW())
ON CONFLICT ("Email") DO NOTHING;

-- 2. Piac
INSERT INTO "Markets" ("Id", "Name", "Address", "MarketDays", "OpensAt", "ClosesAt", "Latitude", "Longitude", "Layout", "CreatedAt")
VALUES (
  '55555555-5555-5555-5555-555555555555',
  'Városi Termelői Piac',
  'Fő tér 1',
  '["Saturday"]'::jsonb,
  '07:00:00',
  '13:00:00',
  46.8417,
  16.8416,
  '{"columns":14,"rows":8,"stalls":[{"number":1,"x":1,"y":1,"width":2,"height":2,"label":"Zöldséges"},{"number":2,"x":3,"y":1,"width":2,"height":2,"label":"Pékáru"}]}'::jsonb,
  NOW()
)
ON CONFLICT ("Id") DO NOTHING;

-- 3. Termelők
INSERT INTO "Producers" ("Id", "UserId", "MarketId", "Name", "Description", "Status", "StallNumber", "CreatedAt")
VALUES
  ('66666666-6666-6666-6666-666666666666', '33333333-3333-3333-3333-333333333333', '55555555-5555-5555-5555-555555555555', 'Kovács Zöldséges', 'Helyi zöldségek és gyümölcsök', 'Approved', 1, NOW()),
  ('77777777-7777-7777-7777-777777777777', '44444444-4444-4444-4444-444444444444', '55555555-5555-5555-5555-555555555555', 'Nagy Pékség', 'Friss kenyér és péksütemény', 'Approved', 2, NOW())
ON CONFLICT ("Id") DO NOTHING;

-- 4. Kategóriák
INSERT INTO "Categories" ("Id", "Name", "Description")
VALUES
  ('88888888-8888-8888-8888-888888888801', 'Zöldség', 'Friss, helyi zöldségek'),
  ('88888888-8888-8888-8888-888888888802', 'Gyümölcs', 'Szezonális gyümölcsök'),
  ('88888888-8888-8888-8888-888888888803', 'Pékáru', 'Kenyér, péksütemények'),
  ('88888888-8888-8888-8888-888888888804', 'Tejtermék', 'Sajtok, tejföl, joghurt')
ON CONFLICT ("Id") DO NOTHING;

-- 5. Termékek
INSERT INTO "Products" ("Id", "ProducerId", "CategoryId", "Name", "Description", "Unit", "Price", "Allergens", "IsArchived", "ImageUrl", "CreatedAt")
VALUES
  ('99999999-9999-9999-9999-999999999901', '66666666-6666-6666-6666-666666666666', '88888888-8888-8888-8888-888888888801', 'Paradicsom', 'Helyi paradicsom', 'kg', 890.00, '[]'::jsonb, false, NULL, NOW()),
  ('99999999-9999-9999-9999-999999999902', '66666666-6666-6666-6666-666666666666', '88888888-8888-8888-8888-888888888802', 'Alma', 'Szezonális alma', 'kg', 650.00, '[]'::jsonb, false, NULL, NOW()),
  ('99999999-9999-9999-9999-999999999903', '77777777-7777-7777-7777-777777777777', '88888888-8888-8888-8888-888888888803', 'Kenyér', 'Friss kenyér', 'db', 750.00, '["gluten"]'::jsonb, false, NULL, NOW()),
  ('99999999-9999-9999-9999-999999999904', '77777777-7777-7777-7777-777777777777', '88888888-8888-8888-8888-888888888803', 'Zsemle', 'Friss zsemle', 'db', 60.00, '["gluten"]'::jsonb, false, NULL, NOW())
ON CONFLICT ("Id") DO NOTHING;

-- 6. Heti készletek
INSERT INTO "ProductStocks" ("Id", "ProductId", "MarketId", "WeekStart", "AvailableQuantity", "ReservedQuantity", "Price", "CreatedAt")
VALUES
  ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa01', '99999999-9999-9999-9999-999999999901', '55555555-5555-5555-5555-555555555555', DATE_TRUNC('week', NOW()) + INTERVAL '3 days', 50.0, 0.0, 890.00, NOW()),
  ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa02', '99999999-9999-9999-9999-999999999902', '55555555-5555-5555-5555-555555555555', DATE_TRUNC('week', NOW()) + INTERVAL '3 days', 40.0, 0.0, 650.00, NOW()),
  ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa03', '99999999-9999-9999-9999-999999999903', '55555555-5555-5555-5555-555555555555', DATE_TRUNC('week', NOW()) + INTERVAL '3 days', 30.0, 0.0, 750.00, NOW()),
  ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa04', '99999999-9999-9999-9999-999999999904', '55555555-5555-5555-5555-555555555555', DATE_TRUNC('week', NOW()) + INTERVAL '3 days', 100.0, 0.0, 60.00, NOW())
ON CONFLICT ("Id") DO NOTHING;

-- 7. Átvételi idősáv
INSERT INTO "PickupSlots" ("Id", "ProducerId", "MarketId", "Date", "StartTime", "EndTime", "Capacity", "BookedCount", "CreatedAt")
VALUES
  ('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb01', '66666666-6666-6666-6666-666666666666', '55555555-5555-5555-5555-555555555555', DATE_TRUNC('week', NOW()) + INTERVAL '3 days', '08:00:00', '10:00:00', 20, 0, NOW()),
  ('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb02', '77777777-7777-7777-7777-777777777777', '55555555-5555-5555-5555-555555555555', DATE_TRUNC('week', NOW()) + INTERVAL '3 days', '08:00:00', '10:00:00', 20, 0, NOW())
ON CONFLICT ("Id") DO NOTHING;

-- 8. Rendelés: több árus, leadott állapot
INSERT INTO "Orders" ("Id", "CustomerId", "ProducerId", "PickupSlotId", "Status", "Note", "TotalAmount", "CreatedAt")
VALUES
  ('cccccccc-cccc-cccc-cccc-cccccccccc01', '22222222-2222-2222-2222-222222222222', '66666666-6666-6666-6666-666666666666', 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb01', 'Pending', 'Kérem a kisebb paradicsomot.', 3180.00, NOW())
ON CONFLICT ("Id") DO NOTHING;

INSERT INTO "OrderItems" ("Id", "OrderId", "ProductId", "ProductStockId", "Quantity", "UnitPrice", "TotalPrice", "ApprovedQuantity")
VALUES
  ('dddddddd-dddd-dddd-dddd-dddddddddd01', 'cccccccc-cccc-cccc-cccc-cccccccccc01', '99999999-9999-9999-9999-999999999901', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa01', 2.0, 890.00, 1780.00, 2.0),
  ('dddddddd-dddd-dddd-dddd-dddddddddd02', 'cccccccc-cccc-cccc-cccc-cccccccccc01', '99999999-9999-9999-9999-999999999902', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa02', 1.0, 650.00, 650.00, 1.0),
  ('dddddddd-dddd-dddd-dddd-dddddddddd03', 'cccccccc-cccc-cccc-cccc-cccccccccc01', '99999999-9999-9999-9999-999999999903', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa03', 1.0, 750.00, 750.00, 1.0)
ON CONFLICT ("Id") DO NOTHING;

-- 9. Fizetés
INSERT INTO "Payments" ("Id", "OrderId", "Method", "Status", "Amount", "CreatedAt")
VALUES
  ('eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee01', 'cccccccc-cccc-cccc-cccc-cccccccccc01', 'Cash', 'Pending', 3180.00, NOW())
ON CONFLICT ("Id") DO NOTHING;

-- 10. Állapotváltozás napló
INSERT INTO "AuditLogs" ("Id", "UserId", "Action", "EntityName", "EntityId", "OldValue", "NewValue", "CreatedAt")
VALUES
  ('ffffffff-ffff-ffff-ffff-fffffffffff01', '22222222-2222-2222-2222-222222222222', 'OrderCreated', 'Order', 'cccccccc-cccc-cccc-cccc-cccccccccc01', NULL, '{"status":"Pending","totalAmount":3180.00}'::jsonb, NOW())
ON CONFLICT ("Id") DO NOTHING;

COMMIT;
