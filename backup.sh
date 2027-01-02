#!/usr/bin/env bash
#
# backup.sh — sichert alles, was sich NICHT aus dem Git-Stand herstellen laesst:
# die PostgreSQL-Datenbank (Dump), die Dateiablage (Anhaenge, erzeugte
# PDFs) und die Konfiguration (.env).
#
# Die .env gehoert zwingend dazu. Bis zum 2026-09-16 fehlte sie, und das Skript
# behauptete trotzdem, es sichere "den gesamten Zustand der Installation" - das war
# falsch. Datenbank-Passwort, JWT- und VAPID-Schluessel stehen nur dort;
# ohne sie sind Dump und Volume zwar vollstaendig, aber die Installation laesst sich
# nicht wieder in Betrieb nehmen. Genau das ist am 2026-09-16 passiert, als ein rsync
# ohne --exclude='.env' die produktive Fassung ueberschrieben hat: Die Daten waren
# unversehrt, die Zugaenge dazu weg.
#
# Verwendung:
#   ./backup.sh                  # sichert nach ./backups/
#   BACKUP_DIR=/mnt/sicherung ./backup.sh
#   BACKUP_TAGE=30 ./backup.sh   # aeltere Sicherungen laenger aufbewahren (Default 14)
#   BACKUP_ANZAHL=2 ./backup.sh  # nur die neuesten 2 behalten (auch als Zeile in .env)
#
# Ergebnis je Lauf (Zeitstempel im Namen):
#   backups/db-2026-09-05_0300.sql.gz      – pg_dump, einspielbar mit
#                                             gunzip -c ... | docker compose exec -T db psql -U <user> <db>
#   backups/dateien-2026-09-05_0300.tar.gz – Inhalt des Volumes dateien (ein Anhang
#                                             je Datei), zurueckspielen: ins Volume
#                                             entpacken
#   backups/env/.env-2026-09-05_0300        – Kopie der .env, zurueckspielen mit
#                                             cp backups/env/.env-<stempel> .env
#                                             (danach compose up -d --build)
#
# Nachts per cron, z. B. um 3 Uhr (crontab -e):
#   0 3 * * * /home/<user>/fortissimo/backup.sh >> /home/<user>/fortissimo/backups/backup.log 2>&1
#
# BEWUSST NICHT gesichert - damit die Luecken benannt sind statt still zu bestehen:
#  - Das Volume caddy-data (Let's-Encrypt-Zertifikat und ACME-Konto). Caddy holt
#    beides selbsttaetig und kostenlos neu; nur bei sehr vielen Neuaufbauten kurz
#    hintereinander greifen die Ratelimits von Let's Encrypt. Es haengt ausserdem am
#    prod-Overlay, das dieses Skript bewusst nicht kennt (siehe COMPOSE unten).
#  - Der Anwendungsstand selbst - der liegt im Git und im gebauten Image.
#
# Die Sicherung liegt danach auf demselben Server wie die Daten. Das schuetzt
# vor einem verunglueckten Update, nicht vor einem Plattenausfall - das
# Verzeichnis gehoert zusaetzlich auf eine andere Maschine (rsync, rclone).
#
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")"

BACKUP_DIR="${BACKUP_DIR:-./backups}"
BACKUP_TAGE="${BACKUP_TAGE:-14}"
STEMPEL=$(date +%F_%H%M)
# Optional: hoechstens so viele Sicherungen behalten. Aus der Umgebung, sonst aus der
# .env der Installation - so gilt es je Server, ohne dass das Skript abweicht.
BACKUP_ANZAHL="${BACKUP_ANZAHL:-$(sed -n 's/^BACKUP_ANZAHL=\([1-9][0-9]*\)[[:space:]]*$/\1/p' .env 2>/dev/null | tail -1)}"

# Ohne Overlay: die Dienste sind in beiden Betriebsarten gleich,
# und "exec" braucht ohnehin nur den laufenden Container.
COMPOSE=(docker compose)

mkdir -p "$BACKUP_DIR"
BACKUP_DIR=$(cd "$BACKUP_DIR" && pwd)

BACKEND=$("${COMPOSE[@]}" ps -aq backend)
if [ -z "$("${COMPOSE[@]}" ps -q db)" ] || [ -z "$BACKEND" ]; then
  echo "Die Container db und backend fehlen - nichts zu sichern." >&2
  exit 1
fi

