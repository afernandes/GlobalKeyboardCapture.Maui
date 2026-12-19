using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Handlers;

namespace GlobalKeyboardCapture.Maui.Sample;

public sealed class ScannerSimulatorViewModel : BindableObject
{
    public string Code { get; set { field = value; OnPropertyChanged(); } } = "4006381333931";
    public string[] Policies { get; } = Enum.GetNames<DuplicateScanPolicy>();
    public string Policy { get; set { field = value; OnPropertyChanged(); } } = nameof(DuplicateScanPolicy.Report);
    public double Delay { get; set { field = value; OnPropertyChanged(); } } = 5;
    public double Pause { get; set { field = value; OnPropertyChanged(); } } = 30;
    public string Result { get; private set { field = value; OnPropertyChanged(); } } = "";
    public Command Run { get; }
    public Command Reset { get; }

    public ScannerSimulatorViewModel()
    {
        Run = new Command(Simulate);
        Reset = new Command(() =>
        {
            Code = "4006381333931";
            Policy = nameof(DuplicateScanPolicy.Report);
            Delay = 5;
            Pause = 30;
            Result = "";
        });
    }

    private void Simulate()
    {
        if (string.IsNullOrEmpty(Code) || Code.Length > 32 || Code.Contains('!') ||
            !Enum.TryParse<DuplicateScanPolicy>(Policy, out var policy))
        {
            Result = "Select a policy and enter 1–32 characters without the ! delimiter.";
            return;
        }

        var clock = new SimulationClock();
        var options = new KeyHandlerOptions { DuplicateScanPolicy = policy };
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("Retail")
        {
            EndDelimiter = "!",
            MinLength = 1,
            MaxLength = 32,
            Validation = BarcodeValidation.Gtin
        });
        using var handler = new BarcodeHandler(options, clock);
        string decision = "";
        handler.ScanCompleted += (_, scan) => decision = scan.IsDuplicate ? "repeat reported" : "accepted";
        handler.FrameRejected += (_, rejection) => decision = rejection.Reason.ToString();

        string Feed()
        {
            decision = "ignored";
            foreach (var c in Code)
            {
                handler.HandleKey(new() { Text = c.ToString() });
                clock.Advance(Delay);
            }
            handler.HandleKey(new() { Text = "!" });
            return $"{clock.GetElapsedTime(0).TotalMilliseconds:F1} ms · Retail (!) · {decision}";
        }

        var first = Feed();
        clock.Advance(Pause);
        Result = first + Environment.NewLine + Feed();
    }
}
