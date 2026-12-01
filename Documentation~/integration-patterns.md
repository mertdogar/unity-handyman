# Integration patterns

Short recipes for wiring Handyman into a real game. Each one solves one task and assumes you've done [Getting started](getting-started.md).

- [Switch between your player and Build mode](#switch-between-your-player-and-build-mode)
- [Start from a prebuilt layout](#start-from-a-prebuilt-layout)
- [Autosave](#autosave)
- [Enforce a budget or a no-build zone](#enforce-a-budget-or-a-no-build-zone)
- [Store your own data on walls and objects](#store-your-own-data-on-walls-and-objects)
- [Give placed objects behaviour](#give-placed-objects-behaviour)
- [Sync edits between players](#sync-edits-between-players)
- [Rebake the NavMesh after edits](#rebake-the-navmesh-after-edits)
- [Use your own door and window models](#use-your-own-door-and-window-models)
- [Offer several wall styles](#offer-several-wall-styles)
- [Build from code](#build-from-code)
- [Use your own UI](#use-your-own-ui)
- [Rebind the controls](#rebind-the-controls)

---

## Switch between your player and Build mode

Build mode never touches your player or camera. Listen to `Entered` and `Exited` and switch them yourself:

```csharp
builder.Entered += () => { playerMovement.enabled = false; playerCamera.enabled = false; };
builder.Exited  += () => { playerMovement.enabled = true;  playerCamera.enabled = true; };
```

- **Tab** toggles by default. Call `builder.Enter()` and `builder.Exit()` from your own button or interaction instead.
- Untick **Start In Build Mode** to start the game walking.
- Assign your player to **Walker**. Build mode then opens its camera over the player, and **T** in Walk mode opens the nearest door within **Door Reach** (2.5 m).
- The optional `BuildCamera` is enabled on `Enter` and disabled on `Exit`. It can live on your gameplay camera, as long as your own camera script is off while building.

## Start from a prebuilt layout

Save a layout once (`view.Save()`), keep the JSON as a `TextAsset`, and load it on start:

```csharp
public TextAsset starterLayout;

void Start() => view.Load(starterLayout.text);
```

`Load` replaces the layout and starts a fresh undo history, so players can't undo past the starting house.

## Autosave

`Changed` fires after every edit, undo and redo. Save a moment after the last change rather than on every drag step:

```csharp
float saveAt = -1;

void OnEnable() => Subscribe();

void Subscribe() => view.History.Changed += () => saveAt = Time.time + 2f;

void Update()
{
    if (saveAt < 0 || Time.time < saveAt || view.History.IsPreviewing) return;
    saveAt = -1;
    File.WriteAllText(path, view.Save());
}
```

> `Load` creates a new `LayoutHistory`. Subscribe to `Changed`, `Executed` and `Rules` **after** loading, or again after every load. See [Best practices](best-practices.md#reattach-history-hooks-after-every-load).

## Enforce a budget or a no-build zone

A game rule sees each edit and the layout before and after it. It returns `null` to allow the edit or a reason to refuse it. Build mode shows the reason in its panel and keeps the layout unchanged.

```csharp
// Budget: what the finished layout costs must fit the player's money.
history.Rules.Add((command, before, after) =>
    after.Objects.Sum(o => PriceOf(o.PlaceableId)) > player.Money ? "You can't afford that" : null);

// No-build zone: nothing may be placed on the road.
var road = new Rect(-20, -6, 40, 3);
history.Rules.Add((command, before, after) =>
    command is PlaceObject or SetObjectTransform && after.Objects.Any(o => road.Contains(o.Position))
        ? "Keep the road clear" : null);

// Walls only inside the plot.
var plot = new Rect(0, 0, 20, 15);
history.Rules.Add((command, before, after) =>
    after.Nodes.All(n => plot.Contains(n.Position)) ? null : "Stay inside your plot");
```

Rules run on every preview too, so the hover preview disappears where the game would refuse. They never block undo or redo.

Charge money from the layout, not from individual edits: compute the price of `history.Committed` whenever you need the balance. Undo, redo and loading are then correct for free.

## Store your own data on walls and objects

Walls, openings and placed objects carry string data that's saved with the layout and changed through a command, so it undoes, replays and passes your rules:

```csharp
history.Execute(new SetData(objectId, "owner", playerId));
history.Execute(new SetData(wallId, "paint", "#7FA37A"));
string owner = history.Layout.GetObject(objectId).Data["owner"];
```

Changing data doesn't rebuild anything. To show it, read it after each sync. Swap shared materials, one per colour, rather than using property blocks: Build mode's selection highlight uses property blocks and clears them.

```csharp
public Material plaster;                              // the style's wall material
readonly Dictionary<string, Material> paints = new();

void Start() => view.Rebuilt += ShowPaint;

void ShowPaint()
{
    foreach (var wall in view.Layout.Walls)
    {
        var material = plaster;
        if (wall.Data.TryGetValue("paint", out var hex) && !paints.TryGetValue(hex, out material))
        {
            material = paints[hex] = new Material(plaster);
            ColorUtility.TryParseHtmlString(hex, out var colour);
            material.color = colour;
        }
        view.GetInstance(wall.Id).GetComponent<Renderer>().sharedMaterial = material;
    }
}
```

## Give placed objects behaviour

Placed objects keep their GameObject while they're moved, turned, scaled or raised, so components you add stay with them. Add them when the object is built:

```csharp
view.Spawned += element =>
{
    if (element.Kind != LayoutElementKind.PlacedObject) return;
    var placed = view.Layout.GetObject(element.Id);
    if (placed.PlaceableId == "floor-lamp") element.gameObject.AddComponent<LampSwitch>();
};
view.Despawning += element => lampStates.Remove(element.Id);
```

Keep long-lived state, such as whether a lamp is on, in a dictionary keyed by the object's id (or in its data), not only on the component. A removed-then-undone object comes back as a new GameObject with the same id. See [Best practices](best-practices.md#keep-ids-not-gameobjects).

## Animate placed objects

Give a placeable's prefab a legacy `Animation` component with its clips, a default **Animation** and **Wrap Mode** Loop. A model imported with glTFast (Animation: Legacy) or a legacy-rigged FBX already has one. Placed objects play the default clip; their `animation` data picks another:

```csharp
history.Execute(new SetData(objectId, LayoutView.AnimationKey, "Wave"));
string playing = view.GetAnimation(objectId);   // "Wave", or the default clip if it has no "Wave"
```

In Build mode, selecting an object with more than one clip shows an **Animation** dropdown in the panel. Picks are ordinary edits: they undo, replay and save with the layout, and your game rules see them as `SetData`. A custom UI lists the clips with `view.GetAnimations(objectId)` and picks one with `controller.SetSelectedAnimation(clip)`.

Scale a model on its prefab's root or on a child; either way the automatic collider is the placeable's **Size**.

## Sync edits between players

Edits are deterministic: the same commands, executed in the same order on the same layout, give the same layout, ids included. So you can send the commands themselves:

```csharp
// Every player: send each edit made here.
history.Executed += command =>
{
    if (!applyingRemote) network.Send(LayoutCommandJson.ToJson(command));
};

// Every player: apply edits from others.
void OnMessage(string json)
{
    applyingRemote = true;
    try { history.Execute(LayoutCommandJson.FromJson(json)); }
    catch (LayoutException) { RequestFullLayout(); }      // out of step: resync
    finally { applyingRemote = false; }
}
```

- **Start from the same layout.** Send `view.Save()` to players who join, and have them `Load` it.
- **Keep one order.** Relay commands through a host or server so everyone applies them in the same order. A server can run the same game rules and refuse a command before relaying it.
- **Undo and redo are local.** They don't raise `Executed`. After one, send the whole layout (`Save()`), or turn undo off in multiplayer.
- **Use the same catalog and package version** everywhere. A peer missing a placeable can't build it.

`LayoutCommandJson.ToJson(history.Applied)` gives the whole edit log since the start, for replays or crash recovery.

## Rebake the NavMesh after edits

Walls carry box colliders, and a closed door blocks until it's fully open. With the AI Navigation package, rebuild the surface after edits (not on every drag step):

```csharp
using Unity.AI.Navigation;

public NavMeshSurface surface;

void Start() => view.History.Changed += () => rebakeAt = Time.time + 0.5f;

void Update()
{
    if (rebakeAt < 0 || Time.time < rebakeAt || view.History.IsPreviewing) return;
    rebakeAt = -1;
    surface.BuildNavMesh();
}
```

For big levels, bake asynchronously with `surface.UpdateNavMesh(surface.navMeshData)`.

## Use your own door and window models

On a **Wall Style**, assign any of:

| Slot | Replaces | Moves? |
|---|---|---|
| **Window Prefab** | the generated glass and sill | no |
| **Door Prefab** | the door leaf | swings on the hinge |
| **Door Frame Prefab** | nothing; it's added to the doorway | no |

![A panelled door with a frame and cross-bar windows](images/opening-models.jpg)

Each model is stretched so its renderers' bounds fill the opening, so one model fits every size. Author them like this:

- **X** along the wall, **Y** up, **Z** through the wall.
- Hinge the door leaf on its **−X** side. Doors hinged at the other end get a mirrored copy, so handles stay on the free edge.
- Leave colliders off. Handyman adds its own, so doors still block until fully open and stay pickable.

The leaf keeps its own thickness unless it's thicker than the wall. If you swap a prefab at runtime, call `view.Rebuild()`.

## Offer several wall styles

Add extra styles to the view's **Styles** list, each with a unique **Id**. Walls without a style id use **Default Style**.

```csharp
history.Execute(new AddWall(from, to, 0.25f, 3f, styleId: "brick"));
history.Execute(new SetWall(wallId, wall.Thickness, wall.Height, "brick"));   // restyle an existing wall
```

Build mode draws new walls with the default style. Restyle the selected wall from your own button with `SetWall`. If a wall names a style the view doesn't know, the edit throws `LayoutException`.

## Build from code

Everything Build mode does is a command you can run yourself, for procedural houses, tutorials or level loading:

```csharp
var h = view.History;
var a = h.Execute(new AddWall(new Vector2(0, 0), new Vector2(8, 0), 0.2f, 2.7f)).WallId;
h.Execute(new AddWall(new Vector2(8, 0), new Vector2(8, 6), 0.2f, 2.7f));
h.Execute(new AddWall(new Vector2(8, 6), new Vector2(0, 6), 0.2f, 2.7f));
h.Execute(new AddWall(new Vector2(0, 6), new Vector2(0, 0), 0.2f, 2.7f));   // closes on the first corner
h.Execute(new AddOpening(a, OpeningKind.Door, new OpeningShape { Offset = 3.5f, Width = 0.9f, Height = 2.1f }));

// Snap a wall-hugging placeable flush to the nearest wall, like Build mode does:
var shelf = view.Catalog.Find("bookshelf");
var (pos, rot) = Placement.Place(h.Layout, shelf, new Vector2(4, 5.6f), 0, Vector3.one, grid: 0.25f, free: false);
h.Execute(new PlaceObject("bookshelf", pos, rot));
```

Ends that land on an existing node join it, and ends that land on a wall split it into a T junction. To build without filling the undo history, build on a separate `LayoutHistory`, then hand it over with `view.Use(history)`, or save and `Load` it.

## Use your own UI

There are four levels, each keeping the ones before it:

1. **Restyle.** Assign a USS to the panel's **Style Sheet**; it's added on top of Handyman's. Every element has an `hm-` class.
2. **Reword or translate.** Edit `BuildModePanel.Text` in the Inspector, or assign a translated `BuildModeText` and call `panel.Rebuild()`.
3. **Reuse pieces.** Add `CatalogGrid` and `MeasurementLabels` to your own UI Toolkit panel.
4. **Replace the panel.** Remove `BuildModePanel` and drive `BuildModeController` from uGUI or anything else.

![A restyled, translated panel docked on the right](images/custom-ui.jpg)

```css
/* A complete add-on style sheet: dock right, blue accent. */
.hm-panel { left: auto; right: 12px; }
.hm-button--active, .hm-button--active:hover { background-color: rgb(63, 110, 140); }
.hm-tile--active { border-color: rgb(63, 110, 140); }
.hm-measure { background-color: rgb(63, 110, 140); }
```

```csharp
panel.Text = new BuildModeText { title = "Usta", tools = new[] { "Seç", "Duvar", "Pencere", "Kapı", "Eşya" }, length = "{0:0.00} metre" };
panel.Rebuild();
```

When you replace the panel, tell the controller when the pointer is over your UI, or clicks will build through it:

```csharp
using Handyman;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MyBuildBar : MonoBehaviour
{
    public BuildModeController controller;
    public Button wallButton, undoButton;
    public Text info;
    readonly BuildModeText text = new();

    void Start()
    {
        controller.IsPointerOverUI = _ => EventSystem.current.IsPointerOverGameObject();
        controller.IsKeyboardTaken = () => EventSystem.current.currentSelectedGameObject is { } go && go.GetComponent<InputField>();
        wallButton.onClick.AddListener(() => controller.SetTool(BuildTool.Wall));
        undoButton.onClick.AddListener(controller.Undo);
        controller.StateChanged += Refresh;
        controller.View.Rebuilt += Refresh;
    }

    void Refresh()
    {
        undoButton.interactable = controller.View.History.CanUndo;
        info.text = string.IsNullOrEmpty(controller.Message) ? text.Selection(controller) : controller.Message;
    }
}
```

The [reference](reference.md#build-mode-ui) lists every class, text field and controller member a custom UI needs.

## Rebind the controls

Build mode reads actions by name. Make an `InputActionAsset` that has an action for every name in `BuildInput.Names` and assign it to the controller's **Actions**. A quick way to start is to save the defaults and edit them:

```csharp
var json = BuildInput.CreateDefaults().ToJson();   // paste into a .inputactions file
```

The default bindings are listed in the [reference](reference.md#build-mode-controls).
