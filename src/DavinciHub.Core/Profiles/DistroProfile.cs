using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DavinciHub.Core.Infrastructure;

namespace DavinciHub.Core.Profiles;

/// <summary>One distribution, as described by <c>distros/&lt;id&gt;/distro.json</c> and <c>install.json</c>.</summary>
public sealed record DistroProfile
{
    [JsonRequired] public int Schema { get; init; }
    [JsonRequired] public string Id { get; init; } = "";
    public int Order { get; init; } = 100;
    [JsonRequired] public string Name { get; init; } = "";
    [JsonRequired] public string BaseSystem { get; init; } = "";
    [JsonRequired] public string Architecture { get; init; } = "";
    [JsonRequired] public string Desktop { get; init; } = "";
    [JsonRequired] public LocalizedText Description { get; init; } = new();

    /// <summary>SVG path data on a 24x24 grid.</summary>
    public string? IconPath { get; init; }

    /// <summary>GitHub repository as "owner/name".</summary>
    [JsonRequired] public string Repository { get; init; } = "";
    [JsonRequired] public ReleaseRules Release { get; init; } = new();
    [JsonRequired] public ArchiveRules Archive { get; init; } = new();
    [JsonRequired] public CompatibilityRules Compatibility { get; init; } = new();
    public IReadOnlyList<LocalizedText> Notes { get; init; } = [];
    public IReadOnlyList<LocalizedText> AfterInstall { get; init; } = [];

    [JsonIgnore] public InstallScenario Scenario { get; init; } = new();
    [JsonIgnore] public string RepositoryUrl => "https://github.com/" + Repository;
}

public sealed record ReleaseRules
{
    /// <summary>Selects firmware releases by tag. The optional group "version" becomes the displayed version.</summary>
    [JsonRequired] public string TagPattern { get; init; } = "";

    /// <summary>Selects the firmware archive among the release assets.</summary>
    [JsonRequired] public string AssetPattern { get; init; } = "";
    public bool IncludePrereleases { get; init; }

    public Match MatchTag(string tag) => Regex.Match(tag, TagPattern, RegexOptions.CultureInvariant, Patterns.Timeout);
    public bool MatchesAsset(string name) => Regex.IsMatch(name, AssetPattern, RegexOptions.CultureInvariant, Patterns.Timeout);
}

public sealed record ArchiveRules
{
    [JsonRequired] public IReadOnlyList<ArchiveFile> Files { get; init; } = [];
    [JsonRequired] public ChecksumRules Checksums { get; init; } = new();
}

public sealed record ArchiveFile
{
    [JsonRequired] public string Name { get; init; } = "";
    [JsonRequired] public bool Required { get; init; }
    [JsonRequired] public int MaxSizeMiB { get; init; }

    /// <summary>Accepted image formats; empty accepts any.</summary>
    public IReadOnlyList<ImageFormat> Formats { get; init; } = [];

    /// <summary>ASCII markers that prove the image was built for the device. A missing marker blocks the installation.</summary>
    public IReadOnlyList<string> MustContain { get; init; } = [];

    /// <summary>ASCII markers whose absence is only reported.</summary>
    public IReadOnlyList<string> ShouldContain { get; init; } = [];
}

public sealed record ChecksumRules
{
    [JsonRequired] public string File { get; init; } = "";
    [JsonRequired] public bool Required { get; init; }
}

public sealed record CompatibilityRules
{
    [JsonRequired] public string DeviceName { get; init; } = "";

    /// <summary>Accepted values of <c>fastboot getvar product</c>.</summary>
    [JsonRequired] public IReadOnlyList<string> Products { get; init; } = [];
}

public enum ImageFormat
{
    [JsonStringEnumMemberName("android-boot")] AndroidBoot,
    [JsonStringEnumMemberName("android-sparse")] AndroidSparse,
    [JsonStringEnumMemberName("fat32")] Fat32,
    [JsonStringEnumMemberName("ext4")] Ext4
}

public enum ScenarioStatus
{
    [JsonStringEnumMemberName("locked")] Locked,
    [JsonStringEnumMemberName("verified")] Verified
}

public enum StepAction
{
    [JsonStringEnumMemberName("erase")] Erase,
    [JsonStringEnumMemberName("flash")] Flash
}

public sealed record InstallScenario
{
    [JsonRequired] public int Schema { get; init; }

    /// <summary>Only a scenario checked against the distribution's official script may write to a phone.</summary>
    [JsonRequired] public ScenarioStatus Status { get; init; } = ScenarioStatus.Locked;
    public LocalizedText? LockReason { get; init; }

    /// <summary>The official script the steps were taken from.</summary>
    public string? Source { get; init; }
    [JsonRequired] public IReadOnlyList<ScenarioStep> Steps { get; init; } = [];

    [JsonIgnore] public bool IsVerified => Status == ScenarioStatus.Verified;
}

public sealed record ScenarioStep
{
    [JsonRequired] public StepAction Action { get; init; }
    [JsonRequired] public string Partition { get; init; } = "";
    public string? Image { get; init; }
    [JsonRequired] public LocalizedText Description { get; init; } = new();
}
