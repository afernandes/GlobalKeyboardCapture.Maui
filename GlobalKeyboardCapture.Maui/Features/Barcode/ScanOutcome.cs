using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal readonly record struct ScanOutcome(BarcodeScanResult? Scan, ScanRejection? Rejection, bool CandidateOnly = false);
