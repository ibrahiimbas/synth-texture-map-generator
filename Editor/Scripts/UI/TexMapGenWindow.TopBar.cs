using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Synth.TexMapGen.RenderTextureUtil;

namespace Synth.TexMapGen
{
    /// <summary>Top bar: source texture field and preset controls.</summary>
    public partial class TexMapGenWindow
    {
        void DrawTopBar()
        {
            GUILayout.Space(6);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(8);

            // Square thumbnail field. Accepts albedo, base color or diffuse textures.
            EditorGUI.BeginChangeCheck();
            _source = (Texture2D)EditorGUILayout.ObjectField(
                _source, typeof(Texture2D), false, GUILayout.Width(64), GUILayout.Height(64));
            if (EditorGUI.EndChangeCheck())
            {
                _dirty = true;
                _mapsReady = false;

                // Picking a source directly leaves batch mode.
                _batchPaths.Clear();
                _batchPathSet.Clear();
            }

            GUILayout.Space(10);

            EditorGUILayout.BeginVertical();
            GUILayout.Label(new GUIContent("Source texture", "Albedo, Base Color or Diffuse. Any color texture works."), _miniGray);

            if (_batchPaths.Count >= 2)
            {
                // Batch mode: a dropdown to pick which texture the preview shows.
                // Generate still processes every texture in the batch; the dropdown only changes the preview.
                var labels = new List<string>();
                int currentIndex = 0;
                string currentPath = _source != null ? AssetDatabase.GetAssetPath(_source) : null;

                for (int i = 0; i < _batchPaths.Count; i++)
                {
                    labels.Add(Path.GetFileNameWithoutExtension(_batchPaths[i]));
                    if (_batchPaths[i] == currentPath) currentIndex = i;
                }

                int newIndex = EditorGUILayout.Popup(currentIndex, labels.ToArray(), GUILayout.Width(160));
                if (newIndex != currentIndex && newIndex >= 0 && newIndex < _batchPaths.Count)
                {
                    _source = AssetDatabase.LoadAssetAtPath<Texture2D>(_batchPaths[newIndex]);
                    _dirty = true;
                    _mapsReady = false;
                }

                GUILayout.Label($"Previewing {currentIndex + 1} of {_batchPaths.Count} · Generate processes all {_batchPaths.Count}", _miniGray);
            }
            else
            {
                GUILayout.Label(_source != null ? _source.name : "None selected", EditorStyles.boldLabel);
            }

            GUILayout.Label(SourceInfoLine(), _miniGray);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Preset", GUILayout.Width(40));

            string label = _presetLabel + (_presetModified ? " *" : "");
            Rect presetRect = GUILayoutUtility.GetRect(150, 18, EditorStyles.popup, GUILayout.Width(150));
            if (EditorGUI.DropdownButton(presetRect, new GUIContent(label), FocusType.Keyboard, EditorStyles.popup))
                ShowPresetMenu(presetRect);

            if (GUILayout.Button("Save preset…", GUILayout.Width(92)))
                _showSaveRow = !_showSaveRow;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            GUILayout.FlexibleSpace();
            GUILayout.Space(8);
            EditorGUILayout.EndHorizontal();

            if (_showSaveRow)
            {
                GUILayout.Space(4);
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(8);
                GUILayout.Label("Preset name", GUILayout.Width(80));
                _newPresetName = EditorGUILayout.TextField(_newPresetName);
                if (GUILayout.Button("Save", GUILayout.Width(60)))
                {
                    if (SaveCustomPreset())
                        _showSaveRow = false;
                }
                if (GUILayout.Button("Cancel", GUILayout.Width(60)))
                    _showSaveRow = false;
                GUILayout.Space(8);
                EditorGUILayout.EndHorizontal();
            }

            GUILayout.Space(6);
            DrawLine();
        }
    }
}
