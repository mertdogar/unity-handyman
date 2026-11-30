# Changelog

## [Unreleased]

### Added
- Core layout model: walls, nodes, junctions, windows, doors and placed objects.
- Edit commands with undo and redo.
- `LayoutView`: builds one mesh per wall with box colliders, windows, swinging doors and placed objects from a catalog.
- Door API: `OpenDoor`, `CloseDoor`, `ToggleDoor`, `GetDoorState` and `DoorStateChanged`.
- `WallStyle` and `Catalog` assets.
- Save and load: `LayoutJson` (versioned, validated on load) and `LayoutView.Save` / `Load`.
