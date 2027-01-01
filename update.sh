#!/usr/bin/env bash
#
# update.sh — holt den aktuellen Stand aus dem Repository und rollt ihn auf
# diesem Server aus (Produktivbetrieb mit docker-compose.prod.yml).
#
# Verwendung:
#   ./update.sh            # git pull, Images neu bauen, Container tauschen
#   ./update.sh --logs     # danach an die Logs anhaengen
#
# Was passiert:
#   1. git pull --ff-only   – nur Fast-Forward; bei lokalen Abweichungen bricht
#                             das Skript ab, statt still zu mergen
#   2. compose up --build   – Compose baut nur die Images neu, deren Quellen
#                             sich geaendert haben, und ersetzt die Container
#   3. Migrationen und Seed – laufen beim Backend-Start automatisch
#                             (DatenbankStart und Seed in Program.cs)
#   4. Health-Check         – wartet, bis das Backend ueber den Proxy antwortet
#   5. image prune          – raeumt die abgeloesten Image-Schichten weg
#
# Vorher eine Sicherung ziehen: ./backup.sh
#
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")"

FOLLOW_LOGS=false
for arg in "$@"; do
  case "$arg" in
    --logs) FOLLOW_LOGS=true ;;
    *)
      echo "Unbekannte Option: $arg" >&2
      echo "Verwendung: $0 [--logs]" >&2
      exit 1
      ;;
  esac
done

if [ ! -f .env ]; then
  echo "Keine .env gefunden. Erst die Installation einrichten (siehe README, Produktivbetrieb)." >&2
  exit 1
fi

if ! grep -Eq '^FQDN=.+' .env; then
  echo "FQDN ist in der .env nicht gesetzt - dieses Skript ist fuer den Produktivbetrieb gedacht." >&2
  exit 1
fi

COMPOSE=(docker compose -f docker-compose.yml -f docker-compose.prod.yml)

# --- Code holen ---------------------------------------------------------------
VORHER=$(git rev-parse --short HEAD)
echo "Hole den aktuellen Stand (bisher: $VORHER) ..."
git pull --ff-only
NACHHER=$(git rev-parse --short HEAD)

if [ "$VORHER" = "$NACHHER" ]; then
  echo "Bereits auf dem neuesten Stand ($NACHHER). Container werden trotzdem abgeglichen."
else
  echo "Aktualisiert: $VORHER -> $NACHHER"
  git --no-pager log --oneline "$VORHER..$NACHHER"
fi

# --- Bauen und tauschen ----------------------------------------------------------
echo "Baue geaenderte Images und tausche die Container ..."
"${COMPOSE[@]}" up -d --build --remove-orphans

# --- Health-Check abwarten --------------------------------------------------------
echo "Warte auf das Backend ..."
ATTEMPTS=60
until curl -sf http://localhost:8080/api/health >/dev/null 2>&1; do
  ATTEMPTS=$((ATTEMPTS - 1))
  if [ "$ATTEMPTS" -le 0 ]; then
    echo "Backend antwortet nach 2 Minuten nicht. Aktueller Status:" >&2
    "${COMPOSE[@]}" ps
    echo "Logs: ${COMPOSE[*]} logs backend" >&2
    exit 1
  fi
  sleep 2
done

# --- Aufraeumen ------------------------------------------------------------------
docker image prune -f >/dev/null

echo ""
echo "Fortissimo laeuft auf Stand $NACHHER:"
"${COMPOSE[@]}" ps
echo ""

if [ "$FOLLOW_LOGS" = true ]; then
  "${COMPOSE[@]}" logs -f
fi
