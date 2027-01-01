using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

/// <summary>Represents the heading of a page section, set off by a line.</summary>
public partial class Abschnittsueberschrift
{
    /// <summary>Gets or sets the heading text.</summary>
    [Parameter, EditorRequired] public string Titel { get; set; } = "";

    /// <summary>Gets or sets controls that stand next to the heading.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
