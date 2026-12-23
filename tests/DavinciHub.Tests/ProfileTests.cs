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

    [Fact]
    public void Ubuntu_scenario_follows_the_official_script()
    {
        var steps = Sandbox.Ubuntu.Scenario.Steps.Select(s => $"{s.Action} {s.Partition} {s.Image}".Trim().ToLowerInvariant());
        Assert.True(Sandbox.Ubuntu.Scenario.IsVerified);
        Assert.Equal(["erase dtbo", "flash boot uboot.img", "flash cache esp.img", "flash userdata rootfs.img"], steps);
    }

    [Fact]
    public void Arch_scenario_is_locked_with_a_reason()
    {
        Assert.False(Sandbox.Arch.Scenario.IsVerified);
        Assert.NotNull(Sandbox.Arch.Scenario.LockReason);
        Assert.Empty(Sandbox.Arch.Scenario.Steps);
    }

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
