using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Synth.TexMapGen.RenderTextureUtil;

namespace Synth.TexMapGen
{
    /// <summary>Preview area drawing and mouse handling (light, rotation, before/after divider).</summary>
    public partial class TexMapGenWindow
    {
        /// <summary>Returns the first option that fits into maxWidth, or null.</summary>
        static string PickFit(GUIStyle style, float maxWidth, params string[] options)
        {
            foreach (string o in options)
                if (style.CalcSize(new GUIContent(o)).x <= maxWidth)
                    return o;
            return null;
        }

        void DrawPreviewArea(Rect r)
        {
            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(r, PreviewBg);

            HandleDrop(r);

            if (_source == null)
            {
                GUI.Label(r, "Select a texture in the Project window\nor drop one here", _centerLabel);
                return;
            }

            Texture t = GetViewTexture();
            if (t == null)
            {
                GUI.Label(r, "Generating preview…", _centerLabel);
                return;
            }

            Rect inner = new Rect(r.x + 8, r.y + 24, r.width - 16, r.height - 34);
            Rect fit = Fit(inner, (float)t.width / Mathf.Max(1, t.height));

            // Everything is drawn through our own material raw values, checkerboard behind transparent pixels.
            Material raw = GetDisplayMaterial();
            if (raw != null)
                raw.SetFloat("_Encode", _view == PreviewView.Source ? 1f : 0f);

            // Before / after: the left side shows the saved "before" image, the right side stays live.
            Texture pin = CompareTexture(t);
            bool compare = pin != null;

            if (raw != null)
            {
                raw.SetFloat("_Compare", compare ? 1f : 0f);
                raw.SetFloat("_Split", _split);
                if (compare) raw.SetTexture("_PinTex", pin);
            }

            if (_view == PreviewView.Lit)
            {
                EditorGUI.DrawPreviewTexture(fit, t, raw, ScaleMode.StretchToFill);
                HandlePreviewMouse(fit, true, compare);
                DrawLightMarker(fit);
            }
            else
            {
                int n = Mathf.Clamp(_previewTiling, 1, 3);
                float cw = fit.width / n;
                float ch = fit.height / n;

                // Magnified low resolution textures show their real pixels instead of a smooth blur.
                bool magnified = cw > t.width + 0.5f;
                SetPreviewFilter(t, magnified);
                if (compare) SetPreviewFilter(pin, magnified);

                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        EditorGUI.DrawPreviewTexture(
                            new Rect(fit.x + x * cw, fit.y + y * ch, cw, ch), t, raw, ScaleMode.StretchToFill);

                HandlePreviewMouse(fit, false, compare);
            }

            if (compare)
                DrawCompareOverlay(fit);

            string title = ViewTitle();
            GUI.Label(new Rect(r.x + 8, r.y + 4, r.width - 16, 16), title, _miniGray);

            if (_view == PreviewView.Lit)
            {
                // Texts adapt to the available width instead of overflowing.
                float titleW = _miniGray.CalcSize(new GUIContent(title)).x;
                float avail = r.width - 16 - titleW - 16;
                string list = LitMapList();
                string caption = PickFit(_miniGrayRight, avail, "Lit with: " + list, list);
                if (caption != null)
                    GUI.Label(new Rect(r.x + 8, r.y + 4, r.width - 16, 16), caption, _miniGrayRight);

                string hint = Is3DShape
                    ? PickFit(_miniGray, r.width - 16,
                        "Drag: move light · Right-drag: rotate · Double-click: reset",
                        "Drag: light · Right-drag: rotate",
                        "Drag to move the light")
                    : PickFit(_miniGray, r.width - 16,
                        "Drag to move the light · double-click to reset",
                        "Drag to move the light");
                if (hint != null)
                    GUI.Label(new Rect(r.x + 8, r.yMax - 20, r.width - 16, 16), hint, _miniGray);
            }
        }

