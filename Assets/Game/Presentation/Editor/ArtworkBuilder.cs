using System;
using System.IO;
using GarageSort.Presentation;
using UnityEditor;
using UnityEngine;

namespace GarageSort.Editor
{
    /// <summary>Reproducible original artwork, sampled from vector shapes with 3x antialiasing.</summary>
    public static class ArtworkBuilder
    {
        private const string Folder = "Assets/GameContent/Art";

        [MenuItem("Garage Sort/Rebuild original artwork")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            var theme = AssetDatabase.LoadAssetAtPath<GarageSortVisualTheme>(
                "Assets/GameContent/Themes/DefaultVisualTheme.asset");
            theme.CarBody = Write("CarBody", 192, 352, Body);
            theme.CarDetails = Write("CarDetails", 192, 352, Details);
            theme.CarShadow = Write("CarShadow", 192, 352, Shadow);
            theme.GateBase = Write("GateBase", 192, 192, GateBase);
            theme.Barrier = Write("Barrier", 288, 48, Barrier);
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
        }

        private static float RoundedDistance(Vector2 point, Vector2 center, Vector2 halfSize, float radius)
        {
            var q = new Vector2(Mathf.Abs(point.x - center.x), Mathf.Abs(point.y - center.y)) - halfSize + Vector2.one * radius;
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - radius;
        }

        private static bool Box(Vector2 p, float x, float y, float w, float h, float r) =>
            RoundedDistance(p, new Vector2(x, y), new Vector2(w, h) / 2, r) <= 0;

        private static Color Body(Vector2 p)
        {
            float distance = RoundedDistance(p, new Vector2(48, 88), new Vector2(38, 79), 25);
            if (distance > 0) return Color.clear;
            float shade = distance > -2 ? 0.84f : 1f;
            return new Color(shade, shade, shade, 1);
        }

        private static Color Details(Vector2 p)
        {
            float side = Mathf.Min(p.x, 96 - p.x);
            var glass = new Color32(38, 55, 73, 255);
            if (Box(new Vector2(side, p.y), 10, 48, 10, 23, 4) ||
                Box(new Vector2(side, p.y), 10, 127, 10, 23, 4)) return glass;
            // Broad windshield with taper towards the nose, and a smaller rear window.
            if (p.y > 106 && p.y < 133 && Mathf.Abs(p.x - 48) < 29 - (p.y - 106) * 0.19f)
                return p.y > 127 ? new Color32(76, 99, 119, 255) : glass;
            if (Box(p, 48, 52, 53, 19, 7)) return glass;
            if (Box(new Vector2(side, p.y), 24, 153, 15, 7, 3)) return new Color32(255, 252, 220, 255);
            if (Box(new Vector2(side, p.y), 23, 21, 12, 5, 2)) return new Color32(156, 41, 51, 255);
            if (Box(p, 48, 15, 27, 3, 1)) return new Color32(38, 55, 73, 100);
            if (Box(p, 48, 92, 47, 2, 1)) return new Color(1, 1, 1, 0.16f);
            return Color.clear;
        }

        private static Color Shadow(Vector2 p)
        {
            float d = RoundedDistance(p, new Vector2(48, 86), new Vector2(38, 77), 24);
            return new Color(1, 1, 1, Mathf.Exp(-Mathf.Pow(Mathf.Max(0, d) / 4, 2)) * 0.85f);
        }

        private static Color GateBase(Vector2 p)
        {
            if (!Box(p, 48, 48, 78, 78, 20)) return Color.clear;
            if (Box(p, 48, 48, 58, 58, 15)) return new Color32(240, 244, 248, 255);
            return new Color32(65, 82, 102, 255);
        }

        private static Color Barrier(Vector2 p)
        {
            if (!Box(p, 72, 12, 140, 20, 5)) return Color.clear;
            if (p.y < 4) return new Color32(160, 172, 185, 255);
            return (p.x + p.y * 0.7f) % 34 < 15 ? new Color32(239, 83, 80, 255) : Color.white;
        }

        private static Sprite Write(string name, int width, int height, Func<Vector2, Color> sample)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var sum = Color.clear;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                        {
                            var color = sample(new Vector2(x + (sx + 0.5f) / 3, y + (sy + 0.5f) / 3) / 2);
                            sum += new Color(color.r * color.a, color.g * color.a, color.b * color.a, color.a);
                        }
                    sum /= 9;
                    if (sum.a > 0) { sum.r /= sum.a; sum.g /= sum.a; sum.b /= sum.a; }
                    pixels[y * width + x] = sum;
                }
            texture.SetPixels(pixels);
            texture.Apply();
            string path = Folder + "/" + name + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 192;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
