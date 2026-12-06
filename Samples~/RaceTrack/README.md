# Race Track

A track of curved roads with a shortcut, a parked car and a walker to drive it.

Open **Race Track.unity** and press Play. Requires the Universal Render Pipeline.

- **Tab** switches between walking and Build mode. Entering Build mode gets you out of the car and parks it back where it was placed.
- **Walking:** WASD or arrows; right-drag turns the camera; **E** gets in the car when you're beside it.
- **Driving:** W or ↑ throttle, S or ↓ brake and reverse, A/D or ←/→ steer, Space handbrake; **E** gets out. The camera chases the car.
- **Build mode:** see the panel on the left, or the [controls reference](https://github.com/mertdogar/unity-handyman/blob/main/Documentation~/reference.md#build-mode-controls). Draw a road with the Road tool, press Tab and drive on it.

## Art bible

- **Style:** low-poly toy race track on a lawn. Soft URP Lit, chunky boxes, flat colours.
- **Palette:** lawn `#739461` · tarmac `#2B2B30` · road paint `#F2F2E6` · kerb `#CC261F` · car `#F2B134` · car glass `#1F2938` · tyre `#0F0F0F` · overalls `#3F6E8C` · skin `#E9C29A` · tool belt `#8C5E38` · sky ground `#5F7F50`.
- **Mood:** late-morning sun, warm key and a cool blue sky.

New colours come from this list. The materials in `Materials/` are its single source.

What's here:

| | |
|---|---|
| `Catalog.asset` | The race car, a vehicle placeable: place, move or remove it in Build mode. |
| `Race Car.prefab` | A `Vehicle` with four `VehicleWheel`s (front steer, all drive, rear handbrake) and a `PlayerDriver`, off until someone gets in. |
| `Road Style.asset` | Tarmac with white markings and red kerbs; `Tarmac Grip.asset` gives its roads more grip than the lawn. |
| `Starter Layout.json` | A loop of curved roads, a straight shortcut meeting it at two T junctions, a track named "Garden Circuit" with its start line, and the car parked on the start straight. |
| `Scripts/RaceTrackDemo.cs` | The game's side of the integration: loading, and handing control between Build mode, walking and driving. |
| `Scripts/SampleWalker.cs`, `SampleFollowCamera.cs` | A minimal character and a camera that follows it, or chases the car, standing in for your own. |
