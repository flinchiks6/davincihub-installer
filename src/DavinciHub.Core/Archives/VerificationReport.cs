namespace DavinciHub.Core.Archives;

/// <param name="ExpandedSize">Size after writing, used to compare with the partition size.</param>
public sealed record VerifiedImage(string Name, string EntryName, long Length, long ExpandedSize, string Sha256);

public sealed class VerificationReport
{
    internal VerificationReport(string profileId, string zipPath, long zipLength, DateTime zipModifiedUtc,
        IReadOnlyList<CheckResult> checks, IReadOnlyList<VerifiedImage> images, bool isValid)
    {
        ProfileId = profileId;
        ZipPath = zipPath;
        ZipLength = zipLength;
        ZipModifiedUtc = zipModifiedUtc;
        Checks = checks;
        Images = images;
        IsValid = isValid;
    }

    public string ProfileId { get; }
    public string ZipPath { get; }
    public long ZipLength { get; }
    public DateTime ZipModifiedUtc { get; }
    public IReadOnlyList<CheckResult> Checks { get; }
    public IReadOnlyList<VerifiedImage> Images { get; }

    /// <summary>The only way to obtain a valid report is a complete successful verification.</summary>
    public bool IsValid { get; }

    public long ExtractedSize => Images.Sum(i => i.Length);
}
