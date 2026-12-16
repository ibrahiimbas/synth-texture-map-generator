using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Synth.TexMapGen
{
    /// <summary>
    /// Uses the generated maps in the project: a URP Lit material (3D) and sprite secondary textures (2D).
    /// </summary>
    internal static class ProjectIntegration
    {
        public static string MaterialPath(OutputSettings o, string srcPath)
        {
            if (string.IsNullOrEmpty(srcPath)) return null;

            string dir = Path.GetDirectoryName(srcPath);
            string baseName = Path.GetFileNameWithoutExtension(srcPath);
            return Path.Combine(dir, ExportService.BuildFileName(o, baseName, "Material") + ".mat").Replace('\\', '/');
        }

        public sealed class ApplyResult
        {
            public int Materials;
            public int Secondary;
        }

        /// <summary>Creates materials and assigns secondary textures for the maps that were just written.</summary>
        public static ApplyResult Apply(OutputSettings o, MapSettings s, List<PlannedFile> written)
        {
            var result = new ApplyResult();
            if (!o.createMaterial && !o.useSpriteSecondary)
                return result;

            // Group the written maps by the texture they came from
            var groups = new Dictionary<string, Dictionary<MapKind, Texture2D>>();
            foreach (var f in written)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(f.path);
                if (tex == null) continue;

                Dictionary<MapKind, Texture2D> maps;
                if (!groups.TryGetValue(f.sourcePath, out maps))
                {
                    maps = new Dictionary<MapKind, Texture2D>();
                    groups[f.sourcePath] = maps;
                }
                maps[f.kind] = tex;
            }

            foreach (var pair in groups)
            {
                var asset = AssetDatabase.LoadAssetAtPath<Texture2D>(pair.Key);
                if (asset == null) continue;

                if (o.createMaterial && CreateOrUpdateMaterial(o, s, asset, pair.Value)) result.Materials++;
                if (o.useSpriteSecondary && AssignSecondaryTextures(o, asset, pair.Value)) result.Secondary++;
            }

            //AssetDatabase.SaveAssets();
            return result;
        }

        static void SetMaterialTexture(Material mat, string property, Texture tex, string keyword)
        {
            if (mat.HasProperty(property))
                mat.SetTexture(property, tex);

            if (keyword == null) return;
            if (tex != null) mat.EnableKeyword(keyword);
            else mat.DisableKeyword(keyword);
        }

        /// <summary>Creates a URP Lit material next to the texture, or updates the one that is already there.</summary>
        static bool CreateOrUpdateMaterial(OutputSettings o, MapSettings s, Texture2D asset, Dictionary<MapKind, Texture2D> maps)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogWarning("[Synth TexMapGen] The shader 'Universal Render Pipeline/Lit' was not found, so no material was created. Is URP installed in this project?");
                return false;
            }

            string path = MaterialPath(o, AssetDatabase.GetAssetPath(asset));
            if (path == null) return false;

            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = mat == null;
            if (isNew)
                mat = new Material(shader);
            else if (mat.shader != shader)
                mat.shader = shader;

            SetMaterialTexture(mat, "_BaseMap", asset, null);

            Texture2D normal, occlusion, packed;
            maps.TryGetValue(MapKind.Normal, out normal);
            maps.TryGetValue(MapKind.Occlusion, out occlusion);
            maps.TryGetValue(MapKind.Packed, out packed);

            SetMaterialTexture(mat, "_BumpMap", normal, "_NORMALMAP");
            if (normal != null && mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1f);

            SetMaterialTexture(mat, "_OcclusionMap", occlusion, "_OCCLUSIONMAP");
            if (occlusion != null && mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", 1f);

            SetMaterialTexture(mat, "_MetallicGlossMap", packed, "_METALLICSPECGLOSSMAP");
            if (packed != null)
            {
                // With a metallic map, URP Lit multiplies the map's alpha by the Smoothness value.
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1f);
                if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 0f); // Metallic alpha
                mat.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            else
            {
                // URP Lit has no slot for a separate smoothness map, so use plain values.
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", s.metallicValue);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", (s.smoothMin + s.smoothMax) * 0.5f);
            }

            if (isNew) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);

            Debug.Log($"[Synth TexMapGen] {(isNew ? "Created" : "Updated")} material: {path}", mat);
            return true;
        }

        static void SetSecondary(List<SecondarySpriteTexture> list, string name, Texture2D tex)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].name == name)
                {
                    list[i] = new SecondarySpriteTexture { name = name, texture = tex };
                    return;
                }
            }

            list.Add(new SecondarySpriteTexture { name = name, texture = tex });
        }

        /// <summary>Sets _NormalMap (and optionally _MaskTex) in the Sprite's Secondary Textures for URP 2D lights.</summary>
        static bool AssignSecondaryTextures(OutputSettings o, Texture2D asset, Dictionary<MapKind, Texture2D> maps)
        {
            string srcPath = AssetDatabase.GetAssetPath(asset);
            var imp = AssetImporter.GetAtPath(srcPath) as TextureImporter;

            if (imp == null || imp.textureType != TextureImporterType.Sprite)
            {
                Debug.LogWarning($"[Synth TexMapGen] '{asset.name}' is not imported as a Sprite (2D and UI), so no secondary textures were assigned.");
                return false;
            }

            var list = new List<SecondarySpriteTexture>();
            var existing = imp.secondarySpriteTextures;
            if (existing != null) list.AddRange(existing);

            bool changed = false;
            var assigned = new List<string>();

            Texture2D normal;
            if (maps.TryGetValue(MapKind.Normal, out normal))
            {
                SetSecondary(list, "_NormalMap", normal);
                assigned.Add("_NormalMap");
                changed = true;
            }
            else
            {
                Debug.LogWarning($"[Synth TexMapGen] No normal map was generated for '{asset.name}', so _NormalMap was not assigned.");
            }

            if (o.spriteMask != SpriteMaskSource.None)
            {
                MapKind maskKind = o.spriteMask == SpriteMaskSource.Occlusion ? MapKind.Occlusion : MapKind.Smoothness;
                Texture2D mask;
                if (maps.TryGetValue(maskKind, out mask))
                {
                    SetSecondary(list, "_MaskTex", mask);
                    assigned.Add("_MaskTex");
                    changed = true;
                }
                else
                {
                    Debug.LogWarning($"[Synth TexMapGen] The {maskKind} map is not being exported, so _MaskTex was not assigned.");
                }
            }

            if (!changed) return false;

            imp.secondarySpriteTextures = list.ToArray();
            imp.SaveAndReimport();

            Debug.Log($"[Synth TexMapGen] Assigned {string.Join(" and ", assigned)} as secondary textures of '{asset.name}'. You can see them in the Sprite Editor under Secondary Textures.", asset);
            return true;
        }
    }
}
