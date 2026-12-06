# Getting started

In this tutorial you add Handyman to an empty scene. You'll make a wall style and a catalog, draw a room, furnish it, walk through its door and save it. It takes about 15 minutes.

You need Unity 6000.0 or later with Handyman installed (see [Install](../README.md#install)) and **Active Input Handling** set to **Input System Package (New)** or **Both**. Any render pipeline works.

> Want to see the finished thing first? Import the **Furnished House** sample from the Package Manager and press Play. For roads and driving, import **Race Track**.

## 1. Prepare a scene

1. Create a new scene with **File → New Scene → Basic (URP)** or **Basic (Built-in)**.
2. Add a floor: **GameObject → 3D Object → Plane**, and set its **Scale** to `(4, 1, 4)` so it's 40 m across.

Handyman never needs the floor; it's only there so you can see where you build.

## 2. Make a wall style

A wall style is the look and default size of walls.

1. In the Project window, choose **Create → Handyman → Wall Style**. Name it `Plaster`.
2. In the Inspector, leave **Id** as `default`. Assign materials to **Wall**, **Glass**, **Sill** and **Door** if you have them. Empty slots use your render pipeline's default material, which is fine for now.
3. Leave **Thickness** at `0.2` and **Height** at `2.7` (metres).

## 3. Make a catalog

A catalog lists what players can place. Each entry is a *placeable*: an id, a prefab and a footprint.

First make a prefab whose origin sits at its base, in the middle:

1. Create an empty GameObject named `Crate` at the origin.
2. Add a Cube as its child, at **Position** `(0, 0.5, 0)`, so the cube sits on the parent's origin rather than through it.
3. Drag `Crate` into the Project window to make a prefab, then delete it from the scene.

Then the catalog:

1. Choose **Create → Handyman → Catalog**. Name it `My Catalog`.
2. Add an entry to **Placeables** and fill it in:

| Field | Value | Why |
|---|---|---|
| Id | `crate` | What save files store. Never change it once players have saves. |
| Display Name | `Crate` | What the panel shows |
| Category | `Storage` | Groups tiles in the panel |
| Prefab | the `Crate` prefab | |
| Size | `(1, 1, 1)` | Footprint in metres; used for snapping and as a pick box if the prefab has no collider |
| Against Wall | off | When on, the item's back (−Z) snaps flush to the nearest wall |

## 4. Show a layout

1. Create an empty GameObject named `House` at the origin.
2. **Add Component → Layout View**.
3. Assign `Plaster` to **Default Style** and `My Catalog` to **Catalog**.

`LayoutView` turns a layout (walls, openings and placed objects) into GameObjects under `House`. Layout coordinates are metres on `House`'s floor plane, so moving or rotating `House` moves the whole building. There's nothing to see yet, because the layout is empty.

## 5. Add Build mode

1. Select **Main Camera** and **Add Component → Build Camera**. This is an optional orbit camera that Build mode drives.
2. Select `House` and **Add Component → Build Mode Controller**. Assign **Main Camera** to **View Camera** and to **Build Camera**.
3. On `House`, **Add Component → Build Mode Panel**. It adds the `UIDocument` it needs.
4. Press **Play**.

The panel appears on the left and the **Wall** tool is active.

## 6. Draw a room

![Drawing walls: each click adds a corner and the length floats beside the new wall](images/draw-walls.jpg)

1. Click on the floor to start a wall, then click at each corner. Walls snap to a 0.5 m grid and run straight along it. Hold **Shift** for any angle.
2. Close the room by clicking on your first corner. Ending on an existing wall connects to it and ends the chain. **Esc** or right-click also stops.
3. Press **3** (Window) and click a wall to cut a window. Press **4** (Door) and click another wall to add a door.
4. Press **1** (Select) and click a wall. Its lengths float above it; drag it, or use the arrow keys to move it. Blue spheres are *nodes*: drag one to reshape the room.
5. Press **Cmd/Ctrl+Z** to undo and **Cmd/Ctrl+Shift+Z** to redo.

The camera orbits with right-drag, zooms with the scroll wheel and pans with WASD or middle-drag. Every control is in the [reference](reference.md#build-mode-controls).

## 7. Furnish it

![The Object tool with the catalog open](images/catalog.jpg)

1. Press **5** (Object). The catalog opens in the panel.
2. Click **Crate**, move over the room and click to place it. **Z**/**X** turn the next one.
3. Press **1**, click the crate, and try **PgUp**/**PgDn** (raise), **+**/**−** (scale) and **Cmd/Ctrl+D** (duplicate).

## 8. Walk through it

Build mode never moves your player or camera itself. It tells you when it starts and stops, and you switch your own scripts. Add this component to `House`, and assign your player's movement script and its camera script:

```csharp
using Handyman;
using UnityEngine;

public class BuildModeSwitch : MonoBehaviour
{
    public BuildModeController builder;
    public MonoBehaviour playerMovement;   // your character controller script
    public MonoBehaviour playerCamera;     // your follow-camera script

    void Awake()
    {
        builder.Entered += () => SetPlaying(false);
        builder.Exited += () => SetPlaying(true);
    }

    void Start() => SetPlaying(!builder.Active);

    void SetPlaying(bool on)
    {
        playerMovement.enabled = on;
        playerCamera.enabled = on;
    }
}
```

Then assign your player's transform to **Walker** on the Build Mode Controller. Press Play and **Tab** to leave Build mode. Walk to your door and press **T** to open it. A door blocks passage until it's fully open.

No player yet? The sample's `SampleWalker` and `SampleFollowCamera` are small enough to copy.

## 9. Save and load

Layouts save to JSON. Where you keep it is up to your game. This component saves on **F5** and loads on **F9**:

```csharp
using System.IO;
using Handyman;
using UnityEngine;
using UnityEngine.InputSystem;

public class SaveHouse : MonoBehaviour
{
    public LayoutView view;
    string SavePath => Path.Combine(Application.persistentDataPath, "house.json");

    void Update()
    {
        var keys = Keyboard.current;
        if (keys == null) return;
        if (keys.f5Key.wasPressedThisFrame) File.WriteAllText(SavePath, view.Save());
        if (keys.f9Key.wasPressedThisFrame && File.Exists(SavePath))
        {
            try { view.Load(File.ReadAllText(SavePath)); }
            catch (LayoutException e) { Debug.LogWarning($"Couldn't load the house: {e.Message}"); }
        }
    }
}
```

Loading checks every reference and rule and throws `LayoutException` rather than guessing, so a broken or hand-edited file never half-loads.

## 10. Lay a road and drive on it

> The **Race Track** sample has all of this built: curved roads with junctions, a named track and a kart to get in. Import it from the Package Manager and press Play.

A road style is the look, width and grip of roads.

1. Choose **Create → Handyman → Road Style**. Name it `Tarmac` and set **Id** to `tarmac`. Assign **Surface**, **Markings** and **Kerbs** materials if you have them, and a physics material with **Dynamic Friction** `1` to **Physics Material** for grip.
2. On `House`, assign `Tarmac` to **Default Road Style**.
3. Press **Play** and click **Road** in the panel. Click on the floor point by point; the road curves smoothly through them, and Shift lays a straight one. Ending on another road's curve splits it into a T junction.

A vehicle is a placeable whose prefab carries a `Vehicle`:

1. Make a prefab with its origin on the floor: a **Rigidbody** (**Mass** `1200`, **Automatic Center Of Mass** off, **Center Of Mass** `(0, 0.35, 0)`), **Vehicle**, and **Player Driver** turned off. Give it a body with a collider.
2. Add an empty child at each wheel, about `0.6` m up, with **Vehicle Wheel**: **Steer** on the front two, **Drive** on all four, **Handbrake** on the rear two.
3. Add it to `My Catalog` with **Category** `Vehicles`, and place it on your road.

Getting in is your game's, like walking. Turn the vehicle's `PlayerDriver` on and your player off, and back again. Entering Build mode puts every vehicle back where it's parked, so get out then too:

```csharp
using Handyman;
using UnityEngine;
using UnityEngine.InputSystem;

public class GetInTheCar : MonoBehaviour
{
    public BuildModeController builder;
    public GameObject player;   // your character
    public float reach = 4;

    PlayerDriver driving;

    void Awake() => builder.Entered += GetOut;

    void Update()
    {
        var keys = Keyboard.current;
        if (keys == null || builder.Active || !keys.eKey.wasPressedThisFrame) return;
        if (driving) GetOut();
        else GetIn();
    }

    void GetIn()
    {
        foreach (var d in builder.View.GetComponentsInChildren<PlayerDriver>())
            if (Vector3.Distance(d.transform.position, player.transform.position) < reach) driving = d;
        if (!driving) return;
        driving.enabled = true;
        player.SetActive(false);
    }

    void GetOut()
    {
        if (!driving) return;
        driving.enabled = false;
        player.transform.position = driving.transform.position - driving.transform.right * 2.5f + Vector3.up;
        player.SetActive(true);
        driving = null;
    }
}
```

Point your camera at the vehicle while you drive; the Race Track sample's `SampleFollowCamera` swings round behind it. Press **Play**, **Tab** to walk to the car and **E** to get in. **W**/**S** drive and brake, **A**/**D** steer and **Space** is the handbrake. Press **Tab** again: the car is back where you placed it.

To race on it, click **Track** in the panel, click the roads of a loop in driving order and name it. The track shows its start line, and `layout.DistanceAlong(track, point)` tells your game how far round the lap a car is.

## What you built

A scene where players draw rooms, add windows and doors, furnish them from your catalog, undo anything, walk through the result and keep it between sessions.

Next:

- Set rules such as a budget or a no-build zone, then sync multiplayer or use your own models: **[Integration patterns](integration-patterns.md)**
- Avoid the mistakes that bite later: **[Best practices](best-practices.md)**
- Learn how the pieces fit: **[Concepts](concepts.md)**
