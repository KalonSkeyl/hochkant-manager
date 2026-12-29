<img src="icon/icon.svg" width="96" alt="">

# Hochkant-Manager

Fenster-Manager für einen hochkant gestellten Bildschirm unter Windows. Er stapelt zwei oder drei Programme untereinander und blättert per Klick zu den übrigen.

*A small window manager for a portrait monitor on Windows: stacks two or three apps and pages through the rest. The interface is in German.*

## Download

[**HochkantManager.exe**](https://github.com/KalonSkeyl/hochkant-manager/releases/latest/download/HochkantManager.exe) herunterladen und starten. Eine Installation ist nicht nötig, .NET ist enthalten.

Voraussetzung: Windows 10 oder 11 (64 Bit) und ein Bildschirm, der in Windows auf Hochformat steht. Die Datei ist nicht signiert, deshalb kann Windows SmartScreen beim ersten Start warnen.

## Bedienung

| Aktion | So geht's |
|---|---|
| Programm aufnehmen oder abgeben | Fenster auf den Hochkant-Bildschirm ziehen oder davon weg |
| Blättern | Pfeile am linken und rechten Rand |
| Ein Programm groß anzeigen | normaler Maximieren-Knopf des Fensters |
| Zurück zu mehreren Fenstern | Knopf unter dem linken Pfeil oder Wiederherstellen |
| Zwischen 2 und 3 Fenstern wechseln | Knopf unter dem linken Pfeil, ab drei Programmen |
| Reihenfolge ändern | Fenster auf einen anderen Platz ziehen |
| Höhen ändern | am Rand zwischen zwei Fenstern ziehen |
| Pausieren oder beenden | Rechtsklick auf das Symbol im Infobereich |

Verdeckte Programme laufen normal weiter. Über Taskleiste oder Alt+Tab geholt, erscheinen sie automatisch.

**Autostart:** `Win+R`, `shell:startup` eingeben und dort eine Verknüpfung zur EXE ablegen.

## Grenzen

- Verwaltet wird genau ein Hochkant-Bildschirm.
- Programme mit Administratorrechten lassen sich nicht verschieben.
- Fenster mit großer Mindesthöhe können ihren Platz überragen.
- Reihenfolge und Höhen gelten bis zum Beenden. Die Wahl zwischen 2 und 3 Fenstern steht in `fenster-pro-seite.txt` neben der EXE.

## Selbst bauen

Mit dem [.NET 10 SDK](https://dotnet.microsoft.com/download):

```powershell
dotnet publish src -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o build/release
```

Die Tests brauchen einen Hochkant-Bildschirm und arbeiten mit eigenen Testfenstern. Den Manager vorher beenden und die Skripte nacheinander starten:

```powershell
dotnet build src -c Release -o build/app
dotnet build test -c Release -o build/test
.\test\test-grundfunktionen.ps1
```

## Lizenz

[MIT](LICENSE)
