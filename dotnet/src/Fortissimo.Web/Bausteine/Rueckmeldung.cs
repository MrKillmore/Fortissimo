using MudBlazor;

namespace Fortissimo.Web.Bausteine;

/// Kurze Rueckmeldungen. Eine Huelle statt direkter ISnackbar-Aufrufe: So sehen Erfolg
/// und Fehler auf jeder Seite gleich aus, und eine spaetere Aenderung trifft eine Stelle.
public sealed class Rueckmeldung(ISnackbar snackbar)
{
    public void Erfolg(string text) => snackbar.Add(text, Severity.Success);

    public void Fehler(string text) => snackbar.Add(text, Severity.Error);
}
