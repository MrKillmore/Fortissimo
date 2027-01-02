# Changelog

Was sich je Version geändert hat, in der Anwendung zu sehen unter „Was ist neu".

**Diese Datei liest der Anwender, nicht der Entwickler.** Jeder Eintrag beschreibt,
was jemand bei seiner Arbeit merkt – keine Dateinamen, keine Befehle, keine Namen
von Bausteinen, Werkzeugen oder Technik. Was niemand merkt, steht hier nicht:
Umbauten hinter den Kulissen, Änderungen an der Dokumentation und Werkzeuge, die
nur beim Aufsetzen gebraucht werden, bekommen keinen Eintrag – und eine Version,
von der nichts übrig bleibt, keinen Abschnitt. Lücken in der Nummernfolge sind
deshalb normal.

`tools/release.sh` schlägt die Einträge aus den Commit-Nachrichten vor. Der
Vorschlag ist ein Entwurf und wird von Hand auf Anwendersprache gebracht.

## 4.3.3 – 2027-01-02

- **Nur für Betreiber:** Fertige Docker-Images machen den Betrieb ohne eigenes Bauen möglich
- **Nur für Betreiber:** Das Backend läuft nicht mehr mit Administratorrechten. Bei einer bestehenden Installation ist einmalig ein Befehl nötig, den das Programm beim Start nennt

## 4.3.2 – 2027-01-02

- **Nur für Betreiber:** Wer eine Version vor 4.3 einsetzt, aktualisiert zuerst auf 4.3.1, damit die hochgeladenen Dateien übernommen werden

## 4.3.1 – 2027-01-02

- **Dateivorschau in Safari, auf iPhone und iPad.** „Anzeigen“ zeigt PDF-Dateien wieder an, statt ein leeres Fenster zu öffnen

## 4.3.0 – 2027-01-02

- **Neue Dateiablage.** Fortissimo verwaltet hochgeladene Dateien jetzt selbst. Beim ersten Start nach dem Update werden die vorhandenen Dateien übernommen; an der Bedienung ändert sich nichts

## 4.2.9 – 2027-01-01

- **Übersichtlichere Formulare.** Bei Kunden, Mitgliedern, Terminen und den anderen Eingabeseiten sind die Abschnitte jetzt wie auf der Seite „Optionen“ durch Überschrift und Linie getrennt statt in Kästen gerahmt
- **Rechnungen lassen sich wieder sicher erzeugen.** In manchen Beständen fehlte die Dateikategorie „Rechnung“, dann schlug das Erzeugen fehl. Sie wird jetzt selbst angelegt
- **Auswahlfelder mit Suche** öffnen sich beim Anklicken, Tippen oder mit der Pfeiltaste, nicht mehr schon beim Weiterspringen mit der Tabulatortaste

## 4.2.8 – 2027-01-01

- **Kunden lassen sich löschen.** Auf der Kundenseite gibt es dafür den Knopf „Löschen“. Solange ein Termin des Kunden noch offen ist (angefragt, Verfügbarkeit wird geklärt oder bestätigt), geht das nicht, und die Termine werden genannt
- **Die Vereinsgeschichte bleibt.** Die Termine eines gelöschten Kunden behalten dessen Namen, Rechnungen und Spielaufträge bleiben erhalten und liegen danach beim Termin. Anschrift und Kontaktdaten sind weg, und neue Rechnungen oder Spielaufträge lassen sich für diese Termine nicht mehr erzeugen

## 4.2.7 – 2026-12-29

- **Aus „Vereinsdaten“ wird „Optionen“.** Die Seite steht jetzt im Menü unter „Admin“ und hat die Register Vereinsdaten, Texte (mit der Fußzeile), Dateien und Optionen. Die Verwaltung kann dort alles lesen, ändern darf nur noch der Administrator – auch die Dateien des Vereins
- **Jubiläumsjahre selbst festlegen.** Unter Optionen lassen sich bis zu fünf Jahre eintragen, nach denen ein Mitglied in der Jubiläumsliste erscheint. Voreingestellt sind wie bisher 5, 10, 25 und 50
- **Zusätzlicher Schutz im Browser.** Die Anwendung lässt sich nicht mehr in fremde Internetseiten einbetten

## 4.2.6 – 2026-12-29

- **Ein einzelnes Jahr im Statistik-Überblick.** Unter den Gesamtzahlen stehen jetzt Termine, Einnahmen, Zusagequote, nicht Erschienene sowie Ein- und Austritte eines Jahres. Vorgewählt ist das laufende Jahr, andere lassen sich auswählen. Die Überschriften der Seite sind deutlicher abgesetzt
- **Die Statistik zählt nur noch, was stattgefunden hat.** Gezählt werden Termine, die „durchgeführt“ oder „abgeschlossen“ sind. Einnahmen zählen, wenn eine Rechnung gestellt ist oder der Termin abgeschlossen wurde. **Dadurch ändern sich Zahlen gegenüber bisher**, vor allem die Einnahmen: Stornierte und künftige Termine sind nicht mehr enthalten
- **Von der Quote zu den Terminen.** In der Zuverlässigkeits-Statistik führt ein Klick auf einen Namen zu den Zusagen, aus denen die Zahl berechnet ist. Dort lässt sich zum vorigen und nächsten Mitglied blättern und jeder Termin öffnen; „Zurück“ führt wieder in die Liste
- **Größtes zuerst.** Einnahmen je Terminart, die Zusagequoten je Mitglied, „Zugesagt, aber nicht erschienen“ und die Genres im Notenarchiv sind absteigend sortiert

## 4.2.5 – 2026-12-20

- **Dateien hochladen ist übersichtlicher.** Statt eines kleinen Knopfes gibt es jetzt ein großes Feld: Dateien lassen sich hineinziehen oder per Klick auswählen. Die gewählten Dateien stehen in einer eigenen Zeile darunter. Sie können auch nacheinander hineingezogen oder ausgewählt werden – sie sammeln sich, und jede lässt sich über das Kreuz am Namen wieder entfernen. Solange noch keine Kategorie gewählt ist, ist das Feld „Kategorie“ rot – so sieht man sofort, warum sich „Hochladen“ noch nicht anklicken lässt

## 4.2.3 – 2026-12-19

- **Mehrere Dateien auf einmal hochladen.** Beim Hochladen von Dateien lassen sich jetzt mehrere auf einmal auswählen (bis zu 50). Sie bekommen alle dieselbe Kategorie. Der Knopf zeigt, wie weit es ist („Lade hoch: 3 von 12“). Scheitert eine Datei, etwa weil sie zu groß ist, werden die übrigen trotzdem hochgeladen, und am Ende steht, welche nicht angekommen ist und warum. Das gilt überall, wo man Dateien hochlädt: bei Mitgliedern, Terminen, Kunden, Musikstücken und im Bereich „Dateien hochladen“

## 4.2.2 – 2026-12-19

- **Erinnerungen einstellbar.** Im Zeitplan lässt sich beim Lauf „Erinnerungen“ einstellen, wie oft Mitglieder an noch nicht beantwortete Termine erinnert werden. Es gibt drei Abstände in Tagen: solange die Antwortfrist noch weit weg ist, wenn sie näher kommt und kurz davor. Zwei Grenzen legen fest, ab wann welcher Abstand gilt; die obere muss größer sein als die untere, sonst weist die Seite die Eingabe mit einem Hinweis ab. **Nach dem Update wird zunächst häufiger erinnert als bisher:** alle 7 Tage, ab 90 Tagen vor der Frist alle 3 Tage und im letzten Monat vor der Frist täglich (bisher alle 42, 14 und 7 Tage). Wer es ruhiger möchte, trägt dort andere Abstände ein
- **Erinnerung vor dem Termin abschaltbar.** Die Nachricht drei Tage vor dem Termin an alle, die zugesagt haben, lässt sich im selben Zeitplan ein- und ausschalten. Ab Werk bleibt sie an

## 4.2.1 – 2026-11-12

