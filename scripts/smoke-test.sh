#!/usr/bin/env bash
# Rövid füstteszt: regisztráció, árus jóváhagyás, termék/készlet/idősáv,
# kosár, rendelés, teljesítés, vita, döntés, lemondások, export, jogosultságok.
# Használat: scripts/smoke-test.sh [API_BASE_URL]   (alapból http://localhost:5205)
# Környezeti változók: ADMIN_PASSWORD (alapból Admin123!), MARKET_TZ (alapból Europe/Budapest)

set -euo pipefail

BASE="${1:-http://localhost:5205}"
ADMIN_PASSWORD="${ADMIN_PASSWORD:-Admin123!}"
MARKET_TZ="${MARKET_TZ:-Europe/Budapest}"
TMP="$(mktemp -d)"
SUFFIX="$(date +%s)$RANDOM"
PASSWORD="Teszt1234!"
STATUS=""; BODY=""
ADMIN=""; MARKET_ID=""; MARKET_ORIGINAL=""

# Kilépéskor (hibánál is) visszaállítja a piac eredeti nyitvatartását és törli a temp mappát
cleanup() {
  if [[ -n "$ADMIN" && -n "$MARKET_ORIGINAL" ]]; then
    curl -sS -o /dev/null -X PUT "$BASE/api/markets/$MARKET_ID" \
      -H 'Content-Type: application/json' -H "Authorization: Bearer $ADMIN" \
      -d "$MARKET_ORIGINAL" || true
  fi
  rm -rf "$TMP"
}
trap cleanup EXIT

# HTTP kérés végrehajtása, státusz és válasz mentése
req() {
  local method="$1" path="$2" token="${3:-}" body="${4:-}"
  local args=(-sS -o "$TMP/body" -w '%{http_code}' -X "$method" "$BASE$path" -H 'Content-Type: application/json')
  [[ -n "$token" ]] && args+=(-H "Authorization: Bearer $token")
  [[ -n "$body" ]] && args+=(-d "$body")
  STATUS="$(curl "${args[@]}")"
  BODY="$(cat "$TMP/body")"
}

# Pontos HTTP státusz ellenőrzése
expect() {
  if [[ "$STATUS" != "$1" ]]; then
    echo "HIBA: $2 (várt: $1, kapott: $STATUS)"; echo "$BODY"; exit 1
  fi
  echo "ok  $2"
}

# Bármilyen 4xx státusz ellenőrzése
expect_4xx() {
  if [[ ! "$STATUS" =~ ^4 ]]; then
    echo "HIBA: $1 (várt: 4xx, kapott: $STATUS)"; echo "$BODY"; exit 1
  fi
  echo "ok  $1 ($STATUS)"
}

# Bejelentkezés, JWT visszaadása
login() {
  req POST /api/auth/login "" "{\"email\":\"$1\",\"password\":\"$2\"}"
  expect 200 "bejelentkezés: $1" >&2
  echo "$BODY" | jq -r .token
}

# Rendelés állapotának lekérése
order_status() {
  req GET "/api/orders/$2" "$1"
  expect 200 "rendelés lekérése #$2" >&2
  echo "$BODY" | jq -r .status
}

# Két érték egyenlőségének ellenőrzése
assert_eq() {
  if [[ "$1" != "$2" ]]; then
    echo "HIBA: $3 (várt: $2, kapott: $1)"; exit 1
  fi
  echo "ok  $3"
}

# Kosárba tétel + rendelés leadása adott idősávra; kiírja a rendelés azonosítóját
place_order() {
  req POST /api/cart/items "$CUSTOMER" "{\"productId\":$PRODUCT_ID,\"quantity\":$2}"
  expect 200 "kosárba tétel ($2)" >&2
  req POST /api/orders "$CUSTOMER" "{\"paymentMethod\":\"Cash\",\"pickups\":[{\"producerId\":$PRODUCER_ID,\"pickupSlotId\":$1}]}"
  expect 200 "rendelés leadása (idősáv #$1)" >&2
  echo "$BODY" | jq -r '(if type == "array" then .[0] else . end).id'
}

