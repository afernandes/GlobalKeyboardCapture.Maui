using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using GlobalKeyboardCapture.Maui.Core.Interfaces;

namespace GlobalKeyboardCapture.Maui.Core.Models;

/// <summary>Reflection-free shortcut profile exchange. Storage belongs to the caller.</summary>
public static class KeyboardShortcutJson
{
    /// <summary>Writes schema 1, preserving case-sensitive command identifiers.</summary>
    public static string Serialize(KeyboardShortcutProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.SchemaVersion != 1 || string.IsNullOrWhiteSpace(profile.Id) ||
            string.IsNullOrWhiteSpace(profile.Name) || profile.Shortcuts is null)
            throw new ArgumentException("Invalid profile.", nameof(profile));

        var bytes = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(bytes))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", 1);
            writer.WriteString("id", profile.Id);
            writer.WriteString("name", profile.Name);
            writer.WriteStartObject("shortcuts");
            foreach (var (id, value) in profile.Shortcuts.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(id);
                ArgumentException.ThrowIfNullOrWhiteSpace(value);
                writer.WriteString(id, value);
            }
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    /// <summary>Checks structure and migrates unversioned mappings. Validate against application defaults before use.</summary>
    public static bool TryDeserialize(string? json, [NotNullWhen(true)] out KeyboardShortcutProfile? profile)
    {
        profile = null;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false, MaxDepth = 2 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return false;
            string? id = null, name = null;
            Dictionary<string, string>? mappings = null;
            foreach (var field in root.EnumerateObject())
            {
                switch (field.Name)
                {
                    case "schemaVersion":
                        if (!field.Value.TryGetInt32(out var version) || version != 1) return false;
                        break;
                    case "id": id = field.Value.GetString(); break;
                    case "name": name = field.Value.GetString(); break;
                    case "shortcuts":
                        mappings = new(StringComparer.Ordinal);
                        foreach (var item in field.Value.EnumerateObject())
                        {
                            var value = item.Value.GetString();
                            if (string.IsNullOrWhiteSpace(item.Name) || string.IsNullOrWhiteSpace(value) ||
                                !mappings.TryAdd(item.Name, value)) return false;
                        }
                        break;
                    default: return false;
                }
            }
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name) || mappings is null) return false;
            profile = new(id, name, mappings);
            return true;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Activates the complete profile atomically, rejecting unknown commands and collisions.</summary>
    public static ShortcutProfileResult TryActivateJson(this IKeyboardShortcutProfiles profiles, string? json)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        return TryDeserialize(json, out var profile) ? profiles.TryActivate(profile) :
            new(false, new Dictionary<string, string> { [""] = "Invalid JSON or unsupported schema." });
    }
}
