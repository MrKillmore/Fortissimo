using Fortissimo.Shared;

namespace Fortissimo.Web.Common;

/// Die Anzeigenamen der vier Rollen: der Enum-Name geht ueber die Leitung, der Text hier
/// nur auf den Schirm.
public static class Rollen
{
    public static string Text(Role rolle) => rolle switch
    {
        Role.ADMINISTRATOR => "Administrator",
        Role.VERWALTUNG => "Verwaltung",
        Role.MITGLIED => "Mitglied",
        Role.ZUSCHAUER => "Zuschauer",
        _ => rolle.ToString(),
    };

    /// In der Reihenfolge des Enums, also von der weitreichendsten zur engsten Rolle.
    public static IReadOnlyList<Role> Alle { get; } = Enum.GetValues<Role>();
}
