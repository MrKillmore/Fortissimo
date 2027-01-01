namespace Fortissimo.Data;

/// DATABASE_URL kommt aus docker-compose.yml im Prisma-Format
/// (postgresql://user:pass@host:port/db). Npgsql will Schlüssel=Wert-Paare.
public static class DatenbankUrl
{
    public static string NachNpgsql(string url)
    {
        if (!url.StartsWith("postgres", StringComparison.OrdinalIgnoreCase)) return url;
        var u = new Uri(url);
        var teile = u.UserInfo.Split(':', 2);
        var benutzer = Uri.UnescapeDataString(teile[0]);
        var passwort = teile.Length > 1 ? Uri.UnescapeDataString(teile[1]) : "";
        var port = u.Port > 0 ? u.Port : 5432;
        return $"Host={u.Host};Port={port};Database={u.AbsolutePath.TrimStart('/')};Username={benutzer};Password={passwort}";
    }
}
