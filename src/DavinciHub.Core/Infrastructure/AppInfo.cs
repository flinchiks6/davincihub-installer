using System.Reflection;

namespace DavinciHub.Core.Infrastructure;

public static class AppInfo
{
    /// <summary>The GitHub repository of this application, as "owner/name".</summary>
    public const string Repository = "flinchiks6/davincihub-installer";

    public static Uri RepositoryUrl { get; } = new("https://github.com/" + Repository);

    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
}
