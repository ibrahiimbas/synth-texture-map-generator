using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Synth.TexMapGen
{
    /// <summary>
    /// Own small result window instead of EditorUtility.DisplayDialog, so it matches the overwrite
    /// window and the text is never cut off.
    /// </summary>
    public class ResultDialog : EditorWindow
    {
        static bool s_showInProject;

        List<string> _lines;
        bool _warning;
        bool _canShow;
        GUIStyle _lineStyle;
        Vector2 _scroll;

        /// <summary>Blocks until closed. Returns true if the user asked to see the result in the Project window.</summary>
        public static bool Display(string title, List<string> lines, bool warning, bool canShowInProject)
        {
            s_showInProject = false;

            var w = CreateInstance<ResultDialog>();
            w._lines = new List<string>(lines);
            w._warning = warning;
            w._canShow = canShowInProject;
            w._scroll = Vector2.zero;
            w.titleContent = new GUIContent(title);

            float width = 560f;

            var measure = new GUIStyle(EditorStyles.label) { wordWrap = true };
            float textHeight = 0f;
            foreach (string line in lines)
                textHeight += measure.CalcHeight(new GUIContent(line), width - 70f) + 2f;

            float height = Mathf.Min(520f, 118f + textHeight);

            w.minSize = new Vector2(width, height);
            w.maxSize = new Vector2(width, height);

            Rect main = EditorGUIUtility.GetMainWindowPosition();
            w.position = new Rect(
                main.x + (main.width - width) * 0.5f,
                main.y + (main.height - height) * 0.5f,
                width, height);

            w.ShowModalUtility();
            return s_showInProject;
        }

        void Finish(bool showInProject)
        {
            s_showInProject = showInProject;
            Close();
            GUIUtility.ExitGUI();
        }

        void OnGUI()
        {
            if (_lineStyle == null)
                _lineStyle = new GUIStyle(EditorStyles.label) { wordWrap = true };

            Event e = Event.current;
            if (e.type == EventType.KeyDown &&
                (e.keyCode == KeyCode.Escape || e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
            {
                e.Use();
                Finish(false);
                return; // Finish() GUIUtility.ExitGUI() çağırıyor zaten, ama return netlik için
            }

            // Colored bar on the left: green when everything went fine, orange otherwise
            EditorGUI.DrawRect(new Rect(0, 0, 5, position.height),
                _warning ? new Color(0.95f, 0.65f, 0.2f) : new Color(0.35f, 0.75f, 0.45f));

            GUILayout.Space(16);

            GUILayout.BeginHorizontal();
            GUILayout.Space(24);
            GUILayout.BeginVertical();

            float maxScroll = Mathf.Max(1f, position.height - 118f);

            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.MaxHeight(maxScroll));
            try
            {
                foreach (string line in _lines)
                    GUILayout.Label(line, _lineStyle);
            }
            finally
            {
                EditorGUILayout.EndScrollView();
            }

            GUILayout.EndVertical();
            GUILayout.Space(18);
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();

            GUILayout.BeginHorizontal();
            GUILayout.Space(24);

            if (_canShow && GUILayout.Button("Show in Project", GUILayout.Height(28), GUILayout.Width(130)))
            {
                Finish(true);
                return;
            }

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("OK", GUILayout.Height(28), GUILayout.Width(110)))
            {
                Finish(false);
                return;
            }

            GUILayout.Space(18);
            GUILayout.EndHorizontal();

            GUILayout.Space(14);
        }
    }
}
