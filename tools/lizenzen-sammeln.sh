#!/bin/sh
# Sammelt beim Bauen eines Images die Lizenz- und Hinweisdateien aller geladenen
# NuGet-Pakete ein. Aufruf: lizenzen-sammeln.sh <zielordner>
set -eu

ziel=$1
mkdir -p "$ziel"
ziel=$(cd "$ziel" && pwd)
cd "${NUGET_PACKAGES:-$HOME/.nuget/packages}"

find . -type f \( -ipath '*licen*' -o -ipath '*notice*' -o -ipath '*copying*' \) ! -name '*.dll' |
while IFS= read -r datei; do
  mkdir -p "$ziel/$(dirname "$datei")"
  cp "$datei" "$ziel/$datei"
done

# Ohne Texte darf kein Image entstehen.
if [ -z "$(find "$ziel" -type f | head -n 1)" ]; then
  echo "Keine Lizenzdateien gefunden." >&2
  exit 1
fi
