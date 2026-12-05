# Mighty Modloader

Mighty Modloader is a Windows desktop mod manager for **Mighty No. 9**. It installs supported game-file replacement mods, keeps reversible backups, checks enabled files, and records launch diagnostics.

> **Compatibility note:** This release manages file-based mods (for example, supported Unreal Engine package replacements). It does not inject code, load arbitrary DLLs, or claim that every Unreal Engine package is compatible. Runtime plugin support requires a verified game-specific loading method and is not implemented by simply copying a DLL into the game folder.

## Requirements

- Windows 10 or 11
- .NET 8 Desktop Runtime to run a framework-dependent build, or use the self-contained publish command below
- A legitimate installed copy of Mighty No. 9

## Build

Open `MN9ModLoader.sln` in Visual Studio 2022, or run:

```powershell
dotnet build .\MN9ModLoader.sln -c Release
```

Publish a self-contained 64-bit Windows build:

```powershell
dotnet publish .\src\MN9ModLoader\MN9ModLoader.csproj -c Release -r win-x64 --self-contained true
```

The publish output is in `src\MN9ModLoader\bin\Release\net8.0-windows\win-x64\publish`.

## Getting started

1. Start **Mighty Modloader**.
2. Select the main Mighty No. 9 installation folder if it wasn't detected automatically. The folder must contain `MN9Game.exe` directly or under `Binaries\Win32` / `Binaries\Win64`.
3. Choose **Import mod** and select a compatible mod ZIP.
4. Select the imported mod and choose **Enable**.
5. Use **Verify mods** if the game behaves unexpectedly.
6. Choose **Launch game** to play normally, or **Safe launch** to temporarily disable currently enabled mods for troubleshooting. Safe launch restores the mods that were enabled when it started after the game process exits.

Close Mighty No. 9 before installing, enabling, disabling, or uninstalling mods. Do not interrupt an install/restore operation.

## Mod package format

A mod is a ZIP with `mn9mod.json` at its root and replacement files below `files/`:

```text
ExampleMod.zip
├── mn9mod.json
└── files/
    └── MN9Game/
        └── CookedPCConsole/
            └── Example.upk
```

Example `mn9mod.json`:

```json
{
  "id": "example-mod",
  "name": "Example Mod",
  "version": "1.0.0",
  "author": "Mod Author",
  "description": "An example Mighty No. 9 file replacement.",
  "files": [
    "MN9Game/CookedPCConsole/Example.upk"
  ]
}
```

Each path in `files` is relative to the game installation root. The corresponding ZIP payload must be at `files/` followed by that exact relative path. For example, the manifest path `MN9Game/CookedPCConsole/Example.upk` maps to `files/MN9Game/CookedPCConsole/Example.upk` inside the ZIP.

Only include files that are intended to replace files at those exact game-relative paths. The loader does not convert, unpack, or validate the internal contents of UE3 `.upk` / `.tfc` packages.

## Safety and diagnostics

- ZIP paths are checked to prevent path traversal.
- Duplicate file targets within a manifest are rejected.
- Two enabled mods cannot claim the same target path.
- Original files are backed up before replacement and restored when a mod is disabled.
- Repeated enable operations create a fresh backup for that activation, avoiding stale backup restoration.
- **Verify mods** compares installed enabled files against their imported package copies.
- **Safe launch** temporarily disables mods and restores the set that was enabled before safe launch when the game exits.
- Launch sessions and application errors are logged under `%LOCALAPPDATA%\MightyModloader\Logs`.
- The crash monitor records the game process exit code and points to recent game logs when found. It is diagnostic only: it cannot prevent every game crash or guarantee that a non-zero exit was caused by a mod.

Keep separate backups of valuable saves and game files. Test one mod at a time, and use mods made for your specific game version.
