using Fortissimo.Shared.Terminarten;
using TerminZeile = Fortissimo.Shared.Termine.MindestbesetzungZeileDto;

namespace Fortissimo.Web.Common;

/// Die Mindestbesetzung gibt es zweimal im Modell: als Vorlage an der TERMINART und als
/// konkrete Liste am TERMIN. Geschrieben wird beides mit derselben Form
/// (`MindestbesetzungSchreibDto`), gelesen mit zwei verschiedenen - und beide Leseformen
/// heissen `MindestbesetzungZeileDto`, in `Fortissimo.Shared.Terminarten` und in
/// `Fortissimo.Shared.Termine`.
///
/// **Der Alias oben ist nicht schmueckend.** Stehen beide Namensraeume im `using`-Block
/// derselben Datei - und genau das braucht das Terminformular -, ist der unqualifizierte
/// Name **CS0104**. Hier ist nur `Terminarten` importiert, der unqualifizierte Name meint
/// also dessen Zeile; die Termin-Zeile kommt ueber `TerminZeile`.
public static class Mindestbesetzung
{
    /// Zwei Besetzungen sind gleich, wenn dieselben Tripel in derselben Reihenfolge stehen.
    /// **Die Reihenfolge zaehlt mit:** Der Server speichert die Liste als Ganzes, und eine
    /// umsortierte Liste ist eine Aenderung, die hinausgehen soll.
    public static bool Gleich(IReadOnlyList<MindestbesetzungSchreibDto> neu,
        IReadOnlyList<MindestbesetzungZeileDto> alt) =>
        neu.Count == alt.Count && neu.Zip(alt).All(p =>
            p.First.InstrumententypId == p.Second.InstrumententypId &&
            p.First.Stimme == p.Second.Stimme && p.First.Anzahl == p.Second.Anzahl);

    public static bool Gleich(IReadOnlyList<MindestbesetzungSchreibDto> neu,
        IReadOnlyList<TerminZeile> alt) =>
        neu.Count == alt.Count && neu.Zip(alt).All(p =>
            p.First.InstrumententypId == p.Second.InstrumententypId &&
            p.First.Stimme == p.Second.Stimme && p.First.Anzahl == p.Second.Anzahl);

    /// Die Leseform des Termins in die Schreibform - und genau HIER fallen `Id` und
    /// `TerminId` weg. Eine GET-Antwort darf nie unveraendert in ein PATCH zurueck; der
    /// Server weist sie ab. Strukturell abgesichert: `UpdateTerminDto.Mindestbesetzung`
    /// nimmt die Leseform gar nicht an.
    public static List<MindestbesetzungSchreibDto> Aus(IEnumerable<TerminZeile> zeilen) =>
    [
        .. zeilen.Select(z => new MindestbesetzungSchreibDto
        {
            InstrumententypId = z.InstrumententypId,
            Stimme = z.Stimme,
            Anzahl = z.Anzahl,
        }),
    ];

    /// "Trommel · 2. Stimme · mind. 3×"
    public static string Text(MindestbesetzungSchreibDto zeile, Func<int, string> typText) =>
        $"{typText(zeile.InstrumententypId)} · {zeile.Stimme}. Stimme · mind. {zeile.Anzahl}×";
}
