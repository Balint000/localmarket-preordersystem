set -euo pipefail

BASE="${1:-http://localhost:5205}"
ADMIN_PASSWORD="${ADMIN_PASSWORD:-Admin123!}"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
SUFFIX="$(date +%s)$RANDOM"
PASSWORD="Teszt1234!"
STATUS=""
BODY=""

# HTTP kérés végrehajtása és válasz mentése
req() {
  local method="$1" path="$2" token="${3:-}" body="${4:-}"
  local args=(-sS -o "$TMP/body" -w '%{http_code}' -X "$method" "$BASE$path" -H 'Content-Type: application/json')

  [[ -n "$token" ]] && args+=(-H "Authorization: Bearer $token")
  [[ -n "$body" ]] && args+=(-d "$body")

  STATUS="$(curl "${args[@]}")"
  BODY="$(cat "$TMP/body")"
}

# Várt HTTP státusz ellenőrzése
expect() {
  if [[ "$STATUS" != "$1" ]]; then
    echo "HIBA: $2 (várt: $1, kapott: $STATUS)"
    echo "$BODY"
    exit 1
  fi
  echo "ok  $2"
}

# 4xx státusz ellenőrzése
expect_4xx() {
  if [[ ! "$STATUS" =~ ^4 ]]; then
    echo "HIBA: $1 (várt: 4xx, kapott: $STATUS)"
    echo "$BODY"
    exit 1
  fi
  echo "ok  $1 ($STATUS)"
}

# Bejelentkezés és JWT token visszaadása
login() {
  req POST /api/auth/login "" "{\"email\":\"$1\",\"password\":\"$2\"}"
  expect 200 "bejelentkezés: $1" >&2
  echo "$BODY" | jq -r .token
}

# Rendelés aktuális állapotának lekérése
order_status() {
  req GET "/api/orders/$2" "$1"
  expect 200 "rendelés állapota #$2" >&2
  echo "$BODY" | jq -r .status
}

# Érték egyezés ellenőrzése
assert_eq() {
  if [[ "$1" != "$2" ]]; then
    echo "HIBA: $3 (várt: $2, kapott: $1)"
    exit 1
  fi
  echo "ok  $3"
}

# Health endpoint és seedelt alapadatok ellenőrzése
echo "== Alapadatok"
req GET /health
expect 200 "health"

req GET /api/markets
expect 200 "piacok listája"
MARKET_ID="$(echo "$BODY" | jq -r '.[0].id')"

req GET /api/categories
expect 200 "kategóriák listája"
CATEGORY_ID="$(echo "$BODY" | jq -r '.[0].id')"

[[ "$MARKET_ID" != "null" && "$CATEGORY_ID" != "null" ]] || {
  echo "HIBA: nincs seedelt piac vagy kategória"
  exit 1
}

# Vevő és árus regisztráció, valamint alap validáció
echo "== Regisztráció"
PRODUCER_EMAIL="arus$SUFFIX@example.com"
CUSTOMER_EMAIL="vevo$SUFFIX@example.com"

req POST /api/auth/register-producer "" "{
  \"firstName\":\"Árus\",
  \"lastName\":\"Teszt\",
  \"email\":\"$PRODUCER_EMAIL\",
  \"password\":\"$PASSWORD\",
  \"phoneNumber\":\"+36301234567\",
  \"producerName\":\"Teszt Gazdaság $SUFFIX\",
  \"marketId\":$MARKET_ID,
  \"stallNumber\":0
}"
expect 200 "árus regisztráció"

req POST /api/auth/register-customer "" "{
  \"firstName\":\"Vevő\",
  \"lastName\":\"Teszt\",
  \"email\":\"$CUSTOMER_EMAIL\",
  \"password\":\"$PASSWORD\",
  \"phoneNumber\":\"+36301234568\"
}"
expect 200 "vevő regisztráció"

req POST /api/auth/register-customer "" "{
  \"firstName\":\"\",
  \"lastName\":\"X\",
  \"email\":\"rossz\",
  \"password\":\"1\",
  \"phoneNumber\":\"1\"
}"
expect 400 "érvénytelen regisztráció 400-at ad"

