namespace DavinciHub.Core.Archives;

public enum CheckStatus { Pending, Running, Passed, Warning, Failed, Skipped }

/// <param name="Id">Stable identifier; a later result with the same id replaces the earlier one.</param>
public sealed record CheckResult(string Id, string Title, CheckStatus Status, string Detail = "");

/// <summary>Collects checks in order and announces every change.</summary>
public sealed class CheckList(Action<CheckResult>? changed = null)
{
    private readonly List<CheckResult> _items = [];

    public IReadOnlyList<CheckResult> Items => _items;
    public bool HasFailures => _items.Any(i => i.Status == CheckStatus.Failed);

    /// <summary>True when everything ran to an acceptable end. Skipped and unfinished checks do not count as success.</summary>
    public bool AllAcceptable => _items.Count > 0 && _items.All(i => i.Status is CheckStatus.Passed or CheckStatus.Warning);

    public void Set(string id, string title, CheckStatus status, string detail = "")
    {
        var item = new CheckResult(id, title, status, detail);
        var index = _items.FindIndex(i => i.Id == id);
        if (index < 0) _items.Add(item);
        else _items[index] = item;
        changed?.Invoke(item);
    }
}
