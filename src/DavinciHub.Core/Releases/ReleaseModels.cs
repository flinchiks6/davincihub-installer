namespace DavinciHub.Core.Releases;

public sealed record ReleaseAsset(long Id, string Name, long Size, string? Sha256, Uri DownloadUrl, Uri ApiUrl);

public sealed record ReleaseInfo(string Tag, string Version, string Name, DateTimeOffset PublishedAt, string Notes, Uri PageUrl, ReleaseAsset Asset);

public enum ReleaseLookupStatus
{
    Available,
    /// <summary>The repository is readable but has no matching firmware release.</summary>
    NoRelease,
    /// <summary>GitHub answers 404: the repository is private or does not exist.</summary>
    RepositoryUnavailable,
    RateLimited,
    NetworkError
}

/// <param name="Known">All matching firmware releases, newest first; used to recognise a local ZIP.</param>
/// <param name="FromCache">GitHub was unreachable and the last saved answer is shown.</param>
public sealed record ReleaseLookup(ReleaseLookupStatus Status, IReadOnlyList<ReleaseInfo> Known, string Message, bool FromCache = false)
{
    public ReleaseInfo? Latest => Known.Count > 0 ? Known[0] : null;
}
