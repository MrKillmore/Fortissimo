using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Tests.Infrastruktur;

/// Test-only: es gibt in Fortissimo.Api noch keinen Endpunkt, der einen JSON-Rumpf
/// entgegennimmt. Dieser Controller existiert ausschliesslich, damit die Tests den
/// echten ASP.NET-Modellbindungspfad (unbekanntes Feld, Typfehler, Pflichtfeld,
/// Enum, BigInt) end-to-end pruefen koennen - er wird nur ueber ApiFabrik
/// (AddApplicationPart auf die Testassembly) sichtbar, niemals in Program.cs.
[ApiController]
[Route("test/wire-vertrag")]
[AllowAnonymous]
public sealed class WireVertragController : ControllerBase
{
    public sealed class Dto
    {
        [Required] public string? Pflicht { get; set; }
        public ProtokollBereich Bereich { get; set; }
        public long? AltId { get; set; }
        public int Zahl { get; set; }
    }

    // "Dto?" statt "Dto": vermeidet die separate, hier nicht relevante implizite
    // "The dto field is required."-Meldung, die ASP.NET fuer nicht-nullable
    // [FromBody]-Referenztypen zusaetzlich zur eigentlichen JSON-Fehlermeldung anhaengt.
    [HttpPost]
    public Dto Echo([FromBody] Dto? dto) => dto!;
}
