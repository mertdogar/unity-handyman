# Furnished House

A three-room house you can walk through and rebuild.

Open **Furnished House.unity** and press Play. Requires the Universal Render Pipeline.

- **Tab** switches between walking and Build mode.
- **Walking:** WASD or arrows; right-drag turns the camera; **T** opens or closes the nearest door.
- **Build mode:** see the panel on the left, or the package README for every control.
- **F5** saves the layout to `Application.persistentDataPath/handyman-layout.json`; **F9** loads it.

What's here:

| | |
|---|---|
| `Catalog.asset` | 26 placeables: seating, tables, storage, kitchen, decor and plants, with thumbnails. Against-wall items (sofa, desk, shelves, stove…) snap flush to walls. |
| `Wall Style.asset` | Plaster walls, glass, sills and oak doors (URP Lit materials in `Materials/`). |
| `Starter Layout.json` | The house the scene loads on start. |
| `Scripts/FurnishedHouseDemo.cs` | The game's side of the integration: loading, saving, and handing control between walking and Build mode. |
| `Scripts/SampleWalker.cs`, `SampleFollowCamera.cs` | A minimal character and camera, standing in for your own. |
