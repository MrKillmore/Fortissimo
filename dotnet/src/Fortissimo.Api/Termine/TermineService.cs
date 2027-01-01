using Fortissimo.Api.Common;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Terminarten;
using Fortissimo.Shared.Termine;

namespace Fortissimo.Api.Termine;

public sealed class TermineService(TermineRepository repository, TerminAbschlussService abschluss)
{
    public async Task<List<TerminMitVorgaengenDto>> FindAll() => (await repository.FindAll()).Select(ZuMitVorgaengen).ToList();

    public async Task<List<TerminMitZusagenDto>> FindByJahr(int jahr) => (await repository.FindByJahr(jahr)).Select(ZuMitZusagen).ToList();

    /// Die Jahre fuer die Auswahlbox. Das aktuelle Jahr ist immer dabei, auch wenn es
    /// noch keinen Termin traegt - die Box soll darauf vorbelegt starten koennen.
    public async Task<List<int>> GetJahre()
    {
        var ausBestand = await repository.FindJahre();
        var jahre = new HashSet<int>(ausBestand) { DateTime.UtcNow.Year };
        return jahre.OrderByDescending(j => j).ToList();
    }

    public async Task<TerminDto> FindById(int id) =>
        Zu(await repository.FindById(id) ?? throw HttpFehler.NichtGefunden($"Termin {id} existiert nicht"));

    public async Task<TerminDto> Create(CreateTerminDto dto)
    {
        var terminart = await repository.FindTerminartById(dto.TerminartId!.Value)
            ?? throw HttpFehler.NichtGefunden($"Terminart {dto.TerminartId} existiert nicht");

        var mindestbesetzung = dto.Mindestbesetzung ?? terminart.TerminartMindestbesetzung.Select(z =>
            new MindestbesetzungSchreibDto { InstrumententypId = z.InstrumententypId, Stimme = z.Stimme, Anzahl = z.Anzahl }).ToList();
        var preisCent = dto.PreisCent ?? terminart.PreisvorschlagCent;

        return Zu(await repository.Create(dto, mindestbesetzung, preisCent));
    }

    /// <summary>
    /// Legt denselben Termin ein Jahr spaeter noch einmal an - als **Vorschlag**, den
    /// danach jemand bestaetigt oder eben nicht (Wunsch des Nutzers vom 2026-10-03:
    /// "quasi eine Kombination aus Neuer Termin + Vorbelegung der alten Werte + neues
    /// Termindatum in einem Jahr").
    ///
    /// **Mit kommen die Termindaten**: Bezeichnung, Terminart, Kunde, Preis, Sichtbarkeit,
    /// Orte und Uhrzeiten, Dauern, Ablaufplan und die Mindestbesetzung.
    ///
    /// **Nicht mit kommen:**
    /// - **Die Zusagen** - ausdrueckliche Warnung des Nutzers. Sie entstehen ueber
    ///   `POST termine/{id}/zusagen`, wenn jemand gefragt wird; an einem Termin, den noch
    ///   niemand bestaetigt hat, haetten sie nichts zu suchen, und die Erinnerungsautomatik
    ///   schriebe die Leute an.
    /// - Dateianhaenge, Spielauftrag und Rechnung: Sie gehoeren zum VORGANG des alten
    ///   Termins, nicht zu seinen Daten.
    /// - Der Vermerk ueber versandte Erinnerungen - er waere von Anfang an gelogen.
    /// - **Die Zusagefrist**: Die des Vorjahrs ist laengst abgelaufen und wuerde die
    ///   Erinnerung sofort ausloesen. Ohne sie faellt die Frist auf das Termindatum zurueck
    ///   (siehe `Antwortfrist.Stichtag`).
    ///
    /// **Warum `repository.Create` direkt und nicht `Create(dto)` daruber:** Jene Methode
    /// faellt bei fehlendem Preis auf den Preisvorschlag der Terminart zurueck. Fuer eine
    /// Neuanlage ist das richtig, fuer eine Kopie waere es falsch - aus "kein Preis
    /// erfasst" wuerde stillschweigend eine Gage, und der Termin bekaeme einen
    /// Abrechnungsreiter, den die Quelle nie hatte. Die Kopie reicht den Preis der Quelle
    /// durch, auch wenn er `null` ist.
    /// </summary>
    public async Task<TerminDto> Kopiere(int id)
    {
        var quelle = await repository.FindById(id)
            ?? throw HttpFehler.NichtGefunden($"Termin {id} existiert nicht");

        var dto = new CreateTerminDto
        {
            Datum = Folgetermin.ImNaechstenJahr(quelle.Datum),
            Bezeichnung = quelle.Bezeichnung,
            TerminartId = quelle.TerminartId,
            KundeId = quelle.KundeId,
            OeffentlichSichtbar = quelle.OeffentlichSichtbar,
            Auftrittsort = quelle.Auftrittsort,
            AuftrittsortUhrzeit = quelle.AuftrittsortUhrzeit,
            Treffpunkt = quelle.Treffpunkt,
            TreffpunktUhrzeit = quelle.TreffpunktUhrzeit,
            DauerGesamtMinuten = quelle.DauerGesamtMinuten,
            DauerAuftrittMinuten = quelle.DauerAuftrittMinuten,
            Ablaufplan = quelle.Ablaufplan,
            // ZusageAblaufdatum bleibt leer - siehe oben.
        };

        var mindestbesetzung = quelle.TerminMindestbesetzung
            .Select(z => new MindestbesetzungSchreibDto
            {
                InstrumententypId = z.InstrumententypId,
                Stimme = z.Stimme,
                Anzahl = z.Anzahl,
            })
            .ToList();

        // Der Status kommt NICHT aus der Quelle: Ein neuer Termin ist ANGEFRAGT (der erste
        // Wert der Aufzaehlung, den die Datenbank von selbst setzt), und genau das soll die
        // Kopie sein - ein Vorschlag, auch wenn das Vorbild laengst bestaetigt war.
        return Zu(await repository.Create(dto, mindestbesetzung, quelle.PreisCent, quelle.KundeName));
    }

