# Furnished House

A three-room house you can walk through and rebuild.

Open **Furnished House.unity** and press Play. Requires the Universal Render Pipeline.

- **Tab** switches between walking and Build mode.
- **Walking:** WASD or arrows; right-drag turns the camera; **T** opens or closes the nearest door.
- **Build mode:** see the panel on the left, or the [controls reference](https://github.com/mertdogar/unity-handyman/blob/main/Documentation~/reference.md#build-mode-controls).
- **F5** saves the layout to `Application.persistentDataPath/handyman-layout.json`; **F9** loads it.

## Art bible

- **Style:** warm low-poly dollhouse. Soft URP Lit, rounded chunky shapes, flat colours; only the furniture carries texture.
- **Palette:** lawn `#739461` · plaster `#E6DECC` · oak `#8C5E38` · trim `#F7F5ED` · overalls `#3F6E8C` · skin `#E9C29A` · hard hat `#F2B134` · sky ground `#5F7F50` · Build-mode accent `#E07B2A`.
- **Mood:** late-morning sun, warm key and a cool blue sky; one lamp warms the living room.

New colours come from this list. The materials in `Materials/` are its single source.

What's here:

| | |
|---|---|
| `Catalog.asset` | 26 placeables: seating, tables, storage, kitchen, decor and plants, with thumbnails. Against-wall items (sofa, desk, shelves, stove…) snap flush to walls. |
| `Wall Style.asset` | Plaster walls, glass, sills and oak doors (URP Lit materials in `Materials/`). |
| `Starter Layout.json` | The house the scene loads on start. |
| `Scripts/FurnishedHouseDemo.cs` | The game's side of the integration: loading, saving, and handing control between walking and Build mode. |
| `Scripts/SampleWalker.cs`, `SampleFollowCamera.cs` | A minimal character and camera, standing in for your own. |