- **Termine löschen.** Ein falsch oder doppelt erfasster Termin lässt sich jetzt löschen: Auf der Terminseite gibt es oben den Knopf „Löschen“. Vor dem Löschen steht in einer Rückfrage, was mit verschwindet – die Zusagen, die Anwesenheiten, ein vorhandener Spielauftrag und Dateien, die nur an diesem Termin hängen. Dateien, die auch an anderer Stelle hängen, bleiben dort erhalten. Gelöscht wird endgültig. Nicht gelöscht werden kann ein Termin, zu dem es eine Rechnung gibt, und ein Termin im Status „Abgeschlossen“; dann fehlt der Knopf. Wer einen abgeschlossenen Termin ohne Rechnung löschen will, setzt zuerst einen anderen Status. Das Löschen wird im Ereignisprotokoll vermerkt
- **Vorabbenachrichtigung.** Im Reiter „Zusagen“ eines Termins gibt es den Knopf „Vorabbenachrichtigung senden“. Er schickt allen Mitgliedern, für die an diesem Termin eine Zusage angelegt wurde, eine Nachricht per Push und E-Mail – egal, ob sie schon geantwortet haben. Auf der Seite lässt sich ein eigener Vortext voranstellen; darunter stehen wie in der Erinnerung Termin, Datum, Treffpunkt und Auftritt. Vorher zeigt eine Vorschau den Text und die Zahl der Empfänger. Es ist eine reine Information ohne Antwortlink; die Erinnerungen laufen unverändert weiter. Die Nachricht lässt sich beliebig oft senden, etwa wenn sich Zeit oder Treffpunkt ändern. Bei einem stornierten Termin und bei einem Termin ohne Zusagen ist sie nicht möglich

## 4.2.0 – 2026-11-01

- **Jubiläen.** Auf der Seite „Mitglieder“ gibt es den Knopf „Jubiläen“: Er zeigt, wer in diesem und im nächsten Jahr 5, 10, 25 oder 50 Jahre im Verein ist, mit Eintrittsdatum. Berücksichtigt werden aktive Mitglieder mit Eintrittsdatum und ohne Austritt. Die Liste lässt sich ausdrucken
- **Termine prüfen.** Auf der Seite „Termine“ gibt es neben „Agenda“ und „Tabelle“ die Ansicht „Prüfen“. Sie zeigt vergangene Termine, die noch nicht abgeschlossen sind, und was jeweils fehlt: der Status ist noch nicht „Durchgeführt“, es sind keine Anwesenheiten gepflegt, die Rechnung fehlt (bei Terminen mit Preis) oder die Rechnung ist weder bezahlt noch storniert. Ein Klick öffnet den Termin, und „Zur Liste“ führt wieder in die Prüfansicht zurück. Mit dem Schalter „Ohne Anwesenheit“ sieht man nur die durchgeführten Termine, bei denen Anwesenheiten fehlen
- **Neuer Terminstatus „Abgeschlossen“.** Ein Termin gilt als abgeschlossen, wenn er durchgeführt ist, Anwesenheiten gepflegt sind und eine Rechnung (sofern es einen Preis gibt) bezahlt oder storniert ist. Das setzt das System selbst, sobald alles zutrifft – auch wenn ein Kunde schon vor dem Auftritt bezahlt hat: Dann schließt sich der Termin ab, sobald er auf „Durchgeführt“ gesetzt wird. Der Status lässt sich auch von Hand setzen und ändern. Abgeschlossene Termine erscheinen nicht mehr in der Prüfliste und zählen in allen Auswertungen wie durchgeführte Termine
- **Alte Termine gesammelt abschließen.** In der Prüfansicht lassen sich Termine markieren und mit „Als abgeschlossen markieren“ auf einmal abschließen – gedacht für ältere Termine, die nie über Rechnung und Anwesenheit verwaltet wurden
- **Listen auf dem Telefon.** Lange Texte in Tabellen werden in der Kartenansicht jetzt umgebrochen und ragen nicht mehr über den Rand

## 4.1.1 – 2026-11-01

- **Hinweis auf „Was ist neu“.** Nach einer neuen Version landet jeder beim ersten Öffnen der App direkt auf „Was ist neu“ und sieht so, was sich geändert hat. Danach kommt die Seite nicht mehr von selbst – erst wieder mit der nächsten Version. Das gilt für jeden Benutzer einzeln, egal an welchem Gerät
- **Zeitplan: Uhrzeit änderbar.** Beim Ändern der Uhrzeit eines automatischen Laufs kam bisher immer „Bitte eine Uhrzeit eintragen“, eine Änderung war nicht möglich. Die Uhrzeit wird jetzt als Text eingetragen (zum Beispiel 18:30; auch 7:00 oder 7.00 werden verstanden)

## 4.1.0 – 2026-11-01

- **Zeitplan der automatischen Läufe.** Unter „Verwaltung → Admin → Zeitplan“ (nur für Administratoren) stehen jetzt alle automatischen Läufe: die Erinnerungen, die Geburtstagsmail sowie das Aufräumen alter Nachrichten und des Protokolls. Zu jedem Lauf steht, was er tut, wann er das nächste Mal läuft und wann und mit welchem Ergebnis er zuletzt gelaufen ist
- **Lauf ein- und ausschalten, Zeiten selbst festlegen.** Mit dem Schalter „Aktiviert“ wird ein Lauf an- oder abgeschaltet. Über „Ändern“ lässt sich einstellen, wann er läuft: täglich, an bestimmten Wochentagen, einmal im Monat (am 1. bis 28. Tag) oder alle paar Stunden – jeweils mit Uhrzeit, in normaler Sprache und ohne Fachbegriffe. Die Änderung gilt sofort, ein Neustart ist nicht nötig. Verpasste Läufe werden nicht nachgeholt
- **Lauf sofort starten.** „Jetzt ausführen“ startet einen Lauf auf Wunsch gleich, auch wenn er abgeschaltet ist; vorher fragt die App nach. Bei den Erinnerungen und der Geburtstagsmail werden dabei echte Mails verschickt
- **Neue Versionen kommen auch auf dem iPad an.** Der Fehler, dass das iPad nach einem Update an der alten Fassung der App festhielt, ist an der Wurzel behoben: Jede neue Fassung wird jetzt unter neuem Namen ausgeliefert und lässt sich nicht mehr aus dem Zwischenspeicher des Geräts bedienen. Wer die neue Fassung auf dem iPad noch nicht sieht, öffnet die Seite einmal in einem privaten Tab oder löscht in den Safari-Einstellungen die Websitedaten dieser Seite – danach ist das nicht mehr nötig

## 4.0.13 – 2026-10-31

- **Neue Versionen kommen sofort an.** Nach einem Update hielt vor allem das iPad zeitweise an der alten Fassung der App fest, auch nach dem Neuladen – neue Knöpfe wie „Drucken“ auf der Terminseite fehlten dann. Die App holt sich jetzt bei jedem Öffnen die aktuelle Fassung. Wer sie auf dem iPad noch nicht sieht, öffnet die Seite einmal in einem privaten Tab oder löscht in den Safari-Einstellungen die Websitedaten dieser Seite

## 4.0.12 – 2026-10-31

- **Terminliste drucken.** In der App gibt es auf der Seite „Termine“ jetzt oben rechts den Knopf „Drucken“. Er zeigt die eigenen Termine als Liste mit Datum, Treffpunkt, Auftrittsort und der eigenen Antwort; sie lässt sich ausdrucken oder herunterladen. Termine, für die man ein Kind angemeldet hat, stehen mit dem Namen des Kindes darin

## 4.0.10 – 2026-10-15

- **Geburtstage per Mail.** Jeden Morgen um 7 Uhr bekommt die Verwaltung eine Mail, wenn ein aktiver Spieler Geburtstag hat — mit Namen, Alter und einem Link zum Mitglied. Wer selbst Geburtstag hat, steht in seiner eigenen Mail nicht drin; ist er das einzige Geburtstagskind, bekommt er an dem Tag keine. Gibt es kein Verwaltungskonto, geht die Mail an die Administratoren