# Health és seedelt alapadatok
echo "== Alapadatok"
req GET /health; expect 200 "health"
req GET /api/markets; expect 200 "piacok listája"
MARKET_ID="$(echo "$BODY" | jq -r '.[0].id')"
req GET /api/categories; expect 200 "kategóriák listája"
CATEGORY_ID="$(echo "$BODY" | jq -r '.[0].id')"
[[ "$MARKET_ID" != "null" && "$CATEGORY_ID" != "null" ]] || { echo "HIBA: nincs seedelt piac/kategória"; exit 1; }

# Regisztráció és validáció
echo "== Regisztráció"
PRODUCER_EMAIL="arus$SUFFIX@example.com"
CUSTOMER_EMAIL="vevo$SUFFIX@example.com"

req POST /api/auth/register-producer "" "{\"firstName\":\"Árus\",\"lastName\":\"Teszt\",\"email\":\"$PRODUCER_EMAIL\",\"password\":\"$PASSWORD\",\"phoneNumber\":\"+36301234567\",\"producerName\":\"Teszt Gazdaság $SUFFIX\",\"marketId\":$MARKET_ID,\"stallNumber\":0}"
expect 200 "árus regisztráció"

req POST /api/auth/register-customer "" "{\"firstName\":\"Vevő\",\"lastName\":\"Teszt\",\"email\":\"$CUSTOMER_EMAIL\",\"password\":\"$PASSWORD\",\"phoneNumber\":\"+36301234568\"}"
expect 200 "vevő regisztráció"

req POST /api/auth/register-customer "" '{"firstName":"","lastName":"X","email":"rossz","password":"1","phoneNumber":"1"}'
expect 400 "érvénytelen regisztráció 400"

req POST /api/auth/login "" "{\"email\":\"$CUSTOMER_EMAIL\",\"password\":\"rossz-jelszo\"}"
expect 401 "rossz jelszó 401"

# Piacvezető jóváhagyja az új árust
echo "== Árus jóváhagyása"
ADMIN="$(login admin@localmarket.test "$ADMIN_PASSWORD")"

req GET "/api/producers?status=Pending" "$ADMIN"; expect 200 "függő árusok"
PRODUCER_ID="$(echo "$BODY" | jq -r --arg n "Teszt Gazdaság $SUFFIX" '[.[] | select(.name == $n)][0].id')"
[[ "$PRODUCER_ID" != "null" ]] || { echo "HIBA: az új árus nem látszik a függők között"; exit 1; }

req POST "/api/producers/$PRODUCER_ID/approve" "$ADMIN"; expect 200 "árus jóváhagyása"

PRODUCER="$(login "$PRODUCER_EMAIL" "$PASSWORD")"
CUSTOMER="$(login "$CUSTOMER_EMAIL" "$PASSWORD")"

# Termék létrehozása és közvetlen lekérése
echo "== Termék"
SAT="$(date -u -d 'next saturday' +%F)"
TODAY="$(TZ="$MARKET_TZ" date +%F)"
TODAY_DOW="$(LC_ALL=C TZ="$MARKET_TZ" date +%A)"

req POST /api/products "$PRODUCER" "{\"name\":\"Teszt alma $SUFFIX\",\"description\":\"Friss\",\"categoryIds\":[$CATEGORY_ID],\"allergies\":[]}"
expect 200 "termék létrehozása"
PRODUCT_ID="$(echo "$BODY" | jq -r .id)"

req GET "/api/products/$PRODUCT_ID"; expect 200 "termék lekérhető"
assert_eq "$(echo "$BODY" | jq -r .id)" "$PRODUCT_ID" "termék azonosító egyezik"

# Heti készlet a szombatra, negatív mennyiség elutasítása
echo "== Készlet és szombati idősáv"
req PUT "/api/products/$PRODUCT_ID/stock" "$PRODUCER" "{\"weekDate\":\"$SAT\",\"quantity\":50,\"unit\":\"Kilogram\",\"unitPrice\":500}"
expect 200 "heti készlet (szombat)"

