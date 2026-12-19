using Windows.System;

namespace Lumikey.App.Hardware;

/// <summary>Übersetzt die in Profilen gespeicherten Tastennamen in Windows-VirtualKeys.</summary>
internal static class KeyNames
{
    public static bool TryGetVirtualKey(string name, out VirtualKey key)
    {
        if (name.StartsWith("Oem", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(name.AsSpan(3), out var code) && code is > 0 and < 256)
        {
            key = (VirtualKey)code;
            return true;
        }

        return Enum.TryParse(name, ignoreCase: true, out key) && Enum.IsDefined(key);
    }
}