## 4.0.8 – 2026-10-03

- **Ein Termin lässt sich ins nächste Jahr kopieren.** Im geöffneten Termin steht dafür „Ins nächste Jahr": Der neue Termin übernimmt Bezeichnung, Terminart, Kunde, Preis, Orte, Zeiten, Ablaufplan und Mindestbesetzung und liegt ein Jahr später **am selben Wochentag** — aus einem Sonntagsumzug wird wieder ein Sonntagsumzug. Er gilt zunächst als **angefragt** und muss bestätigt werden
- **Zusagen werden dabei nicht übernommen**, ebenso wenig Dateien, Spielauftrag und Rechnung — die gehören zum alten Termin
- Vor dem Kopieren wird gefragt und das neue Datum genannt

## 4.0.7 – 2026-10-03

- **Fortissimo startet jetzt auf allen Rechnern.** Auf Geräten, deren Browser auf eine andere Sprache als Deutsch, Englisch, Französisch, Italienisch oder Spanisch eingestellt war, blieb die Anwendung beim Laden hängen und zeigte nur noch „Ein Fehler ist aufgetreten" — betroffen waren vor allem Windows-Rechner. Die Oberfläche legt sich jetzt beim Start selbst auf Deutsch fest, unabhängig von der Spracheinstellung des Browsers

## 4.0.6 – 2026-09-20

- **Die Seitenleiste ist aufgeräumt und neu gruppiert.** Aus dreizehn Einträgen sind zehn geworden: Termine, Mitglieder, Probenplanung, Kunden, Notenarchiv, Kommunikation, Dateien, Stammdaten, Statistik und Admin. Unter **Stammdaten** stehen jetzt Schlüsseldaten, Instrumente, Terminarten, Ausrüstung und Vereinsdaten; unter **Admin** Benutzer und Protokoll — den sieht wie bisher nur, wer Administrator ist
- **„Profil“ und „Post“ stehen jetzt auch in der Seitenleiste.** Bisher kam man aus der Verwaltung nur über den Umweg „Mein Bereich“ dorthin

## 4.0.5 – 2026-09-20

- **Das Speichern einer Einzelprobe führt nicht mehr in „Mein Bereich“.** Wer im Probenplan eine Einzelprobe bearbeitete und speicherte, landete im Mitgliederbereich statt bei seiner Probenreihe. Jetzt bleibt das Formular stehen — wie bei allen anderen Formularen auch; der Weg zurück in die Reihe steht als Knopf darüber

## 4.0.4 – 2026-09-20

- **Auch die übrigen Listen merken sich jetzt, wie man sie verlassen hat.** Im Notenarchiv bleibt die Auswahl „Alle Stücke“ / „Im Repertoire“ stehen, bei den Zusagen eines Mitglieds das Jahr, und bei den Terminen Jahr **und** Ansicht — wer aus der Tabelle in einen Termin geht, landet beim Zurückspringen wieder in der Tabelle

## 4.0.3 – 2026-09-20

- **Im Dateibrowser lassen sich jetzt mehrere Dateien auf einmal anfassen.** Ankreuzen, dann erscheinen über der Liste drei Knöpfe: Kategorie ändern, Herunterladen und Löschen – jeweils für alle markierten zusammen. Beim Herunterladen von zwanzig Dateien oder mehr wird vorher gefragt
- **Die gewählte Kategorie bleibt stehen**, wenn man eine Datei öffnet und zurückkommt. Bisher stand der Filter danach wieder auf „Alle“
- **Eine eigene Fußzeile für Spielauftrag und Rechnung.** Unter Vereinsdaten → Briefkopf lässt sich ein Text hinterlegen, der im Fuß dieser beiden Schreiben erscheint. Die Angaben zu Vertretung, Steuer und Bank bleiben darüber stehen; auf Listen und Stammblättern erscheint die Fußzeile nicht
- **Die Besetzungsübersicht am Termin zeigt auch die tatsächliche Anwesenheit.** Neben „zugesagt“, „abgesagt“ und „offen“ steht jetzt, wie viele wirklich gekommen sind

## 4.0.2 – 2026-09-19

- **„Zur Liste“ führt wieder dorthin zurück, wo man war.** Wer von der zweiten Seite einer Liste in einen Datensatz ging, stand danach wieder am Anfang – das betraf jede Liste, auffallen konnte es nur bei den langen
- **Auch die Sortierung bleibt erhalten.** Sie ging beim selben Weg verloren, nur unauffälliger
- Ebenso die Einstellung **„Zeilen pro Seite“**

## 4.0.0 – 2026-09-19

- **Neuer Mitgliedsstatus „ausgetreten“.** Wer den Verein verlassen hat, wird nicht länger als passives Mitglied geführt – bisher war das so, weil das alte System diesen Status gar nicht kannte. Von 63 „passiven“ Mitgliedern waren 46 in Wahrheit ausgetreten
- **Beim Einspielen dieser Fassung werden alle Mitglieder mit Austrittsdatum einmalig umgestellt.** Danach gehört der Status zur Pflege dazu: Wer ein Austrittsdatum einträgt, setzt bitte auch den Status – das Formular weist darauf hin
- Damit sagt „passiv“ wieder das, was es meint

## 3.1.55 – 2026-09-19

- **Jedes Formular hat jetzt oben einen Pfeil zurück zur Liste**
- **Speichern bleibt im Formular stehen**, statt in die Liste zu springen – wer weiterarbeiten will, kann das. Beim Anlegen geht es weiterhin weiter, und zwar zum neu angelegten Datensatz
- **Auswahlfelder sind sortiert** – nach der gepflegten Reihenfolge, sonst alphabetisch
- In der Mitgliederliste ist der erste Mitgliedsstatus vorbelegt; „Alle" bleibt wählbar

## 3.1.53 – 2026-09-19

- **Die Mitgliederliste wird jetzt über ein Auswahlfeld eingegrenzt** statt über feste Schalter. „Alle" ist die Voreinstellung, und jeder Mitgliedsstatus lässt sich wählen – auch ein neu angelegter
- **Noten lassen sich ansehen und anhören, ohne sie herunterzuladen.** Ein Klick auf das Augensymbol zeigt die Datei im Fenster
- **Stücke des Repertoires sind in der Notenliste hervorgehoben**

## 3.1.52 – 2026-09-19

- **Neu im Mitgliederbereich: die Noten.** Jedes Mitglied kann das Notenarchiv durchsuchen und die hinterlegten Noten herunterladen. Hochladen und Ändern bleiben der Verwaltung vorbehalten
- **Die Reiterleiste passt wieder aufs Telefon.** „Nachrichten" heißt jetzt „Post", und auf schmalen Geräten steht die Beschriftung unter dem Symbol statt daneben

## 3.1.51 – 2026-09-19

- **Listen kommen zurück, wie man sie verlassen hat.** Wer aus einer Liste heraus einen Datensatz öffnet und zurückgeht, steht wieder auf derselben Seite, mit derselben Suche, Sortierung und Vorauswahl – bisher fing jede Ansicht wieder von vorn an
- **Der Mitgliedsstatus lässt sich jetzt auswählen**, statt nur über feste Schalter: Ein neu angelegter Status ist sofort als Filter verfügbar, mit der Anzahl daneben
- **Neu: die Ämterverteilung zum Ausdrucken.** Je Amt, wer es innehat – unbesetzte Ämter stehen mit drin, und die Liste umfasst den ganzen Bestand, nicht nur die gerade gefilterte Auswahl

## 3.1.50 – 2026-09-18

- **Das Handbuch gibt es jetzt als fertiges PDF** – mit Titelblatt, Inhaltsverzeichnis, Seitenzahlen und Schaubildern zum Terminablauf, zu den Zusagen und zu den automatischen Erinnerungen

## 3.1.49 – 2026-09-18

