# Handyman — Procedural Building

Draw connected walls, cut windows and doors, and place furniture, plants and other objects at runtime in Unity.


## Install

Package Manager → **+** → **Install package from git URL…**

```
https://github.com/mertdogar/unity-handyman.git
```

Requires Unity 6000.0 or later and the Input System package (installed as a dependency).

## Try the sample

Package Manager → Handyman → **Samples** → **Furnished House** → Import, then open `Furnished House.unity` and press Play. It's a three-room house with 26 furniture and plant placeables, a walking character, and save/load (F5/F9). It needs the Universal Render Pipeline.

## Layers

| Assembly | What it holds |
|---|---|
| `Handyman.Core` | The layout model, junction geometry, edit commands, undo and redo. No rendering, input or UI. |
| `Handyman.Building` | Turns a layout into wall meshes, colliders, door panels and placed objects, and runs doors. |
| `Handyman.BuildMode` | Build mode: Select, Wall, Window, Door and Object tools, Input System actions, a UI Toolkit panel and an optional build camera. |

## Using Core

Every change goes through a command on a `LayoutHistory`, which gives you undo and redo:

```csharp
using Handyman;

var history = new LayoutHistory();
var wall = history.Execute(new AddWall(new Vector2(0, 0), new Vector2(6, 0), thickness: 0.2f, height: 2.7f));
var door = history.Execute(new AddOpening(wall.WallId, OpeningKind.Door, new OpeningShape { Offset = 2.5f, Width = 0.9f, Height = 2.1f }));
history.Undo();
```

