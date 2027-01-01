using QuestPDF;
using QuestPDF.Drawing;
using QuestPDF.Infrastructure;

namespace Fortissimo.Api.Pdf;

/// <summary>
/// Schriftregistrierung fuer QuestPDF. QuestPDF/SkiaSharp bringt keine eigene Schriftart
/// mit; ohne Registrierung fiele jedes Dokument auf eine vom Zielsystem zufaellig
/// vorhandene Ersatzschrift zurueck und saehe von Server zu Server anders aus. Die vier
/// .ttf-Dateien liegen deshalb als eingebettete Ressource (siehe Fortissimo.Api.csproj) -
/// beim Rendern gibt es weder Dateisystem- noch Netzwerkzugriff.
///
/// Der Familienname steht in den Schriftdateien selbst: Skia liest ihn samt Gewicht und
/// Kursivstellung aus den Metadaten und ordnet alle vier der Familie "Roboto" zu.
///
/// **Dieser Schriftsatz kennt kein echtes Fett** - es gibt keinen Schnitt mit Gewicht 700,
/// der schwerste ist Medium (500). <see cref="PdfStile"/> verlangt deshalb ueberall
/// ausdruecklich <c>.Medium()</c> statt <c>.Bold()</c>: Ein <c>.Bold()</c> liefe in Skias
/// Naeherungslogik und traefe nicht garantiert denselben Schnitt.
///
/// Kursiv ist der Vollstaendigkeit halber registriert, wird aber von keinem der drei
/// Dokumente benutzt.
/// </summary>
public static class PdfSchriften
{
    public const string Familie = "Roboto";

    private static readonly string[] Dateien =
    [
        "Roboto-Regular.ttf",
        "Roboto-Medium.ttf",
        "Roboto-Italic.ttf",
        "Roboto-MediumItalic.ttf",
    ];

    private static bool registriert;
    private static readonly Lock Schloss = new();

    /// Idempotent: Program.cs ruft dies beim Start einmal auf, Tests (ApiFabrik baut je
    /// Fixture einen eigenen Testhost) koennten es mehrfach im selben Prozess tun.
    public static void Registrieren()
    {
        lock (Schloss)
        {
            if (registriert) return;

            Settings.License = LicenseType.Community;
            // Aus: POST /pdf/liste druckt beliebigen Text aus der Oberflaeche. Enthaelt der
            // ein Zeichen, das Roboto nicht hat (Emoji, seltenes Symbol), wirft QuestPDF sonst
            // eine DocumentDrawingException und der ganze Druck scheitert mit 500. Ein
            // Platzhalter im Text ist besser als ein abgebrochener Druck.
            Settings.ThrowOnMissingTextGlyphs = false;

            foreach (var datei in Dateien)
            {
                var ressource = $"{typeof(PdfSchriften).Namespace}.Fonts.{datei}";
                using var stream = typeof(PdfSchriften).Assembly.GetManifestResourceStream(ressource)
                    ?? throw new InvalidOperationException($"Schriftdatei nicht eingebettet: {ressource}");
                FontManager.RegisterFontFromStream(stream);
            }

            registriert = true;
        }
    }
}