- **Neu: ein Handbuch für Anwender** – ein Teil für Mitglieder (Termine zu- und absagen, Proben, Profil, Benachrichtigungen) und einer für die Verwaltung (Termine, Zusagen, Abrechnung, Mitglieder, Proben, Nachrichten)

## 3.1.48 – 2026-09-18

- **Auswahlfelder zeigen wieder alle Einträge.** Wo eine lange Liste zur Wahl stand – etwa die Mitglieder beim Anlegen eines Benutzers –, waren nur die ersten zehn zu sehen, ohne Hinweis darauf, dass es mehr gibt
- **Beim Anlegen eines Benutzers stehen nur noch aktive Mitglieder zur Auswahl.** Ausgetretene machten die Liste fast doppelt so lang; beim Bearbeiten bleibt ein bereits zugeordnetes Mitglied weiterhin wählbar

## 3.1.47 – 2026-09-18

- **Beim Anlegen eines Benutzerkontos wird die E-Mail-Adresse aus dem Mitglied vorgeschlagen.** Wer ein Mitglied auswählt, bekommt dessen hinterlegte Adresse ins Feld – überschreiben geht jederzeit, und eine selbst eingetippte Adresse bleibt stehen

## 3.1.38 – 2026-09-18

- Alle Dateien liegen jetzt in einer einzigen Kategorie „Dokument"

## 3.1.36 – 2026-09-18

- **Uhrzeiten können nicht mehr still um zwei Stunden verrutschen.** Wann etwas angelegt oder geändert wurde, wird jetzt unabhängig davon festgehalten, wie der Server eingestellt ist
- Die Vereinsdaten lassen sich nicht mehr versehentlich doppelt anlegen

## 3.1.35 – 2026-09-18

- **Die Filterschalter sehen jetzt überall gleich aus.** Im Protokoll waren „Alle Stufen / Hinweis / Warnung / Fehler" anders gezeichnet als dieselben Schalter bei den Mitgliedern oder im Notenarchiv

## 3.1.34 – 2026-09-18

- **Eine gelöschte Kundenakte, Probe oder Rechnung nimmt ihre Dateiverweise jetzt mit.** Bisher blieb ein Eintrag zurück, der ins Leere führte – zu sehen war er nur in der Gesamtliste unter „Dateien". Die Dateien selbst bleiben erhalten und liegen danach unter „Dokumente"

## 3.1.33 – 2026-09-18

- **Die Seiten im Mitgliederbereich haben jetzt dieselbe Überschrift wie die Verwaltung** – im weißen Kasten statt lose auf dem grauen Grund. Sieben Seiten sahen bisher anders aus als der Rest, obwohl derselbe Benutzer sie nacheinander sieht
- **Der Kasten „Kategorie“ auf der Stammdaten-Seite ist weg.** Die Kategorien stehen jetzt frei über der Liste wie die Reiter in der Statistik
- **Der Jahresfilter bei den Zusagen eines Mitglieds steht jetzt in der Werkzeugleiste**, neben dem Suchfeld – wie auf allen anderen Listen. Und ein Jahr ohne Zusagen ist keine Sackgasse mehr: Bisher verschwand mit der leeren Liste auch der Filter

## 3.1.27 – 2026-09-18

- **Ein gescheitertes Speichern wird jetzt auch vorgelesen.** Die Meldung stand in vierzehn von fünfzehn Formularen so im Markup, dass ein Vorleseprogramm sie überging – wer das Formular nicht sieht, erfuhr nicht, dass nichts gespeichert wurde
- **Und sie steht jetzt überall an derselben Stelle:** über den Knöpfen, wo man nach dem Klick auf „Speichern“ hinsieht. Bisher stand sie mal dort, mal am Kopf des Formulars

## 3.1.26 – 2026-09-18

- **Alle Eingabefelder sehen jetzt gleich aus** – gerahmt, mit dem Feldnamen im Rahmen. Bisher waren 96 der 118 Felder nur unterstrichen, und das wechselte mitten im Formular: Beim neuen Termin standen ein unterstrichenes Datum und ein unterstrichener Name über einem gerahmten Auswahlfeld

## 3.1.25 – 2026-09-17

- **Rechnung und Spielauftrag lassen sich jetzt löschen** – mit einem Knopf im Abrechnungsreiter des Termins. Danach lässt sich ein neuer erzeugen
- **Das Löschen nimmt immer beides mit:** Wer die PDF-Datei unter „Dateien“ löscht, löscht auch den Vorgang – und umgekehrt. Bisher blieb der Vorgang samt Status am Termin hängen, und ein neuer ließ sich nie mehr erzeugen
- Die Rückfrage nennt vorher Rechnungsnummer und Status, damit das Löschen einer versendeten Rechnung kein Versehen wird

## 3.1.24 – 2026-09-17

- **Bilder bekommen jetzt tatsächlich ihren Anzeigen-Knopf.** In 3.1.23 wurden sie zwar erkannt und das Fenster konnte sie darstellen – der Knopf fehlte trotzdem
- **Die Besetzung unter dem Termin passt jetzt aufs Telefon.** Sie schob bisher die ganze Seite seitwärts; lange Instrumentennamen brechen jetzt um, die Zahlen bleiben in einer Zeile und untereinander

## 3.1.23 – 2026-09-17

- **Der Anzeigen-Knopf richtet sich jetzt nach dem Dateityp, nicht nach der Endung im Namen.** Wer eine Datei umbenannt und dabei die Endung weggelassen hat – etwa „Spielauftrag unterschrieben“ –, konnte sie bisher nicht mehr ansehen, obwohl es ein PDF war
- **Bilder lassen sich jetzt ansehen.** GIF, PNG, JPEG und Co. bekamen bisher keinen Anzeigen-Knopf, obwohl jeder Browser sie darstellen kann
- **Beim Herunterladen wird die Endung ergänzt, wenn der Name keine hat.** Sonst landet eine Datei auf dem Rechner, die sich mit keinem Programm öffnen lässt

## 3.1.22 – 2026-09-17

- **Die Besetzung eines Termins ist jetzt eine schlichte Tabelle** – abgekürzte Spaltenköpfe, damit die Zahlen dicht am Instrumentennamen stehen, eine Linie unter dem Kopf und eine über der Summe, sonst keine Rahmen und keine farbigen Zeilen
- **Neu ist die Spalte „Max.“**: wie viele für diese Besetzung überhaupt zur Verfügung stehen – also alle, die zu diesem Termin gefragt wurden, ob sie nun schon geantwortet haben oder nicht. Ausdrücklich nicht alle Mitglieder mit passendem Instrument: Zu einer Vorstandssitzung ist ein anderer Kreis eingeladen
- **Und eine Summenzeile** über alle Zahlenspalten. Bei der Mindestanzahl zählen nur Zeilen mit hinterlegter Vorgabe mit – eine Zeile ohne ist keine Vorgabe von Null

## 3.1.21 – 2026-09-17

- **Die Besetzung eines Termins steht jetzt in einer Tabelle** – mit den Überschriften Instrument, Zugesagt, Abgesagt, Nicht beantw. und Mindestanzahl. Die Zahlen stehen sauber untereinander, statt mit der Länge des Instrumentennamens hin und her zu rutschen; wo keine Mindestanzahl hinterlegt ist, steht ein Gedankenstrich. Unterbesetzte Zeilen bleiben rot und sagen es weiterhin im Klartext

## 3.1.20 – 2026-09-17

- **Bestehende Terminarten starten mit der Vortragsart „Marsch".** Ohne Vortragsart rechnet die Besetzungsübersicht am Termin nicht – statt jede Terminart einzeln nachzupflegen, ist jetzt eine gesetzt. Was nicht passt, ändert man bei der Terminart; wo gar keine Besetzung sinnvoll ist, etwa bei einer Vereinsversammlung, nimmt man sie wieder heraus

## 3.1.19 – 2026-09-17

