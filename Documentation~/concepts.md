# Concepts

How Handyman is put together, and why. Read this when you want to understand what happens behind a click, or before extending the package. For steps, see [Getting started](getting-started.md); for exact names, see the [Reference](reference.md).

## Three layers

Handyman is three assemblies. Each one depends only on the ones below it, so you can use as much or as little as you need.

```mermaid
flowchart TB
    subgraph BuildMode["Handyman.BuildMode — the editor players use"]
        BMC["BuildModeController<br/>tools, selection, previews"]
        Panel["BuildModePanel<br/>CatalogGrid, MeasurementLabels"]
        Cam["BuildCamera"]
        Input["BuildInput<br/>(Input System actions)"]
    end
    subgraph Building["Handyman.Building — the layout in the scene"]
        View["LayoutView<br/>meshes, colliders, doors, placed prefabs"]
        Assets["WallStyle, RoadStyle, Catalog"]
    end
    subgraph Core["Handyman.Core — the model (no Unity scene objects)"]
        History["LayoutHistory<br/>commands, undo, rules"]
        Layout["Layout<br/>nodes, walls, openings, roads, placed objects"]
        Json["LayoutJson, LayoutCommandJson"]
    end
    BuildMode --> Building --> Core
```

| Use | When you want |
|---|---|
| **Core** alone | a building model on a server, in tests or in a non-visual tool |
| **Core + Building** | to show layouts in a scene and edit them from your own code or tools |
| **all three** | players to build, with the ready-made tools, panel and camera |

