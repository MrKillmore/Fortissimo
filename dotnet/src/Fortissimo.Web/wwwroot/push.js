// Web-Push im Browser: Service Worker anmelden, Abo anlegen und wieder loesen.
// Wortgleich zu frontend/src/lib/push.ts - nur die Aussenkanten sind anders, weil hier
// C# aufruft statt React.

function base64UrlZuBytes(base64Url) {
  const fuellung = '='.repeat((4 - (base64Url.length % 4)) % 4);
  const gewoehnlich = (base64Url + fuellung).replace(/-/g, '+').replace(/_/g, '/');
  const roh = atob(gewoehnlich);
  const bytes = new Uint8Array(roh.length);
  for (let i = 0; i < roh.length; i += 1) bytes[i] = roh.charCodeAt(i);
  return bytes;
}

export function unterstuetzt() {
  return 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
}

// Auf dem iPhone kommt Push ausschliesslich in der installierten App an - im Safari-Tab
// passiert nichts, und zwar ohne Fehlermeldung.
export function alsAppInstalliert() {
  return window.matchMedia('(display-mode: standalone)').matches || window.navigator.standalone === true;
}

export function istApple() {
  return /iPad|iPhone|iPod/.test(navigator.userAgent);
}

function zuAbo(abo) {
  if (!abo) return null;
  const json = abo.toJSON();
  return { endpoint: abo.endpoint, p256dh: json.keys?.p256dh ?? '', auth: json.keys?.auth ?? '' };
}

// Ein Abo ist an den VAPID-Schluessel gebunden, mit dem es angelegt wurde. Wechselt der
// Schluessel auf dem Server, lehnt der Push-Dienst jede Meldung an das alte Abo ab - im
// Browser besteht es aber unveraendert weiter. Ohne diese Pruefung meldete die Oberflaeche
// deshalb weiterhin "Dieses Geraet bekommt Meldungen", und es kam nie wieder etwas an.
function passtZumSchluessel(abo, vapidSchluessel) {
  const roh = abo?.options?.applicationServerKey;
  // Kennt der Browser `options.applicationServerKey` nicht, laesst sich nichts pruefen.
  // Dann gilt das Abo als gueltig: Ein dauerhaftes "nicht angemeldet" waere schlimmer -
  // der Benutzer koennte es durch kein Zutun je wieder loswerden.
  if (!roh) return true;
  const soll = base64UrlZuBytes(vapidSchluessel);
  const ist = new Uint8Array(roh);
  return ist.length === soll.length && ist.every((b, i) => b === soll[i]);
}

export async function bestehendesAbo() {
  if (!unterstuetzt()) return null;
  const registrierung = await navigator.serviceWorker.getRegistration();
  return zuAbo((await registrierung?.pushManager.getSubscription()) ?? null);
}

// Getrennt von `bestehendesAbo`, nicht dort eingebaut: Die Oberflaeche muss die beiden
// Faelle "gar kein Abo" und "Abo auf einem alten Schluessel" auseinanderhalten koennen -
// im zweiten liegt noch ein toter Endpunkt beim Server, der abgeraeumt gehoert.
export async function aboPasstZumSchluessel(vapidSchluessel) {
  if (!unterstuetzt()) return false;
  const registrierung = await navigator.serviceWorker.getRegistration();
  const abo = (await registrierung?.pushManager.getSubscription()) ?? null;
  return abo !== null && passtZumSchluessel(abo, vapidSchluessel);
}

export async function abonniere(vapidSchluessel) {
  const erlaubnis = await Notification.requestPermission();
  if (erlaubnis !== 'granted') {
    throw new Error('Ohne deine Erlaubnis kann der Verein keine Meldungen aufs Gerät schicken.');
  }
  await navigator.serviceWorker.register('/sw.js');
  const registrierung = await navigator.serviceWorker.ready;
  const vorhanden = await registrierung.pushManager.getSubscription();
  if (vorhanden) {
    if (passtZumSchluessel(vorhanden, vapidSchluessel)) return zuAbo(vorhanden);
    // Ein Abo laesst sich nicht auf einen neuen Schluessel umschreiben - es muss erst weg,
    // sonst gaebe `subscribe()` schlicht das alte zurueck und nichts aendert sich.
    await vorhanden.unsubscribe();
  }
  return zuAbo(
    await registrierung.pushManager.subscribe({
      // Ohne diese Zusage lehnen die Browser das Abo ab: Jede Meldung muss dem Nutzer
      // auch angezeigt werden, stille Nachrichten sind nicht erlaubt.
      userVisibleOnly: true,
      applicationServerKey: base64UrlZuBytes(vapidSchluessel),
    }),
  );
}

export async function kuendige() {
  const registrierung = await navigator.serviceWorker.getRegistration();
  const abo = await registrierung?.pushManager.getSubscription();
  if (abo) await abo.unsubscribe();
}
