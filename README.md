# RandomCursor

Lightweight Windows desktop app (C# / .NET Framework 4.x, zero external dependencies) that randomly switches your Windows mouse cursor on startup or on demand, using installed Windows cursor schemes (`HKCU\Control Panel\Cursors\Schemes`) and any custom cursor folder you choose.

## Download & Quick Start

1. Download **`RandomCursor-Setup.exe`** (single standalone installer, ~160 KB) from the [Releases](https://github.com/HanzakiYuri/RandomCursor/releases) page.
2. Double-click **`RandomCursor-Setup.exe`** to open the graphical Setup Wizard:
   - Confirm installation, pick your preferred install folder (default: `%LocalAppData%\Programs\RandomCursor`), and choose shortcuts (Start Menu & *Installed Apps*, Desktop, Windows Startup).
   - Automatically creates a dedicated folder with `RandomCursor.exe`, `Cursors\`, `config.ini`, `README.txt`, and `LICENSE.txt` — no admin rights or `.bat` scripts required.
   - You can delete `RandomCursor-Setup.exe` after installation completes.

## Features

- **Randomize on Startup (`--silent`)**: Runs silently in the background when Windows starts, without UAC prompts.
- **Custom Cursor Folder**: Point the app to any folder containing cursor packs (`Chọn thư mục...`). Changes are picked up automatically via live folder watching or by pressing **`F5` / Làm mới**.
- **Smart Cursor Detection**: Recognizes `.crs`, `.inf` (`[Wreg]` / `[Scheme.Reg]`), standard English & Japanese (CJK) cursor filenames, and numbered `1.`–`17.` cursor packs.
- **Drag & Drop Import**: Drop `.zip` archives, folders, `.inf`, `.crs`, or installer `.exe` files onto the window to extract/import them into your cursor folder.
- **Live Animated Preview**: Preview the Arrow and Hand cursors before applying.
- **Cursor Manager (`Quản lý / Chi tiết`)**: Inspect all 17 cursor roles, replace/clear individual slots, rename schemes, open source folders, export `.zip` packs, or cleanly delete schemes from your PC.
- **Utilities**: **Về mặc định Win** (reset to Windows default), **Dọn bộ hỏng** (clean broken schemes), and **Kích thước** (`32`–`96 px`).
- **Single-Instance UI**: Opening the app again focuses the existing window instead of spawning duplicates.

## Command-Line Options

- `RandomCursor.exe --silent` (or `-s`): Pick and apply a random cursor without showing the UI.
- `RandomCursor.exe --pick <name>`: Apply a specific cursor scheme by name.
- `RandomCursor.exe --register`: Register Start Menu shortcut and *Installed Apps* entry.
- `RandomCursor.exe --uninstall`: Remove shortcuts and *Installed Apps* registration.

## Configuration (`config.ini`)

Stored next to `RandomCursor.exe`:
- `CursorFolder=`: Path to your cursor packs folder.
- `AvoidRepeat=true`: Avoid picking the same cursor scheme twice in a row.
- `SkipDefaultSchemes=true`: Skip built-in Windows default cursor schemes.
- `IncludeSchemes=`: Optional comma-separated whitelist (empty = all valid schemes).
- `ExcludeSchemes=`: Comma-separated list of schemes unchecked in the UI.
- `StartupPrompted=true`: Internal flag indicating whether the first-run startup prompt was shown.

## Build from Source

No Visual Studio or NuGet packages required — uses the built-in Windows .NET Framework 4.x C# compiler (`csc.exe`):

```powershell
.\build.ps1
```

## License

MIT License — see [LICENSE](LICENSE).
