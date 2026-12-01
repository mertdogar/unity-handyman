# Best practices

The habits that keep a Handyman integration working after players have built a hundred houses, saved them and come back next month. Each section says what to do and why. The [concepts](concepts.md) page explains the machinery behind them.

## Change the layout only through commands

`Layout` is read-only on purpose: every change is a command on a `LayoutHistory`. That one rule is what makes undo, save files, game rules, previews and multiplayer sync work. An edit made any other way would skip all of them.

- **Do:** `history.Execute(new MoveWall(id, delta))`, even from your own tools and AI.
- **Don't:** move, delete or re-parent the GameObjects under the view's `Built` child to change the building. The next sync puts the layout back the way the layout says, and your change is lost.

The GameObjects are the layout's *picture*. Add your own components to them (see below), but treat their transforms and meshes as Handyman's.

## Keep ids, not GameObjects

Every wall, node, opening and placed object has an id such as `wall-12` or `object-40`. Those ids are what save files, commands, game data and multiplayer messages refer to. Use them as your keys.

GameObjects are less permanent:

- A placed object keeps its GameObject while it's moved, turned, scaled or raised, but is rebuilt if it's removed and the removal is undone.
- A wall is rebuilt whenever its shape, openings, style or a junction at its ends changes.
- `Rebuild()` and `Load()` rebuild everything. `Use(history)` keeps every wall and object whose id and shape are unchanged.
- **Undo can hand an id to something new.** If you place a sofa (`object-40`), undo, and place a lamp, the lamp is `object-40`.

So keep your state (a lamp's on/off switch, an inventory, a health bar) in a dictionary keyed by id, or in the object's [game data](integration-patterns.md#store-your-own-data-on-walls-and-objects). Attach components in `Spawned`, and look GameObjects up with `view.GetInstance(id)` when you need them, rather than caching them for the whole session.

## Reattach history hooks after every load

`view.Load(json)` and `view.Use(history)` replace the `LayoutHistory`. Anything attached to the old one doesn't carry over: `Rules`, `Changed`, `Executed`. Keep the hookup in one method and call it after every load:

```csharp
void Hook(LayoutHistory history)
{
    history.Rules.Add(BudgetRule);
    history.Executed += SendToPeers;
    history.Changed += ScheduleAutosave;
}

view.Load(json);
Hook(view.History);
```

Events on the view itself (`Spawned`, `Despawning`, `Rebuilt`, `DoorStateChanged`) and on the controller stay attached.

## Write game rules that only look

Rules run for every edit *and every preview*: while a player drags a wall, they run each time the preview changes. So a rule should:

- **Only read** the command and the two layouts, and return `null` or a reason. Never charge money, play sounds or change state in a rule. A refused or previewed edit never happens.
- **Be quick.** Avoid allocating per call or scanning anything bigger than the layout.
- **Work out totals from the layout**, not from a running counter. "What does `after` cost?" stays correct through undo, redo, load and multiplayer. "Add this item's price to a counter" doesn't.

To react to an edit that did happen, use `Executed` (new edits only) or `Changed` (edits, undo and redo).

## Keep catalog and style ids stable

Save files store placeable ids (`"sofa"`) and style ids (`"brick"`), never prefabs or materials. So:

- **Changing a prefab, thumbnail, size or display name is safe.** Existing saves pick it up.
- **Renaming or removing an id breaks the saves that use it.** `view.Load` refuses them with `LayoutException` ("Placeable … is not in the catalog") and keeps the current layout. If you must rename, migrate save files by replacing the old id in the JSON before loading.
- **Keep ids unique** within a catalog, and style ids unique among the view's styles.

## Load defensively, never repair

`LayoutJson.FromJson` and `view.Load` check every reference and rule and throw `LayoutException` instead of guessing. Catch it, tell the player, and keep the current layout or a backup:

```csharp
try { view.Load(json); }
catch (LayoutException e) { ShowError($"This save can't be opened: {e.Message}"); }
```

Save files carry a `version`. Handyman reads its own version and every older one, and refuses newer ones. A save from a newer game build won't half-load in an older one. Write saves somewhere you control (`Application.persistentDataPath`, your backend), and keep one backup before overwriting.

## Author prefabs for the catalog

- **Origin at floor level, in the middle of the footprint.** Handyman places the prefab's origin on the floor at the object's position, raised by its elevation.
- **Size** is the footprint (X width, Y height, Z depth) in metres. Build mode uses it to snap against walls, and as a pick box when the prefab has no collider.
- **Against-wall items face +Z**, with their back (−Z) going against the wall.
- **Colliders are optional.** With them, players pick the exact shape; without them, they pick the size box.
- **Thumbnails** are any `Texture2D`; 128×128 is plenty.
- Keep the prefab's own scale at 1 where you can. A placed object's scale multiplies it.

Door and window models have their own rules; see [the recipe](integration-patterns.md#use-your-own-door-and-window-models).

## Keep multiplayer simple

Edits replay deterministically, but only if every player:

1. starts from the same layout,
2. applies the same commands in the same order (relay through one host),
3. runs the same catalog, styles and package version.

Treat undo and redo as local. They don't raise `Executed`, so either send a full `Save()` after one or turn undo off while connected. When a peer's command throws, resync it with the full layout rather than trying to patch it.

## Mind the cost of edits

- **An edit rebuilds only what changed:** an edited wall and its neighbours at the junctions, a moved object's transform. Each sync still visits every wall and object once to compare, so cost grows with the size of the layout, not with the size of the edit.
- **`Rebuild()` rebuilds everything.** Call it after changing a style's materials or models, not every frame.
- **Previews run the whole pipeline** (apply, rules, sync) for every new preview. Keep rules and `Rebuilt` handlers light, and defer heavy work such as NavMesh baking or autosave until `IsPreviewing` is false.
- **Undo replays every edit from the start**, so its cost grows with the length of the session. For very long sessions, save and `Load` now and then to start a fresh history.

## Keep doors honest

A closing door blocks passage immediately, even if something is standing in the doorway. Check the doorway is clear before calling `CloseDoor`. Door state (open or closed) isn't part of the layout. It isn't saved, sent or undone, and every door starts closed after a load. If your game needs saved door states, store them in the door's game data and reapply them after loading.
