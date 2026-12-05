# Mighty No. 9 Mod Loader

An independent Windows mod manager for Mighty No. 9. This first milestone focuses on safe, reversible file-replacement mods. It does not inject code or modify the game executable.

## Requirements
- Windows 10/11
- .NET 8 SDK to build from source

## Build
Open `MN9ModLoader.sln` in Visual Studio 2022, or run:

```powershell
dotnet build .\MN9ModLoader.sln -c Release
```

To publish a self-contained 64-bit build:

```powershell
dotnet publish .\src\MN9ModLoader\MN9ModLoader.csproj -c Release -r win-x64 --self-contained true
```

## Mod package format

A mod is a ZIP containing `mn9mod.json` at its root and replacement files under `files/`.

Example:

```text
ExampleMod.zip
├── mn9mod.json
└── files/
    └── MN9Game/
        └── CookedPCConsole/
            └── Example.upk
```

`mn9mod.json`:

```json
{
  "id": "example-mod",
  "name": "Example Mod",
  "version": "1.0.0",
  "author": "Mod Author",
  "description": "An example replacement mod.",
  "files": [
    "MN9Game/MN9Game/CookedPCConsole/Example.upk"
  ]
}
```

Paths in `files` are relative to the game installation root. The ZIP payload path must be `files/` followed by the same relative path.

## Safety and limitations
- The loader validates archive paths and rejects path traversal.
- It keeps original copies before replacing existing files.
- Two enabled mods cannot claim the same target path.
- Disable restores the original file. If the destination has changed since installation, the loader stops rather than blindly overwriting it.
- This is a first milestone, not yet a runtime plugin loader. Unreal Engine 3 package editing and runtime extensions need separate, game-version-specific research and testing.
- Always keep a separate copy of valuable saves and game files.
