# Reference

Exact names, defaults and formats. Every type is in the `Handyman` namespace. For how the pieces fit, see [Concepts](concepts.md).

- [Commands](#commands)
- [LayoutHistory](#layouthistory)
- [Layout model](#layout-model)
- [LayoutView](#layoutview)
- [Assets: WallStyle, RoadStyle and Catalog](#assets-wallstyle-roadstyle-and-catalog)
- [BuildModeController](#buildmodecontroller)
- [Build mode controls](#build-mode-controls)
- [Build mode UI](#build-mode-ui)
- [Vehicles](#vehicles)
- [JSON formats](#json-formats)

---

## Commands

Run them with `history.Execute(command)`; `Execute` returns the command, so read result ids from it. A command that breaks a layout rule or a game rule throws `LayoutException` and changes nothing. Distances are metres; angles are degrees.

| Command | Does | Result |
|---|---|---|
| `AddWall(Vector2 from, Vector2 to, float thickness, float height, string styleId = null)` | Adds a wall. An end on an existing node joins it; an end on a wall splits it into a T junction. | `WallId` |
| `MoveNode(string nodeId, Vector2 to, bool connect = true)` | Moves a node and the wall or road ends on it. With `connect`, landing on another node merges into it and landing on a wall's centreline or a road's curve splits it into a T junction; a wall's node and a road's node never merge. | `ResultNodeId` (the merged node, if any) |
| `MoveWall(string wallId, Vector2 delta)` | Moves both of a wall's nodes, and the ends of walls connected to them. | |
| `SetWall(string wallId, float thickness, float height, string styleId = null)` | Sets size and style. A `null` style means the view's default. | |
| `RemoveWall(string wallId)` | Removes a wall, its openings, and nodes left with no walls. | |
| `RemoveNode(string nodeId)` | Removes every wall or road on a node. | |
| `AddRoad(Vector2 from, Vector2 to, float width, string styleId = null, bool smooth = false)` | Adds a flat road. An end on a road's node joins it; an end on a road's curve splits that road at a new node, both halves keeping its exact curve, width and style; an end on a wall's node is refused. Ends never split a wall. Without `smooth` it's straight, with no handles. With `smooth`, at each end that meets exactly one other road, both roads' handles there are set in line (pointing from the other road's far end towards this one's, reaching a third of the shorter road), so they curve through the node. | `RoadId` |
| `SetRoadHandle(string roadId, string nodeId, Vector2 handle, bool broken = false)` | Sets a road's handle at one of its nodes, as an offset from the node into the road. Sets the node's `HandlesBroken` to `broken`. Where exactly two roads meet and the handles aren't broken, the other road's handle there becomes the mirror (`-handle`). | |
| `RemoveRoad(string roadId)` | Removes a road, and nodes left with no roads. | |
| `AddOpening(string wallId, OpeningKind kind, OpeningShape shape)` | Cuts a `Window` or `Door` into a wall. It must fit within the wall's length and height and not overlap another opening. | `OpeningId` |
| `SetOpening(string openingId, OpeningShape shape)` | Changes an opening's position, size, sill or hinge. | |
| `RemoveOpening(string openingId)` | Removes an opening. | |
| `PlaceObject(string placeableId, Vector2 position, float rotation = 0, Vector3? scale = null, float elevation = 0)` | Places a catalog item. Scale defaults to `(1, 1, 1)`. | `ObjectId` |
| `SetObjectTransform(string objectId, Vector2 position, float rotation, Vector3 scale, float elevation)` | Moves, turns, scales or raises a placed object. | |
| `RemoveObject(string objectId)` | Removes a placed object. | |
| `AddRoom(string name, Vector2 position)` | Names the enclosed space around a point. Refused unless the point is in an enclosed space with at least one door and no other room's point, and the name is free. | `RoomId` |
| `RenameRoom(string roomId, string name)` | Renames a room. | |
| `MoveRoom(string roomId, Vector2 position)` | Moves a room's point, under the same rules as `AddRoom`. | |
| `RemoveRoom(string roomId)` | Removes a room. Its walls stay. | |
| `AddTrack(string name, IEnumerable<string> route)` | Names a closed loop of roads, driven in the route's order. Refused unless each road meets the next and the last meets the first, no road is used twice, and the name is free. The start line goes where the first road is driven from. | `TrackId` |
| `RenameTrack(string trackId, string name)` | Renames a track. | |
| `RerouteTrack(string trackId, IEnumerable<string> route)` | Gives a track a new route, under the same rules as `AddTrack`. The start line stays where it is if the new route runs through it, and otherwise goes where the first road is driven from. | |
| `MoveStartLine(string trackId, Vector2 position)` | Puts the start line where the route passes nearest the point, which must be on one of the track's roads. Refused while the track is open. | |
| `RemoveTrack(string trackId)` | Removes a track. Its roads stay. | |
| `SetData(string elementId, string key, string value)` | Sets game data on a wall, opening, placed object or room. A `null` or empty value removes the key. | |

`OpeningShape` fields: `Offset` (from the wall's start to the opening's near edge), `Width`, `Height`, `Sill` (windows: bottom edge above the floor; doors are always at 0), `HingeAtEnd` (doors: hinge on the far side), `SwingFlipped` (doors: open to the other side).

Built-in limits: a wall is at least `Layout.MinWallLength` (0.05 m) long, with positive thickness and height; a road is at least `Layout.MinRoadLength` (0.05 m) long along its curve, with positive width, never bends tighter than half its width (a tighter bend would fold its mesh), and never crosses another road's centre line except where they share a node (ending on another road's curve doesn't count as crossing); a node joins walls or roads, never both; scale is positive on every axis; a room's name is not blank, at most `Room.MaxNameLength` (32) characters, and unique ignoring case. Wall edits are never refused because of a room: a room whose walls stop enclosing its point is kept, and is open. A track's name follows the room rules (`Track.MaxNameLength`, 32), among tracks. Road edits are never refused because of a track: splitting a road in a route puts both halves in its place, in driving order, and a track whose roads stop forming its loop is kept, and is open.

## LayoutHistory

| Member | |
|---|---|
| `LayoutHistory(Layout start = null)` | A history starting from a copy of `start`, or an empty layout |
| `Layout Layout` | The layout showing now, including a preview |
| `Layout Start` | A copy of the layout the history started from |
| `Layout Committed` | The layout without any preview |
| `T Execute<T>(T command)` | Applies, checks and records a command |
| `T Preview<T>(T command)` | Shows a command applied to the committed layout, without recording it. Replaces the previous preview. |
| `void CancelPreview()` | Ends the preview |
| `bool IsPreviewing` | |
| `void Undo()`, `void Redo()` | Ends any preview first |
| `bool CanUndo`, `bool CanRedo` | |
| `IEnumerable<LayoutCommand> Applied` | Commands since the start, up to the current undo point |
| `List<LayoutRule> Rules` | Game rules, checked on `Execute` and `Preview` (never on undo or redo) |
| `event Action Changed` | After every execute, preview, undo and redo |
| `event Action<LayoutCommand> Executed` | After each new recorded edit only |

`delegate string LayoutRule(LayoutCommand command, Layout before, Layout after)`: return `null` to allow, or the reason to refuse. Don't modify the layouts.

## Layout model

Read-only to your code; change it with commands.

| Type | Members |
|---|---|
| `Layout` | `Nodes`, `Walls`, `Roads`, `Objects`, `Rooms`, `Tracks`; `GetNode(id)`, `GetWall(id)`, `GetRoad(id)`, `GetObject(id)`, `GetRoom(id)`, `GetTrack(id)`, `GetOpening(id, out Wall wall)` (throw `LayoutException` if missing); `CheckRoomName(name, roomId = null)`, `CheckRoomPosition(point, roomId = null)`, `CheckTrackName(name, trackId = null)`, `CheckTrackRoute(route)` (null, or why a room or track can't have it); `Loop(track)` (the route's roads in driving order, each with whether it's driven from `Start` to `End`; null while the track is open); `WallsAt(node)`, `RoadsAt(node)`; `FindNode(point, radius)`; `FindWallInterior(point, margin, out along)`; `FindRoadInterior(point, margin, out t)` (the road whose surface is within `margin` of the point, away from its ends); `Clone()`; constants `Epsilon` (1 mm), `MinWallLength`, `MinRoadLength` |
| `Node` | `Id`, `Position`, `HandlesBroken` (where exactly two roads meet here, their handles move independently) |
| `Wall` | `Id`, `Start`, `End` (nodes), `Thickness`, `Height`, `StyleId`, `Openings`, `Data`; `Length`, `Direction`, `PointAt(along)`, `Along(point)`, `Across(point)`, `Touches(node)` |
| `Road` | `Id`, `Start`, `End` (nodes), `Width`, `StyleId`, `StartHandle`, `EndHandle` (offsets from each node into the road; zero means none); `HandleAt(node)`; `StartControl`, `EndControl` (the cubic Bézier's control points: a node plus its handle, or without one, a third of the way to the other control point); `PointAt(t)`, `TangentAt(t)` (`t` from 0 at `Start` to 1 at `End`); `Nearest(point)` (the `t` of the nearest point on the curve); `Length` (along the curve), `LengthTo(t)` (along the curve from `Start`), `TAt(length)` (the `t` that far along it), `MinRadius` (its tightest bend; infinity when straight); `Touches(node)` |
| `Opening` | `Id`, `Kind` (`Window`, `Door`), `Shape`, `Bottom`, `Data` |
| `Room` | `Id`, `Name`, `Position` (a point inside its space), `Data`; constant `MaxNameLength` (32) |
| `Track` | `Id`, `Name`, `Route` (road ids in driving order; a removed road's id stays), `StartLine` (metres along the route from where its first road is driven from); constant `MaxNameLength` (32) |
| `PlacedObject` | `Id`, `PlaceableId`, `Position`, `Elevation`, `Rotation` (yaw), `Scale` (per axis, multiplies the prefab's scale), `Data` |
| `LayoutGeometry` | `EndExtension(layout, wall, end)`, `Fits(wall, kind, shape)`, `SolidPieces(layout, wall)` (the wall's solid rectangles around its openings); `Centreline(road)` and `At(line, s)` (a road's centre line as its mesh is built), `Trim(layout, road, end)` (how far short of a node a road's surface stops for the junction there), `Junction(layout, node)` (the junction surface's outline, counter-clockwise; empty where there's none); for tracks, `layout.LapLength(track)` (null while open), `layout.DistanceAlong(track, point, margin = 0)` (metres from the start line, in the direction of travel, to the nearest point on the track, from 0 up to the lap length; null while open or when the point is more than `margin` beyond its roads' edges), `layout.PointAlong(track, distance)` (the `road`, `point` and direction of travel `forward` that far past the start line, wrapping; null while open) |
| `LayoutSpaces` | `layout.EnclosedSpaces()` → `IReadOnlyList<Space>`, ordered by ids; `spaces.SpaceAt(Vector2 point)` → the `Space` holding it, or null; `layout.SpaceOf(room)` → its `Space`, or null when it is open; `layout.OpenEnds()` → `IReadOnlyList<Node>`, nodes that end exactly one wall, where a gap is |
| `Space` | `IReadOnlyList<Vector2> Outline` (along wall centre lines, positive signed area); `IReadOnlyList<IReadOnlyList<Vector2>> Holes` (negative area); `IReadOnlyList<SpaceDoor> Doors` (`WallId`, `OpeningId`, by wall id then opening id); `bool Contains(Vector2 point)` |

`Data` is an `IReadOnlyDictionary<string, string>` of game data.

## LayoutView

Add it to the GameObject whose local floor plane holds the building.

| Member | |
|---|---|
| **Default Style**, **Styles**, **Default Road Style**, **Road Styles**, **Catalog** | Inspector fields; also `DefaultStyle`, `Styles`, `DefaultRoadStyle`, `RoadStyles`, `Catalog` properties (setting one rebuilds) |
| `LayoutHistory History` | The history it shows; created empty on first use |
| `Layout Layout` | `History.Layout` |
| `void Use(LayoutHistory history)` | Shows another history, keeping the GameObjects of walls and objects whose ids are still there |
| `string Save(bool pretty = true)` | The layout as JSON |
| `void Load(string json)` | Replaces the layout and starts a fresh history. Throws `LayoutException` for a broken file, or one using a wall style, road style or placeable this view doesn't have, and keeps the current layout. |
| `GameObject GetInstance(string id)` | The GameObject showing a wall, opening, road, junction (by its node's id), track or placed object, or `null` |
| `string[] GetAnimations(string objectId)` | Clips the placed object's legacy `Animation` component can play; empty without one |
| `string GetAnimation(string objectId)` | The clip it plays: its `animation` data (`AnimationKey`) when the clip exists, else the component's default clip |
| **Road Height** | Inspector field; also the `RoadHeight` property (setting it rebuilds). How far above the view's floor roads, junctions and their colliders are built, 0.02 m by default; markings and kerbs sit 0.005 m above it and a track's start line and arrow 0.01 m above. Set it below zero to sit roads flush with ground modelled under the floor. |
| `void Rebuild()` | Rebuilds everything (after changing a style's materials or models) |
| `void ResetObjects()` | Puts every placed object back where the layout has it and stops its non-kinematic rigidbodies; Build mode calls it on entering. Edits move only the objects whose placement they change. |
| `WallStyle StyleFor(Wall wall)`, `RoadStyle StyleFor(Road road)` | The style a wall or road uses |
| `OpenDoor(id)`, `CloseDoor(id)`, `ToggleDoor(id)`, `GetDoorState(id)` | Doors take `DoorSeconds` (0.25 s) to swing. `DoorState`: `Closed`, `Opening`, `Open`, `Closing`. |
| `event Action<LayoutElement> Spawned` | A wall, opening, road, junction, track or placed object was built |
| `event Action<LayoutElement> Despawning` | One is about to be destroyed |
| `event Action Rebuilt` | The scene matches the layout again |
| `event Action<string, DoorState> DoorStateChanged` | A door changed state |

`LayoutElement` (on every built GameObject): `Kind` (`Wall`, `Opening`, `PlacedObject`, `Road`, `Junction`, `Track`) and `Id` (a junction's is its node's).

A road is one flat mesh following its curve, with three submeshes (surface, centre-line markings, kerb strips), and a `MeshCollider` on its surface at **Road Height** (0.02 m above the floor by default), with its style's physics material, so a downward raycast hits it and its `LayoutElement` reports `Road`. Its vertices are in the view's local space; the road's GameObject sits at the view's origin.

Where roads meet at a node at an angle (three or more, or two that don't run straight through), each road stops short of the node and a **junction** fills the gap: one flat mesh at the same height with the widest road's surface material, no markings, and a `MeshCollider` with its physics material. Its edges are each road's cut end and, between neighbouring roads, the corner where their edges meet, so the roads and the junction tile the surface without gaps or overlaps.

A closed **track** is one flat mesh just above its road's markings, with its start line road's markings material and no collider: a 0.6 m strip across the road at the start line, and an arrow 3 m past it pointing in the direction of travel. An open track shows nothing.

## Assets: WallStyle, RoadStyle and Catalog

**Wall Style** (Create → Handyman → Wall Style)

| Field | Default | |
|---|---|---|
| Id | `default` | What walls store; unique among a view's styles |
| Wall, Glass, Sill, Door | none | Materials; empty uses the pipeline's default |
| Thickness, Height | 0.2, 2.7 | For newly drawn walls |
| Window Prefab | none | Replaces glass and sill; stretched to fill each window |
| Door Prefab | none | The leaf that swings, hinged on its −X side |
| Door Frame Prefab | none | Stays in each doorway |

**Road Style** (Create → Handyman → Road Style)

| Field | Default | |
|---|---|---|
| Id | `default` | What roads store; unique among a view's road styles |
| Surface, Markings, Kerbs | none | Materials for the driving surface, the dashed centre line and the strip along each edge; empty uses the pipeline's default |
| Width | 6 | For newly drawn roads |
| Physics Material | none | Set on each road's collider; its dynamic friction is the grip vehicles get on the road. Empty uses Unity's default (0.6) |

**Catalog** (Create → Handyman → Catalog): a list of **Placeables**, plus `Find(id)`.

| Placeable field | |
|---|---|
| Id | What placed objects store; keep it stable |
| Display Name, Category | Shown in the panel; empty category is "Other" |
| Prefab | Origin at floor level, centre of the footprint. With no collider, it gets a box of **Size**, whatever the root's scale. A legacy `Animation` component makes it animated. |
| Size | Footprint width, height, depth in metres |
| Against Wall | Its back (−Z) snaps flush to the nearest wall |
| Thumbnail | Optional `Texture2D` for the panel |

`Placement.Place(layout, placeable, point, rotation, scale, grid, free)` returns the snapped `(position, rotation)` Build mode would use.

## BuildModeController

Add it next to the `LayoutView`.

| Inspector field | Default | |
|---|---|---|
| View | same GameObject | |
| View Camera | `Camera.main` | Used for pointer rays |
| Build Camera | none | Optional orbit camera, enabled only in Build mode |
| Actions | built-in defaults | Your `InputActionAsset` (see [controls](#build-mode-controls)) |
| Walker | none | Your player; Build mode opens over it, and T opens the nearest door to it |
| Start In Build Mode | on | |
| Grid, Fine Step, Object Grid | 0.5, 0.1, 0.25 | Snap spacing (m) for walls, fine nudges and objects |
| Node Snap Radius, Door Reach | 0.35, 2.5 | |
| Highlight, Handle Color | orange, blue | Selection and node-handle colours |
| Show Grid, Grid Color, Grid Radius | on, white 22 %, 12 | The floor grid; alpha sets the 1 m lines |
| Joined Wall Message, Joined Road Message | "Joined an existing wall; chain ended.", "Joined an existing road; chain ended." | |
| Rooms | on | Offer the Room tool; turn it off for a game without rooms |
| Room Color, Gap Color | green, red | Room outlines, and wall ends that leave a gap, while the Room tool is active |
| Roads | on | Offer the Road tool; turn it off for a game without roads |
| Tracks | on | Offer the Track tool; turn it off for a game without tracks |

| Member | |
|---|---|
| `Enter()`, `Exit()`, `bool Active` | Switch modes; raise `Entered` / `Exited`. `Enter` first calls `View.ResetObjects()`, returning vehicles to where they're parked |
| `SetTool(BuildTool)`, `BuildTool Tool` | `Select`, `Wall`, `Window`, `Door`, `Object`, `Room`, `Road`, `Track` |
| `SetActivePlaceable(Placeable)`, `Placeable ActivePlaceable` | Picks the Object tool's item |
| `Select(Selection)`, `Selection Selection` | `Selection` has `Kind` (`None`, `Wall`, `Opening`, `Node`, `PlacedObject`, `Room`, `Road`, `Track`) and `Id` |
| `Vector2? PendingRoom`, `CreateRoom(string name)`, `RenameSelectedRoom(string name)` | The Room tool's click in an enclosed space that can be a room, and naming it; both return false and set `Message` when refused |
| `IReadOnlyList<RoomLabel> RoomLabels` | Room names to show: `World`, `RoomId`, `Name`, `Open` |
| `IReadOnlyList<string> PendingRoute`, `CreateTrack(string name)`, `RenameSelectedTrack(string name)` | The roads the Track tool has picked, in driving order, and naming them once they close a loop; both return false and set `Message` when refused |
| `IReadOnlyList<TrackLabel> TrackLabels` | Track names to show at their start lines (an open track's at the middle of its remaining roads): `World`, `TrackId`, `Name`, `Open` |
| `Undo()`, `Redo()`, `DeleteSelection()` | |
| `SetSelectedAnimation(string clip)` | Sets the selected placed object's `animation` data |
| `ToggleNearestDoor(Vector3 worldPosition)` | Within Door Reach |
| `string Message` | The last refusal or notice, for the panel |
| `IReadOnlyList<Measurement> Measurements` | Lengths to show: `World` position, `Length`, `Angle` (NaN unless Shift is held while drawing) |
| `Camera ViewCamera` | |
| `LayoutView View`, `BuildCamera BuildCamera`, `bool StartInBuildMode` | The Inspector fields; set them before the controller is enabled |
| `Func<Vector2, bool> IsPointerOverUI` | Set it so clicks on your UI don't build |
| `Func<string, Action, bool> ConfirmRemoveRoom` | Called with the room id and the removal before Delete removes a room. Return true to take over (ask first, call the removal on confirm); false or unset removes at once |
| `Func<bool> IsKeyboardTaken` | Set it so typing in your text fields doesn't trigger Build mode's keys; pointer input stays live |
| `event Action Entered, Exited, StateChanged` | `StateChanged`: tool, selection, message or mode changed |

`BuildCamera` (optional, on a camera): `focus`, `yaw` (30), `pitch` (55), `distance` (16), `minDistance`/`maxDistance` (3/80), `minPitch`/`maxPitch` (10/89), `orbitDegreesPerPixel`, `keyDegreesPerSecond`; `Apply()` positions the camera.

## Build mode controls

The default bindings. Rebind with your own `InputActionAsset` containing every action in `BuildInput.Names` (action names in brackets).

| | Mouse and trackpad | Keyboard |
|---|---|---|
| **Switch Walk/Build** | | Tab `[ToggleBuildMode]` |
| **Tools** | panel buttons | 1 Select · 2 Wall · 3 Window · 4 Door · 5 Object `[Tool1–5]`; Room, Road and Track have no key |
| **Rooms** | Room tool: click an enclosed space to name it, or a room to rename it | Enter creates or renames · Esc cancels |
| **Tracks** | Track tool: click roads in driving order (the last one again drops it) until they close a loop, then name it; click near a track's name to select it, then click its roads to move the start line | Enter creates or renames · Esc cancels |
| **Draw walls or roads** | click each corner; right-click stops. Roads snap to the grid at any angle and curve through each point; a point on a road snaps onto it and splits it there. | Walls: Shift for any angle `[Fine]` · Roads: Shift for a straight road · Esc stops `[Cancel]` |
| **Select / move** | click (a junction selects its node); drag; drop a node on a node, wall or road to connect | arrows move (Shift: 0.1 m) `[NudgeUp/Down/Left/Right]` |
| **Road handles** | select a road node, then drag one of its orange handles | hold Cmd/Ctrl while dragging to break it from the other road's `[Command]` |
| **Wall size** | | +/− height `[Grow/Shrink]` · [ ] thickness `[Narrower/Wider]` |
| **Opening** | drag along the wall | ←/→ slide · ↑/↓ sill or height · +/− height · [ ] width · T open/close · H hinge side · J swing `[ToggleDoor, FlipHinge, FlipSwing]` |
| **Object** | drag; Shift places freely | Z/X rotate 45° (Shift 15°) `[RotateLeft/Right]` · +/− scale · PgUp/PgDn raise `[Raise/Lower]` · Cmd/Ctrl+D duplicate `[Duplicate]` |
| **Delete** | panel button | Delete or Backspace `[Delete]` |
| **Undo / redo** | panel buttons | Cmd/Ctrl+Z, Cmd/Ctrl+Shift+Z `[Undo]` |
| **Camera** | right-drag or Alt+drag orbit `[Orbit, Alt]`; scroll zoom; Shift+scroll or middle-drag pan `[Scroll, Pan]` | WASD pan `[Move]` · arrows pan when nothing is selected · Q/E rotate `[Rotate]` · R/F zoom `[Zoom]` |
| **Walk mode** | | T opens or closes the nearest door |

Other actions: `Point`, `PointerDelta`, `Click`, `Command` (Ctrl, ⌘).

## Build mode UI

**BuildModePanel** (needs a `UIDocument`; creates Panel Settings if it has none)

| | |
|---|---|
| Style Sheet, `StyleSheet StyleSheet` | Added after Handyman's own; only the rules you change |
| Replace Default Style | Leave Handyman's sheet out |
| Text | A `BuildModeText` with every word shown |
| `Rebuild()` | Builds again after changing `Text` or style sheets |
| `static StyleSheet DefaultStyleSheet` | Handyman's sheet, for your own panels |
| `bool IsPointerOverUI(Vector2 screen)` | Wired to the controller automatically |

**Reusable elements** (UI Toolkit; they refresh themselves while attached): `new CatalogGrid(controller, text = null)` and `new MeasurementLabels(controller, text = null)` (wall lengths, room names and track names).

The panel's name row names and renames both rooms and tracks. While its field has focus, Build mode's keys are off.

**`BuildModeText`** (templates use `string.Format` placeholders):

| Fields | |
|---|---|
| `title`, `walkHint`, `walkAround`, `tools[8]`, `toolKey`, `undo`, `redo`, `delete`, `openClose`, `animation` | Buttons and labels |
| `roomName`, `createRoom`, `renameRoom`, `roomLabel` {name}, `openRoomLabel` {name}, `room` {name, state}, `closedRoom` {doors}, `openRoom`, `oneDoor`/`manyDoors`, `pendingRoom` | Rooms |
| `createTrack`, `trackLabel` {name}, `openTrackLabel` {name}, `track` {name, state}, `closedTrack` {lap length}, `openTrack`, `pendingRoute` {road count}, `pendingTrack` | Tracks |
| `noCatalog`, `otherCategory`, `snapsAgainstWalls` | Catalog |
| `wall` {length, height, thickness}, `node` {x, y, wall count}, `roadNode` {x, y, road count}, `road` {length, width}, `door` {state, width, height}, `window` {width, height, sill}, `placedObject` {name, rotation, scale, elevation}, `summary` {walls, openings, objects} | Selection text |
| `uniformScale`, `axisScale`, `doorStates[4]`, `oneWall`/`manyWalls`, `oneRoad`/`manyRoads`, `oneOpening`/`manyOpenings`, `oneObject`/`manyObjects` | Parts of the above |
| `selectHelp`, `wallHelp`, `windowHelp`, `doorHelp`, `roomHelp`, `roadHelp`, `trackHelp`, `objectHelp`, `cameraHelp` | Help |
| `length` {metres}, `lengthAndAngle` {metres, degrees} | Measurement labels |

Methods for custom UIs: `Selection(controller)`, `Help(tool)`, `Tool(tool)`, `Measure(measurement)`, `Label(roomLabel)`, `Label(trackLabel)`, `Name(placeable)`.

**USS classes**

| Class | Element |
|---|---|
| `hm-panel`, `hm-title`, `hm-mode` | The panel, its title, the Walk button |
| `hm-row`, `hm-button`, `hm-button--active` | Button rows, buttons, the current tool |
| `hm-scroll`, `hm-label`, `hm-message`, `hm-help` | Scrolling area, selection text, refusals, help |
| `hm-animation` | The selected object's Animation dropdown |
| `hm-room`, `hm-room-name` | The name row (rooms and tracks) and its text field |
| `hm-catalog`, `hm-category`, `hm-grid`, `hm-tile`, `hm-tile--active`, `hm-thumb`, `hm-tile-label` | Catalog |
| `hm-walk` | The Walk-mode hint |
| `hm-measures`, `hm-measure` | Labels layer and each label |
| `hm-room-label`, `hm-room-label--open` | A room's name label, and an open room's |
| `hm-track-label`, `hm-track-label--open` | A track's name label, and an open track's |

## Vehicles

In the `Handyman.Vehicles` assembly, which uses no other Handyman assembly.

**Vehicle** (needs a `Rigidbody`; its wheels are the `VehicleWheel`s among its children when it wakes)

| Inspector field | Default | |
|---|---|---|
| Spring Frequency, Damping | 1.8, 0.5 | Suspension bounce in Hz and as a fraction of critical damping, so they suit any mass |
| Acceleration | 7 | m/s² at full throttle from standstill, fading out towards the top speed |
| Top Speed, Reverse Speed | 30, 8 | m/s |
| Braking, Rolling Resistance | 14, 0.3 | m/s² at full brake, and when coasting |
| Tyre Grip | 1.7 | Peak grip as a multiple of the friction of the surface under the wheel |
| Side Grip | curve | Sideways grip as a fraction of the peak, by slip angle in degrees: rises to 1 at 7°, falls to 0.7 when sliding |
| Handbrake Grip | 0.4 | Sideways grip left on handbrake wheels while the handbrake locks them |
| Max Steer Angle, Steer Rate | 32, 150 | Degrees, and degrees per second |
| Steer At Top Speed | 0.35 | Assist: the steering range left at top speed |
| Stability | 2 | Assist: how strongly spin is damped while the vehicle slides sideways, per second |

| Member | |
|---|---|
| `DriverInput Input` | What the driver asks for; set it from any code, every frame or when it changes |
| `IReadOnlyList<VehicleWheel> Wheels` | |
| `float ForwardSpeed` | m/s along the vehicle's forward axis; negative when reversing |
| `float SteerAngle` | degrees the steering wheels are turned; positive to the right |
| `static float GripOf(Collider surface)` | The surface's physics material dynamic friction, or `DefaultGrip` (0.6, Unity's default) without one |

**DriverInput**: `new DriverInput(throttle, brake, steer, handbrake)`, all optional. `Throttle` −1 to 1 (below zero drives backwards), `Brake` 0 to 1, `Steer` −1 (left) to 1 (right), `Handbrake`. Values are clamped. `default` is no input.

**VehicleWheel** (on a child of the vehicle, at the top of the wheel's suspension)

| Inspector field | Default | |
|---|---|---|
| Radius, Suspension | 0.35, 0.3 | Metres; the wheel's centre hangs up to Suspension below the transform |
| Steer, Drive, Handbrake | off | Which wheels turn with steering, are driven, and lock under the handbrake. Every wheel brakes. |
| Model | none | Moved along the suspension, steered and spun about its local X axis |

Read-only: `Grounded`, `Surface` (the collider under it), `Grip` (`GripOf(Surface)`), `Load` (newtons on its spring).

**PlayerDriver** (next to the `Vehicle`): sets `Input` every frame from Input System actions. **Actions** is optional; your own `InputActionAsset` must contain every action in `DriverActions.Names`. Disabling it clears the vehicle's input.

| Action | Keyboard | Gamepad |
|---|---|---|
| `Throttle` | W, ↑ | right trigger |
| `Brake` | S, ↓ | left trigger |
| `Steer` | A/D, ←/→ | left stick X |
| `Handbrake` | Space | south button |

Brake with the throttle released drives backwards once the vehicle is slower than `DriverActions.ReverseBelow` (1 m/s). `DriverActions` reads the same actions without a component: `new DriverActions(asset)`, `Enable()`, `Read(forwardSpeed)`.

## JSON formats

**Layout** (`view.Save()`, `LayoutJson.ToJson`), version 7. Versions 1 to 6 still load; `rooms`, `roads` and `tracks` may be left out, and a road without handles is straight. Positions: `x`, and `y` for the scene's Z axis.

```json
{
  "version": 7,
  "nextId": 12,
  "nodes": [ { "id": "node-1", "x": 0.0, "y": 0.0, "handlesBroken": false }, { "id": "node-2", "x": 6.0, "y": 0.0, "handlesBroken": false },
             { "id": "node-8", "x": 0.0, "y": -5.0, "handlesBroken": false }, { "id": "node-9", "x": 20.0, "y": -5.0, "handlesBroken": false } ],
  "walls": [ {
    "id": "wall-3", "start": "node-1", "end": "node-2", "style": "", "thickness": 0.2, "height": 2.7,
    "openings": [ { "id": "door-4", "kind": "door", "offset": 2.5, "width": 0.9, "height": 2.1, "sill": 0.0,
                    "hingeAtEnd": false, "swingFlipped": false, "data": [] } ],
    "data": [ { "key": "paint", "value": "#7FA37A" } ]
  } ],
  "roads": [ { "id": "road-7", "start": "node-8", "end": "node-9", "style": "tarmac", "width": 6.0,
               "startHandle": { "x": 6.0, "y": 2.0 }, "endHandle": { "x": 0.0, "y": 0.0 } } ],
  "objects": [ { "id": "object-5", "placeable": "sofa", "x": 3.0, "y": 2.0, "elevation": 0.0, "rotation": 180.0,
                 "scale": { "x": 1.0, "y": 1.0, "z": 1.0 }, "data": [ { "key": "owner", "value": "ada" } ] } ],
  "rooms": [ { "id": "room-6", "name": "Kitchen", "x": 3.0, "y": 2.5, "data": [] } ],
  "tracks": [ { "id": "track-11", "name": "Oval", "route": [ "road-7", "road-10", "road-12", "road-13" ], "startLine": 12.5 } ]
}
```

Loading refuses: other versions, malformed JSON, missing or duplicate ids, references to missing nodes, nodes with no walls or roads, nodes joining both walls and roads, duplicate walls or roads between the same nodes, roads that are too short, not wide, bend tighter than half their width or cross another road without a shared node, openings that don't fit, unknown opening kinds, invalid scale or elevation, repeated data keys, and room or track names that are blank, too long or taken. A room's point and a track's route are not checked: they may be open.

**Command** (`LayoutCommandJson.ToJson(command)`), version 1: one object with `version`, `type` and that command's fields. Unity's JSON writer also writes the other fields with empty values, so a command is about 450 characters.

| `type` | Fields used |
|---|---|
| `addWall` | `from`, `to`, `thickness`, `height`, `style` |
| `moveNode` | `node`, `to`, `connect` |
| `moveWall` | `wall`, `delta` |
| `setWall` | `wall`, `thickness`, `height`, `style` |
| `removeWall` / `removeNode` | `wall` / `node` |
| `addRoad` | `from`, `to`, `width`, `style`, `smooth` |
| `setRoadHandle` | `road`, `node`, `handle`, `broken` |
| `removeRoad` | `road` |
| `addOpening` | `wall`, `kind`, `shape` {`offset`, `width`, `height`, `sill`, `hingeAtEnd`, `swingFlipped`} |
| `setOpening` / `removeOpening` | `opening`, `shape` / `opening` |
| `placeObject` | `placeable`, `position`, `rotation`, `scale`, `elevation` |
| `setObjectTransform` / `removeObject` | `object`, `position`, `rotation`, `scale`, `elevation` / `object` |
| `addRoom` | `name`, `position` |
| `renameRoom` / `moveRoom` / `removeRoom` | `room`, `name` / `room`, `position` / `room` |
| `addTrack` | `name`, `route` (road ids) |
| `renameTrack` / `rerouteTrack` / `moveStartLine` / `removeTrack` | `track`, `name` / `track`, `route` / `track`, `position` / `track` |
| `setData` | `element`, `key`, `value` |

A list (`LayoutCommandJson.ToJson(commands)`, read with `FromJsonList`) is `{ "version": 1, "commands": [ … ] }`.
