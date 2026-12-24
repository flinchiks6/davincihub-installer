using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DavinciHub.Core.Infrastructure;

namespace DavinciHub.Core.Profiles;

public sealed record CatalogError(string Directory, string Message);

/// <summary>Loads operating system profiles from the <c>systems</c> directory. An invalid profile is reported and skipped, never repaired.</summary>
public sealed class OsCatalog
{
    public const int SupportedSchema = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    private OsCatalog(IReadOnlyList<OsProfile> profiles, IReadOnlyList<CatalogError> errors)
    {
        Profiles = profiles;
        Errors = errors;
    }

    public IReadOnlyList<OsProfile> Profiles { get; }
    public IReadOnlyList<CatalogError> Errors { get; }

    public static string DefaultDirectory => Path.Combine(AppContext.BaseDirectory, "systems");

    public static OsCatalog Load(string directory)
    {
        var profiles = new List<OsProfile>();
        var errors = new List<CatalogError>();
        if (!Directory.Exists(directory))
        {
            errors.Add(new CatalogError(directory, Loc.T("Каталог операционных систем не найден.", "The catalogue of operating systems was not found.")));
            return new OsCatalog(profiles, errors);
        }

        foreach (var path in Directory.GetDirectories(directory).Order(StringComparer.Ordinal))
        {
            try
            {
                var profile = Parse(File.ReadAllText(Path.Combine(path, "system.json")), File.ReadAllText(Path.Combine(path, "install.json")));
                if (profile.Id != Path.GetFileName(path))
                    throw new InstallerException($"id \"{profile.Id}\" ≠ \"{Path.GetFileName(path)}\"");
                profiles.Add(profile);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InstallerException)
            {
                errors.Add(new CatalogError(path, e.Message));
            }
        }
        return new OsCatalog(profiles.OrderBy(p => p.Order).ThenBy(p => p.Id, StringComparer.Ordinal).ToArray(), errors);
    }

    public static OsProfile Parse(string systemJson, string installJson)
    {
        var profile = JsonSerializer.Deserialize<OsProfile>(systemJson, Options) ?? throw new InstallerException("system.json: null");
        var scenario = JsonSerializer.Deserialize<InstallScenario>(installJson, Options) ?? throw new InstallerException("install.json: null");
        profile = profile with { Scenario = scenario };
        Validate(profile);
        return profile;
    }

    private static void Validate(OsProfile p)
    {
        Require(p.Schema == SupportedSchema && p.Scenario.Schema == SupportedSchema, $"schema must be {SupportedSchema}");
        Require(Patterns.ProfileId().IsMatch(p.Id), "id must be lower-case letters, digits and hyphens");
        Require(!string.IsNullOrWhiteSpace(p.Name), "name is empty");
        Require(Patterns.Colour().IsMatch(p.Accent), "accent must be a colour like #1793D1");
        Require(Patterns.Repository().IsMatch(p.Repository), "repository must be \"owner/name\"");
        RequireRegex(p.Release.TagPattern, "release.tagPattern");
        RequireRegex(p.Release.AssetPattern, "release.assetPattern");

        Require(p.Compatibility.Products.Count > 0 && p.Compatibility.Products.All(x => !string.IsNullOrWhiteSpace(x)), "compatibility.products is empty");

        var files = p.Archive.Files;
        Require(files.Any(f => f.Required), "archive.files has no required file");
        Require(files.All(f => Patterns.PlainFileName().IsMatch(f.Name)), "archive.files: a name is not a plain file name");
        Require(files.Select(f => f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == files.Count, "archive.files has duplicates");
        Require(files.All(f => f.MaxSizeMiB > 0), "archive.files: maxSizeMiB must be positive");
        Require(files.SelectMany(f => f.MustContain.Concat(f.ShouldContain)).All(m => m.Length is > 3 and <= 256 && m.All(char.IsAscii)),
            "archive.files: a marker must be 4 to 256 ASCII characters");
        Require(Patterns.PlainFileName().IsMatch(p.Archive.Checksums.File), "archive.checksums.file is not a plain file name");

        ValidateScenario(p);
    }

    private static void ValidateScenario(OsProfile p)
    {
        var scenario = p.Scenario;
        if (!scenario.IsVerified)
        {
            Require(scenario.LockReason is not null, "install.json: a locked scenario needs lockReason");
            return;
        }

        Require(scenario.Steps.Any(s => s.Action == StepAction.Flash), "install.json: a verified scenario needs flash steps");
        Require(Uri.TryCreate(scenario.Source, UriKind.Absolute, out var source) && source.Scheme == Uri.UriSchemeHttps,
            "install.json: a verified scenario needs an https link to the official script in \"source\"");
        Require(p.Archive.Files.Any(f => f.Required && f.MustContain.Count > 0),
            "system.json: a verified scenario needs at least one required file with a device marker in mustContain");
        Require(scenario.Steps.Select(s => s.Partition).Distinct(StringComparer.Ordinal).Count() == scenario.Steps.Count,
            "install.json: a partition is used twice");

        foreach (var step in scenario.Steps)
        {
            Require(PartitionPolicy.IsAllowed(step.Action, step.Partition), $"install.json: \"{step.Action} {step.Partition}\" is not allowed by the partition policy");
            if (step.Action == StepAction.Erase)
                Require(step.Image is null, $"install.json: erase {step.Partition} must not have an image");
            else
                Require(p.Archive.Files.Any(f => f.Name == step.Image && f.Required), $"install.json: the image for {step.Partition} is not a required archive file");
        }
    }

    private static void RequireRegex(string pattern, string name)
    {
        try
        {
            Require(pattern.Length > 0, name + " is empty");
            _ = new Regex(pattern, RegexOptions.CultureInvariant, Patterns.Timeout);
        }
        catch (ArgumentException e)
        {
            throw new InstallerException($"{name}: {e.Message}");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InstallerException(message);
    }
}
