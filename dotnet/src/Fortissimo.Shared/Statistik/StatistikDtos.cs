namespace Fortissimo.Shared.Statistik;

// Antwortformen der acht Auswertungen. Reine Lese-DTOs, keine Validierung - Statistik hat
// keinen Schreibpfad.

public sealed record VerteilungsEintrag(string Label, int Anzahl);
public sealed record JahresAnzahlEintrag(int Jahr, int Anzahl);

// --- Mitglieder / Ausruestung / Notenarchiv ---

public sealed record MitgliederEntwicklungEintrag(int Jahr, int Eintritte, int Austritte, int Nettobestand);

/// Die Instrumentenverteilung EINER Vortragsart. Bis v3.1.10 gab es nur eine einzige
/// Verteilung ueber alle Zuordnungen - und weil ein Mitglied je Vortragsart eine eigene
/// Zuordnung hat (Marsch: Floete, Konzert: Marimba), zaehlte dieselbe Person mehrfach.
/// Die Summe der Balken war dadurch hoeher als die Mitgliederzahl.
///
/// Je Vortragsart ist die Zaehlung eindeutig: Der Unique-Index
/// `Instrumentenzuordnung_mitgliedId_vortragsartId_key` laesst hoechstens eine Zuordnung
/// je Mitglied und Vortragsart zu. `Verteilung` summiert sich deshalb immer auf
/// `MitgliederStatistikDto.Gesamtanzahl` - wer in dieser Vortragsart kein Instrument
/// hinterlegt hat, steht unter `OhneZuordnung`.
public sealed record InstrumenteJeVortragsart(string Vortragsart, List<VerteilungsEintrag> Verteilung)
{
    /// Der Sammeleintrag fuer Mitglieder, die in DIESER Vortragsart kein Instrument
    /// hinterlegt haben. Als benannte Konstante, weil die Oberflaeche ihn anders faerbt
    /// als ein Instrument - eine Zeichenkette mitten im Ausdruck ginge bei der naechsten
    /// Umformulierung still verloren.
    public const string OhneZuordnung = "ohne Zuordnung";
}

public sealed record MitgliederStatistikDto(
    int Gesamtanzahl,
    List<VerteilungsEintrag> Geschlechterverteilung,
    List<VerteilungsEintrag> Altersstruktur,
    List<VerteilungsEintrag> MitgliedsstatusVerteilung,
    List<VerteilungsEintrag> RegisterVerteilung,
    List<InstrumenteJeVortragsart> InstrumenteJeVortragsart,
    double? DurchschnittlicheZugehoerigkeitsjahre,
    List<MitgliederEntwicklungEintrag> MitgliederEntwicklung,
    List<VerteilungsEintrag> JackengroessenVerteilung,
    List<VerteilungsEintrag> HosengroessenVerteilung);

public sealed record AusruestungsTypWert(string Typ, int Anzahl, int AnschaffungswertCent);

public sealed record AusruestungsStatistikDto(
    int Gesamtanzahl, int ImLager, int Ausgegeben, int Ausgemustert, int AnschaffungswertGesamtCent,
    List<AusruestungsTypWert> JeTyp);

public sealed record NotenarchivStatistikDto(
    int Gesamtanzahl, int RepertoireAnzahl,
    List<VerteilungsEintrag> GenreVerteilung, List<VerteilungsEintrag> VortragsartVerteilung,
    List<VerteilungsEintrag> SchwierigkeitsgradVerteilung);

// --- Termine ---

public sealed record BesetzungsgradZeile(int InstrumententypId, string Instrumententyp, int Stimme, int Benoetigt, int Zugesagt, bool Erfuellt);
public sealed record BesetzungsgradEintrag(int TerminId, string Bezeichnung, DateTime Datum, List<BesetzungsgradZeile> Zeilen, bool VollstaendigBesetzt);
public sealed record OeffentlichVsInternDto(int Oeffentlich, int Intern);
public sealed record TerminartUmsatzEintrag(string Label, int SummeCent);
public sealed record KundenStatusVerteilungDto(int Erstanfrage, int Kunde);
public sealed record KundenentwicklungDto(KundenStatusVerteilungDto AktuellNachStatus, List<JahresAnzahlEintrag> NeuanfragenJeJahr);

