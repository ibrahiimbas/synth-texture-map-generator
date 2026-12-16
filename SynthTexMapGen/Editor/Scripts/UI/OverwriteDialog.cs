using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Synth.TexMapGen
{
    public class OverwriteDialog : EditorWindow
    {
        public const int Overwrite = 0, Cancel = 1, OverwriteNoAsk = 2;

        const int MaxShown = 8;

        static int s_result = Cancel;

        List<string> _paths;
        GUIStyle _nameStyle;
        GUIStyle _hintStyle;

        /// <summary>Blocks until the dialog is closed. Returns Overwrite, Cancel or OverwriteNoAsk.</summary>
        public static int Ask(List<string> paths)
        {
            s_result = Cancel;

            var w = CreateInstance<OverwriteDialog>();
            w._paths = new List<string>(paths);
            w.titleContent = new GUIContent("Overwrite existing files?");

            int shown = Mathf.Min(MaxShown, paths.Count);
            float width = 640f;
            float height = 160f + shown * 18f + (paths.Count > shown ? 18f : 0f);

            w.minSize = new Vector2(width, height);
            w.maxSize = new Vector2(width, height);

            Rect main = EditorGUIUtility.GetMainWindowPosition();
            w.position = new Rect(main.x + (main.width - width) * 0.5f, main.y + (main.height - height) * 0.5f, width, height);

            w.ShowModalUtility();
            return s_result;
        }

        void EnsureStyles()
        {
            if (_nameStyle != null) return;

            _nameStyle = new GUIStyle(EditorStyles.label) { wordWrap = false, clipping = TextClipping.Clip };

            _hintStyle = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };
            _hintStyle.normal.textColor = EditorGUIUtility.isProSkin ? new Color(0.70f, 0.70f, 0.70f) : new Color(0.25f, 0.25f, 0.25f);
        }

        void Choose(int result)
        {
            s_result = result;
            Close();
            GUIUtility.ExitGUI();
        }

        void OnGUI()
        {
            EnsureStyles();

            Event e = Event.current;
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    e.Use();
                    Choose(Cancel);
                }
                else if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    e.Use();
                    Choose(Overwrite);
                }
            }

            GUILayout.Space(12);

            GUILayout.BeginHorizontal();
            GUILayout.Space(18);
            GUILayout.BeginVertical();

            GUILayout.Label(_paths.Count == 1 ? "This file already exists and will be overwritten:" : _paths.Count + " files already exist and will be overwritten:", EditorStyles.boldLabel);
            GUILayout.Space(4);

            int shown = Mathf.Min(MaxShown, _paths.Count);
            for (int i = 0; i < shown; i++)
                GUILayout.Label(new GUIContent("•  " + Path.GetFileName(_paths[i]), _paths[i]), _nameStyle);

            if (_paths.Count > shown)
                GUILayout.Label("•  … and " + (_paths.Count - shown) + " more", _nameStyle);

            GUILayout.Space(8);
            GUILayout.Label("Materials that use these maps keep working. Import settings of the files are set again from this tool's settings.", _hintStyle);

            GUILayout.EndVertical();
            GUILayout.Space(18);
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();

            GUILayout.BeginHorizontal();
            GUILayout.Space(18);

            if (GUILayout.Button("Overwrite, don't ask again", GUILayout.Height(28), GUILayout.Width(190)))
                Choose(OverwriteNoAsk);

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Cancel", GUILayout.Height(28), GUILayout.Width(100)))
                Choose(Cancel);

            if (GUILayout.Button("Overwrite", GUILayout.Height(28), GUILayout.Width(110)))
                Choose(Overwrite);

            GUILayout.Space(18);
            GUILayout.EndHorizontal();

            GUILayout.Space(14);
        }
    }
}