        /// <summary>
        /// Lit view: left drag moves the light, right drag rotates 3D shapes, double-click resets.
        /// With before / after on, dragging the divider moves it instead.
        /// </summary>
        void HandlePreviewMouse(Rect fit, bool lit, bool compare)
        {
            Rect grab = new Rect(fit.x + _split * fit.width - 8f, fit.y, 16f, fit.height);

            if (lit)
                EditorGUIUtility.AddCursorRect(fit, MouseCursor.MoveArrow);
            if (compare)
                EditorGUIUtility.AddCursorRect(grab, MouseCursor.ResizeHorizontal);

            int id = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;

            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (e.button == 0 && compare && grab.Contains(e.mousePosition))
                    {
                        GUIUtility.hotControl = id;
                        _dragMode = DragSplit;
                        MoveSplit(e.mousePosition, fit);
                        e.Use();
                    }
                    else if (lit && (e.button == 0 || e.button == 1) && fit.Contains(e.mousePosition))
                    {
                        GUIUtility.hotControl = id;
                        _dragMode = e.button == 1 ? DragRotate : DragLight;

                        if (e.clickCount == 2)
                            ResetView();
                        else if (_dragMode == DragLight)
                            MoveLight(e.mousePosition, fit);

                        e.Use();
                    }
                    break;

                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        if (_dragMode == DragSplit)
                        {
                            MoveSplit(e.mousePosition, fit);
                        }
                        else if (_dragMode == DragRotate)
                        {
                            if (Is3DShape)
                            {
                                _rotY = Mathf.Repeat(_rotY + e.delta.x * 0.6f, 360f);
                                _rotX = Mathf.Clamp(_rotX + e.delta.y * 0.6f, -85f, 85f);
                                _litDirty = true;
                                Repaint();
                            }
                        }
                        else
                        {
                            MoveLight(e.mousePosition, fit);
                        }
                        e.Use();
                    }
                    break;

                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = 0;
                        _dragMode = DragNone;
                        e.Use();
                    }
                    break;
            }
        }

        void MoveSplit(Vector2 mouse, Rect fit)
        {
            _split = Mathf.Clamp01((mouse.x - fit.x) / Mathf.Max(1f, fit.width));
            Repaint();
        }

        void DrawCompareOverlay(Rect fit)
        {
            if (Event.current.type != EventType.Repaint) return;

            float x = fit.x + _split * fit.width;
            EditorGUI.DrawRect(new Rect(x - 1f, fit.y, 2f, fit.height), new Color(1f, 1f, 1f, 0.9f));
            EditorGUI.DrawRect(new Rect(x - 6f, fit.center.y - 16f, 12f, 32f), new Color(1f, 1f, 1f, 0.95f));

            DrawBadge(new Vector2(fit.x + 6f, fit.y + 6f), "Before", false);
            DrawBadge(new Vector2(fit.xMax - 6f, fit.y + 6f), "After", true);
        }

        void DrawBadge(Vector2 anchor, string text, bool alignRight)
        {
            float w = _miniGray.CalcSize(new GUIContent(text)).x + 12f;
            var r = new Rect(alignRight ? anchor.x - w : anchor.x, anchor.y, w, 16f);
            EditorGUI.DrawRect(r, new Color(0f, 0f, 0f, 0.6f));
            GUI.Label(r, text, _badgeLabel);
        }

        void MoveLight(Vector2 mouse, Rect fit)
        {
            _lightX = Mathf.Clamp01((mouse.x - fit.x) / Mathf.Max(1f, fit.width));
            _lightY = Mathf.Clamp01((mouse.y - fit.y) / Mathf.Max(1f, fit.height));
            _litDirty = true;
            Repaint();
        }

        void DrawLightMarker(Rect fit)
        {
            if (Event.current.type != EventType.Repaint) return;

            Vector3 c = new Vector3(fit.x + _lightX * fit.width, fit.y + _lightY * fit.height, 0f);

            Handles.BeginGUI();
            Handles.color = new Color(0f, 0f, 0f, 0.7f);
            Handles.DrawSolidDisc(c, Vector3.forward, 8f);
            Handles.color = new Color(1f, 0.85f, 0.3f, 1f);
            Handles.DrawSolidDisc(c, Vector3.forward, 5.5f);
            Handles.EndGUI();
        }
    }
}