- **Abgesagte Termine erinnern und mahnen niemanden mehr.** Wer noch nicht geantwortet hatte, wurde bisher weiter an einen stornierten Auftritt erinnert – und wer zugesagt hatte, bekam wenige Tage vorher noch die Erinnerung samt Kalendereintrag. Wird eine Stornierung zurückgenommen, geht die Erinnerung weiterhin raus
- **Terminarten haben jetzt eine Vortragsart.** Damit steht zu jedem Termin fest, in welcher Besetzung er gespielt wird. Die Angabe ist freiwillig; wo sie fehlt, bleibt alles wie bisher
- **Unter den Stammdaten eines Termins steht jetzt die Besetzung** – je Instrument und Stimme, wie viele zugesagt, abgesagt und noch nicht geantwortet haben. Ist eine Mindestbesetzung hinterlegt, steht sie als Vergleichszahl daneben; wird sie nicht erreicht, ist die Zeile rot hervorgehoben und sagt es auch im Klartext. Solange die Terminart keine Vortragsart hat, sagt der Block das, statt zu raten

## 3.1.18 – 2026-09-16

- **Auch im Notenarchiv steht die Vorauswahl jetzt in der Zeile über der Liste**, der Kasten darüber ist weg – wie bei Mitgliedern, Dateien und Protokoll
- **Felder und Knöpfe stehen wieder auf einer Linie.** Der Kategoriefilter bei den Dateien und das Suchfeld im Protokoll waren höher als die Knöpfe daneben und saßen versetzt; bei den Terminen war der Knopf „Neuer Termin“ unnötig hoch
- **Zwischen den Bedienelementen ist jetzt überall derselbe Abstand.** Bisher klebten sie aneinander, und was Luft hatte, hatte sie zufällig

## 3.1.17 – 2026-09-16

- **Die Filterkästen über den Listen sind weg.** Auswahl, Ansicht, Kategorie und Filter standen bisher in einem eigenen Kasten mit Rahmen und Überschrift – der nahm mehr Platz ein als das, was darin stand. Sie stehen jetzt in der Zeile über der Liste, beim Suchfeld
- **Bei den Terminen** stehen Jahr und die Umschaltung zwischen Agenda und Tabelle oben rechts neben „Neuer Termin“, durch einen Strich davon getrennt
- **Bei den Mitgliedern** stehen Aktive, Passive, Aktive Spieler und Alle in der Zeile über der Liste, vor „Neues Mitglied“
- **Im Protokoll** stehen Suche, Stufen und Bereich in derselben Zeile – und sie bleiben jetzt auch dann bedienbar, wenn die Auswahl nichts ergibt. Bisher wäre man aus einer leeren Auswahl nur durch Neuladen der Seite herausgekommen
- **„Jetzt bereinigen“ steht in der Kommunikation jetzt oben neben der Überschrift**, wie im Protokoll – es betrifft den ganzen Bestand und nicht die angezeigte Liste
- **„Dateien“ ist in der Seitenleiste ein einziger Punkt** und führt zur Übersicht aller Dateien des Vereins. Der Knopf „Hochladen“ dort führt auf die Seite zum Hochladen, die vorher als zweiter Punkt danebenstand; ihr Kategoriefilter ist entfallen, denn dort wird nicht gesucht, sondern hochgeladen

## 3.1.16 – 2026-09-16

- **Das Notenarchiv hat eine Vorauswahl bekommen**: „Alle Stücke“ oder „Im Repertoire“, mit der Zahl der Stücke am Schalter. Was der Zug gerade spielt, stand bisher nur als Spalte da und war unter über tausend Stücken nur übers Sortieren zu finden
- **Die Vereinsdaten stehen jetzt untereinander wie alle anderen Formulare.** Dort standen die Felder als einzige nebeneinander und waren dadurch halb so breit; die Gruppen Anschrift, Steuer und Bankverbindung bleiben
- Die Knöpfe für Vorauswahlen — im Notenarchiv, bei den Mitgliedern und beim Umschalten zwischen Agenda und Tabelle — sehen jetzt genauso aus wie die Reiter in der Statistik: eckig mit abgerundeten Kanten und in derselben Höhe

## 3.1.15 – 2026-09-16

- **Mitglieds- und Kundenstammblatt.** Ein Blatt mit allem Wichtigen zu einer Person: Anschrift, Mitgliedschaft, Instrumente, Ämter, Probenreihen, ausgegebene Ausrüstung, Konfektionsgrößen und die Zusage- und Teilnahmequote. Beim Kunden stehen zusätzlich die bisherigen Auftritte mit Preis
- **Gedruckt wird für einen, für eine Auswahl oder für alle** — der Knopf steht auf der Seite des Mitglieds bzw. Kunden und über der jeweiligen Liste, wo die gerade gefilterte Menge zu Papier kommt. Abschnitte ohne Inhalt erscheinen gar nicht erst
- **Die Rechnungsnummer verweist jetzt auf den Termin.** Sie setzt sich aus der Terminnummer und einer dreistelligen laufenden Nummer zusammen — aus „3" wird „3782001". Damit die Nummer auffindbar bleibt, lässt sich in der Terminliste die Spalte „Nr." einblenden. Bestehende Rechnungen haben ihre Nummer nach derselben Regel bekommen
- **Die E-Mails für Spielauftrag und Rechnung sind änderbar.** Betreff und Text stehen unter Vereinsdaten → „Texte auf den Ausdrucken", vorbelegt mit dem bisherigen Wortlaut. Platzhalter wie `{termin}`, `{datum}` oder `{rechnungsnummer}` werden beim Versand eingesetzt; welche es gibt, steht unter dem Feld

## 3.1.14 – 2026-09-16

- **Spielauftrag und Rechnung passen jetzt in einen Fensterumschlag.** Die Anschrift stand bisher nicht an einer festen Stelle: Mit Logo rutschte sie nach unten, ohne Logo nach oben. Sie sitzt jetzt dort, wo die Norm für Geschäftsbriefe sie vorsieht — auch die Rücksendeangabe darüber, ohne die ein unzustellbarer Brief nicht zurückkommt
- **Das Vereinslogo darf größer sein.** Bisher war der Platz dafür so flach, dass ein quadratisches Logo winzig wirkte
- **Beim Drucken erscheint das PDF erst im Fenster, statt sofort im Download-Ordner zu landen.** Wer nur nachsehen wollte, ob die richtigen Spalten drin sind, sammelte dort bisher Dateien an. Der Knopf zum Behalten steht im Fenster
- **Das gezeigte PDF lässt sich von dort am Datensatz ablegen** — bei den Zusagen eines Termins, den Zusagen eines Mitglieds und der Anwesenheit einer Probe. Angehängt wird genau das Blatt, das zu sehen war
- **Vier weitere Listen haben jetzt einen Druckknopf**: Instrumente, Terminarten, Probenreihen und Kommunikation
- **Benutzerkonten lassen sich löschen.** Das zugeordnete Mitglied bleibt dabei bestehen und verliert nur seinen Zugang; Dateien und verschickte Nachrichten bleiben ebenfalls. Das eigene Konto und der letzte verbliebene Administrator lassen sich nicht löschen, und jede Löschung steht im Ereignisprotokoll

## 3.1.13 – 2026-09-16

- **Ein neuer Benutzer bekommt seine Zugangsdaten jetzt per E-Mail.** Bisher musste jeder neue Zugang persönlich mitgeteilt werden. Im Formular steht dafür der Haken „Zugangsdaten per E-Mail senden", vorbelegt mit *ja* — wer jemanden ohnehin trifft, wählt ihn ab
- **Verschickt wird ein Link, kein Passwort.** Die Person vergibt ihr Passwort damit selbst; ein Passwort in einer E-Mail bliebe dauerhaft im Postfach stehen. Der Link gilt sieben Tage und lässt sich einmal verwenden — danach genügt „Passwort vergessen" für einen neuen. Ist der Haken gesetzt, entfällt das Passwortfeld: Es würde ohnehin niemand erfahren
- **Beim Zurücksetzen gibt es denselben Haken.** Dort bleibt das Passwortfeld stehen, denn das bisherige Passwort wird in jedem Fall ungültig — auch wenn die Mail nicht ankommt
- Kommt die Mail nicht durch, bleibt das Konto trotzdem angelegt, und im Ereignisprotokoll steht, was schiefging

