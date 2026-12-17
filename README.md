<div align="center">

  <h1>
    <img src="Documentation~/synth-logo.png" alt="Logo" width="80" align="absmiddle" />
    &nbsp;Synth Texture Map Generator
  </h1>

**Turn one texture into a PBR map set. Live preview, one-click export, no external tools.**

Generate **normal, smoothness / roughness, occlusion and metallic maps** from a single texture, without leaving the Unity Editor. Tweak the settings with a **live lit preview**, then export the maps next to your source texture with one click.

Designed with URP (2D and 3D) in mind, and works especially well with stylized, hand-painted and pixel art textures.

</div>


<p align="center">
  <img alt="Unity 2022.3+" src="https://img.shields.io/badge/Unity-2022.3%2B-black?logo=unity">
  <a href="https://openupm.com/packages/com.synth.texmapgen/">
    <img alt="openupm" src="https://img.shields.io/npm/v/com.synth.texmapgen?label=openupm&registry_uri=https://package.openupm.com">
  </a>
  <img alt="License: MIT" src="https://img.shields.io/badge/License-MIT-green">
  <a href="https://github.com/ibrahiimbas/synth-texture-map-generator/releases/latest">
  <img alt="Latest Release" src="https://img.shields.io/github/v/release/ibrahiimbas/synth-texture-map-generator?label=version&color=blue">
</a>
</p>

<p align="center">
  <a href="#installation">Install</a> ·
  <a href="#quick-start">Getting Started</a>
</p>

---

## Features

- **Maps from one texture:** normal, smoothness (or roughness), ambient occlusion, an optional height map and a URP-ready **Metallic + Smoothness** packed map.
- **Live lit preview:** see the result lit on a plane, sphere, cube, cylinder, capsule or torus. Drag to move the light, right-drag to rotate, or turn on slow auto-rotate.
- **Before / After:** save the current look and compare it with your changes using a draggable divider.
- **Presets:** built-in starting points (Wood, Metal, Stone, Concrete, Stylized) and your own presets, saved as plain JSON files you can share with your team.
- **Pixel art friendly:** small sprites automatically start with Point filtering and no compression, and the preview shows real pixels.
- **Batch generation:** select several textures (or a folder) in the Project window and generate them all with the same settings.
- **Use the maps right away:**
  - Create or update a **URP Lit material** with the maps assigned.
  - Assign the normal map (and an optional mask) as **Sprite secondary textures** for URP 2D lights.
- **Safe exports:** the output is never larger than the source texture, existing files are only overwritten after you confirm, and references in your materials stay intact.
- **Light on memory:** maps are generated one at a time, so large textures stay manageable.
- **Pipeline independent tool:** the editor tool itself does not depend on a render pipeline. Only the optional material creation needs URP.

## Requirements

- Unity 2022.3 or newer
- Tested with Unity 2022.3.62f2 and Unity 6000.3.11f1
- Works in Built-in, URP, and HDRP. URP is only required for the optional
  *Create URP Lit material* feature and for the sprite secondary textures
  used by 2D lights.

## Installation

### Option 1: OpenUPM (Recommended)