req PUT "/api/products/$PRODUCT_ID/stock" "$PRODUCER" "{\"weekDate\":\"$SAT\",\"quantity\":-1,\"unit\":\"Kilogram\",\"unitPrice\":500}"
expect 400 "negatív készlet 400"

# Jövőbeli (szombati) idősáv a lemondásos ágakhoz
req POST /api/pickup-slots "$PRODUCER" "{\"date\":\"$SAT\",\"startTime\":\"09:00:00\",\"endTime\":\"12:00:00\",\"capacity\":10}"
expect 200 "szombati idősáv"
SAT_SLOT_ID="$(echo "$BODY" | jq -r .id)"

# A mai nap felvétele a nyitvatartásba, hogy az átvétel még ma rögzíthető legyen
echo "== Mai piacnap"
req GET /api/markets; expect 200 "piac adatai"
MARKET_ORIGINAL="$(echo "$BODY" | jq -c --argjson id "$MARKET_ID" '.[] | select(.id == $id) | {name, address, openingDays, latitude, longitude, isActive, opensAt, closesAt}')"
MARKET_WITH_TODAY="$(echo "$MARKET_ORIGINAL" | jq -c --arg d "$TODAY_DOW" '.openingDays = ((.openingDays + [$d]) | unique) | .opensAt = "00:00:00" | .closesAt = "23:59:00"')"

req PUT "/api/markets/$MARKET_ID" "$ADMIN" "$MARKET_WITH_TODAY"
expect 200 "a mai nap felvétele a nyitvatartásba"

req PUT "/api/products/$PRODUCT_ID/stock" "$PRODUCER" "{\"weekDate\":\"$TODAY\",\"quantity\":50,\"unit\":\"Kilogram\",\"unitPrice\":500}"
expect 200 "heti készlet (ma)"

# Egész napos idősáv: napszaktól függetlenül nem múltbeli
req POST /api/pickup-slots "$PRODUCER" "{\"date\":\"$TODAY\",\"startTime\":\"00:00:00\",\"endTime\":\"23:59:00\",\"capacity\":10}"
expect 200 "mai, egész napos idősáv"
TODAY_SLOT_ID="$(echo "$BODY" | jq -r .id)"

# Kosár, rendelés és export
echo "== Rendelés"
ORDER_ID="$(place_order "$TODAY_SLOT_ID" 2.5)"
assert_eq "$(order_status "$CUSTOMER" "$ORDER_ID")" Pending "a rendelés függő"

req GET /api/cart "$CUSTOMER"; expect 200 "kosár lekérése"

req GET "/api/export/orders/$ORDER_ID" "$CUSTOMER"; expect 200 "export JSON"
req GET "/api/export/orders/$ORDER_ID?format=Csv" "$CUSTOMER"; expect 200 "export CSV"

# Elfogadás, időkorlátok, átvételre kész, szedési lista, átvétel
echo "== Teljesítés"
req POST "/api/orders/$ORDER_ID/accept" "$PRODUCER"; expect 200 "árus elfogadja"
req POST "/api/orders/$ORDER_ID/not-picked-up" "$PRODUCER"; expect 400 "„nem jött el” az idősáv vége előtt tiltott"
req POST "/api/orders/$ORDER_ID/dispute" "$CUSTOMER" '{"note":"Korai vita"}'; expect 400 "átadás előtt nem nyitható vita"
req POST "/api/orders/$ORDER_ID/ready" "$PRODUCER"; expect 200 "átvételre kész"

req GET "/api/export/picking-list?date=$TODAY&format=Csv" "$PRODUCER"; expect 200 "szedési lista (árus)"
req GET "/api/export/picking-list?date=$TODAY" "$ADMIN"; expect 200 "szedési lista (piacvezető)"

req POST "/api/orders/$ORDER_ID/picked-up" "$PRODUCER"; expect 200 "átvéve"
assert_eq "$(order_status "$CUSTOMER" "$ORDER_ID")" PickedUp "a rendelés átvett"

