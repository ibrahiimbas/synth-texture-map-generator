using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Synth.TexMapGen.RenderTextureUtil;

namespace Synth.TexMapGen
{
    /// <summary>Left panel: collapsible settings sections.</summary>
    public partial class TexMapGenWindow
    {
        void BeginBody() { EditorGUILayout.BeginVertical(_bodyStyle); }

        void EndBody() { EditorGUILayout.EndVertical(); }

        bool IsOpen(Section s) { return (_openMask & (1 << (int)s)) != 0; }

        bool AdvancedFoldout(Section sec)
        {
            int bit = 1 << (int)sec;
            bool open = (_advancedMask & bit) != 0;

            bool changed = GUI.changed;
            bool now = EditorGUILayout.Foldout(open, "Advanced", true);
            GUI.changed = changed;

            if (now != open)
                _advancedMask = now ? (_advancedMask | bit) : (_advancedMask & ~bit);

            return now;
        }

        void SectionHeader(Section sec, string title, bool hasToggle, ref bool toggleValue, bool hasView, PreviewView mapView)
        {
            Rect r = GUILayoutUtility.GetRect(0, 26, GUILayout.ExpandWidth(true));
            bool open = IsOpen(sec);
            Event e = Event.current;

            if (e.type == EventType.Repaint)
            {
                if (open) EditorGUI.DrawRect(r, AccentTint);
                EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1, r.width, 1), LineColor);
                EditorStyles.foldout.Draw(new Rect(r.x + 4, r.y + 5, 14, 16), GUIContent.none, false, false, open, false);
            }

            float x = r.x + 20;

            Rect check = new Rect(x, r.y + 5, 16, 16);
            if (hasToggle)
            {
                toggleValue = EditorGUI.Toggle(check, toggleValue);
                x += 22;
            }

            Rect show = new Rect(r.xMax - 54, r.y + 4, 48, 18);
            if (hasView)
            {
                bool changed = GUI.changed;
                bool on = _view == mapView;
                bool nowOn = GUI.Toggle(show, on, new GUIContent("Show", "Show this map in the preview"), EditorStyles.miniButton);
                GUI.changed = changed;

                if (nowOn != on)
                    _view = nowOn ? mapView : PreviewView.Lit;
            }

