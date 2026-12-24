using DavinciHub.Core.Infrastructure;
using DavinciHub.Core.Profiles;

namespace DavinciHub.Tests;

public class ProfileTests
{
    private static string Read(string id, string file) => File.ReadAllText(Path.Combine(DistroCatalog.DefaultDirectory, id, file));

    [Fact]
    public void Shipped_profiles_are_valid()
    {
        Assert.Empty(Sandbox.Catalog.Errors);
        Assert.Equal(["ubuntu-davinci-gnome", "arch-davinci-kde"], Sandbox.Catalog.Profiles.Select(p => p.Id));
    }

    /// <summary>Both images are built from the same sources; their flash.py erases dtbo and writes three images.</summary>
    [Theory]
    [InlineData("ubuntu-davinci-gnome")]
    [InlineData("arch-davinci-kde")]
    public void Scenario_follows_the_official_script(string id)
    {
        var scenario = Sandbox.Catalog.Profiles.Single(p => p.Id == id).Scenario;
        Assert.True(scenario.IsVerified);
        Assert.Equal(["erase dtbo", "flash boot uboot.img", "flash cache esp.img", "flash userdata rootfs.img"],
            scenario.Steps.Select(s => $"{s.Action} {s.Partition} {s.Image}".Trim().ToLowerInvariant()));
        Assert.EndsWith("/3c7f1c33cef24511f25cdcde338e4f7800cf60ea/scripts/flash/flash.py", scenario.Source);
    }

    [Theory]
    [InlineData("Ubuntu-Davinci-GNOME-ubuntu-gnome-0.1.0.zip", "ubuntu-davinci-gnome")]
    [InlineData("Arch-Davinci-0.1.0.zip", "arch-davinci-kde")]
    [InlineData("Arch-Davinci-source-bundle.tar.gz", null)]
    [InlineData("davinci-kernel.zip", null)]
    public void Archive_name_identifies_the_distribution(string name, string? id) =>
        Assert.Equal(id, Sandbox.Catalog.Profiles.SingleOrDefault(p => p.Release.MatchesAsset(name))?.Id);

    [Theory]
    [InlineData("\"partition\": \"boot\"", "\"partition\": \"persist\"")]
    [InlineData("\"partition\": \"boot\"", "\"partition\": \"abl\"")]
    [InlineData("\"partition\": \"dtbo\"", "\"partition\": \"modem\"")]
    [InlineData("\"partition\": \"cache\"", "\"partition\": \"boot\"")]
    [InlineData("\"image\": \"esp.img\"", "\"image\": \"other.img\"")]
    [InlineData("\"action\": \"erase\"", "\"action\": \"format\"")]
    [InlineData("\"schema\": 1", "\"schema\": 1, \"command\": \"oem unlock\"")]
    public void Unsafe_scenarios_are_rejected(string original, string replacement)
    {
        var scenario = Read("ubuntu-davinci-gnome", "install.json");
        Assert.Contains(original, scenario);
        var error = Record.Exception(() => DistroCatalog.Parse(Read("ubuntu-davinci-gnome", "distro.json"), scenario.Replace(original, replacement)));
        Assert.True(error is InstallerException or System.Text.Json.JsonException, error?.ToString() ?? "accepted");
    }
}
