using MudBlazor;

namespace Fortissimo.Web.Common;

/// Das Erscheinungsbild aus `docs/konzept/11-design.md` - Farben und Schriften, wie sie zu
/// Projektbeginn festgelegt wurden.
///
/// **Bei der Portierung nach Blazor ist davon das meiste verlorengegangen** (Nutzer am
/// 2026-09-15: „das design inkl. farbgebung ... ist aus der jetzigen seite verschwunden").
/// Gerettet hatten sich nur Ink und Paper, und die auch nur, weil sie im PWA-Manifest
/// standen; Brass, Slate, Signal und Moss fehlten ganz, und statt Inter/IBM Plex Mono lief
/// MudBlazors Roboto-Stapel. Diese Klasse traegt die Festlegung wieder ein.
///
/// Die sechs Namen der Palette sind die des Konzepts und heissen deshalb hier genauso.
public static class FortissimoTheme
{
    /// Text, Symbole, dunkles UI - die Kopfleiste. Aus dem „ff"-Abzeichen.
    private const string Ink = "#1C2A3A";

    /// Heller Untergrund, warmes Weiss. Traegt die weissen Flaechen sichtbar.
    private const string Paper = "#F7F4EC";

    /// **Der einzige Akzent** - Messing, wie Uniformtressen und Blech. Knoepfe, aktive
    /// Zustaende, Auswahl. Das Konzept ist hier ausdruecklich: ein Akzent, nicht viele.
    private const string Brass = "#C89A46";

    /// Trennlinien und Rahmen.
    private const string Slate = "#8A93A0";

    /// **Nur** Fehler und zerstoerende Handlungen.
    private const string Signal = "#C1443C";

    /// **Nur** Erfolg und Bestaetigung - etwa eine erhaltene Zusage.
    private const string Moss = "#5C8368";

    /// Sekundaertext. Das ist ABSICHTLICH nicht `Slate`, obwohl das Konzept Slate auch
    /// fuer Sekundaertext nennt: Slate auf Paper hat ein Kontrastverhaeltnis von 2,83 und
    /// verfehlt damit die 4,5 der WCAG-Stufe AA fuer Fliesstext deutlich. Dieselbe Farbe
    /// um gut ein Fuenftel abgedunkelt erreicht 4,68 und sieht noch wie Slate aus.
    /// Als LINIE bleibt Slate unveraendert - dort gilt die Textschwelle nicht.
    private const string SlateText = "#676E78";

    /// Tabellenlinien: Slate, zum Untergrund hin aufgehellt. Volles Slate an jeder
    /// Zeilengrenze wuerde eine Liste mit hundert Eintraegen zum Gitter machen; das
    /// Konzept will „hairline-Trennlinien", keine Rahmen.
    private const string SlateLinie = "#D0D2D1";

    /// Inter fuer die Oberflaeche, IBM Plex Mono fuer Daten - beide liegen als woff2 unter
    /// `wwwroot/schriften/` und werden in `app.css` eingebunden. Kein Laufzeitaufruf nach
    /// aussen; die Fallstapel greifen, falls eine Datei fehlt.
    private static readonly string[] Schriftstapel =
        ["Inter", "-apple-system", "BlinkMacSystemFont", "Segoe UI", "Helvetica", "Arial", "sans-serif"];

    public static readonly MudTheme Standard = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = Brass,

            /// **Ink auf Brass, nicht Weiss.** Weisse Schrift auf Messing kommt auf 2,57 -
            /// eine Aufschrift, die man bei Sonnenlicht auf dem Handy nicht mehr liest.
            /// Ink darauf erreicht 5,66. Betrifft jeden gefuellten Knopf der Anwendung.
            PrimaryContrastText = Ink,

            Secondary = Ink,
            Tertiary = Slate,

            Error = Signal,
            Success = Moss,

            /// Warnungen bekommen keine eigene Farbe: Das Konzept kennt genau einen Akzent,
            /// und zwei goldtoene nebeneinander (Brass und ein Bernstein) waeren nicht mehr
            /// zu unterscheiden. Eine Warnung ist hier Signal.
            Warning = Signal,

            Info = Ink,

            Background = Paper,
            Surface = "#FFFFFF",

            AppbarBackground = Ink,
            AppbarText = "#FFFFFF",
            DrawerBackground = "#FFFFFF",
            DrawerText = Ink,
            DrawerIcon = Ink,

            TextPrimary = Ink,
            TextSecondary = SlateText,

            /// Rahmen der Flaechen und Eingabefelder. Auf dem Standardthema hoben sich die
            /// weissen Flaechen kaum vom Untergrund ab (Befund B-03).
            LinesDefault = Slate,
            LinesInputs = Slate,
            TableLines = SlateLinie,
            Divider = SlateLinie,

            ActionDefault = SlateText,
            ActionDisabled = "#A8AEB7",
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "6px",
            DrawerWidthLeft = "260px",
        },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = Schriftstapel },
            H1 = new H1Typography { FontFamily = Schriftstapel, FontWeight = "700" },
            H2 = new H2Typography { FontFamily = Schriftstapel, FontWeight = "700" },
            H3 = new H3Typography { FontFamily = Schriftstapel, FontWeight = "600" },
            H4 = new H4Typography { FontFamily = Schriftstapel, FontWeight = "600" },
            H5 = new H5Typography { FontFamily = Schriftstapel, FontWeight = "600" },
            H6 = new H6Typography { FontFamily = Schriftstapel, FontWeight = "600" },
            Subtitle1 = new Subtitle1Typography { FontFamily = Schriftstapel },
            Subtitle2 = new Subtitle2Typography { FontFamily = Schriftstapel, FontWeight = "600" },
            Body1 = new Body1Typography { FontFamily = Schriftstapel },
            Body2 = new Body2Typography { FontFamily = Schriftstapel },
            Caption = new CaptionTypography { FontFamily = Schriftstapel },

            /// Knopfaufschriften ohne Versalien: MudBlazor setzt `text-transform: uppercase`,
            /// und das hat in dieser Oberflaeche schon einmal Dateinamen geschrien (Befund
            /// aus Teilplan 4c). „Neues Mitglied" liest sich besser als „NEUES MITGLIED".
            Button = new ButtonTypography { FontFamily = Schriftstapel, FontWeight = "500", TextTransform = "none" },
        },
    };
}
