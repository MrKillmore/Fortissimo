# Fortissimo

Verwaltungssoftware für Spielmannszüge und Orchester: Mitglieder, Instrumente,
Notenarchiv, Ausrüstung, Proben, Termine und Zusagen, Kundenaufträge mit
Spielauftrag und Rechnung, E-Mail- und Push-Benachrichtigungen, Ausdrucke und
Statistiken. Oberfläche und Dokumente sind deutsch.

## Technik

ASP.NET Core (.NET 10), Blazor WebAssembly mit MudBlazor, PostgreSQL, ein Volume als
Dateiablage, Caddy als Reverse-Proxy. Alles läuft mit Docker Compose.

Die Dateianhänge liegen in einem Docker-Volume.

## Betreiben

Mit fertigen Docker-Images, ohne selbst zu bauen: [docker/README.md](docker/README.md).

## Aus dem Quellcode ausprobieren

```bash
cp .env.example .env
# In .env eigene Werte setzen. JWT_ACCESS_SECRET und JWT_REFRESH_SECRET sind leer
# und brauchen je ein Ergebnis von:  openssl rand -base64 32
docker compose --profile dev up -d --build
```

Danach läuft die Anwendung unter http://localhost:8080. Anmelden mit
`SEED_ADMIN_EMAIL` und `SEED_ADMIN_PASSWORD` aus der `.env`. E-Mails fängt im
Entwicklungsbetrieb Mailpit ab (http://localhost:8025).

Für den Betrieb im Internet kommt `docker-compose.prod.yml` dazu (HTTPS über Caddy).
`backup.sh` sichert Datenbank, Dateiablage und Konfiguration.

**Wer Fortissimo betreibt, ist selbst für den Schutz der gespeicherten
personenbezogenen Daten verantwortlich.**

## Lizenz

GNU AGPL 3.0 mit einer Zusatzerlaubnis für QuestPDF, siehe
[LICENSE](LICENSE) und [LICENSE-EXCEPTION.md](LICENSE-EXCEPTION.md).
Bestandteile anderer Urheber: [licenses/](licenses/THIRD-PARTY-NOTICES.md).

Die PDF-Erzeugung nutzt [QuestPDF](https://www.questpdf.com/license/) unter der
Community-Lizenz. Bitte prüfe, ob deine Organisation deren Bedingungen erfüllt.

Beiträge werden unter derselben Lizenz samt Zusatzerlaubnis angenommen.