# Vita nyitása, tiltott műveletek vita alatt, piacvezetői döntés
echo "== Vita"
req POST "/api/orders/$ORDER_ID/dispute" "$CUSTOMER" '{"note":"Nem kaptam meg a terméket"}'; expect 200 "vevő vitatja"
assert_eq "$(order_status "$CUSTOMER" "$ORDER_ID")" Disputed "a rendelés vitatott"

req POST "/api/orders/$ORDER_ID/cancel" "$CUSTOMER"; expect 400 "vitatott rendelés nem mondható le"
req GET /api/orders/disputed "$ADMIN"; expect 200 "vitatott rendelések listája"
req POST "/api/orders/$ORDER_ID/resolve-dispute" "$ADMIN" '{"decision":"Cancelled","note":"Jogos a panasz"}'
expect 200 "piacvezető dönt"
assert_eq "$(order_status "$CUSTOMER" "$ORDER_ID")" Cancelled "a rendelés lemondva"

# Részleges teljesítés, majd árusi lemondás indoklással
echo "== Részleges teljesítés"
ORDER2_ID="$(place_order "$SAT_SLOT_ID" 4)"
req POST "/api/orders/$ORDER2_ID/accept-partially" "$PRODUCER" "{\"lines\":[{\"productId\":$PRODUCT_ID,\"quantity\":1}]}"
expect 200 "részleges teljesítés"
assert_eq "$(order_status "$CUSTOMER" "$ORDER2_ID")" PartiallyFulfilled "részben teljesített"

req POST "/api/orders/$ORDER2_ID/picked-up" "$PRODUCER"; expect 400 "átvétel az átvétel napja előtt tiltott"
req POST "/api/orders/$ORDER2_ID/cancel" "$PRODUCER" '{"reason":"Teszt lezárás"}'; expect 200 "árus lemondja"

# Árusi és piacvezetői lemondás: indoklás kötelező
echo "== Lemondások"
ORDER3_ID="$(place_order "$SAT_SLOT_ID" 1)"
req POST "/api/orders/$ORDER3_ID/accept" "$PRODUCER"; expect 200 "árus elfogadja"
req POST "/api/orders/$ORDER3_ID/cancel" "$PRODUCER"; expect 400 "árusi lemondás indoklás nélkül 400"
req POST "/api/orders/$ORDER3_ID/cancel" "$PRODUCER" '{"reason":"Elfagyott a termés"}'; expect 200 "árus lemondja indoklással"
req GET "/api/orders/$ORDER3_ID" "$CUSTOMER"; expect 200 "vevő látja a lemondott rendelést"
assert_eq "$(echo "$BODY" | jq -r .rejectionReason)" "Elfagyott a termés" "a vevő látja az okot"

ORDER4_ID="$(place_order "$SAT_SLOT_ID" 1)"
req POST "/api/orders/$ORDER4_ID/cancel" "$ADMIN"; expect 400 "piacvezetői lemondás indoklás nélkül 400"
req POST "/api/orders/$ORDER4_ID/cancel" "$ADMIN" '{"reason":"Elmarad a piacnap"}'; expect 200 "piacvezető lemondja"

# Szerepkör-jogosultságok
echo "== Jogosultságok"
req GET /api/audit "$CUSTOMER"; expect 403 "auditnapló vevőnek tiltott"
req GET /api/orders/disputed "$CUSTOMER"; expect 403 "vitatott lista vevőnek tiltott"
req POST /api/categories "$CUSTOMER" '{"name":"Tiltott","description":""}'; expect 403 "kategória létrehozása vevőnek tiltott"

# Auditnapló: a kritikus műveletek naplózottak
echo "== Audit"
req GET /api/audit "$ADMIN"; expect 200 "auditnapló (admin)"
[[ "$(echo "$BODY" | jq '.items | length')" -gt 0 ]] || { echo "HIBA: üres auditnapló"; exit 1; }

# Nyitvatartás visszaállítása (hiba esetén a trap is megteszi)
req PUT "/api/markets/$MARKET_ID" "$ADMIN" "$MARKET_ORIGINAL"; expect 200 "nyitvatartás visszaállítása"
MARKET_ORIGINAL=""

echo
echo "Minden füstteszt sikeres."
