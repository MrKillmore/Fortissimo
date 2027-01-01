#!/usr/bin/env bash
#
# docker-start.sh — baut und startet den kompletten Fortissimo-Docker-Stack
# (PostgreSQL, MinIO, Reverse-Proxy, .NET-Backend, Blazor-Oberflaeche).
#
# Verwendung:
#   ./docker-start.sh            # baut (falls nötig) und startet den Stack
#   ./docker-start.sh --build    # erzwingt einen kompletten Neu-Build der Images
#   ./docker-start.sh --logs     # startet und hängt danach an die Logs an
#   ./docker-start.sh --dev      # nimmt zusätzlich Mailpit mit (Compose-Profil "dev")
#
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")"

# --- .env sicherstellen -----------------------------------------------------
if [ ! -f .env ]; then
  echo "Keine .env gefunden – kopiere .env.example nach .env."
  cp .env.example .env
  echo "In .env muessen JWT_ACCESS_SECRET und JWT_REFRESH_SECRET gesetzt werden (sie sind leer)."
  echo "Je einen Wert erzeugen mit:  openssl rand -base64 32"
  echo "Danach die Passwoerter pruefen und das Skript erneut starten."
  exit 1
fi

# --- Optionen ----------------------------------------------------------------
FORCE_BUILD=false
FOLLOW_LOGS=false
DEV_PROFIL=false
for arg in "$@"; do
  case "$arg" in
    --build) FORCE_BUILD=true ;;
    --logs) FOLLOW_LOGS=true ;;
    --dev) DEV_PROFIL=true ;;
    *)
      echo "Unbekannte Option: $arg" >&2
      echo "Verwendung: $0 [--build] [--logs] [--dev]" >&2
      exit 1
      ;;
  esac
done

# --- Docker Compose Befehl ermitteln (v2 Plugin bevorzugt, v1 als Fallback) --
if docker compose version >/dev/null 2>&1; then
  COMPOSE=(docker compose)
elif command -v docker-compose >/dev/null 2>&1; then
  COMPOSE=(docker-compose)
else
  echo "Weder 'docker compose' noch 'docker-compose' gefunden. Bitte Docker installieren." >&2
  exit 1
fi

# Mailpit haengt am Compose-Profil "dev" und startet nur, wenn es angefordert wird.
if [ "$DEV_PROFIL" = true ]; then
  COMPOSE+=(--profile dev)
fi

# --- Bauen und starten ---------------------------------------------------------
if [ "$FORCE_BUILD" = true ]; then
  echo "Baue alle Images neu (--build) ..."
  "${COMPOSE[@]}" build --no-cache
fi

if [ "$DEV_PROFIL" = true ]; then
  echo "Starte den Stack (db, minio, proxy, backend, web, mailpit) ..."
else
  echo "Starte den Stack (db, minio, proxy, backend, web) ..."
fi
# --remove-orphans: der Dienst heisst seit v2.0.0 "web" statt "frontend"; ohne die
# Option bliebe der alte Container aus einer frueheren Fassung weiterlaufen.
"${COMPOSE[@]}" up -d --build --remove-orphans

# --- Health-Check abwarten ----------------------------------------------------
echo "Warte auf Backend-Health-Check ueber den Reverse-Proxy ..."
ATTEMPTS=30
until curl -sf http://localhost:8080/api/health >/dev/null 2>&1; do
  ATTEMPTS=$((ATTEMPTS - 1))
  if [ "$ATTEMPTS" -le 0 ]; then
    echo "Backend antwortet nach 30 Versuchen nicht. Aktueller Status:"
    "${COMPOSE[@]}" ps
    echo "Logs: ${COMPOSE[*]} logs backend"
    exit 1
  fi
  sleep 2
done

echo ""
echo "Fortissimo laeuft:"
"${COMPOSE[@]}" ps
echo ""
echo "  Verwaltung:        http://localhost:8080"
echo "  Anmeldung:         http://localhost:8080/anmelden"
echo "  Mitgliederbereich: http://localhost:8080/mein/termine"
echo "  API-Health:        http://localhost:8080/api/health"
echo ""

if [ "$FOLLOW_LOGS" = true ]; then
  "${COMPOSE[@]}" logs -f
fi
