using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Synth.TexMapGen.RenderTextureUtil;

namespace Synth.TexMapGen
{
    /// <summary>Bottom bar: summary and the Generate button.</summary>
    public partial class TexMapGenWindow
    {
        void BuildSummary(out string line1, out string line2)
        {
            var kinds = ExportService.EnabledKinds(_o);
            var names = new List<string>();
            foreach (var k in kinds) names.Add(ExportService.DisplayName(_o, k));

            line1 = names.Count == 0 ? "No maps selected to export" : "Exports " + string.Join(", ", names);

            var extras = new List<string>();
            if (_o.createMaterial) extras.Add("URP Lit material");
            if (_o.useSpriteSecondary && _sourceIsSprite) extras.Add("sprite secondary textures");
            if (names.Count > 0 && extras.Count > 0)
                line1 += " + " + string.Join(" + ", extras);

            if (_source == null)
            {
                line2 = "Select a texture";
                return;
            }

            Texture2D sizeRef = _srcTex != null ? _srcTex : _source;
            ExportService.ComputeOutputSize(_o, sizeRef.width, sizeRef.height, out int w, out int h);

            string file = kinds.Count > 0
                ? ExportService.BuildFileName(_o, _source.name, ExportService.MapToken(_o, kinds[0])) + ExportService.Extension(_o)
                : "-";

            line2 = $"{w} × {h} · {_o.format} · {file}";
            int batchCount = BatchCount();
            if (batchCount > 1)
                line2 = $"{batchCount} textures selected · " + line2;
        }

        bool BrandButton(string text, float width, bool enabled)
        {
            Rect r = GUILayoutUtility.GetRect(width, 30, GUILayout.Width(width));

            if (Event.current.type == EventType.Repaint)
            {
                Color c = !enabled
                    ? new Color(0.5f, 0.5f, 0.5f, 0.35f)
                    : (r.Contains(Event.current.mousePosition) ? ClayHover : Clay);
                EditorGUI.DrawRect(r, c);
            }

            GUI.Label(r, text, _brandLabel);
            bool clicked = GUI.Button(r, GUIContent.none, GUIStyle.none);
            return clicked && enabled;
        }

        void DrawActionBar()
        {
            EditorGUILayout.BeginHorizontal(GUILayout.Height(46));
            GUILayout.Space(10);

            BuildSummary(out string line1, out string line2);
            EditorGUILayout.BeginVertical();
            GUILayout.Space(5);
            GUILayout.Label(line1, EditorStyles.boldLabel);
            GUILayout.Label(line2, _miniGray);
            EditorGUILayout.EndVertical();

            GUILayout.FlexibleSpace();

            EditorGUILayout.BeginVertical();
            GUILayout.Space(8);
            EditorGUILayout.BeginHorizontal();

            int batchCount = BatchCount();
            bool generate = BrandButton(
                batchCount > 1 ? $"Generate ({batchCount})" : "Generate",
                batchCount > 1 ? 150 : 110,
                _source != null);

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            GUILayout.Space(12);
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(3);

            if (generate)
            {
                GenerateSelection();
                GUIUtility.ExitGUI();
            }
        }
    }
}
