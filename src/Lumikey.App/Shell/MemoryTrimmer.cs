using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;

namespace Lumikey.App.Shell;

/// <summary>
/// Gibt Arbeitsspeicher an Windows zurück, solange Lumikey nur im Infobereich läuft.
/// Ohne sichtbares Fenster braucht Lumikey kaum Speicher; Windows lädt Benötigtes bei Bedarf zurück.
/// </summary>
public static partial class MemoryTrimmer
{
    public static void Trim()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        using var self = Process.GetCurrentProcess();
        EmptyWorkingSet(self.Handle);
    }

    [LibraryImport("psapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EmptyWorkingSet(IntPtr process);
}
