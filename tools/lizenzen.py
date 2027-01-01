#!/usr/bin/env python3
"""Erzeugt die Liste licenses/THIRD-PARTY-NOTICES.md der ausgelieferten Pakete.

Nach jedem Paket-Update: erst `dotnet restore`, dann `python3 tools/lizenzen.py`.
Die Lizenzdateien der Pakete liegen nicht im Repository: Jedes Image sammelt sie
beim Bauen selbst ein (tools/lizenzen-sammeln.sh). licenses/texte/ enthält die
Standardtexte, die viele Pakete nicht selbst mitbringen.
"""
import glob
import json
import os
import re
import html

WURZEL = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
NUGET = os.path.expanduser('~/.nuget/packages')
ZIEL = os.path.join(WURZEL, 'licenses')
PROJEKTE = ['dotnet/src/Fortissimo.Api', 'dotnet/src/Fortissimo.Web']


def ausgelieferte_pakete():
    """Liefert {"Name/Version": Paketpfad} aller Pakete mit Laufzeit- oder Webdateien."""
    pakete = {}
    for projekt in PROJEKTE:
        with open(os.path.join(WURZEL, projekt, 'obj', 'project.assets.json')) as datei:
            assets = json.load(datei)
        for ziel in assets['targets'].values():
            for name, eintrag in ziel.items():
                if eintrag.get('type') != 'package':
                    continue
                laufzeit = any(not pfad.endswith('_._')
                               for art in ('runtime', 'native', 'runtimeTargets')
                               for pfad in eintrag.get(art, {}))
                paket = assets['libraries'][name]
                if laufzeit or any(f.startswith('staticwebassets/') for f in paket.get('files', [])):
                    pakete[name] = paket['path']
    return pakete


def angaben(ordner):
    """Liest Lizenz und Copyright aus der nuspec eines Pakets."""
    with open(glob.glob(ordner + '/*.nuspec')[0], encoding='utf-8-sig') as datei:
        nuspec = datei.read()
    lizenz = re.search(r'<license type="(\w+)"[^>]*>([^<]+)<', nuspec)
    inhaber = re.search(r'<copyright>([^<]*)<', nuspec) or re.search(r'<authors>([^<]*)<', nuspec)
    name = 'eigene Lizenz' if lizenz[1] == 'file' else lizenz[2]
    return name, html.unescape(inhaber[1]).strip() if inhaber else ''


def main():
    zeilen = []
    for name, pfad in sorted(ausgelieferte_pakete().items(), key=lambda p: p[0].lower()):
        paket, version = name.split('/')
        lizenz, inhaber = angaben(os.path.join(NUGET, pfad))
        seite = f'https://www.nuget.org/packages/{paket}/{version}'
        zeilen.append(f'| {paket} | {version} | {lizenz} | {inhaber} | [Paket]({seite}) |')

    with open(os.path.join(ZIEL, 'THIRD-PARTY-NOTICES.md'), 'w', encoding='utf-8') as datei:
        datei.write(KOPF + '\n'.join(zeilen) + '\n')
    print(len(zeilen), 'Pakete')


KOPF = """# Bestandteile Dritter

Fortissimo enthält Software und Schriften anderer Urheber. Deren Lizenzen gelten
unverändert weiter. Diese Datei wird mit `tools/lizenzen.py` erzeugt.

## Lizenztexte

- MIT: [texte/MIT.txt](texte/MIT.txt), mit dem je Paket unten genannten Rechteinhaber
- Apache 2.0: [texte/Apache-2.0.txt](texte/Apache-2.0.txt)
- PostgreSQL-Lizenz (Npgsql): [texte/PostgreSQL-Npgsql.txt](texte/PostgreSQL-Npgsql.txt)
- QuestPDF: eigene Lizenz, https://www.questpdf.com/license/community.html

In den Docker-Images liegen zusätzlich die Lizenz- und Hinweisdateien, die die
Pakete selbst mitbringen (Ordner `licenses/pakete/`).

Dieses Programm verwendet FreeType (© The FreeType Project, www.freetype.org) und
beruht in Teilen auf der Arbeit der Independent JPEG Group.

## Schriften

| Schrift | Verwendung | Lizenz |
|---|---|---|
| Roboto | PDF-Dokumente | [Apache 2.0](texte/Apache-2.0.txt), Copyright 2011 Google Inc. |
| Lato | in QuestPDF enthalten | [SIL OFL 1.1](texte/OFL-Lato.txt) |
| Inter | Oberfläche | [SIL OFL 1.1](texte/OFL-Inter.txt) |
| IBM Plex Mono | Oberfläche | [SIL OFL 1.1](texte/OFL-IBM-Plex.txt) |

## Basis-Images

Die Docker-Images bauen auf `mcr.microsoft.com/dotnet/aspnet` und `nginx:alpine`
auf. Deren Bestandteile bringen ihre eigenen Lizenzen mit; sie liegen in den
Images an den dort üblichen Stellen.

## Pakete

| Paket | Version | Lizenz | Rechteinhaber | Link |
|---|---|---|---|---|
"""

if __name__ == '__main__':
    main()
