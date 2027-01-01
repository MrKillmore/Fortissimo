/*
 * Service Worker für Push-Meldungen.
 *
 * Bewusst schlank: Er zeigt die Meldung an und öffnet beim Antippen die richtige
 * Seite. Kein Zwischenspeichern von Seiten oder Daten — das wäre ein eigenes
 * Vorhaben mit eigenen Fallstricken (veraltete Stände, Speicherverwaltung).
 */

self.addEventListener('push', (event) => {
  let daten = {};
  try {
    daten = event.data ? event.data.json() : {};
  } catch {
    // Eine Meldung ohne verwertbare Nutzlast soll trotzdem etwas anzeigen,
    // statt stillschweigend zu verschwinden.
    daten = {};
  }

  const titel = daten.titel || 'Neue Nachricht';
  const optionen = {
    body: daten.text || '',
    // Ein Kennzeichen je Ziel: Mehrere Meldungen zur selben Sache ersetzen einander,
    // statt sich zu stapeln.
    tag: daten.ziel || 'fortissimo',
    renotify: true,
    data: { ziel: daten.ziel || '/' },
  };

  event.waitUntil(self.registration.showNotification(titel, optionen));
});

self.addEventListener('notificationclick', (event) => {
  event.notification.close();
  const ziel = (event.notification.data && event.notification.data.ziel) || '/';

  event.waitUntil(
    self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then((fenster) => {
      // Ein bereits offenes Fenster wiederverwenden, statt ein zweites zu öffnen.
      for (const f of fenster) {
        if ('focus' in f && 'navigate' in f) {
          return f.focus().then((geoeffnet) => geoeffnet.navigate(ziel));
        }
      }
      return self.clients.openWindow(ziel);
    }),
  );
});
