# Changelog

All notable changes to this package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this package follows [Semantic Versioning](https://semver.org/).

## [1.1.1] - 2026-12-18

### Changed
- Package size reduced by excluding the `Documentation~` folder from the published tarball (it only contains README images and is not needed by the tool)

## [1.1.0] - 2026-12-17

### Added
- Batch preview dropdown: when 2+ textures are selected, switch between them in the source field without leaving the preview
- Drag and drop a folder into the preview to add every texture inside it to the batch
- Batch indicator in the source texture field ("Batch: N textures" / "Previewing X of N")

### Changed
- Clicking a texture in the Project window no longer changes the source texture shown in the tool. The Project selection still updates the batch list, but the preview stays on whatever was explicitly picked (ObjectField, drag-drop, right-click menu, or opening the tool from the menu).
- Opening `Assets > Synth > Generate Texture Maps` while the tool is already open now sets the source texture to the clicked texture
- Multi-texture selection is more predictable: Generate (N) appears whenever 2+ textures are selected in the Project window, regardless of which texture the preview shows
- Pixel-art auto-switch is disabled while in batch mode, so filter mode and compression stay stable while browsing the batch
- 3D preview now renders to a square target so sphere, cube, cylinder, capsule and torus fit the preview area regardless of the source texture's aspect ratio

### Fixed
- First Generate did not create the URP Lit material, and import settings (normal map type, filter mode, compression) were not applied on the first run — files are now imported once with the correct settings (new `AssetPostprocessor`)
- "Releasing render texture that is set to be RenderTexture.active" warning during Generate
- Result dialog threw "Getting control 0's position in a group with only 0 controls" when the scroll view was present
- Result dialog scroll bar appeared even when the content fit in the window
- Auto pixel-art defaults could override a filter mode / compression the user picked manually
- Normal map with `keepAlpha` on lost its alpha channel on import; normal maps no longer get `alphaIsTransparency`
- `OverwriteDialog` did not respond to Enter (now confirms Overwrite)
- Preset save triggered a full `AssetDatabase.Refresh()`; now only the preset file is imported
- `BatchCount` did an O(n) lookup on every OnGUI

## [1.0.0] - 2026-12-16

First public release.

### Added
- Generate normal, smoothness / roughness, occlusion, height and a packed Metallic + Smoothness map from a single texture.
- Live lit preview with plane, sphere, cube, cylinder, capsule and torus, movable light, environment options and auto-rotate.
- Before / After comparison with a draggable divider.
- Built-in presets and custom presets saved as JSON files.
- Batch generation for several textures or folders.
- Export options: resolution (never above the source), power of two, filter mode, PNG or TGA, compression, tileable edges, naming template, source alpha.
- Create or update a URP Lit material with the generated maps.
- Assign the normal map and an optional mask as Sprite secondary textures for URP 2D lights.
- Pixel art defaults (Point filter, no compression) for small sprites.
- Overwrite confirmation and a result window with the time taken.
