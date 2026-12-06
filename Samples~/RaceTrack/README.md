# Race Track

A track of curved roads with a shortcut, a parked kart and a Barbarian to drive it.

Open **Race Track.unity** and press Play. Requires the Universal Render Pipeline.

- **Tab** switches between walking and Build mode. Entering Build mode gets you out of the kart and parks it back where it was placed.
- **Walking:** WASD or arrows; right-drag turns the camera; **E** gets in the kart when you're beside it, and the Barbarian sits in its seat.
- **Driving:** W or ↑ throttle, S or ↓ brake and reverse, A/D or ←/→ steer, Space handbrake; **E** gets out. The camera chases the kart from closer in.
- **Build mode:** see the panel on the left, or the [controls reference](https://github.com/mertdogar/unity-handyman/blob/main/Documentation~/reference.md#build-mode-controls). Draw a road with the Road tool, press Tab and drive on it.

## Art bible

- **Style:** low-poly toy race track on a lawn. Soft URP Lit, chunky boxes, flat colours; the Barbarian keeps its KayKit texture.
- **Palette:** lawn `#739461` · tarmac `#2B2B30` · road paint `#F2F2E6` · kerb `#CC261F` · kart body `#AA493C` · kart metal `#939195` · kart asphalt `#45454C` · kart white `#ECE7DE` · kart amber `#ECAF57` · tyre `#292930` · sky ground `#5F7F50`.
- **Mood:** late-morning sun, warm key and a cool blue sky.

New colours come from this list. The materials in `Materials/` are its single source.

What's here:

| | |
|---|---|
| `Catalog.asset` | The kart, a vehicle placeable: place, move or remove it in Build mode. |
| `Kart.prefab` | A `Vehicle` with four `VehicleWheel`s (front steer, rear drive and handbrake), a convex hull collider and a `PlayerDriver`, off until someone gets in. `SampleKartControls` turns its steering wheel with the steering and tilts its brake and throttle pedals with the input, and marks where the driver's hands and feet go. Its meshes are in `Kart Meshes.asset`. |
| `Barbarian.prefab` | The walking character: a rigged KayKit Barbarian with Idle, Running_A and Sit_Floor_Idle clips on a legacy `Animation`. Its meshes and clips are in `Barbarian Meshes.asset`. |
| `Road Style.asset` | Tarmac with white markings and red kerbs; `Tarmac Grip.asset` gives its roads more grip than the lawn. |
| `Starter Layout.json` | A loop of curved roads, a straight shortcut meeting it at two T junctions, a track named "Garden Circuit" with its start line, and the kart parked on the start straight. |
| `Scripts/RaceTrackDemo.cs` | The game's side of the integration: loading, and handing control between Build mode, walking and driving. |
| `Scripts/SampleWalker.cs`, `SampleFollowCamera.cs` | A minimal character controller that plays the walk and idle clips, keeps its feet on the ground under them (dropping its hips on a step), and sits in a vehicle's `Seat` child while driving, its hands on the steering wheel's grips and its feet on the pedals, and a camera that follows it or chases the kart, standing in for your own. |
| `Scripts/SampleTwoBoneIK.cs` | Two-bone IK by the law of cosines: bends an arm or leg so the wrist or ankle reaches its target, the elbow or knee turned towards a hint. |

The Barbarian is from [KayKit Adventurers](https://kaylousberg.itch.io/kaykit-adventurers) by Kay Lousberg, CC0.
