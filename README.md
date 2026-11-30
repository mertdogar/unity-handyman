# Handyman — Procedural Building

Draw connected walls, cut windows and doors, and place furniture, plants and other objects at runtime in Unity.

> Work in progress: Core, Building and save/load exist; the editor UI and the sample are next.

## Install

Package Manager → **+** → **Install package from git URL…**

```
https://github.com/mertdogar/unity-handyman.git
```

Requires Unity 6000.0 or later.

## Layers

| Assembly | What it holds |
|---|---|
| `Handyman.Core` | The layout model, junction geometry, edit commands, undo and redo. No rendering, input or UI. |
| `Handyman.Building` | Turns a layout into wall meshes, colliders, door panels and placed objects, and runs doors. |
| `Handyman.EditorUI` (planned) | Build-mode tools, input, panel and build camera. |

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

## Showing a layout in the scene

1. Create a **Wall Style** (Assets → Create → Handyman → Wall Style) and assign wall, glass, sill and door materials. Any render pipeline works; empty slots use the pipeline's default material.
2. Create a **Catalog** (Assets → Create → Handyman → Catalog) and add your placeables: id, prefab, footprint size, and whether it sits against walls.
3. Add a `LayoutView` to an empty GameObject and assign both. Layout coordinates are that GameObject's local floor plane.

```csharp
var view = GetComponent<LayoutView>();
var wall = view.History.Execute(new AddWall(Vector2.zero, new Vector2(6, 0), 0.2f, 2.7f)).WallId;
var door = view.History.Execute(new AddOpening(wall, OpeningKind.Door, new OpeningShape { Offset = 2.5f, Width = 0.9f, Height = 2.1f })).OpeningId;
view.OpenDoor(door);   // also CloseDoor, ToggleDoor, GetDoorState, DoorStateChanged
```

Every edit rebuilds the view. A closed door blocks passage until it is fully open and blocks again as soon as it starts closing; check the doorway is clear before closing it. Windows always block. Built GameObjects carry a `LayoutElement` (kind and id) so raycasts can tell what was hit.

## Saving and loading

```csharp
string json = view.Save();      // or LayoutJson.ToJson(history.Layout)
view.Load(json);                // replaces the layout and starts a fresh undo history
```

Where the JSON is stored (a file, PlayerPrefs, a server) is up to your game. Files carry `"version": 1`. Loading checks every reference and rule and throws `LayoutException` rather than repairing a broken file, and newly created ids never collide with loaded ones. Positions are metres on the floor plane: `x`, and `y` for the scene's Z axis.

## Roadmap

1. ~~Core and tests~~ ✓
2. ~~Building: walls in a scene from a layout~~ ✓
3. ~~Save and load (versioned JSON)~~ ✓
4. Editor UI: tools, input, panel, build camera
5. "Furnished house" sample

## Vocabulary

See [GLOSSARY.md](GLOSSARY.md). Design decisions live in [Documentation~/adr](Documentation~/adr).
