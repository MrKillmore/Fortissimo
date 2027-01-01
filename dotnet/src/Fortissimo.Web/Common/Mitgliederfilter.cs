using Fortissimo.Shared.Mitglieder;

namespace Fortissimo.Web.Common;

/// Die vier Blicke auf die Mitgliederliste.
public enum Mitgliederauswahl { Aktive, Passive, Spieler, Alle }

/// Eigene Klasse statt privater Methoden auf der Seite: Der Filter entscheidet, wen die
/// Verwaltung ueberhaupt zu sehen bekommt - ein Fehler darin laesst Mitglieder
/// verschwinden, ohne dass es auffaellt.
public static class Mitgliederfilter
{
    /// Die Reihenfolge der Schalter.
    public static readonly IReadOnlyList<Mitgliederauswahl> Reihenfolge =
        [Mitgliederauswahl.Aktive, Mitgliederauswahl.Passive, Mitgliederauswahl.Spieler, Mitgliederauswahl.Alle];

    public static string Beschriftung(Mitgliederauswahl auswahl) => auswahl switch
    {
        Mitgliederauswahl.Aktive => "Aktive",
        Mitgliederauswahl.Passive => "Passive",
        Mitgliederauswahl.Spieler => "Aktive Spieler",
        _ => "Alle",
    };

    /// Kein Austrittsdatum heisst aktiv; sonst zaehlt der Austrittstag selbst noch dazu.
    /// Verglichen wird auf Tagesebene, weil ein Austrittsdatum ein Kalendertag ist
    /// (UTC-Mitternacht, ZeitstempelKonvention) und keine Uhrzeit hat.
    ///
    /// `heute` kommt von den Aufrufern als UTC. Zwischen 00:00 und 02:00 Berliner Zeit ist
    /// das ein anderer Tag als der oertliche - siehe die Begruendung an `Mitglieder.heute`.
    public static bool IstAktiv(MitgliedDto mitglied, DateTime heute) =>
        mitglied.Austrittsdatum is not { } austritt || austritt.Date >= heute.Date;

    /// `passivStatusId` ist die Id des Stammdatenwerts "passiv". Ist er nicht angelegt,
    /// bleibt die Auswahl "Passive" leer - raten waere schlechter als nichts zu zeigen.
    public static IEnumerable<MitgliedDto> Anwenden(IEnumerable<MitgliedDto> mitglieder,
        Mitgliederauswahl auswahl, int? passivStatusId, DateTime heute) => auswahl switch
    {
        Mitgliederauswahl.Alle => mitglieder,
        Mitgliederauswahl.Aktive => mitglieder.Where(m => IstAktiv(m, heute)),
        Mitgliederauswahl.Passive => passivStatusId is { } id
            ? mitglieder.Where(m => IstAktiv(m, heute) && m.MitgliedsstatusId == id)
            : [],
        _ => mitglieder.Where(m => IstAktiv(m, heute) && m.NimmtAnSpielterminenTeil),
    };

    // -- Die Schnellfilter der Empfaengerauswahl ----------------
    //
    // Gerechnet wird im Browser: `Benachrichtigungen/EmpfaengerAufloesung.cs` im Backend ist
    // eine interne Klasse ohne Route, es gibt fuer diese Filter KEINEN Endpunkt.
    //
    // Sie liefern IDS, nicht Mitglieder: Die Empfaengerauswahl haelt ihre Haken ueber die
    // Id, und die aufrufende Seite loest sie gegen ihre eigene Liste auf.
    //
    // `heute` als Argument statt `DateTime.Today` im Rumpf: Sonst haengt jeder Test an der
    // Systemuhr, und "der Austrittstag zaehlt noch dazu" liesse sich gar nicht pruefen.

    public static IReadOnlyList<int> Aktive(IEnumerable<MitgliedDto> alle, DateTime heute) =>
        [.. alle.Where(m => IstAktiv(m, heute)).Select(m => m.Id)];

    public static IReadOnlyList<int> NachRegister(IEnumerable<MitgliedDto> alle, int registerId, DateTime heute) =>
        [.. alle.Where(m => m.RegisterId == registerId && IstAktiv(m, heute)).Select(m => m.Id)];

    /// Seit dem 2026-09-15 kann ein Mitglied in mehreren Reihen sein - gesucht wird deshalb,
    /// ob die Reihe unter seinen Zuordnungen VORKOMMT, nicht ob sie die eine ist.
    public static IReadOnlyList<int> NachProbenreihe(IEnumerable<MitgliedDto> alle, int probenreiheId, DateTime heute) =>
        [.. alle.Where(m => m.Probenreihen.Any(z => z.ProbenreiheId == probenreiheId) && IstAktiv(m, heute)).Select(m => m.Id)];
}
