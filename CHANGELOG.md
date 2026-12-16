# Changelog

All notable changes to this package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this package follows [Semantic Versioning](https://semver.org/).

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
