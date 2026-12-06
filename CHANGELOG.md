# Changelog

## [Unreleased]

### Added
- Core layout model: walls, nodes, junctions, windows, doors and placed objects.
- Edit commands with undo and redo.
- `LayoutView`: builds one mesh per wall with box colliders, windows, swinging doors and placed objects from a catalog.
- Door API: `OpenDoor`, `CloseDoor`, `ToggleDoor`, `GetDoorState` and `DoorStateChanged`.
- `WallStyle` and `Catalog` assets.
- Save and load: `LayoutJson` (versioned, validated on load) and `LayoutView.Save` / `Load`.
- Edit previews: `LayoutHistory.Preview` / `CancelPreview`, so drags record one undo step.
- Build mode (`Handyman.BuildMode`): `BuildModeController` with Select, Wall, Window, Door and Object tools, `BuildInput` default actions, `BuildModePanel` (UI Toolkit) and `BuildCamera`.
- `Placement` rule for against-wall placeables.
- Placed objects have an elevation above the floor and a per-axis scale (`Vector3`). Layout JSON is now version 2; version 1 files still load.
- Build mode: PgUp/PgDn raise and lower the selected object.
- Documentation: a new README, a getting-started tutorial, integration patterns, best practices, concepts and a reference in `Documentation~/`, with screenshots and GIFs.
- `LayoutView.Load` refuses a file that uses an unknown style or placeable before replacing anything, so the current layout stays.
- Fixed: leaving Build mode with something selected left it highlighted in Walk mode.
- Customisable Build-mode UI: `BuildModeText` holds every word the panel shows; `BuildModePanel`'s style sheet is added on top of the default (or replaces it with **Replace Default Style**); `CatalogGrid` and `MeasurementLabels` are reusable elements; `showGrid`, `gridColor` and `gridRadius` set the floor grid. `Measurement` now carries `Length` and `Angle` instead of text.
- Wall styles can name window, door-leaf and door-frame prefabs, stretched to fill each opening, in place of the generated glass and panel.
- Game data: walls, openings and placed objects carry string key/value data, changed with the `SetData` command and saved in layout JSON version 3 (versions 1 and 2 still load).
- `LayoutCommandJson`: versioned JSON for single commands and command lists, and `LayoutHistory.Executed` for each new edit, for multiplayer sync, server checks and replay logs.
- Game rules: `LayoutHistory.Rules` can refuse an edit or preview with a reason; undo and redo are never refused.
- `LayoutView` syncs by id: edits rebuild only changed walls (and walls whose junctions moved) and move placed objects in place, keeping their GameObjects. New `Spawned` and `Despawning` events and `GetInstance(id)`.
- Build mode: a floor grid and live wall lengths (`BuildModeController.Measurements`); a restyled panel that scales with screen size and fits its content.
- Animated placed objects: a prefab's legacy `Animation` plays its default clip, or the clip named by the object's `animation` data (`LayoutView.AnimationKey`, `GetAnimations`, `GetAnimation`). Build mode shows an Animation dropdown for the selected object (`BuildModeController.SetSelectedAnimation`, `BuildModeText.animation`, `hm-animation`).
- `BuildModeController.ConfirmRemoveRoom`: a host can ask before Build mode removes a room, and run the removal later.
- Rooms: `Layout.Rooms`, `AddRoom`, `RenameRoom`, `MoveRoom`, `RemoveRoom` (with `SetData`, undo and JSON), `layout.SpaceOf(room)`, and a Room tool in Build mode that outlines spaces, names them, labels rooms, shows open ones and marks gaps (`BuildModeController.rooms` turns it off). Layout JSON is now version 4, with an optional `rooms` list; older files still load.
- Enclosed spaces: `layout.EnclosedSpaces()` returns each `Space` the walls enclose, with its outline, holes and doors; `SpaceAt(point)`; `layout.OpenEnds()` lists the nodes where a gap is.
- `BuildModeController.IsKeyboardTaken`: while it returns true, keyboard-driven actions read as idle (`BuildInput.KeyboardTaken`), so typing in a host's text field doesn't trigger Build mode's keys.
- `LayoutView.Use` syncs by id instead of rebuilding, so a host can swap in a new history after a remote change. `LayoutHistory.Start`. Public setters for `BuildModeController.View`, `BuildCamera` and `StartInBuildMode`, and `BuildModePanel.StyleSheet`, for hosts that add them from code.
- Fixed: a placed object's automatic collider shrank with its prefab root's scale; it now always matches the placeable's size.
- Roads (straight, for now): `Layout.Roads`, `AddRoad` and `RemoveRoad` (with undo, game rules and command JSON), a `RoadStyle` asset (surface, markings and kerb materials, default width), and a flat mesh with a floor collider per road that raycasts report as `LayoutElementKind.Road`, rebuilt only when it changes. A node joins walls or roads, never both. `LayoutView` gains **Default Road Style** and **Road Styles**; Build mode gains a Road tool that lays connected straight roads click by click, and roads can be selected and deleted (`BuildModeController.roads` turns the tool off). Layout JSON is now version 5, with an optional `roads` list; older files still load.
- Curved roads: each road end has a handle (`Road.StartHandle`, `EndHandle`), and a road is a cubic Bézier through its nodes and handles (`PointAt`, `TangentAt`, `Length` along the curve, `MinRadius`). `AddRoad(…, smooth: true)` sets handles in line where it meets exactly one other road; `SetRoadHandle` sets one, mirroring the other road's where exactly two meet unless the node's handles are broken (`Node.HandlesBroken`). A new layout rule refuses a road that bends tighter than half its width. Road meshes follow the curve, with a `MeshCollider` in place of the box (the road's GameObject now sits at the view's origin). Build mode's Road tool curves through the clicked points and snaps to the grid at any angle, Shift lays a straight road, and a selected road node shows its handles to drag (Cmd/Ctrl breaks them apart). Layout JSON is now version 6, with road handles and a node's `handlesBroken`; older files still load, their roads straight. Command JSON gains `setRoadHandle` and `addRoad`'s `smooth`.
- Vehicles (`Handyman.Vehicles`, independent of the other assemblies): `Vehicle`, a sim-cade controller with raycast suspension, weight transfer, its own tyre-grip curve and tunable assists, reading grip per wheel from the physics material under it; `VehicleWheel` children set the number and placement of wheels; `DriverInput` (throttle, brake, steer, handbrake) drives it from any code, and `PlayerDriver` / `DriverActions` from Input System actions.
- Parked vehicles: a vehicle is a placeable whose prefab carries the `Vehicle`, placed, moved and removed in Build mode like any other. Driving never changes the layout or undo history; entering Build mode returns every vehicle to where it's parked and stops it (`LayoutView.ResetObjects`). `RoadStyle.physicsMaterial` sets the grip on its roads' colliders.
- Changed: an edit moves only the placed objects whose placement it changed, so objects moved by physics or driving stay put through other edits.
- "Furnished House" sample: 26 furniture and plant placeables with thumbnails, a URP wall style, a starter layout, a walking character in a hard hat, a palette-matched sky, an art bible and save/load.
