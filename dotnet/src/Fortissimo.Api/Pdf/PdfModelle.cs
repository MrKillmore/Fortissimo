namespace Fortissimo.Api.Pdf;

/// <summary>
/// Interne Uebergabeformen fuer den PDF-Erzeuger - kein Wire-DTO, keine Validierung: der
/// Aufrufer (VereinsdatenService/SpielauftraegeService/RechnungenService, alle im selben
/// Prozess) baut sie aus bereits geladenen Entitaeten.
/// </summary>
public sealed record VereinsdatenFuerDruck(
    string Name,
    string? Strasse,
    string? Plz,
    string? Ort,
    string? Telefon,
    string? Email,
    string? Webseite,
    string? Steuernummer,
    string? UstIdNr,
    bool Kleinunternehmer,
    string? BankName,
    string? Iban,
    string? Bic,
    string? VertretenDurch,
    /// Die frei formulierte Fusszeile aus den Vereinsdaten. Sie steht UNTER den
    /// Pflichtangaben und nur auf den beiden Briefen - siehe Briefkopf.Fusszeile.
    string? Druckfusszeile,
    /// Das Logo als Daten-URI (data:image/...;base64,...) - kommt aus der eigenen Ablage,
    /// nie von einer fremden Adresse.
    string? LogoDatenUri);

public sealed record AnschriftFuerDruck(string Name, string? Ansprechpartner, string? Strasse, string? Plz, string? Ort);

/// Die frei formulierbaren Teile - der Aufbau des Dokuments bleibt fest.
public sealed record Drucktexte(string? Einleitung, string? Schluss);

public sealed record SpielauftragTerminDaten(
    string Bezeichnung,
    DateTime Datum,
    string? Auftrittsort,
    string? AuftrittsortUhrzeit,
    string? Treffpunkt,
    string? TreffpunktUhrzeit,
    int? DauerGesamtMinuten,
    int? DauerAuftrittMinuten,
    int? PreisCent);

public sealed record SpielauftragPdfData(VereinsdatenFuerDruck Verein, Drucktexte Texte, SpielauftragTerminDaten Termin, AnschriftFuerDruck Kunde);

public sealed record RechnungTerminDaten(string Bezeichnung, DateTime Datum);

public sealed record RechnungPdfData(
    VereinsdatenFuerDruck Verein,
    Drucktexte Texte,
    /// Zeichenkette, nicht Zahl: Die Nummer trägt führende Nullen („3778001"), die eine
    /// Zahl verschluckte.
    string Rechnungsnummer,
    DateTime Rechnungsdatum,
    RechnungTerminDaten Termin,
    AnschriftFuerDruck Kunde,
    /// Der Endbetrag. Die Steuer steckt darin und wird herausgerechnet ausgewiesen.
    int BruttoCent,
    int SteuersatzProzent,
    int SteuerbetragCent);

public sealed record ListePdfData(
    VereinsdatenFuerDruck Verein,
    string Titel,
    IReadOnlyList<string> Spalten,
    /// Eine Zeile je Datensatz, in derselben Spaltenreihenfolge wie <see cref="Spalten"/>.
    IReadOnlyList<IReadOnlyList<string>> Zeilen,
    /// Zeitpunkt des Drucks - kommt vom Server (Europe/Berlin), damit die Liste ihren Stand traegt.
    DateTime GedrucktAm);

// --- Stammblätter (v3.1.14) ---------------------------------------------------------
//
// Zweck ist die Übersicht für die Vereinsarbeit, nicht die Datenauskunft nach Art. 15
// DSGVO - deshalb steht hier bewusst NICHT alles, was gespeichert ist (kein verknüpftes
// Benutzerkonto, keine Benachrichtigungseinstellung). Und die Beteiligung steht als
// Quote statt als Terminliste: Ein Mitglied hat im Schnitt rund 280 Zusagen.
//
// Alle Listen dürfen leer sein - der Erzeuger lässt den Abschnitt dann ganz weg, statt
// eine Überschrift über nichts zu setzen.

/// Eine Zeile „Bezeichnung: Wert" im Stammblatt. Der Erzeuger kennt die Fachlichkeit
/// nicht, er setzt nur, was ihm gereicht wird - dieselbe Trennung wie beim Listendruck.
public sealed record StammblattZeile(string Bezeichnung, string Wert);

/// Ein Abschnitt mit Überschrift. Wird nicht gesetzt, wenn er keine Zeilen hat.
public sealed record StammblattAbschnitt(string Titel, IReadOnlyList<StammblattZeile> Zeilen);

public sealed record MitgliedStammblattData(
    VereinsdatenFuerDruck Verein,
    string Name,
    /// Steht unter dem Namen - etwa „Mitgliedsnummer 042 · aktiv". Fehlt die Nummer,
    /// bleibt nur der Status; der Aufrufer setzt das zusammen.
    string? Untertitel,
    IReadOnlyList<StammblattAbschnitt> Abschnitte,
    DateTime GedrucktAm);

/// Ein Auftritt in der Kundenhistorie.
public sealed record KundeAuftrittZeile(DateTime Datum, string Bezeichnung, string Status, string Preis);

public sealed record KundeStammblattData(
    VereinsdatenFuerDruck Verein,
    string Name,
    string? Untertitel,
    IReadOnlyList<StammblattAbschnitt> Abschnitte,
    /// Anders als beim Mitglied ausdrücklich als Liste (Entscheidung des Nutzers vom
    /// 2026-09-16): Ein Kunde hat eine Handvoll Termine, und die sind das Interessante.
    IReadOnlyList<KundeAuftrittZeile> Auftritte,
    DateTime GedrucktAm);