            float titleRight = hasView ? show.x - 4 : r.xMax - 4;
            GUI.Label(new Rect(x, r.y + 3, Mathf.Max(10, titleRight - x), 20), title, EditorStyles.boldLabel);

            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
            {
                _openMask ^= 1 << (int)sec; // toggle only this section
                GUI.FocusControl(null);
                e.Use();
            }
        }

        /// <summary>Resolution choices never go above the source size.</summary>
        void DrawResolutionPopup()
        {
            Texture2D sizeRef = _source != null ? (_srcTex != null ? _srcTex : _source) : null;
            int srcMax = sizeRef != null ? Mathf.Max(sizeRef.width, sizeRef.height) : 0;

            var labels = new List<string>();
            var values = new List<int>();

            labels.Add(sizeRef != null ? $"Source ({sizeRef.width} × {sizeRef.height})" : "Source");
            values.Add(0);

            foreach (int s in SizeChoices)
            {
                if (s < srcMax)
                {
                    labels.Add(s.ToString());
                    values.Add(s);
                }
            }

            int idx = values.IndexOf(_o.maxSize);
            if (idx < 0) idx = 0; // unknown or too large for this source: same as Source

            int newIdx = EditorGUILayout.Popup(
                new GUIContent("Resolution", "Output is never larger than the source texture."),
                idx, labels.ToArray());

            _o.maxSize = values[Mathf.Clamp(newIdx, 0, values.Count - 1)];
        }

        void DrawLeftPanel()
        {
            float prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 105f;

            EditorGUILayout.BeginVertical(GUILayout.Width(LeftWidth));
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUI.BeginChangeCheck();

            // ---- Base detail ----
            SectionHeader(Section.Base, "Base detail", false, ref _unusedToggle, true, PreviewView.Base);
            if (IsOpen(Section.Base))
            {
                BeginBody();
                EditorGUILayout.LabelField("Every map is built from this shared detail.", _miniGray);
                _s.channel = (HeightChannel)EditorGUILayout.EnumPopup("Read from", _s.channel);
                _s.heightBlur = EditorGUILayout.Slider("Blur (px)", _s.heightBlur, 0f, 16f);
                _s.contrast = EditorGUILayout.Slider("Contrast", _s.contrast, 0f, 4f);
                if (AdvancedFoldout(Section.Base))
                {
                    _s.brightness = EditorGUILayout.Slider("Brightness", _s.brightness, -0.5f, 0.5f);
                    _s.invertHeight = EditorGUILayout.Toggle("Invert detail", _s.invertHeight);
                }
                EndBody();
            }

            // ---- Normal ----
            SectionHeader(Section.Normal, "Normal", true, ref _o.genNormal, true, PreviewView.Normal);
            if (IsOpen(Section.Normal))
            {
                BeginBody();
                _s.normalStrength = EditorGUILayout.Slider("Strength", _s.normalStrength, 0f, 30f);
                if (AdvancedFoldout(Section.Normal))
                    _o.flipY = EditorGUILayout.Toggle(new GUIContent("Flip Y", "DirectX style. Unity expects the default (off)."), _o.flipY);
                EndBody();
            }

            // ---- Smoothness / Roughness ----
            SectionHeader(Section.Smoothness, _o.exportAsRoughness ? "Roughness" : "Smoothness", true, ref _o.genSmooth, true, PreviewView.Smoothness);
            if (IsOpen(Section.Smoothness))
            {
                BeginBody();
                _s.smoothMin = EditorGUILayout.Slider("Min", _s.smoothMin, 0f, 1f);
                _s.smoothMax = EditorGUILayout.Slider("Max", _s.smoothMax, 0f, 1f);
                if (AdvancedFoldout(Section.Smoothness))
                {
                    _s.smoothCurve = EditorGUILayout.Slider("Curve (gamma)", _s.smoothCurve, 0.1f, 4f);
                    _s.invertSmooth = EditorGUILayout.Toggle("Invert", _s.invertSmooth);
                    _o.exportAsRoughness = EditorGUILayout.Toggle("Export as roughness", _o.exportAsRoughness);
                }
                EndBody();
            }

            // ---- Occlusion ----
            SectionHeader(Section.Occlusion, "Occlusion", true, ref _o.genAO, true, PreviewView.Occlusion);
            if (IsOpen(Section.Occlusion))
            {
                BeginBody();
                _s.aoRadius = EditorGUILayout.Slider("Radius (px)", _s.aoRadius, 1f, 64f);
                _s.aoIntensity = EditorGUILayout.Slider("Intensity", _s.aoIntensity, 0f, 8f);
                EndBody();
            }

            // ---- Metallic (URP packed map) ----
            SectionHeader(Section.Metallic, "Metallic (URP)", true, ref _o.genPacked, true, PreviewView.Metallic);
            if (IsOpen(Section.Metallic))
            {
                BeginBody();
                EditorGUILayout.LabelField("Checked = export Metallic (RGB) + Smoothness (A) in one map.", _miniGray);
                _s.metallicValue = EditorGUILayout.Slider("Metallic", _s.metallicValue, 0f, 1f);
                _s.metallicFromDetail = EditorGUILayout.Toggle("Mask by detail", _s.metallicFromDetail);
                using (new EditorGUI.DisabledScope(!_s.metallicFromDetail))
                    _s.invertMetallic = EditorGUILayout.Toggle(new GUIContent("Invert mask", "Flips which areas are metallic."), _s.invertMetallic);
                if (AdvancedFoldout(Section.Metallic))
                {
                    using (new EditorGUI.DisabledScope(!_s.metallicFromDetail))
                    {
                        _s.metallicThreshold = EditorGUILayout.Slider("Threshold", _s.metallicThreshold, 0f, 1f);
                        _s.metallicSoftness = EditorGUILayout.Slider("Softness", _s.metallicSoftness, 0f, 0.5f);
                    }
                }
                EditorGUILayout.HelpBox("Use it in the Metallic Map slot of URP Lit and keep Smoothness Source on Metallic Alpha.", MessageType.None);
                EndBody();
            }

            // ---- Use in project ----
            SectionHeader(Section.Project, "Use in project", false, ref _unusedToggle, false, PreviewView.Lit);
            if (IsOpen(Section.Project))
            {
                BeginBody();

                _o.createMaterial = EditorGUILayout.Toggle(
                    new GUIContent("Create URP Lit material", "Creates (or updates) a material next to the texture with the generated maps assigned. For 3D."),
                    _o.createMaterial);

                if (_o.createMaterial && !_o.genPacked)
                    EditorGUILayout.HelpBox("URP Lit takes smoothness from the alpha of the Metallic map. Turn on 'Metallic (URP)' to get the generated smoothness in the material.", MessageType.None);

                GUILayout.Space(4);

                using (new EditorGUI.DisabledScope(!_sourceIsSprite))
                {
                    _o.useSpriteSecondary = EditorGUILayout.Toggle(
                        new GUIContent("Sprite secondary textures", "Assigns the normal map as _NormalMap (and an optional mask as _MaskTex) in the Sprite's Secondary Textures, so URP 2D lights use them."),
                        _o.useSpriteSecondary);

                    using (new EditorGUI.DisabledScope(!_o.useSpriteSecondary))
                    {
                        _o.spriteMask = (SpriteMaskSource)EditorGUILayout.Popup(
                            new GUIContent("Mask map (_MaskTex)", "Light 2D uses the red channel of this map to decide how much light each pixel receives."),
                            (int)_o.spriteMask, MaskLabels);
                    }
                }

                if (_source != null && !_sourceIsSprite)
                    EditorGUILayout.HelpBox("For 2D lights, set the source's Texture Type to Sprite (2D and UI). Then secondary textures can be assigned here.", MessageType.None);
                else if (_o.useSpriteSecondary && !_o.genNormal)
                    EditorGUILayout.HelpBox("Turn on the Normal map so _NormalMap can be assigned.", MessageType.None);

                if (_o.useSpriteSecondary && _sourceIsSprite)
                    EditorGUILayout.HelpBox("No material is created for 2D. The normal map is stored in the sprite's Secondary Textures (Sprite Editor > Secondary Textures) and Sprite-Lit materials use it automatically. Your Light 2D needs 'Use Normal Map' turned on.", MessageType.None);

                EndBody();
            }

            // ---- Export settings ----
            SectionHeader(Section.Export, "Export settings", false, ref _unusedToggle, false, PreviewView.Lit);
            if (IsOpen(Section.Export))
            {
                BeginBody();
                DrawResolutionPopup();
                _o.powerOfTwo = EditorGUILayout.Toggle(
                    new GUIContent("Power of two", "Rounds down to the nearest power of two. Never enlarges."), _o.powerOfTwo);
                var prevFilter = _o.filterMode;
                var prevCompression = _o.compression;
                _o.filterMode = (FilterMode)EditorGUILayout.EnumPopup("Filter mode", _o.filterMode);
                _o.format = (OutputFormat)EditorGUILayout.EnumPopup("Format", _o.format);
                _o.compression = (OutputCompression)EditorGUILayout.Popup(
                    new GUIContent("Compression", "High quality or None avoids green / magenta tints that block compression can add to gray data maps."),
                    (int)_o.compression, CompressionLabels);
                if (_o.filterMode != prevFilter || _o.compression != prevCompression)
                {
                    _autoPixelApplied = false;
                    _userChangedPixelSettings = true;
                    _pixelNote = null;
                }
                if (!string.IsNullOrEmpty(_pixelNote))
                    EditorGUILayout.HelpBox(_pixelNote, MessageType.None);

                _o.tileable = EditorGUILayout.Toggle("Tileable", _o.tileable);
                _o.nameTemplate = EditorGUILayout.TextField(
                    new GUIContent("Naming", "{name} = source file name, {map} = map type"),
                    _o.nameTemplate);
                _o.genHeight = EditorGUILayout.Toggle("Also export height", _o.genHeight);
                _o.keepAlpha = EditorGUILayout.Toggle(
                    new GUIContent("Keep source alpha", "Copies the transparency of the source into the Normal, Smoothness, Occlusion and Height maps and shows it in the preview. The packed map is excluded because its alpha holds smoothness."),
                    _o.keepAlpha);
                using (new EditorGUI.DisabledScope(!_o.keepAlpha))
                {
                    _o.alphaIsTransparency = EditorGUILayout.Toggle(
                        new GUIContent("Alpha is transparency", "Sets the importer option of the same name on those maps. It avoids dark halos at transparent edges."),
                        _o.alphaIsTransparency);
                }

                if (_source != null)
                {
                    Texture2D sizeRef = _srcTex != null ? _srcTex : _source;
                    ExportService.ComputeOutputSize(_o, sizeRef.width, sizeRef.height, out int outputW, out int outputH);
                    EditorGUILayout.LabelField("Output size", $"{outputW} × {outputH}");
                }
                EndBody();
            }

            GUILayout.Space(10);

            if (EditorGUI.EndChangeCheck())
            {
                _dirty = true;
                // "Modified" only reflects preset values, not output options.
                _presetModified = JsonUtility.ToJson(_s) != _presetSnapshot;
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();

            EditorGUIUtility.labelWidth = prevLabelWidth;
        }
    }
}