# --- Konfiguration ----------------------------------------------------------------
# Zwei Abweichungen von den uebrigen Sicherungen, beide mit Absicht:
#  - Es wird nur geschrieben, wenn sich etwas geaendert hat. Die .env steht monatelang
#    still; ein Lauf je Nacht erzeugte sonst nur Rauschen.
#  - Sie faellt NICHT unter die Aufbewahrungsfrist. Sonst waere nach BACKUP_TAGE ohne
#    Aenderung wieder keine Kopie da - genau die Luecke, die das hier schliessen soll.
# Zuerst, weil es der billigste Teil ist und auch dann entstehen soll, wenn pg_dump
# oder das Volume-tar scheitern.
ENV_DIR="$BACKUP_DIR/env"
if [ -f .env ]; then
  mkdir -p "$ENV_DIR"
  chmod 700 "$ENV_DIR"
  LETZTE=$(find "$ENV_DIR" -maxdepth 1 -name '.env-*' -type f | sort | tail -1)
  if [ -z "$LETZTE" ] || ! cmp -s .env "$LETZTE"; then
    ENV_DATEI="$ENV_DIR/.env-$STEMPEL"
    cp .env "$ENV_DATEI"
    chmod 600 "$ENV_DATEI"
    echo "Konfiguration geaendert - gesichert nach $ENV_DATEI"
  else
    echo "Konfiguration unveraendert - $LETZTE gilt weiter."
  fi
else
  echo "WARNUNG: .env nicht gefunden - diese Sicherung ist unvollstaendig!" >&2
fi

# --- Datenbank ------------------------------------------------------------------
# Benutzer und Datenbankname liest pg_dump aus der Umgebung des Containers,
# so muss die .env hier nicht geparst werden.
DB_DATEI="$BACKUP_DIR/db-$STEMPEL.sql.gz"
DATEIEN_ARCHIV="$BACKUP_DIR/dateien-$STEMPEL.tar.gz"
# Ein abgebrochener Lauf hinterlaesst keine halben Dateien: Sie zaehlten sonst bei
# BACKUP_ANZAHL als neueste Sicherung und verdraengten eine vollstaendige.
trap 'rm -f "$DB_DATEI" "$DATEIEN_ARCHIV"' ERR
echo "Sichere die Datenbank nach $DB_DATEI ..."
"${COMPOSE[@]}" exec -T db sh -c 'pg_dump -U "$POSTGRES_USER" "$POSTGRES_DB"' \
  | gzip > "$DB_DATEI"

# --- Dateiablage ------------------------------------------------------------------
# --volumes-from haengt das Volume des Containers ein, ohne seinen vom
# Compose-Projektnamen abhaengigen Volume-Namen kennen zu muessen. Die Anwendung
# laeuft dabei weiter; ein Upload waehrend der Sicherung kann fehlen, mehr nicht.
echo "Sichere die Dateiablage nach $DATEIEN_ARCHIV ..."
docker run --rm \
  --volumes-from "$BACKEND" \
  -v "$BACKUP_DIR:/backup" \
  alpine:3.20 \
  tar czf "/backup/dateien-$STEMPEL.tar.gz" -C /data/dateien .

# --- Alte Sicherungen entfernen -----------------------------------------------------
# -maxdepth 1 laesst backups/env/ bewusst aus: Die Konfiguration soll nie verfallen.
# minio-*.tar.gz: Sicherungen von vor 4.3, sie laufen hier nach BACKUP_TAGE aus.
GELOESCHT=$(find "$BACKUP_DIR" -maxdepth 1 -type f \
  \( -name 'db-*.sql.gz' -o -name 'minio-*.tar.gz' -o -name 'dateien-*.tar.gz' \) \
  -mtime +"$BACKUP_TAGE" -print -delete | wc -l | tr -d ' ')

trap - ERR

# Nur die neuesten BACKUP_ANZAHL behalten. Der Zeitstempel im Namen sortiert zeitlich.
ZUVIEL=0
if [ -n "$BACKUP_ANZAHL" ]; then
  for muster in 'db-*.sql.gz' 'dateien-*.tar.gz'; do
    while IFS= read -r alt; do
      rm -f "$alt"
      ZUVIEL=$((ZUVIEL + 1))
    done < <(find "$BACKUP_DIR" -maxdepth 1 -type f -name "$muster" | sort -r | tail -n +$((BACKUP_ANZAHL + 1)))
  done
fi

echo ""
echo "Sicherung abgeschlossen ($STEMPEL):"
ls -lh "$DB_DATEI" "$DATEIEN_ARCHIV"
[ -n "${ENV_DATEI:-}" ] && ls -lh "$ENV_DATEI"
if [ "$GELOESCHT" -gt 0 ]; then
  echo "$GELOESCHT Sicherung(en) aelter als $BACKUP_TAGE Tage entfernt."
fi
if [ "$ZUVIEL" -gt 0 ]; then
  echo "$ZUVIEL Sicherungsdatei(en) ueber die neuesten $BACKUP_ANZAHL hinaus entfernt."
fi