req POST /api/auth/login "" "{\"email\":\"$CUSTOMER_EMAIL\",\"password\":\"rossz-jelszo\"}"
expect 401 "rossz jelszó 401-et ad"

# Admin belépés és új árus jóváhagyása
echo "== Árus jóváhagyása"
ADMIN="$(login admin@localmarket.test "$ADMIN_PASSWORD")"

req GET "/api/producers?status=Pending" "$ADMIN"
expect 200 "függő árusok"

PRODUCER_ID="$(echo "$BODY" | jq -r --arg n "Teszt Gazdaság $SUFFIX" '[.[] | select(.name == $n)][0].id')"

[[ "$PRODUCER_ID" != "null" ]] || {
  echo "HIBA: az új árus nem látszik a függők között"
  exit 1
}

req POST "/api/producers/$PRODUCER_ID/approve" "$ADMIN"
expect 200 "árus jóváhagyása"

# Termelő belépése és termék létrehozása
echo "== Termék és készlet"
PRODUCER="$(login "$PRODUCER_EMAIL" "$PASSWORD")"
CUSTOMER="$(login "$CUSTOMER_EMAIL" "$PASSWORD")"

TODAY="$(TZ=Europe/Budapest date +%F)"

req POST /api/products "$PRODUCER" "{
  \"name\":\"Teszt alma $SUFFIX\",
  \"description\":\"Friss\",
  \"categoryIds\":[$CATEGORY_ID],
  \"allergies\":[]
}"
expect 200 "termék létrehozása"
PRODUCT_ID="$(echo "$BODY" | jq -r .id)"

# Heti készlet megadása és negatív mennyiség visszautasítása
req PUT "/api/products/$PRODUCT_ID/stock" "$PRODUCER" "{
  \"weekDate\":\"$TODAY\",
  \"quantity\":20,
  \"unit\":\"Kilogram\",
  \"unitPrice\":500
}"
expect 200 "heti készlet megadása"

req PUT "/api/products/$PRODUCT_ID/stock" "$PRODUCER" "{
  \"weekDate\":\"$TODAY\",
  \"quantity\":-1,
  \"unit\":\"Kilogram\",
  \"unitPrice\":500
}"
expect 400 "negatív készlet 400-at ad"

# Átvételi idősáv létrehozása
req POST /api/pickup-slots "$PRODUCER" "{
  \"date\":\"$TODAY\",
  \"startTime\":\"09:00:00\",
  \"endTime\":\"12:00:00\",
  \"capacity\":5
}"
expect 200 "átvételi idősáv létrehozása"
SLOT_ID="$(echo "$BODY" | jq -r .id)"

# Termék létrehozás után közvetlenül lekérhető
req GET "/api/products/$PRODUCT_ID"
expect 200 "termék lekérhető"
assert_eq "$(echo "$BODY" | jq -r .id)" "$PRODUCT_ID" "termék azonosító egyezik"

# Kosárba tétel és rendelés leadása
echo "== Rendelés"
req POST /api/cart/items "$CUSTOMER" "{
  \"productId\":$PRODUCT_ID,
  \"quantity\":2.5
}"
expect 200 "kosárba tétel"

req GET /api/cart "$CUSTOMER"
expect 200 "kosár lekérése"

req POST /api/orders "$CUSTOMER" "{
  \"paymentMethod\":\"Cash\",
  \"pickups\":[
    {
      \"producerId\":$PRODUCER_ID,
      \"pickupSlotId\":$SLOT_ID
    }
  ]
}"
expect 200 "rendelés leadása"

ORDER_ID="$(echo "$BODY" | jq -r '(if type == "array" then .[0] else . end).id')"

assert_eq "$(order_status "$CUSTOMER" "$ORDER_ID")" Pending "a rendelés függő"

# Rendelési összesítő export JSON és CSV formátumban
req GET "/api/export/orders/$ORDER_ID" "$CUSTOMER"
expect 200 "rendelés export JSON"

req GET "/api/export/orders/$ORDER_ID?format=Csv" "$CUSTOMER"
expect 200 "rendelés export CSV"

# Árus elfogadja, majd átvételre készre állítja a rendelést
echo "== Teljesítés"
req POST "/api/orders/$ORDER_ID/accept" "$PRODUCER"
expect 200 "árus elfogadja"

