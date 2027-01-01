using System.ComponentModel.DataAnnotations;

namespace Fortissimo.Shared.Kundenpost;

/// Vorschlag fuer Empfaenger, Betreff und Text - der Vorstand darf alles vor dem Versand
/// noch aendern.
public sealed record MailentwurfDto(string Empfaenger, string Betreff, string Text);

/// Was tatsaechlich verschickt wird.
public sealed class SendeKundenpostDto
{
    private string _betreff = null!;
    private string _text = null!;

    [Required(ErrorMessage = "Betreff ist erforderlich")]
    [MinLength(1, ErrorMessage = "Betreff darf nicht leer sein")]
    public string Betreff { get => _betreff; set => _betreff = value?.Trim()!; }

    [Required(ErrorMessage = "Text ist erforderlich")]
    [MinLength(1, ErrorMessage = "Text darf nicht leer sein")]
    public string Text { get => _text; set => _text = value?.Trim()!; }
}
