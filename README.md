# Handyman — Procedural Building

Draw connected walls, cut windows and doors, and place furniture, plants and other objects at runtime in Unity.

> Work in progress. Only the Core layer exists so far; see the roadmap below.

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
| `Handyman.Building` (planned) | Turns a layout into meshes, colliders and door panels. |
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

## Roadmap

1. Core and tests
2. Building: walls in a scene from a layout
3. Save and load (versioned JSON)
4. Editor UI: tools, input, panel, build camera
5. "Furnished house" sample

## Vocabulary

See [GLOSSARY.md](GLOSSARY.md). Design decisions live in [Documentation~/adr](Documentation~/adr).
