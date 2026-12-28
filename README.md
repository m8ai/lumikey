<p align="center"><img src="assets/lumikey-256.png" alt="Lumikey-Logo" width="128" /></p>

# Lumikey

Lokale Windows-11-App (WPF, .NET 11) zum Verwalten deiner Tastaturen und ihrer RGB-Beleuchtung.
Ohne Cloud, Konto oder Telemetrie. Es gibt keine Abhängigkeiten außer offiziellen Microsoft-Paketen.

## Funktionen

- **Übersicht der Tastaturen**: Zeigt alle Tastaturen, die Lumikey steuern kann, mit Status und Hardware-ID. Ein blauer Punkt hinter dem Namen markiert angeschlossene Tastaturen. Andere Geräte (z. B. Funkempfänger) erscheinen nicht. Nicht verbundene Tastaturen bleiben in der Liste und lassen sich entfernen.
- **RGB-Profile**: Profile anlegen, duplizieren, umbenennen, löschen, als Standard festlegen und einzelnen Tastaturen zuweisen, am schnellsten per Doppelklick auf das Profil.
- **Zufallsprofil**: „🎲 Zufall“ würfelt Effekt, Farbe und Geschwindigkeit passend zur ausgewählten Tastatur und wendet das Ergebnis sofort an. Jeder Klick überschreibt das Profil „Zufall“. Gefällt es dir, benenne es um, dann bleibt es erhalten.
- **Farben & Effekte**: Zur Wahl stehen genau die Effekte, die die ausgewählte Tastatur kennt. Dazu Farbe, Helligkeit und Geschwindigkeit. Eine Vorschau zeigt ungefähr, wie es aussieht.
- **Ein/Aus**: Pro Tastatur oder für alle Tastaturen gleichzeitig.
- **Infobereich (Tray)**: Lumikey läuft als Symbol im Infobereich der Taskleiste weiter, wenn du das Fenster schließt. Die Beleuchtung bleibt dadurch aktiv. Siehe [Im Infobereich weiterlaufen](#im-infobereich-weiterlaufen).
- **RGB Shortcuts** (eigener Reiter): Anleitungen, mit welchen Fn-Tasten du die Beleuchtung direkt an der Tastatur bedienst. Mitgeliefert für acht Modelle, weitere lassen sich selbst anlegen.

## Unterstützte Tastaturen

Getestet mit **Montech MKey PRO 75** (MK75DB), **Keychron V3** und **Ducky ProjectD 75 % ISO**.

### Steuerung über VIA (QMK-Firmware)

Tastaturen mit VIA-fähiger QMK-Firmware werden direkt über ihre „Raw HID“-Schnittstelle angesprochen. Dazu gehören Keychron Q, V, K Pro und K Max, Montech MKey PRO, Ducky ProjectD sowie viele andere.
Die Tastatur berechnet die Effekte selbst. Lumikey überträgt nur Effekt, Farbe, Helligkeit und Geschwindigkeit.

- **Nur per USB-Kabel.** Im Bluetooth- oder 2,4-GHz-Funkmodus ist VIA nicht erreichbar.
- Pro Profil gibt es einen Effekt und eine Farbe. Farben für einzelne Tasten oder Zonen kann Lumikey über VIA nicht übertragen.
- Änderungen gelten sofort, sind aber nur vorübergehend. Mit **„Dauerhaft in Tastatur speichern“** landen sie im Speicher der Tastatur und bleiben auch ohne Lumikey und nach dem Ausstecken erhalten.
- Welche Effekte es gibt und welche Nummer sie haben, hängt von der Firmware ab. Lumikey erkennt das an der USB-Herstellerkennung: Keychron und Montech MKey PRO haben 22 Effekte, alle anderen (z. B. Ducky ProjectD) die QMK-Standardliste mit 30 Effekten. Profile speichern den Effekt als Namen, daher sieht dasselbe Profil auf allen Tastaturen gleich aus. Kennt eine Tastatur den Effekt nicht, zeigt sie „Einfarbig“ oder „Farbzyklus“; der Profil-Editor weist darauf hin.
- Ältere Firmware mit VIA-Protokoll 10 (z. B. Keychron V3 im Auslieferungszustand) wird ebenfalls unterstützt. Sie kennt nur die ersten 13 Effekte und nur vier Geschwindigkeitsstufen. Lumikey rechnet die Geschwindigkeit entsprechend um. Welches Protokoll deine Tastatur spricht, steht in den Details unter „Steuerung“.

### Alle anderen Tastaturen: Reiter „RGB Shortcuts“

Viele Tastaturen bedient man direkt mit Fn-Tastenkombinationen. Der Reiter **„RGB Shortcuts“** sammelt diese Anleitungen: links die Bibliothek nach Hersteller, rechts die Anleitung als Karten nach Themen (Ein/Aus, Effekte, Helligkeit und Tempo, Farbe, Sonstiges).

Mitgeliefert, aus den Handbüchern der Hersteller:

| Hersteller | Modell | Artikelnummer | Automatisch erkannt (USB) |
| --- | --- | --- | --- |
| Akko | 5087S RGB | 5087S RGB (kabelgebunden) | 3151:4003 |
| Cherry | Xtrfy K5V2 | CX-K5V2 | 1C6C:C00C |
| Ducky | One 2 SF / Mecha SF | DKON1967ST, DKME2067ST | – |
| Ducky | One 3 Mini | DKON2161ST | – |
| Ducky | Tinker 75 / Year of the Snake 2025 | DKYOTS2025 | 3233:0011 |
| Keychron | V3 | – (QMK-Standardbelegung) | 3434:0333 |
| Montech | MKey PRO 75 | MK75DB, MK75DY, MK75FB, MK75FY | 362D:1701, 362D:1700 |

- Bei jeder Tastatur legst du im Reiter „Beleuchtung“ unter **„RGB Shortcuts“** fest, welche Anleitung zu ihr gehört. „Automatisch“ erkennt die Modelle mit USB-Kennung.
- Ein blauer Punkt markiert die Anleitung angeschlossener Tastaturen, sie steht ganz oben. Das klappt auch bei nicht steuerbaren Modellen, deren USB-Kennung Lumikey kennt (Akko 5087S RGB, Cherry K5V2).
- Der Knopf **„RGB Shortcuts anzeigen“** springt direkt zur Anleitung.
- **Bearbeiten** ändert eine Anleitung, **＋ Eigene Anleitung** legt eine für ein weiteres Modell an. Eine Zeile pro Eintrag: `# Überschrift` beginnt eine Karte, `Fn + Taste | Was passiert` ist ein Tastenkürzel, alles andere ein Hinweis.
- Geänderte mitgelieferte Anleitungen lassen sich mit **„Änderungen verwerfen“** zurücksetzen.

## Im Infobereich weiterlaufen

- Das **X** blendet das Fenster nur aus. Lumikey bleibt als Symbol im Infobereich der Taskleiste (unten rechts, ggf. hinter dem Pfeil **^**) und steuert die Beleuchtung weiter.
- **Klick** auf das Symbol öffnet das Fenster wieder. **Rechtsklick** zeigt ein Menü: Lumikey öffnen, alle Beleuchtungen an oder aus, **Beenden**.
- Startest du Lumikey ein zweites Mal, holt das nur das laufende Fenster nach vorn.
- Unten im Fenster schaltest du um:
  - **„Beim Schließen im Infobereich weiterlaufen“** (Standard: an). Aus = das X beendet Lumikey wie früher.
  - **„Im Infobereich starten“** (Standard: aus). An = beim Start öffnet sich kein Fenster, nur das Symbol erscheint. Dasselbe erreichst du einmalig mit `Lumikey.exe --tray`.
- Tipp: Damit das Symbol immer sichtbar ist, ziehe es aus dem Überlaufbereich (**^**) in die Taskleiste, oder schalte es unter *Einstellungen › Personalisierung › Taskleiste › Andere Taskleistensymbole* ein.

## Starten (Entwicklung)

Voraussetzung ist das .NET 11 SDK (`dotnet --list-sdks`).

```powershell
dotnet run --project src/Lumikey.App
```

Tests ausführen:

```powershell
dotnet test
```

## Veröffentlichen (eine einzelne EXE)

**Ohne eingebautes .NET** (klein, ca. 1 MB, vorkompiliert mit ReadyToRun für weniger CPU-Last). Dafür muss auf dem Rechner die [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) installiert sein:

```powershell
dotnet publish src/Lumikey.App -c Release -r win-x64 --self-contained false -o publish/ohne-runtime
```

**Mit eingebautem .NET** (ca. 63 MB, läuft auch ohne installiertes .NET):

```powershell
dotnet publish src/Lumikey.App -c Release -r win-x64 --self-contained -o publish/mit-runtime
```

Mit `-p:Version=1.2.3` am Ende bekommt die EXE eine Versionsnummer. Sie steht im Fenster neben dem Namen „Lumikey“ und in den Dateieigenschaften. Ohne Angabe steht dort „Entwicklungsversion“. Bei Releases kommt die Nummer automatisch aus dem Tag.

Das Ergebnis ist jeweils eine einzige `Lumikey.exe`. Kopiere sie in einen Ordner, für den du Schreibrechte hast, z. B. `C:\Tools\Lumikey\`.

Hinweis zur Variante mit eingebautem .NET: Beim ersten Start entpackt sich die EXE einmalig in einen Cache-Ordner (`%TEMP%\.net\Lumikey\…`). Das ist nötig, weil WPF sonst nicht aus einer einzelnen Datei startet. Der Ordner ist rund 140 MB groß; jede neue Version legt einen neuen an. Lumikey löscht beim Start die Ordner älterer Versionen automatisch. Den Cache kannst du auch jederzeit selbst löschen.

### Warum ist die App so groß, wie viel Speicher braucht sie?

- **EXE ohne .NET (ca. 1 MB):** nur Lumikey selbst. Windows-Funktionen (Geräteerkennung, HID, Infobereich) ruft Lumikey direkt auf, ohne zusätzliche Bibliothek.
- **EXE mit .NET (ca. 63 MB):** Fast alles davon ist die .NET-Runtime mit WPF (z. B. PresentationFramework, CoreLib, Grafik). WPF-Anwendungen lassen sich nicht kürzen (kein „Trimming“). Ist die .NET 11 Desktop Runtime installiert, nimm die kleine Variante.
- **Arbeitsspeicher:** Mit offenem Fenster zeigt der Task-Manager rund 80–100 MB (WPF, Grafiktreiber, Vorschau). Im Infobereich gibt Lumikey wenige Sekunden nach dem Ausblenden fast alles an Windows zurück (gemessen ca. 5 MB).

### GitHub-Release

Fertige EXE-Dateien gibt es unter [Releases](https://github.com/m8ai/lumikey/releases). Ein neues Release entsteht automatisch, sobald ein Versions-Tag gepusht wird. Der Workflow `.github/workflows/release.yml` testet dann, baut beide Varianten und lädt sie hoch:

```powershell
git tag v1.0.1
git push origin v1.0.1
```

## Wo liegen die Daten?

Alle Daten liegen als lesbare JSON-Dateien **im selben Ordner wie die `Lumikey.exe`**:

| Datei | Inhalt |
| --- | --- |
| `lumikey-profile.json` | Alle RGB-Profile (Effekt, Farbe, Helligkeit, Geschwindigkeit) |
| `lumikey-tastaturen.json` | Bekannte Tastaturen, USB-Kennung, zugewiesene Profile und Anleitungen, Ein/Aus, VIA-Version |
| `lumikey-anleitungen.json` | Eigene und geänderte Tastenkürzel-Anleitungen (entsteht beim ersten Speichern) |
| `lumikey-einstellungen.json` | Standardprofil, Verhalten im Infobereich |

Mit `dotnet run` liegen die Dateien in `src/Lumikey.App/bin/Debug/net11.0-windows/`.
Die Schaltfläche **Datenordner** in der App öffnet den Ordner direkt. Den Pfad siehst du auch unten rechts im Fenster.

Lege die EXE nicht unter `C:\Program Files` ab, denn dort darf die App ohne Administratorrechte nicht schreiben.
Dateien aus älteren Lumikey-Versionen werden beim Start automatisch umgestellt.
Ist eine Datei beschädigt, wird sie beim Start als `….defekt-JJJJMMTT-HHMMSS.json` beiseitegelegt und es werden Standardwerte geladen. Es geht dabei nichts verloren.

## Daten sichern und wiederherstellen

1. Lumikey beenden (Rechtsklick auf das Symbol im Infobereich › **Beenden**; das X blendet nur aus). Änderungen werden automatisch gespeichert, spätestens beim Beenden.
2. Alle Dateien `lumikey-*.json` an einen sicheren Ort kopieren, z. B. auf einen USB-Stick oder in einen Sicherungsordner.

Wiederherstellen: Lumikey beenden, die gesicherten Dateien zurück neben die `Lumikey.exe` kopieren und Lumikey neu starten.
Für einen Umzug auf einen anderen Rechner kopierst du einfach die EXE zusammen mit den `lumikey-*.json`-Dateien.

## Projektaufbau

```
assets/                  Logo (PNG) und Skript make_logo.py, das Logo und App-Icon erzeugt
src/Lumikey.Core         Modelle, JSON-Speicher, Profilverwaltung, Effekt-Vorschau, VIA-Protokoll
                         (net11.0, ohne UI und ohne Hardwarezugriff)
src/Lumikey.App          WPF-Oberfläche (MVVM), Geräteerkennung, HID-Zugriff für VIA,
                         Symbol im Infobereich (Shell/)
tests/Lumikey.Core.Tests MSTest-Tests für den Core, inkl. simulierter VIA-Tastatur
```
