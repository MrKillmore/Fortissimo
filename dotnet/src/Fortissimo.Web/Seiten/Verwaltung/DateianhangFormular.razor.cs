using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Json;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class DateianhangFormular
{
    /// Wohin nach dem Speichern und beim Abbrechen. Die Dateiliste steckt in einem Dutzend
    /// Seiten - ohne diesen Weg landete man nach dem Bearbeiten irgendwo, nur nicht dort,
    /// wo man herkam.
    [Parameter, EditorRequired] public string Zurueck { get; set; } = "/dateien";

    /// Der Anhang, wie er beim Oeffnen stand. Dient dem Formular als Ausgangswert und den
    /// Angaben darunter (Groesse, Typ, Zeitpunkt) als Quelle.
    [Parameter, EditorRequired] public DateianhangDto Anhang { get; set; } = null!;

    /// Die waehlbaren Kategorien - die Liste haelt die aufrufende Seite ohnehin schon, ein
    /// zweiter Serveraufruf von hier aus waere verschenkt.
    [Parameter, EditorRequired] public IReadOnlyList<Auswahleintrag> Kategorien { get; set; } = [];

    [Inject] private Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private Formularmodell formular = new();

    protected override void OnInitialized() =>
        formular = new Formularmodell { Dateiname = Anhang.Dateiname, KategorieId = Anhang.KategorieId };

    /// Geschickt wird nur, was sich geaendert hat - `Feld&lt;T&gt;` unterscheidet "nicht
    /// angegeben" von "auf null gesetzt", und der Server laesst ein nicht gesetztes Feld
    /// unangetastet.
    private async Task<bool> Speichern()
    {
        var dto = new UpdateDateianhangDto();
        var name = formular.Dateiname?.Trim() ?? "";
        if (name != Anhang.Dateiname) dto.Dateiname = Feld<string>.Mit(name);
        if (formular.KategorieId != Anhang.KategorieId) dto.KategorieId = Feld<int?>.Mit(formular.KategorieId);

        await Api.DateianhangAendern(Anhang.Id, dto);
        Navigation.NavigateTo(Zurueck);
        return true;
    }

    private sealed class Formularmodell
    {
        [Required(ErrorMessage = "Dateiname ist erforderlich")]
        [MinLength(1, ErrorMessage = "Dateiname darf nicht leer sein")]
        public string? Dateiname { get; set; }

        public int? KategorieId { get; set; }
    }
}
