using System.Text.Json;

namespace Fortissimo.Api.Tests.Infrastruktur;

public static class JsonEinstellungenFuerTests
{
    public static JsonSerializerOptions Erzeuge() =>
        Fortissimo.Api.Common.JsonEinstellungen.Anwenden(new JsonSerializerOptions(JsonSerializerDefaults.Web));
}