    public async Task<TerminDto> Update(int id, UpdateTerminDto dto)
    {
        var t = await repository.Update(id, dto) ?? throw HttpFehler.NichtGefunden($"Termin {id} existiert nicht");
        // Wer einen bezahlten Termin auf "durchgefuehrt" setzt, soll ihn gleich abgeschlossen sehen.
        if (await abschluss.PruefeUndSchliesse(id)) t.Status = TerminStatus.ABGESCHLOSSEN;
        return Zu(t);
    }

    /// Die Besetzungsuebersicht: je Instrumententyp und Stimme, wie viele der dafuer
    /// zustaendigen Mitglieder zugesagt, abgesagt oder noch nicht geantwortet haben.
    ///
    /// Wer "zustaendig" ist, entscheidet die VORTRAGSART der Terminart - die
    /// Instrumentenzuordnung eines Mitglieds haengt daran (Instrumentenzuordnung.VortragsartId).
    /// Fehlt sie an der Terminart, kommt eine leere Uebersicht zurueck; ueber alle
    /// Vortragsarten zu summieren waere falsch, weil ein Mitglied je Vortragsart eine
    /// Zuordnung hat und dabei mehrfach gezaehlt wuerde.
    public async Task<TerminBesetzungDto> GetBesetzung(int terminId)
    {
        var termin = await repository.FindByIdMitTerminart(terminId)
            ?? throw HttpFehler.NichtGefunden($"Termin {terminId} existiert nicht");

        if (termin.Terminart.VortragsartId is not { } vortragsartId)
            return new TerminBesetzungDto(null, null, []);

        var zusagen = await repository.FindBesetzung(terminId, vortragsartId);
        var typen = (await repository.FindInstrumententypen()).ToDictionary(t => t.Id);

        // Mehrere Zeilen zu demselben Instrumententyp und derselben Stimme sind in der
        // Datenbank nicht ausgeschlossen (kein eindeutiger Index). Sie werden addiert - zwei
        // Zeilen "Floete, 1. Stimme" mit 2 und 3 heissen zusammen 5.
        var mindest = termin.TerminMindestbesetzung
            .GroupBy(m => (m.InstrumententypId, m.Stimme))
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Anzahl));

        // Die Zeilenmenge ist die VEREINIGUNG aus beidem: Eine hinterlegte Mindestbesetzung
        // ohne einen einzigen zustaendigen Spieler muss sichtbar bleiben - gerade die ist ja
        // unterbesetzt. Umgekehrt gehoert auch ein Instrumententyp in die Liste, fuer den gar
        // keine Mindestanzahl festgelegt wurde.
        //
        // NICHT dazu gehoeren Besetzungen, fuer die es zwar Spieler im Verein gaebe, die zu
        // diesem Termin aber niemand gefragt hat: Zu einer Vorstandssitzung wird ein anderer
        // Kreis eingeladen, und deren Instrumente haben hier nichts zu suchen.
        var schluessel = zusagen
            .Select(z => (z.InstrumententypId, z.Stimme))
            .Concat(mindest.Keys)
            .Distinct();

        var zeilen = schluessel
            .Select(k => new BesetzungZeileDto(
                k.InstrumententypId,
                typen.TryGetValue(k.InstrumententypId, out var typ) ? typ.Wert : $"#{k.InstrumententypId}",
                k.Stimme,
                Zaehle(zusagen, k, ZusageStatus.ZUGESAGT),
                Zaehle(zusagen, k, ZusageStatus.ABGESAGT),
                Zaehle(zusagen, k, ZusageStatus.OFFEN),
                ZaehleAnwesende(zusagen, k),
                mindest.TryGetValue(k, out var anzahl) ? anzahl : null))
            .OrderBy(z => typen.TryGetValue(z.InstrumententypId, out var typ) ? typ.Sortierung : int.MaxValue)
            .ThenBy(z => z.Instrumententyp, StringComparer.CurrentCulture)
            .ThenBy(z => z.Stimme)
            .ToList();

        return new TerminBesetzungDto(vortragsartId, termin.Terminart.Vortragsart?.Wert, zeilen);
    }

    private static int Zaehle(List<BesetzungRohzeile> zusagen, (int InstrumententypId, int Stimme) k, ZusageStatus status) =>
        zusagen.Count(z => z.InstrumententypId == k.InstrumententypId && z.Stimme == k.Stimme && z.Status == status);

    /// Die tatsaechlich Anwesenden dieser Besetzung. **Ohne Statusbedingung**: Wer trotz
    /// Absage erscheint, war da - und wer zusagte und wegblieb, war es nicht. Die Spalte
    /// waere sonst nur eine zweite Schreibweise von "zugesagt".
    private static int ZaehleAnwesende(List<BesetzungRohzeile> zusagen, (int InstrumententypId, int Stimme) k) =>
        zusagen.Count(z => z.InstrumententypId == k.InstrumententypId && z.Stimme == k.Stimme && z.Anwesend);

    public async Task<List<int>> GetAnwesenheit(int terminId)
    {
        _ = await repository.FindById(terminId) ?? throw HttpFehler.NichtGefunden($"Termin {terminId} existiert nicht");
        return await repository.FindAnwesendeMitgliedIds(terminId);
    }

    public async Task SetAnwesenheit(int terminId, List<int> mitgliedIds)
    {
        _ = await repository.FindById(terminId) ?? throw HttpFehler.NichtGefunden($"Termin {terminId} existiert nicht");
        await repository.SetAnwesenheit(terminId, mitgliedIds);
        await abschluss.PruefeUndSchliesse(terminId);
    }

    public async Task SetEinzelAnwesenheit(int terminId, int mitgliedId, bool anwesend)
    {
        _ = await repository.FindById(terminId) ?? throw HttpFehler.NichtGefunden($"Termin {terminId} existiert nicht");
        await repository.SetEinzelAnwesenheit(terminId, mitgliedId, anwesend);
        await abschluss.PruefeUndSchliesse(terminId);
    }

    private static List<Fortissimo.Shared.Termine.MindestbesetzungZeileDto> ZuMindestbesetzung(Termin t) =>
        t.TerminMindestbesetzung.Select(z => new Fortissimo.Shared.Termine.MindestbesetzungZeileDto(z.Id, z.TerminId, z.InstrumententypId, z.Stimme, z.Anzahl)).ToList();

    private static TerminDto Zu(Termin t) => new(
        t.Id, t.AltId, t.Bezeichnung, t.Datum, t.TerminartId, t.KundeId, t.PreisCent, t.Status, t.OeffentlichSichtbar,
        t.Auftrittsort, t.AuftrittsortUhrzeit, t.Treffpunkt, t.TreffpunktUhrzeit, t.DauerGesamtMinuten, t.DauerAuftrittMinuten,
        t.Ablaufplan, t.ZusageAblaufdatum, t.ErinnerungVorTerminGesendetAm, t.CreatedAt, ZuMindestbesetzung(t), t.KundeName);

    private static TerminMitVorgaengenDto ZuMitVorgaengen(Termin t) => new(
        t.Id, t.AltId, t.Bezeichnung, t.Datum, t.TerminartId, t.KundeId, t.PreisCent, t.Status, t.OeffentlichSichtbar,
        t.Auftrittsort, t.AuftrittsortUhrzeit, t.Treffpunkt, t.TreffpunktUhrzeit, t.DauerGesamtMinuten, t.DauerAuftrittMinuten,
        t.Ablaufplan, t.ZusageAblaufdatum, t.ErinnerungVorTerminGesendetAm, t.CreatedAt, ZuMindestbesetzung(t),
        t.Spielauftrag is null ? null : new TerminSpielauftragDto(t.Spielauftrag.Status),
        t.Rechnung is null ? null : new TerminRechnungDto(t.Rechnung.Status), t.KundeName);

    private static TerminMitZusagenDto ZuMitZusagen(Termin t) => new(
        t.Id, t.AltId, t.Bezeichnung, t.Datum, t.TerminartId, t.KundeId, t.PreisCent, t.Status, t.OeffentlichSichtbar,
        t.Auftrittsort, t.AuftrittsortUhrzeit, t.Treffpunkt, t.TreffpunktUhrzeit, t.DauerGesamtMinuten, t.DauerAuftrittMinuten,
        t.Ablaufplan, t.ZusageAblaufdatum, t.ErinnerungVorTerminGesendetAm, t.CreatedAt, ZuMindestbesetzung(t),
        new ZusageZahlenDto(t.TerminZusage.Count, t.TerminZusage.Count(z => z.Status == ZusageStatus.ZUGESAGT), t.TerminZusage.Count(z => z.Status == ZusageStatus.OFFEN)), t.KundeName);
}