## 3.1.12 – 2026-09-16

- **Die Push-Meldungen müssen auf jedem Gerät einmal neu eingeschaltet werden.** Der Schlüssel, mit dem der Server die Meldungen verschickt, musste neu erzeugt werden; alle bisherigen Anmeldungen gelten damit nicht mehr. Im Profil steht unter „Benachrichtigungen" ein Hinweis darauf, der Knopf heißt dort jetzt „Meldungen auf diesem Gerät neu einschalten". Ein Klick genügt — bis dahin kommt auf dem Gerät nichts an
- **Die Anwendung merkt jetzt selbst, wenn eine Push-Anmeldung nicht mehr gilt.** Bisher stand dort unverändert „Dieses Gerät bekommt Meldungen", obwohl längst nichts mehr ankam — und erneutes Einschalten änderte daran nichts, weil der Browser die alte Anmeldung einfach wieder hergab. Vereinspost erreicht in dieser Zeit weiterhin das Postfach und die E-Mail
- Sicherungen des Servers enthalten jetzt auch dessen Einstellungen. Bisher wurden nur Datenbank und Dateien gesichert — damit ließ sich zwar kein Datensatz verlieren, die Installation aber nicht wieder in Betrieb nehmen

## 3.1.11 – 2026-09-16

- **Die Instrumentenstatistik zählt jede Person nur noch einmal.** Wer im Marsch Flöte spielt und im Konzert Marimba, stand bisher zweimal in der Auswertung — die Balken summierten sich dadurch auf mehr als den doppelten Mitgliederbestand. Es gibt jetzt **je Vortragsart eine eigene Verteilung**, und neben der Überschrift steht die Mitgliederzahl zur Gegenprobe
- Auf der Seite „Instrumente" steht dafür je Vortragsart eine eigene Torte. Wer in einer Vortragsart kein Instrument hinterlegt hat, erscheint dort als „ohne Zuordnung", statt einfach zu fehlen — so passt jede Verteilung zur Mitgliederzahl

## 3.1.10 – 2026-09-16

- **Gleiche Dinge heißen jetzt überall gleich.** Die Vortragsarten eines Instruments standen unter „Eignung", im Notenarchiv unter „Vortragsart" — jetzt beide „Vortragsart". Ebenso angeglichen: „Musiker" → „Name", „Postfach" → „Konto", „Angelegt am" → „Angelegt", „Deaktiviert" → „Inaktiv", „Inv.-Nr." → „Inventarnummer"
- In der Ausrüstung heißen Datum und Preis jetzt **Anschaffungsdatum** und **Anschaffungspreis**, in der Mitgliederliste **Eintrittsdatum** und **Austrittsdatum** — passend zum „Geburtsdatum" daneben
- Die Dauer eines Musikstücks steht als „2 min" in der Spalte, statt als blanke Zahl unter „Dauer (min)" — wie bei den Terminen
- **Ausgeblendete Spalten bleiben ausgeblendet**, obwohl sie umbenannt wurden

## 3.1.9 – 2026-09-16

- **In der Kopfleiste steht jetzt der Vereinsname** statt „Fortissimo". Der Name kommt aus der Einstellung des Servers; in der Seitenleiste bleibt „Fortissimo" mit der Versionsnummer stehen
- **„Was ist neu" zeigt Hervorhebungen richtig an.** Bisher standen die Sternchen der Textauszeichnung mitten im Satz
- **Ein Passwortwechsel beendet alle Sitzungen sofort.** Wer sein Passwort ändert, wird überall abgemeldet — auch auf dem Telefon oder einem zweiten Rechner. Bisher konnte dort bis zu einer Viertelstunde weitergearbeitet werden. Dasselbe gilt für ein abgeschaltetes Benutzerkonto
- **Eine beendete Sitzung führt zur Anmeldeseite.** Bisher blieb man auf einer Seite stehen, deren Listen leer blieben, und musste die Seite von Hand neu laden

## 3.1.8 – 2026-09-15

- **Die Instrumente der Mitglieder werden aus dem Altsystem nicht mehr übernommen** — der Stand dort ist veraltet und kennt weder die Vortragsarten noch die heutigen Instrumentennamen. Die aus v3.1.6 übernommenen Zuordnungen sind wieder entfernt; die von Hand gepflegten bleiben unberührt
- Die 37 Vereinsinstrumente in der Ausrüstung bleiben — das sind die Instrumente selbst, nicht ihre Zuordnung zu Personen

## 3.1.7 – 2026-09-15

- **Die Übernahme aus dem Altsystem überschreibt keine gepflegten Instrumentenzuordnungen mehr**, sondern ergänzt nur fehlende. Das Altsystem kennt weder die Vortragsarten noch die echten Stimmen — zehn von Hand gepflegte Zuordnungen wären dabei verschlechtert worden

## 3.1.6 – 2026-09-15

- **Die Daten aus dem Altsystem lassen sich wieder übernehmen.** Das Werkzeug dafür war beim Umstieg auf C# verloren gegangen und ist neu gebaut — es liest die alte Datenbank und schreibt die Daten hier hinein, wiederholbar und ohne zu verdoppeln
- **Die Instrumente der Mitglieder sind jetzt da.** Alle 105 Mitglieder haben im Altsystem ein Instrument hinterlegt; übernommen wurde es bisher nie. Die Besetzungsstatistik und die Mindestbesetzung an Terminen rechnen damit erstmals mit echten Zahlen
- **Die 37 Vereinsinstrumente stehen in der Ausrüstung** — mit Kaufdatum und Anschaffungspreis
- **Mobilnummern gehen nicht mehr verloren.** 51 Mitglieder haben im Altsystem Festnetz und Handy hinterlegt; bisher kam nur die Festnetznummer an
- Termine, Zusagen und Anwesenheiten sind auf dem aktuellen Stand des Altsystems: vier Termine, 31 Zusagen und 80 Anwesenheiten kamen dazu

## 3.1.5 – 2026-09-15

- **Ein Stammdatenwert, der noch irgendwo verwendet wird, lässt sich nicht mehr löschen.** Bisher hätte das Löschen eines Registers, einer Anrede, einer Konfektionsgröße oder eines Genres die Angabe bei allen betroffenen Mitgliedern und Musikstücken stillschweigend geleert — ohne Meldung und ohne Spur. Die Datenbank weist es jetzt ab. Dasselbe gilt für Instrumente, Terminarten und Probenreihen
- Um einen Wert aus den Auswahllisten zu nehmen, dient wie bisher der Haken „Aktiv": Er verschwindet aus der Auswahl, die bestehenden Datensätze behalten ihn

## 3.1.4 – 2026-09-15

- **Alle Formulare sind jetzt gleich aufgebaut.** Die Abschnitte tragen überall Rahmen und Namen — bisher tat das nur das Mitgliederformular, die übrigen vierzehn hatten schlichte Überschriften oder gar keine Gliederung. Deshalb sah das Formular für eine neue Nachricht völlig anders aus als die anderen
- **Nichts liegt mehr lose auf dem Seitenhintergrund.** Die Kategorieauswahl im Dateibrowser, die Filterzeilen bei Protokoll, Terminen, Mitgliedern und Stammdaten, die Anlegezeile der Einzelproben und die Dateiliste unter „Dateien" stehen jetzt eingerahmt da, wie überall sonst
- **Die Dateiliste im Notenarchiv sieht aus wie bei Instrumenten, Ausrüstung, Probenreihen und Terminarten** — dort war sie als einzige noch im alten Format
- **Passwort ändern, Passwort vergessen, Passwort zurücksetzen und die Zusageseite stehen auf einer Karte** wie die Anmeldung; bisher standen die Eingabefelder dort nackt auf dem Hintergrund
- **Mein Bereich wurde angeglichen**: Profil, Postfach und Proben nutzen dieselbe Flächenform wie die Verwaltung, das Profil ist in benannte Gruppen geteilt, und „Neue Nachricht" ist ein richtiges Formular geworden — mit gesperrtem Senden-Knopf, solange kein Empfänger gewählt ist
- Die Ansicht einer versendeten Nachricht gliedert sich jetzt in Zustellung, Text, Empfänger und E-Mail-Versand statt in vier lose Blöcke