public sealed record TerminStatistikDto(
    List<VerteilungsEintrag> AnzahlNachTerminart,
    OeffentlichVsInternDto AnzahlOeffentlichVsIntern,
    List<JahresAnzahlEintrag> TerminEntwicklungJeJahr,
    int EinnahmenGesamtCent,
    List<TerminartUmsatzEintrag> EinnahmenJeTerminartCent,
    List<BesetzungsgradEintrag> Besetzungsgrad,
    KundenentwicklungDto Kundenentwicklung);

// --- Zuverlaessigkeit ---

public sealed record QuoteEintrag(int Zaehler, int Nenner, double? Quote);
public sealed record MitgliedQuoteEintrag(int MitgliedId, string Name, int Zaehler, int Nenner, double? Quote);

public sealed record ZuverlaessigkeitStatistikDto(
    /// Gesamtquote der aktiven Spielterminteilnehmer - passend zur Liste je Mitglied.
    QuoteEintrag ZusageQuoteGesamt,
    /// Gesamtquote ueber alles: alle Mitglieder (auch ausgetretene), alle Jahre.
    QuoteEintrag ZusageQuoteGesamtAlle,
    List<MitgliedQuoteEintrag> ZusageQuoteJeMitglied,
    QuoteEintrag NoShowQuoteGesamt,
    QuoteEintrag NoShowQuoteGesamtAlle,
    List<MitgliedQuoteEintrag> NoShowQuoteJeMitglied);

// --- Probenplanung ---

public sealed record ProbenreiheStatistikEintrag(int ProbenreiheId, string Wert, int Stattfindend, int Ausgefallen, double? Ausfallquote);
public sealed record MitgliedProbenQuoteEintrag(int MitgliedId, string Name, int ProbenreiheId, string ProbenreiheWert, int Stattfindend, int Anwesend, double? Quote);
public sealed record JahresAnwesendEintrag(int Jahr, int AnzahlAnwesend);
public sealed record AusbilderVerguetungEintrag(int MitgliedId, string Name, List<JahresAnwesendEintrag> JeJahr);

public sealed record ProbenplanungStatistikDto(
    List<ProbenreiheStatistikEintrag> JeProbenreihe,
    List<MitgliedProbenQuoteEintrag> AnwesenheitsquoteJeMitglied,
    List<AusbilderVerguetungEintrag> AusbilderVerguetung);

// --- Einzelnes Mitglied ---

public sealed record JahresZusageEintrag(int Jahr, int Moeglich, int Zugesagt, int Teilgenommen);

public sealed record MitgliedZusageStatistikDto(
    /// Grundgesamtheit: durchgefuehrte und bestaetigte Termine mit Anfrage.
    int Moeglich,
    int Zugesagt,
    int Abgesagt,
    int Offen,
    /// Davon bereits durchgefuehrt - der Massstab fuer Teilnahmen.
    int Durchgefuehrt,
    /// Tatsaechlich anwesend gewesen.
    int Teilgenommen,
    /// Anteil der Zusagen an den moeglichen Auftritten.
    double? ZusageQuote,
    /// Anteil der Teilnahmen an den DURCHGEFUEHRTEN Auftritten.
    double? TeilnahmeQuote,
    /// Zugesagt, aber nicht erschienen (nur durchgefuehrte Termine).
    int NichtErschienen,
    List<JahresZusageEintrag> JeJahr);

// --- Einzelner Kunde ---

public sealed record JahresAuftragEintrag(int Jahr, int Anzahl, int UmsatzCent);

public sealed record KundeAuftrittsStatistikDto(
    int AnzahlTermine,
    int Durchgefuehrt,
    int Storniert,
    /// Summe der Preise aller durchgefuehrten Termine dieses Kunden.
    int UmsatzGesamtCent,
    string? ErsterTermin,
    string? LetzterTermin,
    List<JahresAuftragEintrag> JeJahr,
    List<VerteilungsEintrag> JeTerminart);
