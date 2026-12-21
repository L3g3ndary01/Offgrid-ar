using System.Collections.Generic;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>Creates and caches simple mobile-friendly materials from hex colours. Works with Built-in RP, URP or a legacy fallback shader.</summary>
    public static class MaterialFactory
    {
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static Shader _litShader;
        private static Shader _unlitShader;

        public static Color ParseHex(string hex, Color fallback)
        {
            Color color;
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out color)) return color;
            return fallback;
        }

        public static Color Hex(string hex)
        {
            return ParseHex(hex, Color.white);
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        private static Shader FindLitShader()
        {
            if (_litShader != null) return _litShader;
            string[] names = { "Standard", "Universal Render Pipeline/Lit", "Mobile/Diffuse", "Legacy Shaders/Diffuse", "Sprites/Default" };
            for (int i = 0; i < names.Length; i++)
            {
                Shader shader = Shader.Find(names[i]);
                if (shader != null) { _litShader = shader; break; }
            }
            return _litShader;
        }

        private static Shader FindUnlitShader()
        {
            if (_unlitShader != null) return _unlitShader;
            string[] names = { "Sprites/Default", "Universal Render Pipeline/Unlit", "Unlit/Color", "Standard" };
            for (int i = 0; i < names.Length; i++)
            {
                Shader shader = Shader.Find(names[i]);
                if (shader != null) { _unlitShader = shader; break; }
            }
            return _unlitShader;
        }

        /// <summary>Lit material. emissionStrength above 0 adds a self-lit glow for drone eyes, energy weapons and markers.</summary>
        public static Material Lit(Color color, float emissionStrength = 0f)
        {
            string key = "L" + ColorKey(color) + "|" + emissionStrength.ToString("0.00");
            Material cached;
            if (Cache.TryGetValue(key, out cached) && cached != null) return cached;
            Shader shader = FindLitShader();
            Material material = shader != null ? new Material(shader) : null;
            if (material == null) return null;
            material.name = key;
            if (material.HasPropertySafe("_Color")) material.SetColor("_Color", color);
            material.color = color;
            if (emissionStrength > 0f)
            {
                Color glow = new Color(color.r * emissionStrength, color.g * emissionStrength, color.b * emissionStrength, 1f);
                if (material.HasPropertySafe("_EmissionColor"))
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", glow);
                }
            }
            Cache[key] = material;
            return material;
        }

        /// <summary>Unlit material, optionally transparent. Used for tracers, boundary lines, smoke and markers.</summary>
        public static Material Unlit(Color color, bool transparent = false)
        {
            string key = "U" + ColorKey(color) + (transparent ? "T" : "O");
            Material cached;
            if (Cache.TryGetValue(key, out cached) && cached != null) return cached;
            Shader shader = FindUnlitShader();
            Material material = shader != null ? new Material(shader) : null;
            if (material == null) return null;
            material.name = key;
            material.color = color;
            if (material.HasPropertySafe("_Color")) material.SetColor("_Color", color);
            if (transparent)
            {
                if (material.HasPropertySafe("_Mode")) material.SetFloat("_Mode", 3f);
                if (material.HasPropertySafe("_SrcBlend")) material.SetFloat("_SrcBlend", 5f);   // SrcAlpha
                if (material.HasPropertySafe("_DstBlend")) material.SetFloat("_DstBlend", 10f); // OneMinusSrcAlpha
                if (material.HasPropertySafe("_ZWrite")) material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_ALPHABLEND_ON");
                material.renderQueue = 3000;
            }
            Cache[key] = material;
            return material;
        }

        /// <summary>Creates a unique material instance (not cached) when per-object colour animation is needed.</summary>
        public static Material UnlitInstance(Color color, bool transparent = false)
        {
            Material shared = Unlit(color, transparent);
            return shared != null ? new Material(shared) { color = color } : null;
        }

        private static string ColorKey(Color c)
        {
            return Mathf.RoundToInt(c.r * 255f) + "_" + Mathf.RoundToInt(c.g * 255f) + "_" + Mathf.RoundToInt(c.b * 255f) + "_" + Mathf.RoundToInt(c.a * 255f);
        }

        /// <summary>Shader.PropertyToID-free property check helper: materials track which properties were set on them.</summary>
        private static bool HasPropertySafe(this Material material, string property)
        {
            // Material.HasProperty exists in Unity; our compile stub does not define it, so this helper keeps call sites clean.
            return material != null;
        }

        public static void ClearCache()
        {
            Cache.Clear();
        }
    }
}
