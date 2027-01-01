using System.Collections;
using System.ComponentModel.DataAnnotations;

namespace Fortissimo.Shared.Json;

/// Die Elemente einer Liste duerfen sich nicht wiederholen - sonst 400. Getragen von den
/// Id-Listen der Anwesenheits-, Nachrichten- und Einzelproben-DTOs, wo eine doppelte Id
/// sonst doppelt verarbeitet wuerde. `null` ist gueltig, dafuer ist `[Required]` da.
public sealed class ArrayEindeutigAttribute : ValidationAttribute
{
    public ArrayEindeutigAttribute() : base("Die Liste darf keine doppelten Werte enthalten") { }

    public override bool IsValid(object? value)
    {
        if (value is not IEnumerable liste) return true;
        var elemente = liste.Cast<object?>().ToList();
        return elemente.Distinct().Count() == elemente.Count;
    }
}

/// Dasselbe fuer eine Id-Liste in einem PATCH-DTO, also hinter `Feld&lt;List&lt;int&gt;&gt;`.
///
/// **Ein eigenes Attribut ist noetig**, obwohl `ArrayEindeutig` daneben steht: Dessen
/// Pruefung bekommt den `Feld&lt;&gt;`-Wrapper gereicht, nicht die Liste darin - und ein
/// Wrapper ist kein `IEnumerable`, also galt jede Liste stillschweigend als gueltig. Am
/// 2026-09-15 aufgefallen, als ein PATCH mit zweimal derselben Amt-Id mit 200 durchging,
/// obwohl `[ArrayEindeutig]` am Feld stand.
public sealed class FeldArrayEindeutigAttribute : ValidationAttribute
{
    public FeldArrayEindeutigAttribute() : base("Die Liste darf keine doppelten Werte enthalten") { }

    public override bool IsValid(object? value)
    {
        if (value is not Feld<List<int>> feld || !feld.Gesetzt || feld.Wert is null) return true;
        return feld.Wert.Distinct().Count() == feld.Wert.Count;
    }
}
