using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Synth.TexMapGen.RenderTextureUtil;

namespace Synth.TexMapGen
{
    /// <summary>Right panel: preview tabs and preview controls.</summary>
    public partial class TexMapGenWindow
    {
        void DrawRightPanel()
        {
            EditorGUILayout.BeginVertical();

            GUILayout.Space(5);
            string[] tabs =
            {
                "Lit", "Source", "Normal",
                _o.exportAsRoughness ? "Roughness" : "Smoothness",
                "Occlusion", "Metallic", "Base"
            };
            _view = (PreviewView)GUILayout.Toolbar((int)_view, tabs);

            Rect r = GUILayoutUtility.GetRect(10, 10, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            DrawPreviewArea(r);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(8);

            EditorGUI.BeginChangeCheck();
            using (new EditorGUI.DisabledScope(_view != PreviewView.Lit))
            {
                GUILayout.Label("Shape", GUILayout.Width(38));
                _shape = (PreviewShape)EditorGUILayout.EnumPopup(_shape, GUILayout.Width(86));
            }

            GUILayout.Space(8);
            GUILayout.Label("Tiling", GUILayout.Width(36));
            _previewTiling = GUILayout.Toolbar(Mathf.Clamp(_previewTiling, 1, 3) - 1,
                new[] { "1×1", "2×2", "3×3" }, GUILayout.Width(120)) + 1;

            using (new EditorGUI.DisabledScope(_view != PreviewView.Lit || !Is3DShape))
            {
                GUILayout.Space(8);
                _autoRotate = GUILayout.Toggle(_autoRotate,
                    new GUIContent("Auto-rotate", "Slowly rotates the shape so you can check the material from different angles."),
                    EditorStyles.miniButton, GUILayout.Width(80));
            }
            if (EditorGUI.EndChangeCheck())
                _litDirty = true;

            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(_view != PreviewView.Lit))
            {
                if (GUILayout.Button("Reset view", GUILayout.Width(80)))
                    ResetView();
            }
            GUILayout.Space(8);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(8);

            bool compareAllowed = _source != null && _view != PreviewView.Source
                                  && (_view == PreviewView.Lit || _previewTiling == 1);
            using (new EditorGUI.DisabledScope(!compareAllowed))
            {
                bool wasCompare = _compare;
                _compare = GUILayout.Toggle(_compare,
                    new GUIContent("Before / After", "Saves the current look as 'Before' and shows it next to the live result."),
                    EditorStyles.miniButton, GUILayout.Width(92));
                if (_compare && !wasCompare)
                    _pinRequested = true;

                using (new EditorGUI.DisabledScope(!_compare))
                {
                    if (GUILayout.Button(new GUIContent("Set before", "Use the current look as the new 'Before' image."),
                            EditorStyles.miniButton, GUILayout.Width(76)))
                        _pinRequested = true;
                }
            }

            if (_compare && compareAllowed)
                GUILayout.Label("Left: before · Right: after (live) · drag the divider", _miniGray);
            else if (_compare && !compareAllowed)
                GUILayout.Label("Not available in this view", _miniGray);

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUI.BeginChangeCheck();
            bool qualityChanged = false;
            _showPreviewSettings = EditorGUILayout.Foldout(_showPreviewSettings, "Preview settings", true);
            if (_showPreviewSettings)
            {
                int q = EditorGUILayout.Popup("Preview quality", _previewQuality, PreviewQualityLabels);
                if (q != _previewQuality)
                {
                    _previewQuality = q;
                    qualityChanged = true;
                }

                _lightIntensity = EditorGUILayout.Slider("Light intensity", _lightIntensity, 0f, 4f);
                _lightHeight = EditorGUILayout.Slider("Light height", _lightHeight, 0.1f, 1.5f);
                _envMode = (EnvMode)EditorGUILayout.Popup("Environment", (int)_envMode, EnvLabels);

                using (new EditorGUI.DisabledScope(_envMode == EnvMode.Dark))
                    _envIntensity = EditorGUILayout.Slider("Env. intensity", _envIntensity, 0f, 2f);

                if (_envMode == EnvMode.Scene)
                    EditorGUILayout.LabelField("Reads Lighting > Environment of the open scene.", _miniGray);

                _rotSpeed = EditorGUILayout.Slider("Rotation speed (°/s)", _rotSpeed, 5f, 90f);
            }
            if (EditorGUI.EndChangeCheck())
            {
                _litDirty = true;
                if (qualityChanged) _dirty = true;
            }

            GUILayout.Space(6);
            EditorGUILayout.EndVertical();
        }
    }
}
