using Lumikey.Core.Models;
using Lumikey.Core.Storage;

namespace Lumikey.Core.Services;

/// <summary>Merkt sich erkannte Tastaturen und die Einstellungen des Benutzers dazu.</summary>
public sealed class KeyboardRegistry(LumikeyStore store)
{
    public IReadOnlyList<KeyboardEntry> Keyboards => store.Keyboards;

    public KeyboardEntry? Find(string key) =>
        store.Keyboards.FirstOrDefault(k => string.Equals(k.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>Meldet eine gerade erkannte Tastatur. Legt sie an oder aktualisiert Name/Fähigkeiten.</summary>
    public KeyboardEntry Register(string key, string deviceName, bool supportsRgb, int? vendorId = null, int? productId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var entry = Find(key);
        if (entry is null)
        {
            entry = new KeyboardEntry { Key = key };
            store.Keyboards.Add(entry);
        }

        if (!string.IsNullOrWhiteSpace(deviceName))
        {
            entry.DeviceName = deviceName.Trim();
        }

        // RGB-Fähigkeit bleibt erhalten, wenn sie einmal erkannt wurde.
        entry.SupportsRgb |= supportsRgb;
        if (vendorId is not null && productId is not null)
        {
            entry.VendorId = vendorId;
            entry.ProductId = productId;
        }

        entry.LastSeen = DateTimeOffset.Now;
        return entry;
    }

    public bool Forget(string key)
    {
        var entry = Find(key);
        return entry is not null && store.Keyboards.Remove(entry);
    }
}