A fourth assembly, **Handyman.Vehicles**, stands apart: it uses none of the others (see [Vehicles](#vehicles)).

## The layout

A **layout** is everything one player has built in one place, and it's what gets saved.

```mermaid
flowchart LR
    N1((node)) --- W1[wall] --- N2((node)) --- W2[wall] --- N3((node))
    W1 -.owns.-> O1[window]
    W2 -.owns.-> O2[door]
    P[placed object] -.refers to.-> C[(placeable in catalog)]
```

- A **node** is a point on the floor. A **wall** is a straight segment between two nodes, with its own thickness, height and optional style. Walls that share a node are connected.
- A **road** is a flat strip between two nodes, with its own width and optional road style. A node joins walls or roads, never both ([ADR 0002](adr/0002-roads-have-their-own-nodes.md)), so a road can't end on a wall's node and a wall can't end on a road's node. Roads don't split walls, and they never change what the walls enclose.
- Each end of a road has a **handle**: the direction and reach with which the road leaves its node. The road is a cubic Bézier curve through its two nodes and handles; a road with no handles is straight. Handles belong to road ends, not nodes, so at a T junction a road can run straight through while a branch meets it at an angle. Where exactly two roads meet, setting one handle mirrors the other so the road runs smoothly through, unless the node's handles are **broken** (`Node.HandlesBroken`). A road can't bend tighter than half its width, or its mesh would fold over itself.
- An **opening** (a window or a door) is a hole owned by one wall. It's described by its offset along the wall, width, height and, for windows, sill height. Removing the wall removes its openings.
- A **placed object** is one instance of a catalog **placeable**, with a floor position, elevation, yaw rotation and per-axis scale.
- Walls, openings and placed objects can carry [game data](integration-patterns.md#store-your-own-data-on-walls-and-objects): your own string values.

Positions are metres on the `LayoutView`'s local floor plane: layout `x` is the view's X axis, and layout `y` is its Z axis. Move or rotate the view's GameObject to place the whole building.

### Junctions

Where walls meet, Handyman decides the geometry so corners close cleanly:

- **An end that lands on an existing node joins it.** Two walls meeting at an angle make an L corner.
- **An end that lands in the middle of a wall splits that wall** at a new node, making a T junction. Each of the split wall's openings stays with the half it's on, and its game data is copied to both halves.
- **At a corner, each wall end extends** by half the thickness of the wall it meets, so the outside corner is filled without overlapping meshes.

Roads join the same way, with their own nodes:

- **A road end that lands on a road's node joins it.**
- **A road end that lands on a road's curve splits that road** at a new node. Both halves keep the road's exact curve (their handles come from splitting the Bézier there), its width and its style.
- **Roads can't cross without a node.** A road whose centre line crosses another's away from a shared node is refused, whichever command would cause it, and so is a file that has one. To build an X, draw to the other road, which splits it, and carry on from that node.
- **Where roads meet at an angle, a junction surface fills the gap.** At a T, an X or any node of three or more roads, and at a two-road corner that doesn't run straight through, each road stops short of the node and one flat surface, with its own collider, fills the space between their cut ends. Its sides run along each road's edges to the corner where neighbouring roads' edges meet, so the roads and the junction tile the surface with no gap or overlap. The centre line and edge strips stop at the junction. Two roads whose handles are in line run straight into each other and need none.

Walls can run at any angle. Build mode keeps new walls on the grid and straight along it unless you hold Shift.

### Tracks

A **track** is a closed loop of roads a builder has named, with a direction of travel and a **start line**. Its identity is its name and its **route**: the roads in driving order ([ADR 0003](adr/0003-tracks-store-their-route.md)). A room can find its space from a point, but a track can't find its loop from its roads: at an X junction more than one loop runs through the same roads, so the builder picks the route and the track stores it.

- **The route must close a loop when the track is made or re-routed.** Each road meets the next at a node, the last meets the first, and no road is used twice. The direction of travel follows the route's order, whichever way each road was drawn.
- **The start line is a distance along the route**, from where its first road is driven from. Moving it puts it where the route passes nearest a point on one of its roads.
- **Splitting a road in the route puts both halves in its place**, in driving order, whether a new road ends on it or a node is dropped on it. The track stays whole and its start line stays where it was, even when the first road is split.
- **Removing a road in the route leaves the track open, not removed**, like a room whose walls stop enclosing it. Its route keeps the removed road's id. Open is worked out from the roads, not stored: `layout.Loop(track)` is null while the track is open. Undo, re-routing it, or a road edit that makes the loop again closes it.

Handyman answers a track's geometry and nothing more: `layout.LapLength(track)`, `layout.DistanceAlong(track, point)` (how far past the start line, in the direction of travel, the nearest point on the track is, wrapping at the lap length) and `layout.PointAlong(track, distance)`. Laps, timing and checkpoints are the game's: count a lap when a vehicle's distance along drops from near the lap length to near zero.

## Edits are commands

The layout can't be changed directly. Every change is a **command** (`AddWall`, `MoveNode`, `PlaceObject`, `SetData`…) executed on a `LayoutHistory`. This is the package's central decision ([ADR 0001](adr/0001-layout-edits-are-commands.md)), and nearly every feature depends on it:

```mermaid
sequenceDiagram
    participant P as Player / your code
    participant H as LayoutHistory
    participant R as Rules
    participant V as LayoutView
    P->>H: Execute(new PlaceObject("sofa", …))
    H->>H: apply to the layout
    H->>H: check layout rules (fits? connected? valid?)
    H->>R: check game rules (command, before, after)
    alt refused
        R-->>H: "You can't afford that"
        H-->>P: throw LayoutException, layout unchanged
    else allowed
        H->>H: record the command (undo point)
        H->>V: Changed
        V->>V: sync: rebuild changed walls, move objects
        V-->>P: Spawned / Despawning, then Rebuilt
        H-->>P: Executed(command)
    end
```

That one path gives you:

- **Undo and redo.** The history keeps the list of commands. Undo replays all but the last one from the starting layout, so there's no hand-written "reverse" for each kind of edit to get wrong.
- **All-or-nothing edits.** A command that breaks a rule throws `LayoutException` and the layout stays as it was.
- **Game rules.** Your rules see every edit before it's recorded.
- **Saves and sync.** Commands are deterministic: the same commands in the same order on the same layout give the same layout, ids included. That's why they can be sent to other players or logged with `LayoutCommandJson`.

### Previews

While a player drags or hovers, Build mode shows the result without recording it. `LayoutHistory.Preview(command)` applies a command to a copy of the committed layout and shows that. The next preview replaces it, and `Execute`, `Undo`, `Redo` or `CancelPreview` ends it. A drag therefore records exactly one undo step, on release. `history.Layout` is what's showing; `history.Committed` is the layout without the preview.

### Ids

Commands create ids from a counter in the layout (`wall-3`, `door-4`, `object-12`). Because undo replays commands from the start, the counter rewinds too, and the next new element can reuse an id an undone one had. Loading a file sets the counter past every id in it, so new ids never collide with loaded ones.

## The view keeps the scene in sync

`LayoutView` listens to its history and makes the scene match the layout after every change:

- **Walls** become one mesh each, with a box collider per solid piece (the parts around the openings). A wall is rebuilt only when its ends, size, style, openings or a junction at either end changes.
- **Windows** are glass and a sill (or your window model), with a collider that always blocks.
- **Doors** are a leaf on a hinge (or your models). Each door has a trigger collider for picking and a blocking collider that turns off only once the door is fully open.
- **Roads** become one flat mesh each that follows the curve (surface, dashed centre line and an edge strip each side, all within the road's width), with a mesh collider on the surface. A road is rebuilt only when its ends, handles, width, style or the junction at either end change. Where roads meet at an angle, a **junction** GameObject (its `LayoutElement` is a `Junction` with its node's id) carries the flat surface and collider that joins them (see [Junctions](#junctions)).
- **Tracks** show their start line across the road and an arrow just past it in the direction of travel, painted with the road's markings material and without a collider. The `LayoutElement` is a `Track` with the track's id; an open track shows nothing.
- **Placed objects** are your prefabs. Moving, turning, scaling or raising one only updates its transform, so components and state on it survive. An edit moves only the objects whose placement it changed, so something your game or physics moved stays where it is until its own placement changes or `ResetObjects()` puts every object back where the layout has it, with its rigidbodies stopped.

Every built GameObject has a `LayoutElement` with its kind and id, so a raycast can tell what it hit. `Spawned` and `Despawning` report elements as they're built and destroyed, and `Rebuilt` fires once the scene matches.

Door state (open, closed, swinging) belongs to the view, not the layout. It isn't saved or undone, and it survives unrelated edits. So does where a vehicle has been driven (see [Vehicles in a layout](#vehicles-in-a-layout)).

## Build mode and Walk mode

**Build mode** is when the player edits the layout. **Walk mode** is when they move through it as a character. `BuildModeController` switches between them (Tab by default) and raises `Entered` and `Exited`. It never touches your player or camera, so you decide what changes. Entering Build mode calls `view.ResetObjects()`, so every vehicle, and anything else physics moved, is back where it's placed.

In Build mode the controller reads input through Input System actions and turns it into commands:

| Tool | Click does | Command |
|---|---|---|
| Select | picks a wall, opening, node, road or object; drag moves it; a selected road node shows its roads' handles to drag | `MoveWall`, `MoveNode`, `SetOpening`, `SetObjectTransform`, `SetRoadHandle` |
| Wall | adds a corner | `AddWall` |
| Road | adds a point the road curves smoothly through (Shift: a straight road); ending on a road's node or curve joins it (splitting the road) and ends the chain | `AddRoad` |
| Track | picks roads in driving order; once they close a loop the panel names the track. With a track selected, a click on its roads moves its start line | `AddTrack`, `RenameTrack`, `MoveStartLine` |
| Window / Door | cuts an opening where you point | `AddOpening` |
| Object | places the chosen placeable | `PlaceObject` |

Keys edit the selection with the same commands (`SetWall`, `SetOpening`, `SetObjectTransform`, `RemoveWall`, `RemoveRoad`…). Since Build mode is only a command producer, your own tools, AI or network code can do anything it does.

## Vehicles

A **vehicle** drives on any collider, with or without a layout ([ADR 0004](adr/0004-vehicles-are-independent-of-layouts.md)). `Handyman.Vehicles` uses no other Handyman assembly, so a racing game can use it alone.

```mermaid
flowchart LR
    D["Driver<br/>PlayerDriver, AI, network"] -- DriverInput --> V["Vehicle<br/>Rigidbody"]
    V --> W1["VehicleWheel"] & W2["VehicleWheel"] & W3["…"]
    W1 -- raycast --> S[("collider under it<br/>physics material")]
```

- **Wheels come from the prefab.** Each `VehicleWheel` child is one wheel, wherever it sits, so a vehicle can have three wheels or six. Each says whether it steers, is driven and locks under the handbrake.
- **Suspension is a raycast per wheel**, not Unity's `WheelCollider`. A spring and damper push the body up at the contact point; their stiffness is set as a bounce frequency so the same values suit a kart and a truck.
- **Weight transfer comes from the springs.** A wheel's grip is proportional to the load on its spring, and braking, accelerating and cornering shift that load: braking loads the front wheels and gives them more grip.
- **Grip is the vehicle's own model.** Each wheel's peak grip is its load × **Tyre Grip** × the friction of the surface under it. Sideways grip follows the **Side Grip** curve by slip angle: it builds as the tyre starts to slip and falls off once it slides. Drive, brakes and sideways grip share that peak, so a wheel spinning or locked grips less sideways.
- **Grip is read per wheel from the physics material under it** (its dynamic friction; 0.6 without one). Give tarmac, grass and ice different `PhysicsMaterial`s and a vehicle with two wheels on the grass feels it.
- **Assists are tunable**: steering narrows with speed (**Steer At Top Speed**), and **Stability** damps spin while the vehicle slides sideways. Set Steer At Top Speed to 1 and Stability to 0 for raw handling.

A **driver** is whoever sets `vehicle.Input`: throttle, brake, steer and handbrake. `PlayerDriver` fills it from Input System actions; AI or network code sets it the same way. Keep the body's centre of mass low (the Rigidbody's **Center of Mass**) so it corners without rolling over. Vehicles are single-player for now.

### Vehicles in a layout

A **vehicle** in a layout is a placeable whose prefab carries the `Vehicle`. Its placed object is where it is **parked**: it's placed, moved and removed in Build mode like any placeable, and that's what is saved and undone. Author the prefab with its origin on the floor and its wheels at their resting height, like any placeable.

Driving is view state, like a door's swing. It moves the vehicle's GameObject, never its placed object, so it isn't saved or undone, and edits to other things leave a driven vehicle where it is. Entering Build mode puts every vehicle back where it's parked and stops it: `ResetObjects()` resets every placed object's transform and Rigidbody, so neither Building nor Build mode needs to know about `Vehicle`. Turn your driver off in `Entered` too (disabling `PlayerDriver` clears its input), or it drives the vehicle off again.

Each **road style** sets the grip on its roads through its **Physics Material**, assigned to every road collider. Give your ground a different material and a vehicle feels the road under each wheel.

## Words used here

These terms have exact meanings in Handyman (for example, a *placeable* is a catalog entry and a *placed object* is one in a layout). The [glossary](../GLOSSARY.md) defines them all.
