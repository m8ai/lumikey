using System.Runtime.InteropServices;
using Lumikey.Core.Via;
using Microsoft.Win32.SafeHandles;

namespace Lumikey.App.Hardware;

/// <summary>
/// Direkter Zugriff auf die "Raw HID"-Schnittstelle einer QMK/VIA-Tastatur über die Windows-HID-API
/// (CreateFile + hid.dll), wie es auch VIA und QMK-Werkzeuge tun.
/// </summary>
internal sealed partial class HidRawTransport : IViaTransport
{
    private static readonly TimeSpan ResponseTimeout = TimeSpan.FromSeconds(1);

    private readonly FileStream _stream;
    private readonly int _outputLength;
    private readonly int _inputLength;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private HidRawTransport(FileStream stream, int outputLength, int inputLength)
    {
        _stream = stream;
        _outputLength = outputLength;
        _inputLength = inputLength;
    }

    /// <summary>Öffnet die Schnittstelle. Liefert null, wenn es nicht die VIA-Schnittstelle ist oder sie nicht geöffnet werden kann.</summary>
    public static HidRawTransport? Open(string devicePath)
    {
        var handle = CreateFileW(devicePath, GenericRead | GenericWrite, FileShareRead | FileShareWrite,
            IntPtr.Zero, OpenExisting, FileFlagOverlapped, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return null;
        }

        try
        {
            if (!HidD_GetPreparsedData(handle, out var preparsed))
            {
                handle.Dispose();
                return null;
            }

            // HIDP_CAPS: Usage, UsagePage, InputReportByteLength, OutputReportByteLength, … (64 Byte)
            var caps = new byte[64];
            int status;
            try
            {
                status = HidP_GetCaps(preparsed, caps);
            }
            finally
            {
                HidD_FreePreparsedData(preparsed);
            }

            var usage = BitConverter.ToUInt16(caps, 0);
            var usagePage = BitConverter.ToUInt16(caps, 2);
            var inputLength = BitConverter.ToUInt16(caps, 4);
            var outputLength = BitConverter.ToUInt16(caps, 6);
            if (status != HidpStatusSuccess || usagePage != ViaProtocol.RawHidUsagePage || usage != ViaProtocol.RawHidUsage
                || outputLength < 2 || inputLength < 2)
            {
                handle.Dispose();
                return null;
            }

            var stream = new FileStream(handle, FileAccess.ReadWrite, bufferSize: 0, isAsync: true);
            return new HidRawTransport(stream, outputLength, inputLength);
        }
        catch (Exception)
        {
            handle.Dispose();
            throw;
        }
    }

    public async Task<byte[]> ExchangeAsync(byte[] packet, CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            // Byte 0 ist unter Windows die Report-ID (bei QMK immer 0), danach die 32 Nutzbytes.
            var output = new byte[_outputLength];
            Array.Copy(packet, 0, output, 1, Math.Min(packet.Length, output.Length - 1));
            await _stream.WriteAsync(output, cancellationToken);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(ResponseTimeout);
            var input = new byte[_inputLength];
            while (true)
            {
                int read;
                try
                {
                    read = await _stream.ReadAsync(input, timeout.Token);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new ViaException("Die Tastatur antwortet nicht auf VIA-Befehle.");
                }

                if (read < 2)
                {
                    continue;
                }

                var response = input[1..read];
                // Alte, nicht abgeholte Antworten (z. B. von anderen Programmen) überspringen.
                if (response[0] == packet[0] || response[0] == ViaProtocol.Unhandled)
                {
                    return response;
                }
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        _lock.Dispose();
        return _stream.DisposeAsync();
    }

    // ---------- Windows-API ----------

    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 0x1;
    private const uint FileShareWrite = 0x2;
    private const uint OpenExisting = 3;
    private const uint FileFlagOverlapped = 0x40000000;
    private const int HidpStatusSuccess = 0x00110000;

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileW(string fileName, uint desiredAccess, uint shareMode,
        IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [LibraryImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool HidD_GetPreparsedData(SafeFileHandle device, out IntPtr preparsedData);

    [LibraryImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool HidD_FreePreparsedData(IntPtr preparsedData);

    [LibraryImport("hid.dll")]
    private static partial int HidP_GetCaps(IntPtr preparsedData, [Out] byte[] capabilities);
}
