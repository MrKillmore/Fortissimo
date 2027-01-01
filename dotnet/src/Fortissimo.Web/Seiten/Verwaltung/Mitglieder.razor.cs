using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Probenreihen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class Mitglieder
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private List<MitgliedDto> mitglieder = [];
    private List<StammdatenWertDto> status = [];
    private List<StammdatenWertDto> register = [];
    private List<StammdatenWertDto> anreden = [];
    private List<StammdatenWertDto> geschlechter = [];
    private List<StammdatenWertDto> jackengroessen = [];
    private List<StammdatenWertDto> hosengroessen = [];
    private List<ProbenreiheDto> probenreihen = [];
    private List<StammdatenWertDto> aemter = [];
    private bool laeuft = true;
    private string? fehler;

    /// Die Kennung des Eintrags "Alle" im Statusfeld. Null waere zweideutig - ein leeres
    /// Auswahlfeld sieht aus, als habe man vergessen, etwas zu waehlen.
    private const int AlleStatus = 0;

    /// Nimmt die gemerkte Vorauswahl von der Tabelle entgegen, wenn die Liste wieder aufgeht.
    ///
    /// Ein unbekannter Wert wird stillschweigend uebergangen: Im Sitzungsspeicher kann noch
    /// der Name einer Auswahl stehen, die es nicht mehr gibt - dann gilt die Vorgabe.
    /// Was die Tabelle sich je Liste merkt - hier der gewaehlte Status. Die Tabelle deutet
    /// den Wert nicht; was er bedeutet, weiss allein diese Seite.
    private string Vorauswahltext => statusId.ToString();

    /// Ob die Tabelle einen gemerkten Stand zurueckgemeldet hat. Nur dann bleibt die
    /// Vorbelegung unten aus: Wer aus einem Mitglied zurueckkommt, soll seine Auswahl
    /// wiederfinden und nicht die Vorgabe.
    private bool vorauswahlKamZurueck;

    private void VorauswahlSetzen(string? gemerkt)
    {
        if (!int.TryParse(gemerkt, out var id)) return;
        statusId = id;
        vorauswahlKamZurueck = true;
    }

    /// Vorbelegt wird der ERSTE Mitgliedsstatus, nicht "Alle" (Nutzer am 2026-09-19: "der
    /// erste Eintrag aus Mitgliedsstatus soll die Vorbelegung sein"). "Alle" bleibt im Feld
    /// waehlbar, ist aber nicht der Ausgangspunkt.
    ///
    /// Erst NACH dem Laden, denn vorher ist die Statusliste leer. Und nur, wenn die Tabelle
    /// keinen gemerkten Stand mitgebracht hat - sonst ueberschriebe die Vorgabe genau die
    /// Auswahl, die wiederhergestellt werden sollte.
    private void BelegeStatusVor()
    {
        if (vorauswahlKamZurueck || statusId != AlleStatus) return;

        // DIESELBE Reihenfolge wie im Auswahlfeld (siehe Auswahlfeld.Sortiert): erst das
        // Sortierfeld, dann das Alphabet. Sonst waere "der erste Eintrag" im Code ein
        // anderer als der, den der Benutzer oben stehen sieht.
        var erster = status
            .Where(w => w.Aktiv)
            .OrderBy(w => w.Sortierung)
            .ThenBy(w => w.Wert, StringComparer.CurrentCulture)
            .FirstOrDefault();
        if (erster is not null) statusId = erster.Id;
    }


    /// Der gewaehlte Mitgliedsstatus, `AlleStatus` heisst "jeder".
    private int statusId = AlleStatus;

    /// Die waehlbaren Status: die aktiven Werte plus der gerade gewaehlte, falls er
    /// abgeschaltet wurde. Dieselbe Regel wie in jedem anderen Auswahlfeld.
    ///
    /// Die Zahl im Text ist kein Schmuck: Sie ersetzt das Durchprobieren auf der Suche nach
    /// der Gruppengroesse - genau wie die Zahl an den Schaltern daneben.
    private IReadOnlyList<Auswahleintrag> Statuseintraege =>
    [
        // Sortierung -1: "Alle" steht oben, nicht dort, wo das Alphabet es hinstellte.
        new(AlleStatus, $"Alle ({mitglieder.Count})", -1),
        .. Auswahleintrag.Aus(status, statusId, w => w.Id, w => w.Aktiv,
            w => $"{w.Wert} ({mitglieder.Count(m => m.MitgliedsstatusId == w.Id)})",
            w => w.Sortierung),
    ];

    /// Ein geleertes Feld faellt auf "Alle" zurueck: Ein leeres Auswahlfeld, das eine leere
    /// Liste ergibt, waere eine Sackgasse ohne sichtbaren Grund.
    private void StatusGewaehlt(int? gewaehlt) => statusId = gewaehlt ?? AlleStatus;

    private List<MitgliedDto> Gefiltert =>
        statusId == AlleStatus
            ? mitglieder
            : [.. mitglieder.Where(m => m.MitgliedsstatusId == statusId)];

    /// Die Ämterverteilung zum Ausdrucken: je Amt, wer es innehat.
    ///
    /// **Über den GANZEN Bestand, nicht über die gefilterte Liste** - anders als beim
    /// Stammblatt daneben. Eine Ämterübersicht, die nur die gerade sichtbare Auswahl zeigt,
    /// beantwortet die Frage nicht, die man an sie stellt ("wer hat welches Amt?"), und wäre
    /// je nach Filter still unvollständig.
    ///
    /// **Unbesetzte Ämter stehen mit drin.** Gerade sie sind der Grund, so eine Liste
    /// anzusehen - ein Amt, das niemand hat, fällt in einer Aufstellung ohne Leerzeilen
    /// nirgends auf.
    private static List<string> AemterSpalten() => ["Amt", "Name", "Mitgliedsnummer"];

    private List<List<string>> AemterZeilen() =>
    [
        .. aemter
            .Where(a => a.Aktiv || mitglieder.Any(m => m.Aemter.Any(z => z.AmtId == a.Id)))
            .OrderBy(a => a.Wert, StringComparer.CurrentCulture)
            .SelectMany(amt =>
            {
                var traeger = mitglieder
                    .Where(m => m.Aemter.Any(z => z.AmtId == amt.Id))
                    .OrderBy(m => m.Nachname, StringComparer.CurrentCulture)
                    .ThenBy(m => m.Vorname, StringComparer.CurrentCulture)
                    .ToList();

                return traeger.Count == 0
                    ? [new List<string> { amt.Wert, "— nicht besetzt —", "" }]
                    : traeger.Select(m => new List<string>
                        { amt.Wert, $"{m.Vorname} {m.Nachname}", m.Mitgliedsnummer ?? "" });
            }),
    ];


    /// Als Methodengruppe, nicht als Lambda im Markup - dieselbe Falle wie bei
    /// Kunden.KennungVon (CS8917).
    private static int KennungVon(MitgliedDto m) => m.Id;

    /// Dieselbe Aufloesung fuer alle sieben Id-Spalten: Id nachschlagen, sonst "#id" statt
    /// einer stillen Luecke - eine Zahl in der Zelle zeigt wenigstens, dass dort etwas
    /// steht, das sich nicht aufloesen liess. Eine nicht gesetzte Id bleibt der
    /// Gedankenstrich.
    private static string WertText<T>(List<T> werte, int? id, Func<T, int> kennung, Func<T, string> text) =>
        id is not { } i ? "–" : werte.Where(w => kennung(w) == i).Select(text).FirstOrDefault() ?? $"#{i}";

    private static string WertText(List<StammdatenWertDto> werte, int? id) =>
        WertText(werte, id, w => w.Id, w => w.Wert);

    /// Mehrere Namen in einer Zelle, alphabetisch und mit Komma - fuer Probenreihen und
    /// Aemter, die seit dem 2026-09-15 beide mehrfach vorkommen koennen. Eine unbekannte Id
    /// erscheint als "#7" statt zu verschwinden, wie bei `WertText`: Sie waere sonst ein
    /// unsichtbarer Datenfehler.
    private static string Namen<T>(List<T> werte, IEnumerable<int> ids, Func<T, int> kennung, Func<T, string> text)
    {
        var namen = ids
            .Select(id => werte.Where(w => kennung(w) == id).Select(text).FirstOrDefault() ?? $"#{id}")
            .OrderBy(n => n, StringComparer.CurrentCulture)
            .ToList();
        return namen.Count == 0 ? "–" : string.Join(", ", namen);
    }

    /// Der Mitgliedsstatus ist als einziger nicht nullbar - deshalb ohne den
    /// Gedankenstrich-Zweig.
    private string StatusText(MitgliedDto m) =>
        status.FirstOrDefault(w => w.Id == m.MitgliedsstatusId)?.Wert ?? $"#{m.MitgliedsstatusId}";

    private static string DatumText(DateTime? datum) => datum is null ? "–" : Anzeige.Tagesdatum(datum.Value);

    private List<Spalte<MitgliedDto>> Spalten =>
    [
        new("Nachname", m => m.Nachname),
        new("Vorname", m => m.Vorname),
        new("Mitgliedsnummer", m => m.Mitgliedsnummer ?? "–"),
        new("Status", StatusText, StandardVerborgen: true),
        new("Register", m => WertText(register, m.RegisterId), StandardVerborgen: true),
        new("Probenreihen", m => Namen(probenreihen, m.Probenreihen.Select(z => z.ProbenreiheId), p => p.Id, p => p.Wert),
            StandardVerborgen: true),
        new("Anrede", m => WertText(anreden, m.AnredeId), StandardVerborgen: true),
        new("Geschlecht", m => WertText(geschlechter, m.GeschlechtId), StandardVerborgen: true),
        new("E-Mail", m => m.Email ?? "–", StandardVerborgen: true),
        new("Telefon", m => m.Telefon ?? "–", StandardVerborgen: true),
        new("Ort", m => m.Ort ?? "–", StandardVerborgen: true),
        new("PLZ", m => m.Plz ?? "–", StandardVerborgen: true),
        new("Straße", m => m.Strasse ?? "–", StandardVerborgen: true),
        new("Geburtsdatum", m => DatumText(m.Geburtsdatum), StandardVerborgen: true,
            Sortwert: m => m.Geburtsdatum),
        new("Eintrittsdatum", m => DatumText(m.Eintrittsdatum), StandardVerborgen: true,
            Sortwert: m => m.Eintrittsdatum),
        new("Austrittsdatum", m => DatumText(m.Austrittsdatum), StandardVerborgen: true,
            Sortwert: m => m.Austrittsdatum),
        new("Ämter", m => Namen(aemter, m.Aemter.Select(z => z.AmtId), w => w.Id, w => w.Wert),
            StandardVerborgen: true),
        new("Spieltermine", m => m.NimmtAnSpielterminenTeil ? "Ja" : "Nein", StandardVerborgen: true),
        new("Minderjährig", m => m.Minderjaehrig ? "Ja" : "Nein", StandardVerborgen: true),
        new("E-Mail-Benachrichtigung", m => m.BenachrichtigungPerEmail ? "Ja" : "Nein",
            StandardVerborgen: true),
        // Die beiden Uniformgroessen sind genau der Fall, fuer den man eine Spalte
        // einblendet und die Liste druckt: die Sammelbestellung beim Ausstatter.
        new("Jackengröße", m => WertText(jackengroessen, m.JackengroesseId), StandardVerborgen: true),
        new("Hosengröße", m => WertText(hosengroessen, m.HosengroesseId), StandardVerborgen: true),
        new("Konto", m => m.UserId is null ? "Nein" : "Ja", StandardVerborgen: true),
        new("Angelegt", m => Anzeige.Zeitpunkt(m.CreatedAt), StandardVerborgen: true,
            Sortwert: m => m.CreatedAt),
    ];

    /// Die Mitgliederliste selbst bleibt ausdruecklich UNGESCHUETZT - ohne sie gibt es
    /// nichts zu zeigen, und ihr Ausfall gehoert gemeldet. Die sieben Nebenlisten dagegen
    /// laufen ueber `Ladehelfer.Notfalls`: Ein Ausfall kostet dort Namen, nicht die Liste.
    protected override async Task OnInitializedAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            // MitgliedDto traegt nur Ids - die Texte kommen aus den Stammdaten. auchInaktive,
            // weil ein abgeschalteter Status in der Liste sonst als "#7" stuende.
            //
            // NEBENLAEUFIG, nicht nacheinander: Keine der acht Abfragen haengt von einer
            // anderen ab, sequenziell kostete die Seite acht Umlaeufe hintereinander.
            // `HttpClient` ist fuer nebenlaeufige Anfragen ausgelegt; `Task.WhenAll` wirft
            // die erste Ausnahme, und `Ladehelfer.Fehlermeldung` faengt sie wie bisher.
            var mitgliederAufgabe = Api.Mitglieder();
            var statusAufgabe = Ladehelfer.Notfalls(Api.Stammdaten("mitgliedsstatus", auchInaktive: true));
            var registerAufgabe = Ladehelfer.Notfalls(Api.Stammdaten("register-stimmlagen", auchInaktive: true));
            var anredenAufgabe = Ladehelfer.Notfalls(Api.Stammdaten("anreden", auchInaktive: true));
            var geschlechtAufgabe = Ladehelfer.Notfalls(Api.Stammdaten("geschlecht", auchInaktive: true));
            var jackenAufgabe = Ladehelfer.Notfalls(Api.Stammdaten("jackengroessen", auchInaktive: true));
            var hosenAufgabe = Ladehelfer.Notfalls(Api.Stammdaten("hosengroessen", auchInaktive: true));
            var probenreihenAufgabe = Ladehelfer.Notfalls(Api.Probenreihen());
            var aemterAufgabe = Ladehelfer.Notfalls(Api.Stammdaten("aemter", auchInaktive: true));

            await Task.WhenAll(mitgliederAufgabe, statusAufgabe, registerAufgabe, anredenAufgabe,
                geschlechtAufgabe, jackenAufgabe, hosenAufgabe, probenreihenAufgabe, aemterAufgabe);

            mitglieder = await mitgliederAufgabe;
            status = await statusAufgabe;
            register = await registerAufgabe;
            anreden = await anredenAufgabe;
            geschlechter = await geschlechtAufgabe;
            jackengroessen = await jackenAufgabe;
            hosengroessen = await hosenAufgabe;
            probenreihen = await probenreihenAufgabe;
            aemter = await aemterAufgabe;
            BelegeStatusVor();
        });
        laeuft = false;
    }

    private void Oeffnen(MitgliedDto m) => Navigation.NavigateTo($"/mitglieder/{m.Id}/bearbeiten");
}
