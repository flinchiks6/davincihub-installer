namespace DavinciHub.Core.Infrastructure;

/// <summary>An expected failure whose message is written for the user.</summary>
public sealed class InstallerException(string message, Exception? inner = null) : Exception(message, inner);