req POST "/api/orders/$ORDER_ID/ready" "$PRODUCER"
expect 200 "átvételre kész"

# Átvétel rögzítése
req POST "/api/orders/$ORDER_ID/picked-up" "$PRODUCER"
expect 200 "átvéve"

assert_eq "$(order_status "$CUSTOMER" "$ORDER_ID")" PickedUp "a rendelés átvett"

# Vevő vitatja a rendelést, piacvezető lezárja
echo "== Vita"
req POST "/api/orders/$ORDER_ID/dispute" "$CUSTOMER" '{"note":"Nem kaptam meg a terméket"}'
expect 200 "vevő vitatja"

assert_eq "$(order_status "$CUSTOMER" "$ORDER_ID")" Disputed "a rendelés vitatott"

req GET /api/orders/disputed "$ADMIN"
expect 200 "vitatott rendelések listája"

req POST "/api/orders/$ORDER_ID/resolve-dispute" "$ADMIN" '{
  "decision":"Cancelled",
  "note":"Jogos a panasz"
}'
expect 200 "piacvezető dönt"

assert_eq "$(order_status "$CUSTOMER" "$ORDER_ID")" Cancelled "a rendelés lemondva"

# Részleges teljesítés és vevői lemondás
echo "== Részleges teljesítés"
req POST /api/cart/items "$CUSTOMER" "{
  \"productId\":$PRODUCT_ID,
  \"quantity\":4
}"
expect 200 "kosárba tétel"

req POST /api/orders "$CUSTOMER" "{
  \"paymentMethod\":\"Cash\",
  \"pickups\":[
    {
      \"producerId\":$PRODUCER_ID,
      \"pickupSlotId\":$SLOT_ID
    }
  ]
}"
expect 200 "második rendelés leadása"

ORDER2_ID="$(echo "$BODY" | jq -r '(if type == "array" then .[0] else . end).id')"

req POST "/api/orders/$ORDER2_ID/accept-partially" "$PRODUCER" "{
  \"lines\":[
    {
      \"productId\":$PRODUCT_ID,
      \"quantity\":1
    }
  ]
}"
expect 200 "részleges teljesítés"

assert_eq "$(order_status "$CUSTOMER" "$ORDER2_ID")" PartiallyFulfilled "részben teljesített"

req POST "/api/orders/$ORDER2_ID/cancel" "$CUSTOMER"
expect 200 "vevő lemondja"

# Árusi lemondás indoklással
echo "== Lemondás"
req POST /api/cart/items "$CUSTOMER" "{
  \"productId\":$PRODUCT_ID,
  \"quantity\":1
}"
expect 200 "kosárba tétel"

req POST /api/orders "$CUSTOMER" "{
  \"paymentMethod\":\"Cash\",
  \"pickups\":[
    {
      \"producerId\":$PRODUCER_ID,
      \"pickupSlotId\":$SLOT_ID
    }
  ]
}"
expect 200 "harmadik rendelés leadása"

ORDER3_ID="$(echo "$BODY" | jq -r '(if type == "array" then .[0] else . end).id')"

req POST "/api/orders/$ORDER3_ID/accept" "$PRODUCER"
expect 200 "árus elfogadja"

req POST "/api/orders/$ORDER3_ID/cancel" "$PRODUCER"
expect 400 "indoklás nélküli árusi lemondás 400"

req POST "/api/orders/$ORDER3_ID/cancel" "$PRODUCER" '{"reason":"Elfagyott a termés"}'
expect 200 "árus lemondja indoklással"

assert_eq "$(order_status "$CUSTOMER" "$ORDER3_ID")" Cancelled "a rendelés lemondott"

# Jogosultságok: vevő nem férhet admin funkciókhoz
echo "== Jogosultságok"
req GET /api/audit "$CUSTOMER"
expect 403 "auditnapló vevőnek tiltott"

req GET /api/orders/disputed "$CUSTOMER"
expect 403 "vitatott lista vevőnek tiltott"

req POST /api/categories "$CUSTOMER" '{"name":"Tiltott","description":""}'
expect 403 "kategória létrehozása vevőnek tiltott"

echo
echo "Minden füstteszt sikeres."
