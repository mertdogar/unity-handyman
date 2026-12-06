# Handyman

Building interiors and their surroundings at runtime: walls joined into structures, openings cut into them, and catalog items placed around them.

## Structure

**Layout**:
Everything one player has built in one place: its walls, openings and placed objects. The unit that is saved and loaded.
_Avoid_: Map, level, floorplan, graph

**Wall**:
A straight segment between two nodes with its own thickness and height.
_Avoid_: Segment, edge

**Wall style**:
A named look and default size shared by walls: surface, glass and door appearance, thickness and height. Editing a style changes every wall that uses it.
_Avoid_: Preset, material, theme

**Node**:
A point on the floor where one or more walls end, or one or more roads end, never both. Walls or roads sharing a node are connected.
_Avoid_: Anchor, endpoint, vertex, corner

**Junction**:
A node shared by walls that are not collinear: an L corner when two meet, a T junction when one meets the middle of a run. For roads, a node where three or more roads meet, or two meet without running smoothly through; the junction is also the drivable surface built there.
_Avoid_: Joint, intersection, crossing

**Opening**:
A hole cut through a wall, owned by that wall and removed with it. Either a window or a door.
_Avoid_: Hole, cutout

**Window**:
An opening that starts above the floor and does not permit passage.

**Door**:
An opening that starts at the floor, with a panel that can be open or closed. A closed door blocks passage.
_Avoid_: Doorway, gate

**Space**:
An area the walls enclose with no gap. Windows and doors don't break it. A space may have holes: walls inside it that enclose another space.
_Avoid_: Area, zone

**Room**:
A space a builder has named. Its identity is the name and a point inside it; its space is whatever the walls enclose around that point. It needs a door when it's made, and one space holds one room. When the walls stop enclosing its point the room is **open**, not removed.
_Avoid_: Zone, area

**Open end**:
A node that ends exactly one wall, which is where a gap keeps walls from enclosing a space.

## Roads

**Road**:
A strip that vehicles drive on, running between two nodes and bending smoothly through them. Roads lie flat on the floor.
_Avoid_: Path, street, lane, segment, spline

**Road style**:
A named look and default width shared by roads: surface, markings, kerbs and the grip vehicles get on it. Editing a style changes every road that uses it.
_Avoid_: Preset, material, theme

**Track**:
A closed loop of roads a builder has named, with a direction of travel and a start line. Its identity is the name and its **route**: the roads in driving order, chosen by the builder. When the roads stop forming that loop the track is **open**, not removed.
_Avoid_: Circuit, course, race

**Start line**:
The line across a track where its route begins and ends.
_Avoid_: Finish line, checkpoint

**Handle**:
The direction and reach with which a road leaves one of its nodes, setting how it bends. Where exactly two roads meet, their handles stay in line so the road runs smoothly through, unless the builder breaks them.
_Avoid_: Tangent, control point

## Vehicles

**Vehicle**:
A placeable that can be driven. Its placed object is where it is **parked**; driving moves the vehicle but not where it's parked, and returning to Build mode brings it back.
_Avoid_: Car, kart

**Driver**:
Whoever is steering a vehicle at the moment: a player, AI or the network. A vehicle has at most one.
_Avoid_: Pilot, controller, owner

## Objects

**Catalog**:
The set of placeables a project offers for building.
_Avoid_: Asset library, palette

**Placeable**:
An entry in the catalog that can be placed into a layout, such as a sofa, a tree or a fence.
_Avoid_: Prop, asset, object, furniture, catalog item

**Placed object**:
One instance of a placeable in a layout, with its own position on the floor, elevation, rotation and scale.
_Avoid_: Prop, instance, object

**Elevation**:
How far a placed object sits above the layout's floor, in metres: a monitor on a desk, a sconce on a wall, a raised floor.
_Avoid_: Height (a wall's or opening's size), y, altitude

**Against-wall placeable**:
A placeable whose back sits flush against the nearest wall face when placed.
_Avoid_: Wall-mounted

**Game data**:
Values a game stores on a wall, opening, placed object or room, such as an owner, a price or a paint colour. Saved with the layout; Handyman itself reads only a placed object's `animation`.
_Avoid_: Metadata, tags, properties, attributes

**Animation**:
The clip a placed object's model plays, named by its `animation` game data; without one it plays the placeable's default clip.
_Avoid_: State, pose, action

## Rules

**Layout rule**:
A condition every layout keeps whatever the game: an opening fits inside its wall, a wall has length, no split cuts through an opening.
_Avoid_: Constraint, validation

**Game rule**:
A condition one game adds on top of the layout rules, such as a budget, a no-build zone or an object limit. It can refuse an edit with a reason, but never an undo or redo.
_Avoid_: Validator, policy, hook

## Modes

**Build mode**:
The state in which the player edits the layout.
_Avoid_: Edit mode (clashes with Unity's Edit Mode)

**Walk mode**:
The state in which the player moves through the layout as a character.
_Avoid_: Play mode (clashes with Unity's Play Mode)
