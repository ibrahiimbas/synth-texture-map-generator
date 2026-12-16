using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Synth.TexMapGen.RenderTextureUtil;

namespace Synth.TexMapGen
{
    /// <summary>Preset menu, saving and deleting presets.</summary>
    public partial class TexMapGenWindow
    {
        void ShowPresetMenu(Rect anchor)
        {
            _customPresets = MapPresetStore.LoadAll();

            var menu = new GenericMenu();

            foreach (var e in BuiltInPresets.All)
            {
                var entry = e;
                menu.AddItem(new GUIContent("Built-in/" + entry.Name), false,
                    () => ApplyPreset(entry.Name, entry.Settings));
            }

            if (_customPresets.Count == 0)
            {
                menu.AddDisabledItem(new GUIContent("Custom/(none saved yet)"));
            }
            else
            {
                foreach (var c in _customPresets)
                {
                    var entry = c;
                    menu.AddItem(new GUIContent("Custom/" + entry.Name), false,
                        () => ApplyPreset(entry.Name, entry.Settings));
                }
            }

            menu.AddSeparator("");

            foreach (var c in _customPresets)
            {
                var entry = c;
                menu.AddItem(new GUIContent("Delete custom preset/" + entry.Name), false,
                    () => DeleteCustomPreset(entry));
            }

            menu.AddItem(new GUIContent("Open preset folder"), false, MapPresetStore.RevealFolder);

            menu.DropDown(anchor);
        }

        void ApplyPreset(string label, MapSettings settings)
        {
            _s = settings.Clone();
            _presetLabel = label;
            _presetSnapshot = JsonUtility.ToJson(_s);
            _presetModified = false;
            _dirty = true;

            GUI.FocusControl(null); // make sure text fields refresh
            Repaint();
        }

        bool SaveCustomPreset()
        {
            string safe = MapPresetStore.SanitizeName(_newPresetName);
            if (safe == null)
            {
                EditorUtility.DisplayDialog("Save preset", "Enter a name for the preset.", "OK");
                return false;
            }

            if (MapPresetStore.Exists(safe) &&
                !EditorUtility.DisplayDialog("Overwrite preset",
                    $"A preset named \"{safe}\" already exists. Overwrite it?", "Overwrite", "Cancel"))
            {
                return false;
            }

            MapPresetStore.Save(safe, _s.Clone());

            _presetLabel = safe;
            _presetSnapshot = JsonUtility.ToJson(_s);
            _presetModified = false;
            _newPresetName = "";
            _customPresets = MapPresetStore.LoadAll();

            GUI.FocusControl(null);
            Repaint();
            return true;
        }

        void DeleteCustomPreset(MapPresetStore.Entry entry)
        {
            if (!EditorUtility.DisplayDialog("Delete preset",
                    $"Delete the preset \"{entry.Name}\"?", "Delete", "Cancel"))
                return;

            MapPresetStore.Delete(entry);
            _customPresets = MapPresetStore.LoadAll();
            Repaint();
        }
    }
}
