using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Interfaces;

/// <summary>Application shortcut mappings. Persist exported profiles in application storage.</summary>
public interface IKeyboardShortcutService
{
    /// <summary>Raised once after a successful mapping change.</summary>
    event EventHandler? Changed;
    /// <summary>Looks up the current gesture for an identifier.</summary>
    bool TryGetGesture(string id, out KeyGesture gesture);
    /// <summary>Changes one mapping unless the gesture belongs to another identifier.</summary>
    bool TryRebind(string id, KeyGesture gesture);
    /// <summary>Returns a detached profile of canonical gesture strings.</summary>
    IReadOnlyDictionary<string, string> Export();
    /// <summary>Atomically applies a complete or partial profile. Unknown, invalid or conflicting mappings are rejected.</summary>
    bool TryImport(IReadOnlyDictionary<string, string> mappings);
    /// <summary>Restores all configured defaults.</summary>
    void Reset();
}
