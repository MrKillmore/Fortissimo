// Blazor kann keine Datei zum Speichern anbieten - das geht nur ueber einen Blob und
// einen Anker, den wir selbst ausloesen.
export function speichere(dateiname, base64, mimeTyp) {
  const bytes = Uint8Array.from(atob(base64), (z) => z.charCodeAt(0));
  const adresse = URL.createObjectURL(new Blob([bytes], { type: mimeTyp }));
  const anker = document.createElement('a');
  anker.href = adresse;
  anker.download = dateiname;
  document.body.appendChild(anker);
  anker.click();
  document.body.removeChild(anker);
  // Erst freigeben, wenn der Browser den Blob gelesen hat.
  setTimeout(() => URL.revokeObjectURL(adresse), 10000);
}

// Vorschau: Objektadresse erzeugen und wieder freigeben. Getrennt von `speichere`,
// weil die Adresse hier NICHT nach zehn Sekunden verfaellt - das Fenster zeigt sie,
// solange es offen ist, und gibt sie beim Schliessen selbst zurueck. Ein Zeitgeber
// waere hier falsch: Wer ein Video ansieht, haette nach zehn Sekunden ein schwarzes
// Bild.
export function objektadresse(base64, mimeTyp) {
  const bytes = Uint8Array.from(atob(base64), (z) => z.charCodeAt(0));
  return URL.createObjectURL(new Blob([bytes], { type: mimeTyp }));
}

export function gibFrei(adresse) {
  URL.revokeObjectURL(adresse);
}
