using Fortissimo.Api.Mail;
using Fortissimo.Api.Push;
using Fortissimo.Api.Storage;
using Fortissimo.Api.Zeitplan;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
// Namensalias noetig: "Fortissimo.Api.Tests" enthaelt selbst einen Unternamensraum
// "Mail" (Tests/Mail/MailVersandTests.cs), der beim unqualifizierten Zugriff ueberall
// unterhalb von Fortissimo.Api.Tests den gleichnamigen Typ verdeckt (CS0118).
using MailNachricht = Fortissimo.Api.Mail.Mail;

namespace Fortissimo.Api.Tests.Infrastruktur;

public sealed class MailFake : IMailVersand
{
    public List<MailNachricht> Gesendet { get; } = [];
    public List<(string Empfaenger, string Link)> ResetLinks { get; } = [];
    public Task Sende(MailNachricht mail) { Gesendet.Add(mail); return Task.CompletedTask; }
    public Task SendePasswortReset(string e, string link) { ResetLinks.Add((e, link)); return Task.CompletedTask; }
}

public sealed class SpeicherFake : IStorage
{
    public Dictionary<string, (byte[] Inhalt, string MimeType)> Objekte { get; } = [];
    public async Task Upload(string key, Stream inhalt, long laenge, string mimeType) { using var ms = new MemoryStream(); await inhalt.CopyToAsync(ms); Objekte[key] = (ms.ToArray(), mimeType); }
    public Task Lade(string key, Stream ziel) { if (!Objekte.ContainsKey(key)) throw new FileNotFoundException(key); var inhalt = Objekte[key].Inhalt; return ziel.WriteAsync(inhalt, 0, inhalt.Length); }
    public Task Loesche(string key) { Objekte.Remove(key); return Task.CompletedTask; }
}

public sealed class PushFake : IPush
{
    public List<(int UserId, PushMeldung Meldung)> Gesendet { get; } = [];
    public bool IstAktiv => true;
    public string? OeffentlicherSchluessel => "test-schluessel";
    public Task Abonniere(int userId, PushAboDaten abo) => Task.CompletedTask;
    public Task Kuendige(int userId, string endpoint) => Task.CompletedTask;
    public Task<int> SendeAn(int userId, PushMeldung m) { Gesendet.Add((userId, m)); return Task.FromResult(1); }
}

/// Haengt Fake-Implementierungen fuer Aussenwelt-Dienste ein (Mail, Storage, Push), damit
/// Tests weder SMTP/Mailpit noch ein Dateiverzeichnis noch einen echten Push-Dienst brauchen.
///
/// Je Fabrik eine eigene Instanz, nicht prozessweit: Eine Testklasse leert eine dieser
/// Listen unmittelbar vor ihrer Pruefung. Solange nichts parallel laeuft, ist das sicher -
/// wer die Testreihe spaeter parallelisiert, faende sonst genau hier den Fehler, den
/// niemand sucht. Der Preis ist ein Feld statt eines statischen Zugriffs.
public sealed class Fakes
{
    public MailFake Mail { get; } = new();
    public SpeicherFake Speicher { get; } = new();
    public PushFake Push { get; } = new();

    /// `pushEcht`: Der Push-Controller-Test prueft gegen den echten `PushDienst`
    /// (DB + Fake-HttpClient), nicht gegen `PushFake` - dafuer bleibt `IPush` unangetastet,
    /// wenn der Aufrufer hier `true` uebergibt. Die echte Ablage bleibt in Tests ohnehin
    /// aussen vor (Program.cs registriert sie nur ausserhalb der Testumgebung).
    ///
    /// `mailEcht` ist dasselbe fuer die Post, und es gibt genau einen Grund dafuer:
    /// `MailVersandVerdrahtungTests` prueft, dass `IMailVersand` wirklich die `MailWeiche`
    /// ist. Solange dieser Fake davorsteht, ist diese Frage nicht zu beantworten - und an
    /// der Verdrahtung haengt der ganze Schutz (Program.cs sagt es selbst: "Wuerde
    /// MailVersand direkt als IMailVersand registriert, liefe der Schutz ins Leere").
    public void Einhaengen(IServiceCollection services, bool pushEcht, bool mailEcht = false)
    {
        if (!mailEcht) { services.RemoveAll<IMailVersand>(); services.AddSingleton<IMailVersand>(Mail); }
        services.RemoveAll<IStorage>(); services.AddSingleton<IStorage>(Speicher);
        if (!pushEcht) { services.RemoveAll<IPush>(); services.AddSingleton<IPush>(Push); }
        services.RemoveAll<ZeitplanRegistrierung>();
    }
}
