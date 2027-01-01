using Fortissimo.Shared.Optionen;

namespace Fortissimo.Web.Api;

public sealed partial class Api
{
    /// <summary>Returns the options of this installation.</summary>
    /// <returns>A task that represents the asynchronous operation. The task result contains the options.</returns>
    public Task<OptionenDto> Optionen() => Hole<OptionenDto>("optionen");

    /// <summary>Changes the options; only the administrator may do this.</summary>
    /// <param name="dto">The new values.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the saved options.</returns>
    public Task<OptionenDto> OptionenAendern(UpdateOptionenDto dto) => Aendere<OptionenDto>("optionen", dto);
}
