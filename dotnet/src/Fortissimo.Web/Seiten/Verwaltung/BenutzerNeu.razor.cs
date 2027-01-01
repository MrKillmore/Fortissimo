using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class BenutzerNeu
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    private IReadOnlyList<Auswahleintrag> mitglieder = [];
    private bool laeuft = true;
    private string? fehler;

    /// Die im Mitgliederbestand hinterlegten Adressen, fuer den Vorschlag im Formular.
    /// Faellt aus derselben Abfrage ab - `MitgliedDto` traegt die Adresse ohnehin mit.
    private Dictionary<int, string?> emailJeMitglied = [];

    protected override async Task OnInitializedAsync()
    {
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            var alle = await Api.Mitglieder();

            // Nur AKTIVE zur Auswahl: Ein neues Konto fuer jemanden anzulegen, der
            // ausgetreten ist, ist kein Vorgang, den es zu unterstuetzen gilt - und die Liste
            // waere fast doppelt so lang (105 statt 59 im Bestand vom 2026-09-18). Dieselbe
            // Definition wie ueberall sonst: `Mitgliederfilter.IstAktiv`.
            var heute = DateTime.UtcNow;
            mitglieder = Auswahleintrag.Aus(alle, null, m => m.Id,
                m => Mitgliederfilter.IstAktiv(m, heute), m => $"{m.Vorname} {m.Nachname}");

            // Die Adressen ALLER Mitglieder: Das Woerterbuch wird nur gefragt, wenn eine Id
            // aus der Auswahl kommt - dort stehen ohnehin nur aktive.
            emailJeMitglied = alle.ToDictionary(m => m.Id, m => m.Email);
        });
        laeuft = false;
    }

    private string? EMailZumMitglied(int id) => emailJeMitglied.GetValueOrDefault(id);
}