## 3.1.3 – 2026-09-15

- **Alle Formulare öffnen jetzt als eigene Seite**, nicht mehr als Fenster über der Liste. Das galt bisher nur für Mitglied, Kunde, Termin und Musikstück; Instrumente, Ausrüstung, Probenreihen, Einzelproben, Terminarten, Stammdatenwerte, Benutzer, die Kundenpost und die eigenen Kontaktdaten zogen nach
- **Die Dateianhänge stehen dadurch endlich am richtigen Ort**: als Abschnitt unter dem Formular, statt in einem zweiten Fenster über dem ersten
- **Alle Reiter stehen auf weißem Grund.** Bisher lagen Dateien, Zusagen und Zuordnungslisten direkt auf dem grauen Seitenhintergrund, während Formulare und Statistik weiß hinterlegt waren – bei Mitglied, Kunde und Termin gleichermaßen
- Rückfragen vor dem Löschen und die Dateivorschau bleiben Fenster – dort gibt es nichts einzugeben

## 3.1.2 – 2026-09-15

- **Die Abschnitte im Mitgliederformular sind jetzt als Gruppen zu erkennen** – jeder mit Rahmen und Namen, statt nur durch eine Zeile Text getrennt. Vorher sah ein langes Formular aus wie ein einziger Block
- **Die Instrumente fügen sich ein**: dieselbe Gruppenform wie Anschrift und Mitgliedschaft, statt einer eigenen Überschrift mit eigener Optik
- **Material lässt sich direkt am Mitglied zuordnen und zurücknehmen** – genauso wie Instrumente und Ämter. Bisher konnte man es dort nur ansehen und musste zum Ändern in die Ausrüstung wechseln. Das Ausgabedatum setzt die Anwendung beim Zuordnen selbst und löscht es bei der Rückgabe wieder

## 3.1.1 – 2026-09-15

- **Das Mitgliederformular ist auf zwei Reiter aufgeteilt.** „Stammdaten" trägt Person, Anschrift und Mitgliedschaft, darunter wie bisher die Instrumente; der neue Reiter **„Mitwirkung"** trägt Probenreihen, Uniformgrößen, Ämter und das ausgegebene Material. Das Formular war mit alledem in einem Stück zu lang geworden
- **Anschrift und Telefonnummer lassen sich endlich in der Verwaltung eintragen.** Straße, PLZ, Ort, Telefon und E-Mail gab es in der Datenbank und in den Listenspalten von Anfang an – im Formular fehlten sie. Pflegen konnte sie bisher allein das Mitglied selbst unter „Mein Bereich"
- **Ämter werden jetzt einzeln hinzugefügt und entfernt**, wie die Instrumente – statt einer Liste von Kästchen, die mit jedem neuen Amt länger wurde. Die Probenreihen bleiben Kästchen: Es sind zwei, und ein Haken ist dafür der kürzeste Weg
- Auf dem Mitglied steht jetzt, **welches Material an es ausgegeben ist** – mit einem Sprung in die Bearbeitung, etwa um eine Rückgabe einzutragen

## 3.1.0 – 2026-09-15

> **Diese Version ändert die Datenbank.** Der Dateibezug zieht aus dem Anhang in eine
> eigene Tabelle um. Vor dem Einspielen eine Sicherung anlegen.

- **Dieselbe Datei kann jetzt an mehreren Datensätzen hängen.** Ein Rechnungs-PDF liegt in der Kundenakte *und* am Termin, ein Probenplan an der Probenreihe *und* an der einzelnen Probe. Bisher musste man sich für einen Ort entscheiden
- **Jede Dateizeile hat einen Knopf „Verknüpfen"**: Art des Datensatzes wählen, dann den Datensatz. Darunter steht, wo die Datei sonst noch hängt – jede Nennung lässt sich einzeln lösen. Gelöst wird dabei nur die Verknüpfung, nie die Datei: War es die letzte, liegt sie danach unter „Dateien" im allgemeinen Ablagebereich
- **Sechs weitere Datensatzarten können Dateien tragen**: Probenreihe, einzelne Probe, Terminart und Vereinsdaten, dazu Spielauftrag und Rechnung. Die Vereinsdaten haben dafür einen dritten Reiter bekommen – für Satzung, Protokolle und Vordrucke
- **Spielauftrag und Rechnung hängen ihr PDF jetzt an beiden Stellen an**: beim Kunden, wo alle Unterlagen desselben Kunden stehen, und am Vorgang selbst
- Nicht möglich – und das mit Absicht – ist eine Datei an einer Datei: Kein Datensatz kann mit sich selbst verknüpft werden

## 3.0.1 – 2026-09-15

- **Eintritts- und Austrittsdatum lassen sich endlich eingeben.** Beide Felder gab es in der Datenbank und in den Listenspalten schon immer, nur im Formular fehlten sie – der Eintritt ließ sich bisher allein über die Altdatenübernahme setzen, der Austritt gar nicht. Sie stehen jetzt unter „Mitgliedschaft", mit dem Hinweis, dass ein gesetztes Austrittsdatum das Mitglied aus den Listen der Aktiven und aus der Statistik nimmt

## 3.0.0 – 2026-09-15

> **Diese Version ändert die Datenbank.** Zwei Felder am Mitglied verschwinden,
> ihre Inhalte wandern in neue Tabellen. Vor dem Einspielen eine Sicherung anlegen.

- **Ämter statt „ist Ausbilder".** Ein Verein hat Abteilungsleiter, Kassenwart, Jugendwart und Registerführer – „Ausbilder" ist eines dieser Ämter, nicht die einzige Rolle, die es gibt. Die Ämter werden wie die übrigen Auswahllisten unter Stammdaten gepflegt, und **ein Mitglied kann mehrere tragen**. Wer bisher als Ausbilder angehakt war, hat jetzt das Amt „Ausbilder"; die Vergütungsstatistik hängt weiterhin daran
- **Ein Mitglied kann an mehreren Probenreihen teilnehmen.** Bei den Ausbildern ist das der Regelfall – sie sind auf der Anfängerprobe und auf der Hauptprobe. Sie stehen jetzt in beiden Anwesenheitslisten, und im Mitgliederbereich sehen sie beide Terminlisten untereinander. In der Probenstatistik bekommt jede Reihe ihre eigene Anwesenheitsquote, weil Anfänger- und Hauptprobe verschieden oft stattfinden
- Die Mitgliederliste zeigt statt „Probenreihe" und „Ausbilder" jetzt die Spalten **„Probenreihen"** und **„Ämter"** mit allen Einträgen
- Eine doppelt angegebene Auswahl beim Speichern wurde bisher stillschweigend hingenommen, obwohl sie abgelehnt werden sollte
- In den Stammdaten stand **„Ämter" am Ende der Liste** statt bei A – die Kategorien sind jetzt deutsch sortiert

## 2.2.2 – 2026-09-15

- **Jede Seite heißt jetzt so wie ihr Punkt in der Seitenleiste.** Bei fünf Punkten war das nicht so – wer „Probenplanung" anklickte, landete auf einer Seite namens „Probenreihen", und ebenso ging es bei Instrumenten, Kommunikation, Dateien und Vereinsdaten. Was eine Seite genauer zeigt, steht weiterhin im Untertitel darunter
- **„Was ist neu" behält die Seitenleiste.** Bisher verschwand dort die gesamte Navigation, und es führte kein Weg zurück
- **Das Logo oben in der Leiste dreht sich, solange Daten geladen werden** – an derselben Stelle auf jeder Seite, statt am linken Rand mitten im Inhalt. Im Mitgliederbereich, der keine solche Leiste hat, bleibt das drehende Zeichen im Inhalt stehen, dort jetzt mittig
- **Auf dem Telefon fällt die Spaltenauswahl weg.** Dort stehen die Zeilen ohnehin als Karten untereinander, es gibt also keine Spalten zu wählen; das Menü klappte trotzdem über die halbe Seite auf. Die Sortierauswahl, die dort an ihre Stelle tritt, trägt jetzt die Aufschrift „Sortieren nach" statt eines Pfeils ohne Beschriftung

