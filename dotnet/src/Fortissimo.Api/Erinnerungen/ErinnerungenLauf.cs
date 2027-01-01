using Fortissimo.Api.Protokoll;
using Fortissimo.Api.Zeitplan;
using Fortissimo.Shared;
using Fortissimo.Shared.Zeitplaene;

namespace Fortissimo.Api.Erinnerungen;

/// Der taegliche Anstoss der Erinnerungsautomatik.
///
/// Morgens um sieben, damit die Post zum Fruehstueck da ist statt mitten in der Nacht -
/// die Zeitzone steht ausdruecklich hier und verlaesst sich nicht auf die des Containers
/// (siehe IZeitplanAufgabe: Cron in Europe/Berlin).
///
/// `ZeitplanDienst` faengt jeden Fehler eines Laufs ohnehin ab und stoppt den Zeitplan
/// nicht; das try/catch hier schreibt zusaetzlich bei Erfolg wie Fehlschlag einen Eintrag
/// ins Ereignisprotokoll, damit ein ausgefallener Lauf dort sichtbar ist und nicht nur im
/// Anwendungslog verschwindet.
public sealed class ErinnerungenLauf(ErinnerungenService erinnerungen, IProtokoll protokoll, ILogger<ErinnerungenLauf> logger) : IZeitplanAufgabe
{
    public static string Schluessel => "erinnerungen";
    public static string Bezeichnung => "Erinnerungen";
    public static string Beschreibung => "Erinnert Mitglieder an Termine, auf die sie noch nicht geantwortet haben, und Zusager kurz vor dem Termin.";
    public static bool StandardAktiv => true;
    public static Takt StandardTakt => Takt.Taeglich(new TimeOnly(7, 0));

    /// <summary>Die Kennung des Abstands bei mehr als <see cref="OptionGrenzeOben"/> Tagen bis zur Frist.</summary>
    public const string OptionAbstandWeit = "abstandWeit";

    /// <summary>Die Kennung des Abstands zwischen den beiden Grenzen.</summary>
    public const string OptionAbstandMittel = "abstandMittel";

    /// <summary>Die Kennung des Abstands bei höchstens <see cref="OptionGrenzeUnten"/> Tagen bis zur Frist.</summary>
    public const string OptionAbstandNah = "abstandNah";

    /// <summary>Die Kennung der Grenze, über der der weite Abstand gilt.</summary>
    public const string OptionGrenzeOben = "grenzeOben";

    /// <summary>Die Kennung der Grenze, über der der mittlere Abstand gilt.</summary>
    public const string OptionGrenzeUnten = "grenzeUnten";

    /// <summary>Die Kennung des Schalters für die Erinnerung kurz vor dem Termin.</summary>
    public const string OptionErinnerungVorTermin = "erinnerungVorTermin";

    /// <summary>Die größte einstellbare Zahl von Tagen.</summary>
    private const int MaxTage = 365;

    /// <inheritdoc/>
    public static IReadOnlyList<LaufOption> Optionen { get; } =
    [
        new(OptionAbstandWeit, "Erinnern, solange die Frist noch weit weg ist",
            "So oft wird jemand mit offener Zusage erinnert, solange die Frist weiter weg ist als die obere Grenze. " +
            "Beispiel: Bei 7 kommt einmal pro Woche eine Erinnerung.",
            LaufOptionArt.ZAHL, "Tage", Staffelungswerte.Vorgabe.AbstandWeit, 1, MaxTage),
        new(OptionAbstandMittel, "Erinnern, wenn die Frist näher kommt",
            "So oft wird erinnert, solange die Frist zwischen der unteren und der oberen Grenze liegt.",
            LaufOptionArt.ZAHL, "Tage", Staffelungswerte.Vorgabe.AbstandMittel, 1, MaxTage),
        new(OptionAbstandNah, "Erinnern kurz vor der Frist",
            "So oft wird erinnert, wenn die Frist höchstens so weit weg ist wie die untere Grenze. Bei 1 gibt es jeden Tag eine Erinnerung.",
            LaufOptionArt.ZAHL, "Tage", Staffelungswerte.Vorgabe.AbstandNah, 1, MaxTage),
        new(OptionGrenzeOben, "Obere Grenze",
            "Liegt die Frist weiter in der Zukunft als hier eingetragen, gilt sie als weit weg. Der Wert muss größer sein als die untere Grenze.",
            LaufOptionArt.ZAHL, "Tage", Staffelungswerte.Vorgabe.GrenzeOben, 1, MaxTage, MussGroesserSeinAls: OptionGrenzeUnten),
        new(OptionGrenzeUnten, "Untere Grenze",
            "Liegt die Frist höchstens so viele Tage in der Zukunft, gilt sie als nah und es wird im kurzen Abstand erinnert.",
            LaufOptionArt.ZAHL, "Tage", Staffelungswerte.Vorgabe.GrenzeUnten, 1, MaxTage),
        new(OptionErinnerungVorTermin, "Erinnerung vor dem Termin",
            "Wer zugesagt hat, bekommt drei Tage vor dem Termin noch einmal Treffpunkt, Uhrzeit und Kalenderdatei zugeschickt. " +
            "Ausgeschaltet entfällt diese Nachricht.",
            LaufOptionArt.SCHALTER, null, 1, 0, 1),
    ];

    public async Task<LaufErgebnis> Ausfuehren(CancellationToken ct)
    {
        var jetzt = DateTime.UtcNow;
        try
        {
            var zusagen = await erinnerungen.ZusageErinnerungen(jetzt);
            var termine = await erinnerungen.TerminErinnerungen(jetzt);
            var meldung =
                $"Erinnerungen: {zusagen.Mitglieder} Mitglieder zu {zusagen.Zusagen} offenen Zusagen, " +
                $"{termine.Termine} bevorstehende Termine an {termine.Empfaenger} Zusager";
            logger.LogInformation("{Meldung}", meldung);
            await protokoll.Info(ProtokollBereich.ERINNERUNGEN, meldung);
            return LaufErgebnis.Ok(meldung);
        }
        catch (Exception fehler)
        {
            logger.LogError(fehler, "Der taegliche Erinnerungslauf ist abgebrochen");
            await protokoll.Fehler(ProtokollBereich.ERINNERUNGEN, "Der tägliche Erinnerungslauf ist abgebrochen", fehler.ToString());
            return LaufErgebnis.Fehler("Der Erinnerungslauf ist abgebrochen: " + fehler.Message);
        }
    }
}
