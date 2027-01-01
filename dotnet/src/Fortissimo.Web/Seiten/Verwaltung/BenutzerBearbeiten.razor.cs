using Fortissimo.Shared.Users;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class BenutzerBearbeiten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    private BenutzerDto? konto;
    private IReadOnlyList<Auswahleintrag> mitglieder = [];
    private bool laeuft = true;
    private string? fehler;

    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            // Kein GET /users/{id} - die Liste holen und das eigene Konto heraussuchen.
            konto = (await Api.Benutzer()).FirstOrDefault(k => k.Id == Id);
            // Aktive plus das bereits zugeordnete Mitglied - genau die Regel, fuer die es
            // `Auswahleintrag.Aus` gibt. Ohne den Zusatz verschwaende ein Konto, das an einem
            // ausgetretenen Mitglied haengt, beim naechsten Speichern seine Zuordnung.
            var heute = DateTime.UtcNow;
            mitglieder = Auswahleintrag.Aus(await Api.Mitglieder(), konto?.Mitglied?.Id, m => m.Id,
                m => Mitgliederfilter.IstAktiv(m, heute), m => $"{m.Vorname} {m.Nachname}");
        });
        laeuft = false;
    }
}