## 2.2.1 – 2026-09-15

- **Eine einzelne Zusage ließ sich am Termin nicht zurücknehmen**, sobald zu ihr schon eine Erinnerung verschickt worden war. Der Dialog meldete „Der Server hat nicht geantwortet" und blieb stehen. Betroffen war jeder Termin, dessen Erinnerungen schon gelaufen sind – die gehen drei Tage vorher hinaus. „Alle entfernen" war nie betroffen

## 2.2.0 – 2026-09-15

- **Diese Installation verschickt keine E-Mails mehr an echte Empfänger.** Sie ist ein Testsystem mit echten Daten; ohne diese Sperre hätte der nächtliche Erinnerungslauf alle Mitglieder angeschrieben und die Kundenpost echte Kunden. Alles geht stattdessen an eine einzige Adresse, der eigentliche Empfänger steht im Betreff – so bleibt nachvollziehbar, was rausgegangen wäre

## 2.1.1 – 2026-09-15

- **Auf dem Telefon lagen die untersten Bedienelemente unter der Menüleiste** und waren nicht antippbar – auf dem Profil der Abmelden-Knopf, auf der Terminseite die Zusagen- und Absagen-Knöpfe des letzten Termins, im Postfach die letzte Nachricht. Der Inhalt endet jetzt über der Leiste

## 2.1.0 – 2026-09-15

- Die Oberfläche trägt wieder das Farb- und Schriftkonzept des Projekts: Messing als einziger Akzent, gedecktes Marineblau für Text und Kopfleiste, warmes Weiß als Untergrund. Bei der Umstellung auf die neue Technik war das verlorengegangen
- Die Schriftfarben sind auf Lesbarkeit hin nachgemessen: Auf den geprüften Seiten erreicht jede Textstelle die Kontraststufe AA – auch auf dem Telefon bei Sonnenlicht
- Registerkarten sehen überall gleich aus: kleine Knöpfe wie in der Statistik, auch in den Formularen für Termine, Mitglieder, Kunden und Vereinsdaten. Auf schmalen Schirmen brechen sie um, statt hinter Blätterknöpfen zu verschwinden
- Alle Flächen der Anwendung haben dieselbe Form – Überschriften, Tabellen und Karten waren vorher unterschiedlich gerahmt
- **Dateien lassen sich endlich bearbeiten**: Dateiname und Kategorie eines Anhangs sind änderbar, im Dateibrowser und an jeder Entität
- Ein Ladezeichen mit drehendem Logo zeigt an, wenn Daten abgerufen werden
- Tabellen: fette Spaltennamen, eine Trennlinie unter der Werkzeugleiste, und die Suchbox ist nicht mehr höher als die Knöpfe daneben. Auf dem Telefon bekommt sie eine eigene Zeile
- Der Knopf zum Anlegen steht jetzt in der Werkzeugleiste der Liste, dort wo auch Drucken und die Spaltenauswahl sind
- Der Inhaltsbereich nutzt die volle Breite des Schirms statt zentriert zu stehen
- Die Anmeldeseite hat wieder ein Bild und zeigt, um welche Anwendung es geht
- Am Fuß der Seitenleiste stehen Versionsnummer und Urheberrechtsvermerk
- **Mein Bereich**: Die Terminkarten sind deutlich kompakter – statt anderthalb passen jetzt drei Termine auf einen Schirm. Die Kalenderübernahme ist ein Symbol im Kopf der Karte
- **Mein Bereich**: Abgesagte Termine erscheinen nicht mehr in der eigenen Terminliste und zählen nicht mehr als offene Anfrage. In der Verwaltung bleiben sie sichtbar
- Kennzahlen, Beträge und Dateigrößen stehen in einer Schrift mit gleich breiten Ziffern, damit Zahlen untereinander stehen

Unter der Haube, für Anwender nicht sichtbar: Der Quelltext des Servers ist von
Wiederholungen befreit (gemeinsames Grundgerüst für die Fachmodule, aufgeteilte
Datenbankkonfiguration, aufgeteilter API-Client), und die Kommentare erklären
jetzt den Code statt seiner Entstehungsgeschichte.

## 2.0.0 – 2026-09-13

- Die Anwendung ist vollständig neu gebaut. Fachlich ändert sich nichts – dieselben Daten, dieselben Seiten, dieselben Rechte
- Anmeldung und Passwörter bleiben gültig: Wer angemeldet war, bleibt es, und kein Passwort muss neu gesetzt werden
- Der bestehende Datenbestand wird vollständig übernommen
- Die Verwaltung ist mobil bedienbar: eine ausklappbare Seitenleiste, Tabellen, die auf dem Telefon zu Karten werden, und Knöpfe, die sich mit dem Finger treffen lassen
- Jede Liste lässt sich durchsuchen, nach jeder Spalte sortieren und in den Spalten ein- und ausblenden; die Auswahl bleibt bis zum nächsten Besuch erhalten
- Die Anmeldeseite führt wieder zu „Passwort vergessen", und die Zu- oder Absage aus der Erinnerungsmail funktioniert ohne Anmeldung
- Der Vereinsname wird nicht mehr beim Bauen eingetragen, sondern steht in den Vereinsdaten – eine Änderung wirkt sofort. Ein eigenes Logo ist damit vorerst entfallen

## 1.3.0 – 2026-09-11

- **Neu: der Mitgliederbereich.** Termine mit Zu- und Absage und Kalendereintrag, die eigenen Proben, das Postfach samt Nachricht verfassen und das eigene Profil mit den Kontaktdaten
- Benachrichtigungen aufs Gerät lassen sich je Gerät ein- und ausschalten
- Lange Listen blättern ab 25 Zeilen, und welche Spalten eingeblendet sind, bleibt bis zum nächsten Besuch erhalten
- Die Anmeldeseite führt bei „Passwort vergessen“ wieder weiter, statt auf einer toten Seite zu enden
- Beim Ändern des Passworts wird das neue ein zweites Mal zur Bestätigung abgefragt
- Dialogtitel – etwa bei den Kontaktdaten im Profil – werden wieder angezeigt
- Menü und Ladeanzeigen sind für Vorleseprogramme richtig ausgezeichnet
- Die Seiten laden schneller, weil keine Schriftart mehr aus dem Netz nachgeladen wird

## 1.2.0 – 2026-09-09

- **Neu: das Ereignisprotokoll für Administratoren**, das sich nach einer einstellbaren Frist selbst aufräumt

## 1.1.0 – 2026-09-09

- **Neu: die Seite „Was ist neu“** mit der laufenden Versionsnummer und dem Verlauf der Änderungen
- Die Terminkarte im Mitgliederbereich ist neu gestaltet: der Kartenlink als Symbol, der Preis standardmäßig ausgeblendet
- Wer auch verwaltet, kommt jetzt direkt aus dem Profil in die Verwaltung
- Die Detailseiten von Kunden und Mitgliedern lassen sich blättern
- Nachrichten werden drei Monate aufbewahrt und danach nachts selbsttätig entfernt; ein Knopf räumt auf Wunsch sofort auf
- Die Vereinsdaten lassen sich wieder speichern

## 1.0.0 – 2026-09-08

- Erste Produktivversion: Mitglieder, Termine und Zusagen, Proben, Notenarchiv, Ausrüstung, Kunden mit Spielauftrag und Rechnung, Kommunikation mit E-Mail und Push, Statistik, Benutzerverwaltung und Mitglieder-App
- Altdaten aus dem Vorgängersystem übernommen (Mitglieder, Termine, Zusagen, Notenarchiv)
