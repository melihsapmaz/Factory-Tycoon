using System.Collections.Generic;
using UnityEngine;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Generates crisp, lightweight 256x256 tileable procedural industrial textures at runtime
    /// and binds them onto runtime Material clones so serialized .mat assets on disk are never dirtied.
    /// </summary>
    public static class IndustrialTextureFactory
    {
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static Texture2D _asphaltTex;
        private static Texture2D _concreteTex;
        private static Texture2D _grassTex;
        private static Texture2D _corrugatedTex;
        private static readonly Dictionary<Material, Material> RuntimeClones = new Dictionary<Material, Material>();

        public static Material GetTexturedAsphalt(Material source) => GetOrCreateClone(source, GetAsphaltTexture(), new Vector2(8f, 8f));
        public static Material GetTexturedConcrete(Material source) => GetOrCreateClone(source, GetConcreteTexture(), new Vector2(6f, 6f));
        public static Material GetTexturedGrass(Material source) => GetOrCreateClone(source, GetGrassTexture(), new Vector2(10f, 10f));
        public static Material GetTexturedCorrugatedWall(Material source) => GetOrCreateClone(source, GetCorrugatedMetalTexture(), new Vector2(3f, 2f));

        public static Material CreateEmissiveClone(Material source, Color baseColor)
        {
            if (source == null) return null;
            var mat = new Material(source)
            {
                name = $"{source.name}_RuntimeEmissive",
                color = baseColor
            };
            mat.EnableKeyword("_EMISSION");
            mat.SetColor(EmissionColorId, Color.black);
            return mat;
        }

        public static void SetEmission(Material mat, Color emissionColor)
        {
            if (mat == null) return;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor(EmissionColorId, emissionColor);
        }

        private static Material GetOrCreateClone(Material source, Texture2D tex, Vector2 tiling)
        {
            if (source == null) return null;
            if (!Application.isPlaying) return source;

            if (RuntimeClones.TryGetValue(source, out var cached) && cached != null)
            {
                return cached;
            }

            var clone = new Material(source) { name = $"{source.name}_RuntimeTex" };
            if (clone.HasProperty(BaseMapId))
            {
                clone.SetTexture(BaseMapId, tex);
                clone.SetTextureScale(BaseMapId, tiling);
            }
            else if (clone.HasProperty(MainTexId))
            {
                clone.SetTexture(MainTexId, tex);
                clone.SetTextureScale(MainTexId, tiling);
            }

            RuntimeClones[source] = clone;
            return clone;
        }

        private static Texture2D GetAsphaltTexture()
        {
            if (_asphaltTex != null) return _asphaltTex;
            const int size = 256;
            _asphaltTex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "ProcTex_Asphalt",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = Hash01(x, y, 17);
                    float fine = Hash01(x * 3, y * 3, 53);
                    // Keep luminance near white (0.86..1.0) so it multiplies cleanly with URP _BaseColor
                    float v = 0.87f + n * 0.08f + fine * 0.05f;
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(b, b, b, 255);
                }
            }
            _asphaltTex.SetPixels32(pixels);
            _asphaltTex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return _asphaltTex;
        }

        private static Texture2D GetConcreteTexture()
        {
            if (_concreteTex != null) return _concreteTex;
            const int size = 256;
            _concreteTex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "ProcTex_Concrete",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool seam = (x % 64 < 2) || (y % 64 < 2);
                    float grain = Hash01(x, y, 91) * 0.055f;
                    float patch = Mathf.PerlinNoise(x * 0.04f, y * 0.04f) * 0.06f;
                    float v = seam ? 0.84f : (0.91f + grain * 0.5f + patch * 0.6f);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(b, b, b, 255);
                }
            }
            _concreteTex.SetPixels32(pixels);
            _concreteTex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return _concreteTex;
        }

        private static Texture2D GetGrassTexture()
        {
            if (_grassTex != null) return _grassTex;
            const int size = 256;
            _grassTex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "ProcTex_Grass",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float clump = Mathf.PerlinNoise(x * 0.07f + 11.3f, y * 0.07f + 4.7f);
                    float blade = Hash01(x, y, 131);
                    float r = 0.88f + clump * 0.09f + blade * 0.03f;
                    float g = 0.91f + clump * 0.07f + blade * 0.02f;
                    float b = 0.85f + clump * 0.08f;
                    pixels[y * size + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                        255);
                }
            }
            _grassTex.SetPixels32(pixels);
            _grassTex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return _grassTex;
        }

        private static Texture2D GetCorrugatedMetalTexture()
        {
            if (_corrugatedTex != null) return _corrugatedTex;
            const int size = 256;
            _corrugatedTex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "ProcTex_CorrugatedMetal",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                bool panelSeam = (y % 128 < 2);
                for (int x = 0; x < size; x++)
                {
                    float rib = Mathf.Sin((x / 16f) * Mathf.PI * 2f) * 0.055f;
                    float noise = Hash01(x, y, 211) * 0.025f;
                    float v = (panelSeam ? 0.86f : 0.945f) + rib + noise;
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(b, b, b, 255);
                }
            }
            _corrugatedTex.SetPixels32(pixels);
            _corrugatedTex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return _corrugatedTex;
        }

        private static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFu) / 65535f;
            }
        }
    }
}
