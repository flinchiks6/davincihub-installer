using DavinciHub.Core.Archives;
using DavinciHub.Core.Profiles;
using DavinciHub.Core.Releases;

namespace DavinciHub.Core.Diagnostics;

public enum DiagnosticGroup { Tools, Device, Image, Report }

public sealed record DiagnosticResult(CheckStatus Status, string Detail)
{
    public static DiagnosticResult Passed(string detail) => new(CheckStatus.Passed, detail);
    public static DiagnosticResult Warning(string detail) => new(CheckStatus.Warning, detail);
    public static DiagnosticResult Failed(string detail) => new(CheckStatus.Failed, detail);
    public static DiagnosticResult Skipped(string detail) => new(CheckStatus.Skipped, detail);
}

/// <summary>What the user is working with when the tests start.</summary>
public sealed record DiagnosticContext
{
    public required OsProfile System { get; init; }

    /// <summary>The selected archive, if any, and the result of its verification, if it has already finished.</summary>
    public string? ArchivePath { get; init; }
    public VerificationReport? ArchiveReport { get; init; }
    public IReadOnlyList<ReleaseInfo> KnownReleases { get; init; } = [];

    /// <summary>Tests that have already run in this session, for the report.</summary>
    public IReadOnlyList<(DiagnosticTest Test, DiagnosticResult Result)> Completed { get; init; } = [];
}

/// <summary>
/// One read-only test. Nothing here may write to the phone. A family of systems with its own requirements adds its own tests
/// and limits them with <see cref="AppliesTo"/>.
/// </summary>
public abstract class DiagnosticTest
{
    public abstract string Id { get; }
    public abstract DiagnosticGroup Group { get; }

    /// <summary>Read on every access, because the language may change.</summary>
    public abstract string Title { get; }
    public abstract string Description { get; }

    /// <summary>The test talks to the phone, so nothing else may use adb or fastboot meanwhile.</summary>
    public virtual bool UsesDevice => false;

    public virtual bool AppliesTo(OsProfile system) => true;

    public abstract Task<DiagnosticResult> RunAsync(DiagnosticContext context, IProgress<double>? progress, CancellationToken ct);
}
