# Roadmap

## Milestone 1 — Safe file mod manager
- [x] Windows desktop UI
- [x] Steam installation auto-detection plus manual path
- [x] ZIP import and manifest validation
- [x] Enable/disable and uninstall
- [x] Original-file backups and restoration
- [x] Duplicate target conflict checks
- [x] ZIP path traversal protection
- [x] Installed-file verification
- [x] Safe launch and launch diagnostics

## Milestone 2 — Mod management
- [ ] Profiles and per-profile enable states
- [ ] Load-order and conflict viewer
- [ ] Drag-and-drop import
- [ ] Mod update metadata
- [ ] Export/package creator
- [ ] Compatibility tags and game-build fingerprints

## Milestone 3 — Mighty No. 9 / Unreal Engine 3 tooling
- [ ] Inspect installed game build and package inventory
- [ ] UPK/TFC package metadata viewer
- [ ] Integrate supported external UE3 package tools through documented adapters
- [ ] Validate texture/audio replacement packages before install
- [ ] Test supported package replacements against each distribution build

## Milestone 4 — Runtime extensions
- [ ] Establish a safe, documented extension contract
- [ ] Verify whether the target executable/build supports a stable runtime loading path
- [ ] Prototype non-invasive extensions only after that path is confirmed
- [ ] Add a developer SDK and sample plugin only after a verified loader exists

Runtime extensions are not currently supported. Do not label arbitrary DLLs or scripts as loadable mods until the game-specific loading mechanism has been proven.
