using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Lumikey.App.Hardware;

/// <summary>Eine aktive HID-Schnittstelle, wie Windows sie im Gerätebaum führt.</summary>
/// <param name="Path">Gerätepfad zum Öffnen ("\\?\HID#VID_…").</param>
/// <param name="ContainerId">Kennung des physischen Geräts; alle Schnittstellen einer Tastatur teilen sie sich.</param>
internal sealed record HidInterface(string Path, uint Node, IReadOnlyList<string> HardwareIds, Guid? ContainerId)
{
    /// <summary>Hat die Schnittstelle diese HID-Verwendung? Windows führt sie als Hardware-ID "HID_DEVICE_UP:FF60_U:0061".</summary>
    public bool HasUsage(int usagePage, int usage) =>
        HardwareIds.Contains($"HID_DEVICE_UP:{usagePage:X4}_U:{usage:X4}", StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Listet HID-Schnittstellen auf und meldet An- und Abstecken, direkt über den Windows-Konfigurationsmanager
/// (cfgmgr32.dll). Geräte werden dafür nicht geöffnet.
/// </summary>
internal static unsafe partial class HidDevices
{
    private static readonly Guid HidInterfaceClass = new("4d1e55b2-f16f-11cf-88cb-001111000030");

    private static readonly DevPropKey InstanceId = new(new("78c34fc8-104a-4aca-9ea4-524d52996e57"), 256);
    private static readonly DevPropKey HardwareIds = new(new("a45c254e-df1c-4efd-8020-67d146a850e0"), 3);
    private static readonly DevPropKey ContainerId = new(new("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), 2);
    private static readonly DevPropKey BusReportedName = new(new("540b947e-8b40-45bc-a8a2-6a0b894cbda2"), 4);

    /// <summary>Alle gerade vorhandenen HID-Schnittstellen.</summary>
    public static List<HidInterface> List()
    {
        var result = new List<HidInterface>();
        foreach (var path in InterfacePaths())
        {
            // Zwischen Auflisten und Abfragen kann ein Gerät verschwinden: dann einfach auslassen.
            if (InterfaceProperty(path, InstanceId) is { } id
                && CM_Locate_DevNodeW(out var node, Text(id), 0) == Success)
            {
                result.Add(new HidInterface(path, node, TextList(NodeProperty(node, HardwareIds)), Container(node)));
            }
        }

        return result;
    }

    /// <summary>
    /// Produktname, den das Gerät selbst über USB meldet (z. B. "MKey PRO 75"). Er steht beim obersten Knoten
    /// des physischen Geräts, daher geht die Suche so weit nach oben, wie die Container-ID gleich bleibt.
    /// </summary>
    public static string? ProductName(HidInterface device)
    {
        string? name = null;
        var node = device.Node;
        while (true)
        {
            if (NodeProperty(node, BusReportedName) is { } data && Text(data).Trim() is { Length: > 0 } text)
            {
                name = text;
            }

            if (device.ContainerId is null || CM_Get_Parent(out var parent, node, 0) != Success || Container(parent) != device.ContainerId)
            {
                return name;
            }

            node = parent;
        }
    }

    /// <summary>Ruft <paramref name="changed"/> (auf einem Hintergrund-Thread) auf, wenn ein HID-Gerät hinzukommt oder verschwindet.</summary>
    public static IDisposable Watch(Action changed) => new Subscription(changed);

    private static string[] InterfacePaths()
    {
        while (true)
        {
            if (CM_Get_Device_Interface_List_SizeW(out var length, HidInterfaceClass, null, PresentOnly) != Success || length == 0)
            {
                return [];
            }

            var buffer = new char[length];
            switch (CM_Get_Device_Interface_ListW(HidInterfaceClass, null, buffer, length, PresentOnly))
            {
                case Success:
                    return Split(buffer);
                case BufferSmall:
                    continue; // Seit der Größenabfrage kam ein Gerät hinzu.
                default:
                    return [];
            }
        }
    }

    private static Guid? Container(uint node) =>
        NodeProperty(node, ContainerId) is { Length: 16 } data && new Guid(data) is var id && id != Guid.Empty ? id : null;

    private static byte[]? InterfaceProperty(string path, in DevPropKey key)
    {
        uint size = 0;
        if (CM_Get_Device_Interface_PropertyW(path, key, out _, null, ref size, 0) != BufferSmall)
        {
            return null;
        }

        var data = new byte[size];
        return CM_Get_Device_Interface_PropertyW(path, key, out _, data, ref size, 0) == Success ? data : null;
    }

    private static byte[]? NodeProperty(uint node, in DevPropKey key)
    {
        uint size = 0;
        if (CM_Get_DevNode_PropertyW(node, key, out _, null, ref size, 0) != BufferSmall)
        {
            return null;
        }

        var data = new byte[size];
        return CM_Get_DevNode_PropertyW(node, key, out _, data, ref size, 0) == Success ? data : null;
    }

    private static string Text(byte[] data) => new string(MemoryMarshal.Cast<byte, char>(data)).TrimEnd('\0');

    private static string[] TextList(byte[]? data) => data is null ? [] : Split(MemoryMarshal.Cast<byte, char>(data));

    private static string[] Split(ReadOnlySpan<char> list) => new string(list).Split('\0', StringSplitOptions.RemoveEmptyEntries);

    private sealed class Subscription : IDisposable
    {
        private readonly GCHandle _callback;
        private nint _registration;

        public Subscription(Action changed)
        {
            _callback = GCHandle.Alloc(changed);
            var filter = new NotifyFilter { Size = (uint)sizeof(NotifyFilter), ClassGuid = HidInterfaceClass };
            // Schlägt das Anmelden fehl, bleibt „Aktualisieren“ als Weg, neue Tastaturen zu finden.
            if (CM_Register_Notification(in filter, GCHandle.ToIntPtr(_callback), &OnNotify, out _registration) != Success)
            {
                _registration = 0;
            }
        }

        public void Dispose()
        {
            if (_callback.IsAllocated)
            {
                if (_registration != 0)
                {
                    // Wartet, bis ein laufender Aufruf fertig ist. Erst danach darf der Verweis weg.
                    _ = CM_Unregister_Notification(_registration);
                    _registration = 0;
                }

                _callback.Free();
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint OnNotify(nint registration, nint context, int action, nint data, uint size)
    {
        if (action is InterfaceArrival or InterfaceRemoval && GCHandle.FromIntPtr(context).Target is Action changed)
        {
            changed();
        }

        return 0;
    }

    // ---------- Windows-API ----------

    private const int Success = 0;
    private const int BufferSmall = 0x1A;
    private const uint PresentOnly = 0;
    private const int InterfaceArrival = 0;
    private const int InterfaceRemoval = 1;

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct DevPropKey(Guid format, uint id)
    {
        public readonly Guid Format = format;
        public readonly uint Id = id;
    }

    /// <summary>CM_NOTIFY_FILTER mit FilterType 0 = Geräteschnittstellen einer Klasse. Die Größe gibt die Union in Windows vor.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 416)]
    private struct NotifyFilter
    {
        [FieldOffset(0)] public uint Size;
        [FieldOffset(4)] public uint Flags;
        [FieldOffset(8)] public uint FilterType;
        [FieldOffset(16)] public Guid ClassGuid;
    }

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CM_Get_Device_Interface_List_SizeW(out uint length, in Guid interfaceClass, string? deviceId, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CM_Get_Device_Interface_ListW(in Guid interfaceClass, string? deviceId, [Out] char[] buffer, uint length, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CM_Get_Device_Interface_PropertyW(string path, in DevPropKey key, out uint type, [Out] byte[]? buffer, ref uint size, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial int CM_Get_DevNode_PropertyW(uint node, in DevPropKey key, out uint type, [Out] byte[]? buffer, ref uint size, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CM_Locate_DevNodeW(out uint node, string instanceId, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial int CM_Get_Parent(out uint parent, uint node, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial int CM_Register_Notification(in NotifyFilter filter, nint context,
        delegate* unmanaged[Stdcall]<nint, nint, int, nint, uint, uint> callback, out nint registration);

    [LibraryImport("cfgmgr32.dll")]
    private static partial int CM_Unregister_Notification(nint registration);
}
