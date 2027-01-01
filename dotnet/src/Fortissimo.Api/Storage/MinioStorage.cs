using Fortissimo.Api.Common;
using Minio;
using Minio.DataModel.Args;

namespace Fortissimo.Api.Storage;

/// Transport zu einem einzigen flachen MinIO-Bucket (kein Ordnerbaum); die Zugangsdaten
/// stehen allein in der Konfiguration. `IHostedService` legt den Bucket beim Start an.
public sealed class MinioStorage(Konfiguration konfig) : IStorage, IHostedService
{
    private readonly IMinioClient client = new MinioClient()
        .WithEndpoint(konfig.MinioEndpoint, konfig.MinioPort).WithCredentials(konfig.MinioAccessKey, konfig.MinioSecretKey).WithSSL(konfig.MinioUseSsl).Build();
    private string Bucket => konfig.MinioBucket;

    public async Task StartAsync(CancellationToken ct)
    {
        if (!await client.BucketExistsAsync(new BucketExistsArgs().WithBucket(Bucket), ct))
            await client.MakeBucketAsync(new MakeBucketArgs().WithBucket(Bucket), ct);
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

    public Task Upload(string key, Stream inhalt, long laenge, string mimeType) =>
        client.PutObjectAsync(new PutObjectArgs().WithBucket(Bucket).WithObject(key).WithStreamData(inhalt).WithObjectSize(laenge).WithContentType(mimeType));

    // Die asynchrone WithCallbackStream-Ueberladung kopiert direkt aus dem
    // HTTP-Antwortstream des MinIO-Clients in `ziel` - kein MemoryStream, keine
    // vollstaendige Kopie im Prozessspeicher.
    public Task Lade(string key, Stream ziel) =>
        client.GetObjectAsync(new GetObjectArgs().WithBucket(Bucket).WithObject(key)
            .WithCallbackStream(async (s, ct) => await s.CopyToAsync(ziel, ct)));

    public Task Loesche(string key) => client.RemoveObjectAsync(new RemoveObjectArgs().WithBucket(Bucket).WithObject(key));
}
