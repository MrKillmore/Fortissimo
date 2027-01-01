#!/usr/bin/env bash
#
# initial.sh — richtet Fortissimo erstmalig auf einem Ubuntu-Server ein:
# holt das Repository, legt die .env mit frischen Secrets an und sagt, was
# danach noch von Hand zu tun ist. Der Stack wird bewusst NICHT gestartet -
# vorher gehoeren SMTP-Zugang und Domainname geprueft.
#
# Das Skript liegt zwar im Repository, wird aber VOR dem Clone gebraucht.
# Deshalb einmal auf den Server bringen, z. B. vom eigenen Rechner aus:
#
#   scp initial.sh <user>@<server>:~/
#   ssh <user>@<server> 'bash ~/initial.sh'
#
# Verwendung auf dem Server:
#   bash initial.sh                          # klont nach ~/fortissimo
#   bash initial.sh /srv/fortissimo          # anderes Zielverzeichnis
#
# Was passiert:
#   1. git und Docker pruefen; Docker auf Wunsch ueber get.docker.com nachinstallieren
#   2. Repository klonen (HTTPS mit Personal Access Token, Scope "Code (Read)";
#      das Token wird ueber den Git-Credential-Store gemerkt, damit update.sh
#      spaeter ohne Rueckfrage ziehen kann)
#   3. .env aus .env.example anlegen, die JWT-Secrets und alle "change-me"-Werte durch Zufallswerte
#      ersetzen, FQDN und Administrator-Adresse abfragen
#   4. die restlichen Schritte ausgeben (SMTP, DNS, Firewall, Start)
#
set -euo pipefail

REPO_URL="${REPO_URL:-}"
ZIEL="${1:-$HOME/fortissimo}"

fehler() { echo "Fehler: $*" >&2; exit 1; }

# --- 1. Werkzeuge ----------------------------------------------------------------
command -v git >/dev/null 2>&1 || fehler "git fehlt. Installieren mit: sudo apt install -y git"
command -v openssl >/dev/null 2>&1 || fehler "openssl fehlt. Installieren mit: sudo apt install -y openssl"

if ! docker compose version >/dev/null 2>&1; then
  echo "Docker (mit Compose-Plugin) ist nicht installiert."
  read -r -p "Jetzt ueber https://get.docker.com installieren? [j/N] " antwort
  case "$antwort" in
    j|J|ja|Ja)
      curl -fsSL https://get.docker.com | sudo sh
      sudo usermod -aG docker "$USER"
      echo ""
      echo "Docker ist installiert. Die Gruppenmitgliedschaft gilt erst nach einem"
      echo "neuen Login - danach dieses Skript einfach noch einmal aufrufen."
      exit 0
      ;;
    *) fehler "Ohne Docker geht es nicht weiter." ;;
  esac
fi

if ! docker info >/dev/null 2>&1; then
  fehler "Docker laeuft, aber $USER darf es nicht benutzen. sudo usermod -aG docker $USER, dann neu einloggen."
fi

# --- 2. Repository -----------------------------------------------------------------
if [ -d "$ZIEL/.git" ]; then
  echo "In $ZIEL liegt bereits ein Repository - Clone wird uebersprungen."
else
  [ -e "$ZIEL" ] && fehler "$ZIEL existiert schon, ist aber kein Git-Repository."
  [ -n "$REPO_URL" ] || fehler "REPO_URL setzen: Adresse des Git-Repositorys."
  echo "Klone $REPO_URL nach $ZIEL ..."
  echo "Beim Passwort-Prompt das Personal Access Token (Scope: Code (Read)) eingeben."
  echo "Es wird im Git-Credential-Store gemerkt, damit update.sh spaeter ohne Rueckfrage zieht."
  git config --global credential.helper store
  git clone "$REPO_URL" "$ZIEL"
fi

cd "$ZIEL"
chmod +x update.sh backup.sh 2>/dev/null || true

# --- 3. .env ---------------------------------------------------------------------------
if [ -f .env ]; then
  echo ".env existiert bereits - wird nicht angefasst."
else
  cp .env.example .env

  # Jeden "change-me"-Platzhalter durch einen eigenen Zufallswert ersetzen.
  # Das Admin-Passwort bleibt kuerzer, es muss einmal von Hand eingetippt werden.
  setze() { sed -i.bak "s|^$1=.*|$1=$2|" .env && rm -f .env.bak; }
  for schluessel in POSTGRES_PASSWORD MINIO_ROOT_PASSWORD JWT_ACCESS_SECRET JWT_REFRESH_SECRET; do
    setze "$schluessel" "$(openssl rand -hex 32)"
  done
  ADMIN_PASSWORT=$(openssl rand -hex 8)
  setze SEED_ADMIN_PASSWORD "$ADMIN_PASSWORT"

  echo ""
  read -r -p "Oeffentlicher Domainname (ohne https://, z. B. fortissimo.verein.de): " FQDN
  read -r -p "E-Mail-Adresse des ersten Administrator-Kontos: " ADMIN_EMAIL
  read -r -p "Vereinsname fuer die Oberflaeche [Fortissimo]: " VEREINSNAME
  setze FQDN "$FQDN"
  setze SEED_ADMIN_EMAIL "$ADMIN_EMAIL"
  [ -n "$VEREINSNAME" ] && setze VEREINSNAME "$VEREINSNAME"
  # Der Entwicklungs-Posteingang existiert produktiv nicht; leer lassen zwingt zur Angabe.
  setze SMTP_HOST ""
  setze MAIL_ABSENDER "noreply@${FQDN:-fortissimo.local}"
  chmod 600 .env

  echo ""
  echo "Zugangsdaten des ersten Administrator-Kontos (stehen auch in der .env):"
  echo "  E-Mail:   $ADMIN_EMAIL"
  echo "  Passwort: $ADMIN_PASSWORT"
fi

# --- 4. Was noch fehlt ----------------------------------------------------------------------
cat <<TEXT

Einrichtung vorbereitet in $ZIEL. Vor dem ersten Start:

  1. .env oeffnen und den E-Mail-Versand eintragen:
       SMTP_HOST, SMTP_PORT, SMTP_SECURE, SMTP_USER, SMTP_PASSWORT
     (ohne SMTP_HOST startet das Backend nicht sinnvoll: Passwort-Reset und
     Erinnerungen laufen ueber Mail)
  2. DNS: der Name aus FQDN zeigt auf diesen Server
  3. Firewall: Ports 80 und 443 offen, z. B.
       sudo ufw allow 22 && sudo ufw allow 80 && sudo ufw allow 443 && sudo ufw enable
  4. Optional Web-Push: npx web-push generate-vapid-keys, Werte in die .env

Dann starten:

  cd $ZIEL
  docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d --build

Spaeter aktualisieren mit ./update.sh, sichern mit ./backup.sh (siehe README).
TEXT
