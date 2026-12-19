using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

// Keep the common single-frame path allocation-free beyond the result itself.
internal struct ScanBatch
{
    internal long Generation { get; set; }
    internal ScannerProgress? Progress { get; set; }
    private ScanOutcome _first;
    private List<ScanOutcome>? _rest;
    internal bool Accepted { get; private set; }
    internal int Count { get; private set; }
    internal readonly ScanOutcome this[int index] => index == 0 ? _first : _rest![index - 1];

    internal void RestoreConsumption(bool consumed) => Accepted = consumed;

    internal void Reserve() => Accepted = true;

    internal void Add(BarcodeScanResult scan, bool consume = true)
    {
        Accepted |= consume;
        Append(new(scan, null));
    }

    internal void Add(ScanRejection rejection) => Append(new(null, rejection));

    internal void AddRejections(List<ScanRejection>? rejections, bool hasWinner = false, bool group = false)
    {
        if (rejections is null) return;
        for (var i = 0; i < rejections.Count; i++)
            Append(new(null, rejections[i], group && (hasWinner || i != 0)));
    }

    private void Append(ScanOutcome item)
    {
        if (Count++ == 0) _first = item;
        else (_rest ??= []).Add(item);
    }
}
