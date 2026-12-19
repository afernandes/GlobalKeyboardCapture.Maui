using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;

namespace GlobalKeyboardCapture.Maui.Sample;

public sealed class CaptureHealthViewModel(IKeyboardHealthDetails healthService,
    IKeyboardBindingCatalog catalog, IKeyboardConflictQueries queries, IKeyboardDeviceService devices) : BindableObject
{
    public string Health { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string HealthReasons { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string DevicesLabel { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string BindingsLabel { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string ConflictsLabel { get; private set { field = value; OnPropertyChanged(); } } = "";

    internal void Inspect()
    {
        BindingsLabel = "Active shortcuts · " + string.Join(", ", catalog.GetRegisteredBindings()
            .Select(binding => binding.Location is null ? binding.Gesture.ToString() : $"{binding.Gesture} ({binding.Location})"));
        var page = queries.FindConflicts(new() { MaxResults = 20 });
        ConflictsLabel = page.TotalCount == 0 ? "No overlapping shortcuts"
            : $"Showing {page.Items.Count} of {page.TotalCount} conflicts · " + string.Join(", ", page.Items.Select(c => c.First.Gesture));
    }

    internal string Refresh()
    {
        DevicesLabel = !devices.IsSupported ? "Keyboard inventory unavailable on this platform"
            : "Devices · " + string.Join(", ", devices.Devices.Select(d => $"#{d.Id} {(d.IsExternal ? "external" : "internal")}"));
        var details = healthService.GetDetailedSnapshot();
        var health = details.Summary;
        var state = health.IsSuspended ? "Suspended" : health.IsCapturing ? "Active" : "Waiting for window";
        Health = $"Scopes {health.ActiveScopeCount} · Pending {health.PendingAsyncActions} · Dropped {health.DroppedEvents} · Scans {health.CompletedScans} · Rejected {health.RejectedScans} · Capacity per queue {details.QueueCapacity}" +
            $" · Session refusals (sequence/scanner) {details.RejectedSequenceSessions}/{details.RejectedScannerSessions}";
        var causes = details.Rejections.Where(pair => pair.Value > 0).Select(pair => $"{pair.Key} {pair.Value}")
            .Concat(details.Interruptions.Where(pair => pair.Value > 0).Select(pair => $"{pair.Key} {pair.Value}"));
        HealthReasons = string.Join(" · ", causes);
        return state;
    }
}
