namespace Lumikey.App.Shell;

/// <summary>
/// Die EXE mit eingebauter .NET-Runtime entpackt sich beim ersten Start nach %TEMP%\.net\Lumikey\&lt;Kennung&gt;.
/// Jede neue Version bekommt einen neuen Ordner (rund 150 MB); .NET räumt alte nicht auf. Das übernimmt Lumikey.
/// </summary>
public static class ExtractionCleanup
{
    public static void RemoveOutdatedInBackground() => Task.Run(RemoveOutdated);

    private static void RemoveOutdated()
    {
        try
        {
            var current = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            var appFolder = current.Parent;
            // Nur im Entpack-Ordner von .NET aufräumen (…\.net\Lumikey\…), nie bei "dotnet run" oder der EXE ohne Runtime.
            if (appFolder is null || appFolder.Parent is not { Name: ".net" }
                || !appFolder.Name.Equals("Lumikey", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            foreach (var folder in appFolder.EnumerateDirectories())
            {
                if (folder.FullName.Equals(current.FullName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    // Erst umbenennen: Das klappt nur, wenn keine Datei darin geöffnet ist.
                    // So bleibt eine gleichzeitig laufende ältere Version unangetastet.
                    var doomed = folder.FullName + ".wird-geloescht";
                    if (!folder.Name.EndsWith(".wird-geloescht", StringComparison.Ordinal))
                    {
                        Directory.Move(folder.FullName, doomed);
                    }
                    else
                    {
                        doomed = folder.FullName;
                    }

                    Directory.Delete(doomed, recursive: true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // In Benutzung oder gesperrt: beim nächsten Start erneut versuchen.
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
        }
    }
}
