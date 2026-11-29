namespace Suwwhisper.Spending;

internal sealed class CostLedger(string path)
{
    private readonly Lock _gate = new();
    private readonly List<CostEntry> _entries = [.. JsonLines.Read<CostEntry>(path)];

    public void Add(CostEntry entry)
    {
        JsonLines.Append(path, entry);
        lock (_gate)
        {
            _entries.Add(entry);
        }
    }

    public IReadOnlyList<CostEntry> Snapshot()
    {
        lock (_gate)
        {
            return [.. _entries];
        }
    }

    public decimal SpentSince(DateTimeOffset since) => Sum(entry => entry.At > since);

    public decimal SpentOnDay(DateTimeOffset now) => Sum(entry => entry.At.ToLocalTime().Date == now.ToLocalTime().Date);

    public decimal SpentInMonth(DateTimeOffset now) =>
        Sum(entry =>
        {
            var at = entry.At.ToLocalTime();
            var local = now.ToLocalTime();
            return at.Year == local.Year && at.Month == local.Month;
        });

    private decimal Sum(Func<CostEntry, bool> filter)
    {
        lock (_gate)
        {
            return _entries.Where(filter).Sum(entry => entry.CostUsd);
        }
    }
}
