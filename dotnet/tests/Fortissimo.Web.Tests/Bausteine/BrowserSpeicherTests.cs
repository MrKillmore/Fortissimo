using Bunit;
using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// <summary>Verifies that <see cref="BrowserSpeicher"/> calls the browser's own local storage.</summary>
public class BrowserSpeicherTests
{
    /// <summary>Reading, writing and removing map to the three functions of localStorage.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Ruft_die_Funktionen_des_Browsers_auf()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Setup<string?>("localStorage.getItem", "a").SetResult("1");
        ctx.JSInterop.SetupVoid("localStorage.setItem", "b", "2").SetVoidResult();
        ctx.JSInterop.SetupVoid("localStorage.removeItem", "c").SetVoidResult();
        var speicher = new BrowserSpeicher(ctx.JSInterop.JSRuntime);

        var gelesen = await speicher.Lese("a");
        await speicher.Schreibe("b", "2");
        await speicher.Entferne("c");

        Assert.That(gelesen, Is.EqualTo("1"));
        ctx.JSInterop.VerifyInvoke("localStorage.setItem");
        ctx.JSInterop.VerifyInvoke("localStorage.removeItem");
    }
}