An edit that breaks a rule (an opening that doesn't fit, a split through a door) throws `LayoutException` and leaves the layout unchanged.

Add your game's own rules to `history.Rules`. Each sees the command and the layout before and after it, and returns `null` to allow the edit or a reason to refuse it. A refused edit throws `LayoutException` with that reason, which Build mode shows in its panel. Rules apply to `Execute` and `Preview`, never to `Undo` or `Redo`:

```csharp
history.Rules.Add((command, before, after) =>
    after.Objects.Count > 40 ? "This house is full" : null);
history.Rules.Add((command, before, after) =>
    command is PlaceObject p && p.PlaceableId == "piano" && !playerOwnsPiano ? "Buy a piano first" : null);
```

## Showing a layout in the scene

1. Create a **Wall Style** (Assets → Create → Handyman → Wall Style) and assign wall, glass, sill and door materials. Any render pipeline works; empty slots use the pipeline's default material. To use your own models, also assign a **Window Prefab** (replaces the glass and sill), a **Door Prefab** (the leaf that swings) and a **Door Frame Prefab** (stays in the doorway). Each is stretched so its renderers' bounds fill the opening, whatever its size. Author them with X along the wall, Y up and Z through it, hinge the door leaf on its -X side (it's mirrored for doors hinged at the other end), and leave colliders off.
2. Create a **Catalog** (Assets → Create → Handyman → Catalog) and add your placeables: id, prefab, footprint size, and whether it sits against walls.
3. Add a `LayoutView` to an empty GameObject and assign both. Layout coordinates are that GameObject's local floor plane.

```csharp
var view = GetComponent<LayoutView>();
var wall = view.History.Execute(new AddWall(Vector2.zero, new Vector2(6, 0), 0.2f, 2.7f)).WallId;
var door = view.History.Execute(new AddOpening(wall, OpeningKind.Door, new OpeningShape { Offset = 2.5f, Width = 0.9f, Height = 2.1f })).OpeningId;
view.OpenDoor(door);   // also CloseDoor, ToggleDoor, GetDoorState, DoorStateChanged
```

Every edit syncs the view, rebuilding only what changed. A wall is rebuilt when it, its openings or a junction at its ends change. A placed object keeps its GameObject when it is moved, turned, scaled or raised, so components you add to it and their state survive edits:

```csharp
view.Spawned += el => { if (el.Kind == LayoutElementKind.PlacedObject) el.gameObject.AddComponent<Flicker>(); };
view.Despawning += el => Debug.Log($"{el.Id} is going away");
var lamp = view.GetInstance(objectId);   // the GameObject showing a wall, opening or placed object
```

Undo can reuse an id, so key your own state by id and listen to `Spawned` rather than caching GameObjects forever. `Rebuild()` rebuilds everything, e.g. after editing a style's materials.

A closed door blocks passage until it is fully open and blocks again as soon as it starts closing; check the doorway is clear before closing it. Windows always block. Built GameObjects carry a `LayoutElement` (kind and id) so raycasts can tell what was hit.

## Saving and loading

```csharp
string json = view.Save();      // or LayoutJson.ToJson(history.Layout)
view.Load(json);                // replaces the layout and starts a fresh undo history
```

Where the JSON is stored (a file, PlayerPrefs, a server) is up to your game. Files carry `"version": 3`; version 2 files load without game data, and version 1 files also give placed objects elevation 0 and their single scale on all three axes. Loading checks every reference and rule and throws `LayoutException` rather than repairing a broken file, and newly created ids never collide with loaded ones. Positions are metres on the floor plane: `x`, and `y` for the scene's Z axis. A placed object also has an `elevation` above that floor, a yaw `rotation` in degrees, and a per-axis `scale` multiplying the prefab's own scale:

```json
{ "id": "object-12", "placeable": "monitor", "x": 4.0, "y": 3.5, "elevation": 0.92, "rotation": 90.0,
  "scale": { "x": 1.0, "y": 1.0, "z": 1.0 }, "data": [{ "key": "owner", "value": "ada" }] }
```

### Game data

Walls, openings and placed objects carry the game's own string values, such as an owner, a price or a paint colour. They're saved with the layout and change through a command, so they undo, replay and pass game rules like any other edit. Handyman never reads them:

```csharp
history.Execute(new SetData(objectId, "owner", playerId));
history.Execute(new SetData(wallId, "paint", "sage"));
history.Execute(new SetData(objectId, "owner", null));     // null or "" removes the key
string owner = history.Layout.GetObject(objectId).Data["owner"];
```

Splitting a wall copies its data to both halves. Changing data doesn't rebuild anything; read it in `Rebuilt` or `Spawned` to show it.

## Sending and replaying edits

Commands are deterministic: the same commands executed in the same order on the same layout give the same layout, ids included. `Executed` reports each new edit (not previews, undo or redo), and `LayoutCommandJson` turns commands into versioned JSON and back. Together they let you send edits to other players, have a server check them against its own game rules, or keep a log:

```csharp
history.Executed += command => network.Send(LayoutCommandJson.ToJson(command));
// on every other peer, starting from the same layout:
history.Execute(LayoutCommandJson.FromJson(message));

string log = LayoutCommandJson.ToJson(history.Applied);              // everything since the start
foreach (var c in LayoutCommandJson.FromJsonList(log)) other.Execute(c);
```

Undo and redo are local: they don't raise `Executed`. To share one, send the full layout with `Save()`. A command is about 450 characters of JSON, since every field is written.

## Build mode

Add to the GameObject that has the `LayoutView`:

1. `BuildModeController`: assign the camera, and optionally a `BuildCamera` (add it to that camera) and the player's transform as **Walker**.
2. `BuildModePanel` (adds a `UIDocument`): the side panel with tools, undo/redo and the catalog grid.

Tab switches between Build mode and Walk mode. The package never touches your player or camera; switch them yourself:

```csharp
controller.Entered += () => { playerMovement.enabled = false; followCamera.enabled = false; };
controller.Exited  += () => { playerMovement.enabled = true;  followCamera.enabled = true; };
```

Default controls (rebind by assigning your own InputActionAsset with the action names in `BuildInput.Names`):

| | |
|---|---|
| Tools | 1 Select · 2 Wall · 3 Window · 4 Door · 5 Object |
| Wall | click to start, click each corner; Shift for any angle; ending on a wall connects and ends the chain; Esc or right-click stops |
| Select | click wall / opening / object / node; drag to move; drop a node on another node or a wall to connect |
| Edit selection | arrows move (Shift finer) · PgUp/PgDn raise or lower an object · +/- height or scale · [ ] thickness or width · Z/X rotate · T open/close door · H hinge side · J swing · Cmd/Ctrl+D duplicate · Delete |
| Undo | Cmd/Ctrl+Z, add Shift to redo |
| Camera | right-drag or Alt+drag orbit · scroll zoom · Shift+scroll, WASD or middle-drag pan · Q/E rotate · R/F zoom |

Dragging and hovering show a live preview (`LayoutHistory.Preview`) and record one undo step on release. A fading grid marks the snap spacing on the floor, and wall lengths float beside the wall being drawn and the selected wall or node (`BuildModeController.Measurements`, with the angle while Shift is held). The panel scales with screen size. Restyle the panel with your own style sheet; its classes start with `hm-`.

## Roadmap

1. ~~Core and tests~~ ✓
2. ~~Building: walls in a scene from a layout~~ ✓
3. ~~Save and load (versioned JSON)~~ ✓
4. ~~Build mode: tools, input, panel, build camera~~ ✓
5. ~~"Furnished House" sample~~ ✓

## Vocabulary

See [GLOSSARY.md](GLOSSARY.md). Design decisions live in [Documentation~/adr](Documentation~/adr).
