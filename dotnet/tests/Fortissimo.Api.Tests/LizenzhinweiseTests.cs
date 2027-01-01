using System.Xml.Linq;

namespace Fortissimo.Api.Tests;

/// <summary>Verifies that the third-party notices keep up with the shipped packages.</summary>
public class LizenzhinweiseTests
{
    /// <summary>Represents the projects whose packages end up in the published images.</summary>
    private static readonly string[] AusgelieferteProjekte = ["Fortissimo.Api", "Fortissimo.Data", "Fortissimo.Shared", "Fortissimo.Web"];

    /// <summary>Every package a shipped project references is listed with its current version.</summary>
    [Test]
    public void Jedes_ausgelieferte_Paket_steht_mit_seiner_Version_in_den_Hinweisen()
    {
        var wurzel = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (!File.Exists(Path.Combine(wurzel.FullName, "VERSION"))) wurzel = wurzel.Parent!;
        var versionen = XDocument.Load(Path.Combine(wurzel.FullName, "dotnet", "Directory.Packages.props"))
            .Descendants("PackageVersion")
            .ToDictionary(e => e.Attribute("Include")!.Value, e => e.Attribute("Version")!.Value);
        var hinweise = File.ReadAllText(Path.Combine(wurzel.FullName, "licenses", "THIRD-PARTY-NOTICES.md"));

        var fehlend = AusgelieferteProjekte
            .SelectMany(p => XDocument.Load(Path.Combine(wurzel.FullName, "dotnet", "src", p, p + ".csproj")).Descendants("PackageReference"))
            .Where(e => e.Element("PrivateAssets") is null && e.Attribute("PrivateAssets") is null)
            .Select(e => e.Attribute("Include")!.Value)
            .Distinct()
            .Where(name => !hinweise.Contains($"| {name} | {versionen[name]} |"))
            .ToList();

        Assert.That(fehlend, Is.Empty, "tools/lizenzen.py neu laufen lassen");
    }
}
