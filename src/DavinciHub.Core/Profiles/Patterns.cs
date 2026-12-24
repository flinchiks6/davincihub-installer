using System.Text.RegularExpressions;

namespace DavinciHub.Core.Profiles;

internal static partial class Patterns
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{1,62}$")]
    public static partial Regex ProfileId();

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    public static partial Regex Colour();

    [GeneratedRegex("^[A-Za-z0-9-]+/[A-Za-z0-9._-]+$")]
    public static partial Regex Repository();

    [GeneratedRegex(@"^[A-Za-z0-9_][A-Za-z0-9._-]{0,126}$")]
    public static partial Regex PlainFileName();
}
