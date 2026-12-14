namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class PlatformViewRegistration(
    long id,
    object platformView,
    bool isPermanent,
    int leaseCount)
{
    public long Id { get; } = id;
    public object PlatformView { get; } = platformView;
    public bool IsPermanent { get; set; } = isPermanent;
    public int LeaseCount { get; set; } = leaseCount;
}
