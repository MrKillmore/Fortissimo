namespace Fortissimo.Api.Common;

/// Registriert die Repository- und Service-Klassen der Fachmodule.
///
/// Sie haben seit dem Einzug des Grundgeruests alle dieselbe Form - ein Repository und ein
/// Service je Modul, beide `Scoped` - und standen bis hierher einzeln in `Program.cs`. Bei
/// 46 gleichlautenden Zeilen faellt ein vergessener Eintrag nicht beim Uebersetzen auf,
/// sondern erst, wenn jemand die Seite oeffnet.
///
/// **Ausgenommen sind die drei, die dieser Form NICHT folgen:** `VersionService` ist ein
/// Singleton, `ProtokollService` und `AuthService` haengen an einer Schnittstelle. Sie
/// stehen weiterhin von Hand in `Program.cs` - wer eine davon hier mit einsammelte, machte
/// aus dem Singleton stillschweigend einen Scoped und aus der Schnittstellenbindung eine
/// zweite, eigene Instanz je Bereich.
///
/// Die Kehrseite: Eine kuenftige Klasse auf `…Service` oder `…Repository`, die etwas
/// anderes als Scoped sein soll, muss hier in die Ausnahmeliste - sonst faengt der Scan sie
/// ein, ohne dass es jemand bemerkt.
public static class Moduldienste
{
    private static readonly HashSet<string> Ausgenommen =
        ["VersionService", "ProtokollService", "AuthService"];

    public static IServiceCollection AddFortissimoModule(this IServiceCollection services)
    {
        foreach (var typ in Moduldiensttypen()) services.AddScoped(typ);
        return services;
    }

    /// Oeffentlich, damit sich die Auswahl pruefen laesst, ohne einen Container zu bauen.
    /// `IsAbstract` und `IsGenericTypeDefinition` halten `BaseService` und
    /// `GenericRepository` heraus - die Bausteine selbst werden nie registriert, nur ihre
    /// Ableitungen.
    public static IEnumerable<Type> Moduldiensttypen() =>
        typeof(Moduldienste).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false, IsPublic: true })
            .Where(t => t.Name.EndsWith("Repository", StringComparison.Ordinal)
                     || t.Name.EndsWith("Service", StringComparison.Ordinal))
            .Where(t => !Ausgenommen.Contains(t.Name))
            .OrderBy(t => t.Name);
}
