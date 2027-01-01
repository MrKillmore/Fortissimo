#!/usr/bin/env python3
"""Erzeugt den Ordner licenses/ aus den Paketen, die API und Oberfläche ausliefern.

Nach jedem Paket-Update: erst `dotnet restore`, dann `python3 tools/lizenzen.py`.
Die Texte unter licenses/texte/ sind Originale der Herausgeber und bleiben unberührt.
"""
import glob
import json
import os
import re
import shutil
import html

WURZEL = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
NUGET = os.path.expanduser('~/.nuget/packages')
ZIEL = os.path.join(WURZEL, 'licenses')
PROJEKTE = ['dotnet/src/Fortissimo.Api', 'dotnet/src/Fortissimo.Web']
BEILAGE = re.compile(r'licen|notice|copying', re.I)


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
    name = 'eigene Lizenz, siehe Paketordner' if lizenz[1] == 'file' else lizenz[2]
    return name, html.unescape(inhaber[1]).strip() if inhaber else ''


def kopiere(quelle, ziel):
    os.makedirs(os.path.dirname(ziel), exist_ok=True)
    if os.path.isdir(quelle):
        shutil.copytree(quelle, ziel, dirs_exist_ok=True)
    else:
        shutil.copyfile(quelle, ziel)


def main():
    for unterordner in ('pakete', 'dotnet-runtime'):
        shutil.rmtree(os.path.join(ZIEL, unterordner), ignore_errors=True)

    zeilen = []
    for name, pfad in sorted(ausgelieferte_pakete().items(), key=lambda p: p[0].lower()):
        paket, version = name.split('/')
        ordner = os.path.join(NUGET, pfad)
        lizenz, inhaber = angaben(ordner)
        zeilen.append(f'| {paket} | {version} | {lizenz} | {inhaber} |')
        for beilage in os.listdir(ordner):
            if BEILAGE.search(beilage):
                kopiere(os.path.join(ordner, beilage), os.path.join(ZIEL, 'pakete', paket, beilage))

    laufzeit = sorted(glob.glob(NUGET + '/microsoft.netcore.app.runtime.mono.browser-wasm/10.*'))[-1]
    for beilage in ('LICENSE.TXT', 'THIRD-PARTY-NOTICES.TXT'):
        kopiere(os.path.join(laufzeit, beilage), os.path.join(ZIEL, 'dotnet-runtime', beilage))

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
- QuestPDF: eigene Lizenz samt Lizenzen der enthaltenen Bibliotheken (u. a. Skia,
  HarfBuzz, FreeType, libjpeg-turbo) unter [pakete/QuestPDF/](pakete/QuestPDF/)
- Weitere Hinweise der Herausgeber je Paket unter [pakete/](pakete/)
- .NET-Laufzeit im Browser: [dotnet-runtime/](dotnet-runtime/)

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

| Paket | Version | Lizenz | Rechteinhaber |
|---|---|---|---|
"""

if __name__ == '__main__':
    main()
