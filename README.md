<img src="icon/icon.svg" width="96" alt="">

# Hochkant-Manager

A small window manager for a portrait monitor on Windows. It stacks two or three programs on top of each other and pages through the rest with a click. *Hochkant* is German for "upright".

## Download

Download [**HochkantManager.exe**](https://github.com/KalonSkeyl/hochkant-manager/releases/latest/download/HochkantManager.exe) and run it. There is nothing to install, .NET is included.

Requirements: Windows 10 or 11 (64-bit) and a monitor set to portrait in Windows. The file is not signed, so Windows SmartScreen may show a warning on first start.

## Usage

| To do this | Do that |
|---|---|
| Add or remove a program | Drag its window onto the portrait monitor or away from it |
| Turn the page | Arrows at the left and right edge |
| Show one program only | The window's regular maximize button |
| Back to several windows | Button below the left arrow, or restore the window |
| Switch between 2 and 3 windows | Button below the left arrow, with three or more programs |
| Swap windows, even across pages | Button with the two arrows opens a list: drop a row on another one to swap them, or between two rows to move it |
| Reorder on the same page | Drag a window to another slot |
| Change heights | Drag the border between two windows |
| Pause or exit | Right-click the tray icon |

Covered programs keep running. Bring one up from the taskbar or with Alt+Tab and the manager turns to its page.

**Start with Windows:** press `Win+R`, enter `shell:startup` and put a shortcut to the EXE there.

## Limitations

- Exactly one portrait monitor is managed.
- Programs running as administrator cannot be moved.
- Windows with a large minimum height may exceed their slot.
- Order and heights last until you exit. The choice between 2 and 3 windows is stored in `windows-per-page.txt` next to the EXE.

## Building

With the [.NET 10 SDK](https://dotnet.microsoft.com/download):

```powershell
dotnet publish src -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o build/release
```

The tests need a portrait monitor and use their own test windows. Exit the manager first and run the scripts one after another:

```powershell
dotnet build src -c Release -o build/app
dotnet build test -c Release -o build/test
.\test\test-basics.ps1
```

## License

[MIT](LICENSE)
