using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Synth.TexMapGen
{
    public static class MapPresetStore
    {
        const string FallbackFolder = "Assets/SynthTexMapGen/Presets";
        const int FileVersion = 1;

        public class Entry
        {
            public string Name;
            public string Path;
            public MapSettings Settings;
        }

        [Serializable]
        class PresetFile
        {
            public int version = FileVersion;
            public MapSettings settings;
        }

        static string _folder;

        /// <summary>Project-relative folder, Assets/SynthTexMapGen/Presets</summary>
        public static string GetFolder()
        {
            if (!string.IsNullOrEmpty(_folder))
                return _folder;

            // Put "Presets" in the tool root, next to the Editor folder
            foreach (string guid in AssetDatabase.FindAssets("MapPresetStore t:MonoScript"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith("/MapPresetStore.cs", StringComparison.Ordinal))
                    continue;

                // Packages from a registry are read-only, only use writable Assets/ locations.
                if (!path.StartsWith("Assets/", StringComparison.Ordinal))
                    break;

                string dir = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');

                string child = null;
                string cur = dir;
                while (!string.IsNullOrEmpty(cur) && System.IO.Path.GetFileName(cur) != "Editor")
                {
                    child = cur;
                    cur = System.IO.Path.GetDirectoryName(cur);
                    if (cur != null) cur = cur.Replace('\\', '/');
                }

                string root;
                if (string.IsNullOrEmpty(cur))
                {
                    root = dir; // no Editor folder in the path: next to the scripts
                }
                else
                {
                    string parent = System.IO.Path.GetDirectoryName(cur).Replace('\\', '/');
                    root = (parent == "Assets" && child != null) ? child : parent;
                }

                _folder = root + "/Presets";
                return _folder;
            }

            _folder = FallbackFolder;
            return _folder;
        }

        public static string SanitizeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            foreach (char c in System.IO.Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');

            name = name.Trim();
            return name.Length == 0 ? null : name;
        }

        public static List<Entry> LoadAll()
        {
            var list = new List<Entry>();
            string folder = GetFolder();
            if (!Directory.Exists(folder))
                return list;

            foreach (string file in Directory.GetFiles(folder, "*.json"))
            {
                try
                {
                    var pf = JsonUtility.FromJson<PresetFile>(File.ReadAllText(file));
                    if (pf == null || pf.settings == null)
                        continue;

                    list.Add(new Entry
                    {
                        Name = System.IO.Path.GetFileNameWithoutExtension(file),
                        Path = file.Replace('\\', '/'),
                        Settings = pf.settings
                    });
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Synth TexMapGen] Could not read preset '{file}': {e.Message}");
                }
            }

            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        public static bool Exists(string safeName)
        {
            return File.Exists(PathFor(safeName));
        }

        public static void Save(string safeName, MapSettings settings)
        {
            string folder = GetFolder();
            Directory.CreateDirectory(folder);

            var pf = new PresetFile { settings = settings };
            string path = PathFor(safeName);
            File.WriteAllText(path, JsonUtility.ToJson(pf, true));

            // Import only this file. AssetDatabase.Refresh() would scan the whole project.
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        public static void Delete(Entry entry)
        {
            if (!AssetDatabase.DeleteAsset(entry.Path))
            {
                if (File.Exists(entry.Path)) File.Delete(entry.Path);
                AssetDatabase.Refresh();
            }
        }

        public static void RevealFolder()
        {
            string folder = GetFolder();
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            EditorUtility.RevealInFinder(folder);
        }

        static string PathFor(string safeName)
        {
            return GetFolder() + "/" + safeName + ".json";
        }
    }
}
