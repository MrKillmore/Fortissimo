using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Data;

public class DesignZeitFabrik : IDesignTimeDbContextFactory<FortissimoDbContext>
{
    public FortissimoDbContext CreateDbContext(string[] args)
    {
        var url = Environment.GetEnvironmentVariable("DATABASE_URL") ?? "postgresql://fortissimo:x@127.0.0.1:5432/fortissimo";
        var sp = new ServiceCollection().AddFortissimoDbContext(DatenbankUrl.NachNpgsql(url)).BuildServiceProvider();
        return sp.GetRequiredService<FortissimoDbContext>();
    }
}
