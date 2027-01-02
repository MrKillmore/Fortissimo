# Fortissimo mit fertigen Docker-Images betreiben

Gebraucht werden Docker mit Compose und vier Dateien aus diesem Repository:

```bash
mkdir fortissimo && cd fortissimo
basis=https://raw.githubusercontent.com/MrKillmore/Fortissimo/main
curl -fsSLO "$basis/docker/docker-compose.yml"
curl -fsSL "$basis/docker/.env.example" -o .env
curl -fsSLO "$basis/reverse-proxy/Caddyfile"
curl -fsSLO "$basis/backup.sh" && chmod +x backup.sh

# .env ausfüllen, dann:
docker compose up -d
```

Die Anwendung läuft dann unter http://localhost bzw. unter deiner Domain.
Für HTTPS müssen die Domain auf den Server zeigen und die Ports 80 und 443 erreichbar sein.

- **Aktualisieren:** `./backup.sh && docker compose pull && docker compose up -d`
- **Sichern:** `./backup.sh` sichert Datenbank, Dateien und `.env` nach `backups/`.

**Wer Fortissimo betreibt, ist selbst für den Schutz der gespeicherten personenbezogenen Daten
verantwortlich.** Die PDF-Erzeugung nutzt [QuestPDF](https://www.questpdf.com/license/) unter der
Community-Lizenz; bitte prüfe, ob deine Organisation deren Bedingungen erfüllt.
