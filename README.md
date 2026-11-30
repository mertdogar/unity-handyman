# Handyman — Procedural Building

**Let players build houses inside your Unity game.** Draw connected walls, cut windows and doors, furnish rooms from your own catalog, then walk through the result. Edits undo, save to JSON, replay across the network and pass through your game's own rules.

![Build mode in the Furnished House sample: a selected wall with its length labels and the side panel](Documentation~/images/hero.jpg)

![Unity 6000.0+](https://img.shields.io/badge/Unity-6000.0%2B-black?logo=unity) ![Any render pipeline](https://img.shields.io/badge/render%20pipeline-any-blue) ![MIT](https://img.shields.io/badge/license-MIT-green)

## Features

| | |
|---|---|
| ![Drawing three walls that join the house](Documentation~/images/draw-walls.gif) | **Walls that connect themselves.** Click corner to corner; walls snap to a grid, join at L and T junctions and close cleanly at every corner. Live lengths float beside what you draw. |
| ![Placing a bookshelf, rug, armchair, plant and lamp from the catalog](Documentation~/images/place-furniture.gif) | **Furnish from your catalog.** Your prefabs, with thumbnails and categories. Wall-hugging items snap flush to the nearest wall. Move, turn, scale and raise anything. |
| ![A walker in front of an open door](Documentation~/images/walk.jpg) | **Doors you walk through.** Doors swing open and block passage until fully open. Walk mode hands control back to your own player. |
| ![A game rule refusing a third tree with its reason in the panel](Documentation~/images/game-rule.jpg) | **Your game's rules.** Budgets, no-build zones, ownership: refuse any edit with a reason the player sees. Store your own data (owner, price, paint) on walls and objects. |
| ![A custom panel docked on the right with Turkish labels](Documentation~/images/custom-ui.jpg) | **Your UI, your words.** Restyle with one USS file, translate every label, reuse the catalog grid and length labels, or drive it from your own UI. |
| ![A panelled door and framed windows from custom prefabs](Documentation~/images/opening-models.jpg) | **Your art.** Wall styles take your materials and your own window, door and door-frame models, stretched to fit every opening. |

Also: undo and redo for every edit, versioned JSON save files, deterministic edits you can send to other players, stable GameObjects that keep your components across edits, and no render-pipeline lock-in.

## Install

In **Window → Package Manager**, choose **+ → Install package from git URL…** and enter:

```
https://github.com/mertdogar/unity-handyman.git
```

Handyman needs **Unity 6000.0 or later** and the **Input System** package, which installs with it. Set **Project Settings → Player → Active Input Handling** to **Input System Package (New)** or **Both**.

## Quick start

1. In the Package Manager, select **Handyman — Procedural Building → Samples → Furnished House → Import**.
2. Open `Assets/Samples/Handyman — Procedural Building/<version>/Furnished House/Furnished House.unity`. The sample uses URP; the package itself works with any pipeline.
3. Press **Play**. Press **Tab** to switch between walking and Build mode, **1–5** to pick a tool, and **F5**/**F9** to save and load.

To add Handyman to your own scene, follow **[Getting started](Documentation~/getting-started.md)**. It takes about 15 minutes.

## Documentation

| | Read it when you want to… |
|---|---|
| [Getting started](Documentation~/getting-started.md) | build your first house in an empty scene, step by step |
| [Integration patterns](Documentation~/integration-patterns.md) | solve a specific task: hand over your player, add a budget, sync multiplayer, autosave, use your own UI or models |
| [Best practices](Documentation~/best-practices.md) | avoid the mistakes that bite later: ids, save files, catalog changes, performance |
| [Concepts](Documentation~/concepts.md) | understand how layouts, commands, history and the view fit together |
| [Reference](Documentation~/reference.md) | look up a command, event, control, JSON field or style class |
| [Glossary](GLOSSARY.md) | check what a term means here: node, junction, placeable, game rule… |
| [Changelog](CHANGELOG.md) | see what changed |

## At a glance

```csharp
using Handyman;

var view = GetComponent<LayoutView>();                 // shows a layout in the scene
var history = view.History;                            // every edit goes through here

var wall = history.Execute(new AddWall(new Vector2(0, 0), new Vector2(6, 0), 0.2f, 2.7f)).WallId;
history.Execute(new AddOpening(wall, OpeningKind.Door, new OpeningShape { Offset = 2.5f, Width = 0.9f, Height = 2.1f }));
history.Execute(new PlaceObject("sofa", new Vector2(3, 2), rotation: 180));
history.Undo();

history.Rules.Add((command, before, after) => after.Objects.Count > 40 ? "This house is full" : null);
string json = view.Save();
```

## License

[MIT](LICENSE). The Furnished House sample's furniture models are by the package author and ship under the same license.
