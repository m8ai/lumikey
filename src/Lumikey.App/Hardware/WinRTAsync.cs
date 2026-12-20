using System.Runtime.CompilerServices;
using Windows.Foundation;

namespace Lumikey.App.Hardware;

/// <summary>
/// Ermöglicht <c>await</c> auf Windows-Runtime-Vorgänge (IAsyncOperation). Diese Hilfe steckte früher in der
/// großen Windows-SDK-Bibliothek; die schlanke Anbindung bringt sie nicht mit.
/// </summary>
internal static class WinRTAsync
{
    public static Task<T> AsTask<T>(this IAsyncOperation<T> operation)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        operation.Completed = (op, status) =>
        {
            try
            {
                switch (status)
                {
                    case AsyncStatus.Completed:
                        tcs.TrySetResult(op.GetResults());
                        break;
                    case AsyncStatus.Canceled:
                        tcs.TrySetCanceled();
                        break;
                    default:
                        tcs.TrySetException(op.ErrorCode ?? new InvalidOperationException("Windows-Vorgang fehlgeschlagen."));
                        break;
                }
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        };
        return tcs.Task;
    }

    public static TaskAwaiter<T> GetAwaiter<T>(this IAsyncOperation<T> operation) => operation.AsTask().GetAwaiter();
}