The package is available on the [OpenUPM](https://openupm.com/packages/com.synth.texmapgen/) registry. You can install it via [openupm-cli](https://github.com/openupm/openupm-cli):

```bash
openupm add com.synth.texmapgen
```

Or add the scoped registry manually in Unity:

1. Open **Edit > Project Settings > Package Manager**.
2. Under **Scoped Registries**, add a new entry:
   - **Name:** `https://openupm.com`
   - **URL:** `https://openupm.com`
   - **Scope(s):** `com.synth`
3. Open **Window > Package Manager**, select **My Registries** from the top-left dropdown, find **Synth Texture Map Generator**, and click **Install**.

### Option 2: Package Manager (Git URL)

1. Make sure [Git](https://git-scm.com/downloads) is installed on your computer. Unity needs it for Git packages.
2. In Unity, open **Window > Package Manager**.
3. Click **+** and choose **Add package from git URL...**
4. Enter:

   ```
   https://github.com/ibrahiimbas/synth-texture-map-generator.git
   ```

   To install a specific version, add its tag:

   ```
   https://github.com/ibrahiimbas/synth-texture-map-generator.git#1.0.0
   ```

<p align="center">
  <img src="Documentation~/git_install_gif.gif" alt="Installing" /><br>
  <em>Installing via Git URL</em>
</p>


You can also add this line to `Packages/manifest.json`:

```json
"com.synth.texmapgen": "https://github.com/ibrahiimbas/synth-texture-map-generator.git#1.0.0"
```

### Option 2: Download

1. Download the source `.zip` of the version you want from the [Releases](../../releases) page and unzip it.
2. In Unity open **Window > Package Manager**, click **+** and choose **Add package from disk...**
3. Select the `package.json` file in the unzipped folder.

## Quick start

1. Open **Tools > Synth > Texture Map Generator** (or right-click a texture and choose **Synth > Generate Texture Maps**).
2. Select a texture in the Project window, or drop one onto the preview. It can be an albedo, base color or diffuse texture.
3. Pick a preset and adjust the settings while watching the preview.
4. Press **Generate**. The maps are created next to your texture, for example `Brick_Normal.png`.

<p align="center">
  <img src="Documentation~/quick_start.gif" alt="Preview" width="640"/><br>
  <em>Quick start</em>
</p>

## Layout

<p align="center">
  <img src="Documentation~/window_overview_01.gif" alt="Window_Overview" /><br>
  <em>Main Window Overview</em>
</p>

| Area | What it does |
| --- | --- |
| **Top bar** | Source texture, preset menu, saving your own presets. |
| **Left panel** | Collapsible sections for every map. The checkbox in a section header decides whether that map is exported, **Show** displays that map in the preview. |
| **Preview** | Lit view and the individual maps, shape, tiling, light and environment settings, Before / After. |
| **Bottom bar** | Summary of what will be created and the **Generate** button. |

### Settings

- **Base detail:** every map is built from this shared grayscale detail. Choose which channel to read (luminance, R, G or B), then blur, contrast and brightness.
- **Normal:** strength, and *Flip Y* under *Advanced*. Unity expects the default (off).
- **Smoothness / Roughness:** min, max, curve, invert, and an option to export roughness instead of smoothness.
- **Occlusion:** radius and intensity.
- **Metallic (URP):** metallic value, optionally masked by the surface detail (with threshold, softness and invert). When enabled, a packed map is exported with **Metallic in RGB and Smoothness in alpha**, ready for the Metallic Map slot of URP Lit.

### Presets

Open the preset menu in the top bar. **Built-in** presets are starting points, not physically accurate materials. To save your own, press **Save preset...**, type a name and save.

Custom presets are JSON files:

- When the tool is installed from Git or the Package Manager: `Assets/SynthTexMapGen/Presets`
- When the tool folder is copied into `Assets`: the `Presets` folder next to the tool's `Editor` folder

Presets store how the maps look. Export choices (filter mode, format, which maps to export) are not part of a preset.

### Preview

- **Lit** shows your texture with the maps that are switched on. Maps that are off are ignored, and the caption in the preview tells you what takes part.
- **Left drag** moves the light, **right drag** rotates 3D shapes, **double-click** resets the view.
- **Environment:** Dark, Studio, Sky, or the ambient settings of the open scene.
- **Before / After:** saves the current look. Left of the divider is the saved image, right is live.
- **Preview quality** can be lowered for slower computers.

<p align="center">
  <img src="Documentation~/window_overview_02.gif" alt="Preview" width="700"/><br>
  <em>3D Lit Preview</em>
</p>

<p align="center">
  <img src="Documentation~/before_after.gif" alt="Before/After" width="700"/><br>
  <em>Before / After</em>
</p>


### Export settings

| Setting | Notes |
| --- | --- |
| **Resolution** | Source size or smaller. The output is never larger than the source. |
| **Power of two** | Rounds down, never enlarges. |
| **Filter mode** | Applied to the generated textures. |
| **Format** | PNG or TGA. |
| **Compression** | *High quality* or *None* avoids green or magenta tints that block compression can add to gray data maps. |
| **Tileable** | Wraps the edges when computing the maps, so tiling textures stay seamless. |
| **Naming** | Template with `{name}` (source file name) and `{map}` (Normal, Smoothness, ...). |
| **Keep source alpha** | Copies the transparency of the source into the maps (not into the packed map). |

### Use in project

- **Create URP Lit material:** creates (or updates) `<name>_Material.mat` next to the texture and assigns base map, normal, occlusion and the packed metallic map. URP Lit has no slot for a separate smoothness map, so turn on *Metallic (URP)* to get smoothness into the material.
- **Sprite secondary textures (2D):**
  1. Import the source texture with **Texture Type: Sprite (2D and UI)**.
  2. Turn on *Sprite secondary textures* in the **Use in project** section. Optionally pick a mask map.
  3. Generate. The normal map is stored as `_NormalMap` (and the mask as `_MaskTex`) in the sprite's *Secondary Textures*. You can check them in the Sprite Editor.
  4. In your scene, use a 2D Renderer, make sure the sprite uses a Sprite-Lit material, and turn on **Use Normal Map** on the **Light 2D**. For the mask, use a Light 2D blend style that uses the mask (the red channel is used).


### Batch generation

Select several textures, or a folder, in the Project window. The **Generate** button shows how many textures will be processed. A progress bar with a cancel button appears for batches, and generated maps (for example `*_Normal`) are skipped automatically.

### Pixel art

When the source is a Sprite up to 256 pixels or already uses Point filtering, the tool starts with **Point** filtering and **no compression**. A note appears in *Export settings*. You can change both at any time.

## Good to know

- The maps are **estimated from the brightness of your texture**. This works very well for stylized, hand-painted and pixel art textures. For photorealistic materials, scanned or baked maps will be more accurate.
- The tool does not look at your 3D model. Maps like curvature or edge wear that depend on mesh geometry are not part of it.
- A texture with baked-in shadows or lighting will also produce those shadows in the maps. Adjust *Base detail* (blur, contrast, channel) to reduce that.
- Generating large textures can take a few seconds, mostly for saving and importing. The result window shows how long it took.

## Troubleshooting

**Green or magenta patches on materials**
Set *Compression* to *High quality* or *None* in *Export settings* and generate again.

**The lit preview looks different from my material**
The preview is a quick approximation, not a copy of URP Lit. Use it to judge the maps, then check the final result on your material.

**The sprite does not react to 2D lights**
Check that the texture is imported as a Sprite, that the normal map was exported, that the sprite uses a Sprite-Lit material and that **Use Normal Map** is on in the Light 2D.

**Nothing happens when I press Generate**
Turn on at least one map in the left panel. The bottom bar always shows what will be exported.

## Contributing and support

Bug reports and ideas are welcome. Please open an [issue](../../issues) and include your Unity version, render pipeline and the Console output if there is any.

## License

[MIT](LICENSE) © İbrahim Emre Baş ([ibrahiimbas](https://github.com/ibrahiimbas))
