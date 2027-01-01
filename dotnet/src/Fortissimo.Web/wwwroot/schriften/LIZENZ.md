# Mitgelieferte Schriften

Beide Schriften stehen unter der **SIL Open Font License 1.1** und dürfen
deshalb mit der Anwendung ausgeliefert werden.

| Datei | Schrift | Urheber | Lizenz |
|---|---|---|---|
| `inter-400/500/600/700.woff2` | Inter | Rasmus Andersson | SIL OFL 1.1 — [OFL-Inter.txt](OFL-Inter.txt) |
| `plex-mono-400/500.woff2` | IBM Plex Mono | IBM Corp. | SIL OFL 1.1 — [OFL-IBM-Plex.txt](OFL-IBM-Plex.txt) |

Nur die **Latin**-Teilmenge, geholt über `cdn.jsdelivr.net/fontsource`.
Sie deckt Deutsch vollständig ab (ä ö ü ß) und kostet zusammen rund 126 KB.

**Warum mitgeliefert und nicht von Google Fonts geladen:** Die Anwendung ruft
zur Laufzeit keine fremden Server auf — weder für Schriften noch für sonst
etwas. Das war schon vor diesem Stand so entschieden (Kommentar in
`wwwroot/index.html`) und bleibt es; selbst ausliefern ist der Weg, der beides
erfüllt: die Schriften des Gestaltungskonzepts **und** keine Fremdaufrufe.

Beim Austausch gegen neue Fassungen: dieselben Dateinamen behalten, dann muss
`app.css` nicht angefasst werden.
