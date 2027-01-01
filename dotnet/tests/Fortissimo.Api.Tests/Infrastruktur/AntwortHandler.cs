using System.Net;

namespace Fortissimo.Api.Tests.Infrastruktur;

/// Ein `HttpMessageHandler`, der jede Anfrage mit demselben Status beantwortet, ohne sie
/// zu versenden - fuer Tests, die einen `HttpClient` brauchen, aber kein echtes Ziel
/// (z. B. `PushDienst`s Web-Push-Transport). Gemeinsam genutzt von `PushDienstTests`
/// (Task 7) und `PushControllerTests` (Task 10).
public sealed class AntwortHandler(HttpStatusCode status) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) => Task.FromResult(new HttpResponseMessage(status));
}
