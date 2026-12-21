using System.Collections.Generic;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>Runtime-generated UI sprites and the AR alignment marker texture. No binary art assets are required.</summary>
    public static class ProceduralTextures
    {
        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();
        private static Texture2D _marker;

        public static Sprite RoundedRect(int size, int radius, Color fill, Color border, int borderWidth = 0)
        {
            string key = "rr" + size + "_" + radius + "_" + C(fill) + "_" + C(border) + "_" + borderWidth;
            Sprite cached;
            if (SpriteCache.TryGetValue(key, out cached) && cached != null) return cached;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = size * 0.5f;
            float r = Mathf.Min(radius, half - 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - half;
                    float py = y + 0.5f - half;
                    float qx = Mathf.Abs(px) - (half - r);
                    float qy = Mathf.Abs(py) - (half - r);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                    float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
                    float distance = outside + inside - r; // negative inside the rounded rect
                    float alpha = Mathf.Clamp01(0.5f - distance);
                    Color color = fill;
                    if (borderWidth > 0 && distance > -borderWidth - 0.5f)
                    {
                        float borderBlend = Mathf.Clamp01(distance + borderWidth + 0.5f);
                        color = Color.Lerp(fill, border, borderBlend);
                    }
                    color.a *= alpha * fill.a;
                    tex.SetPixel(x, y, color);
                }
            }
            tex.Apply();
            float b = Mathf.Min(radius + 1, size * 0.5f - 1f);
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            SpriteCache[key] = sprite;
            return sprite;
        }

        public static Sprite Circle(int size)
        {
            string key = "circle" + size;
            Sprite cached;
            if (SpriteCache.TryGetValue(key, out cached) && cached != null) return cached;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude;
                    float a = Mathf.Clamp01(half - d - 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            SpriteCache[key] = sprite;
            return sprite;
        }

        /// <summary>Soft radial glow, white with alpha falloff. Tint with Image.color.</summary>
        public static Sprite Glow(int size = 64)
        {
            string key = "glow" + size;
            Sprite cached;
            if (SpriteCache.TryGetValue(key, out cached) && cached != null) return cached;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            SpriteCache[key] = sprite;
            return sprite;
        }

        /// <summary>Vertical two-colour gradient. Tint stays white so both colours stay accurate.</summary>
        public static Sprite VerticalGradient(int width, int height, Color bottom, Color top)
        {
            string key = "grad" + width + "x" + height + "_" + C(bottom) + "_" + C(top);
            Sprite cached;
            if (SpriteCache.TryGetValue(key, out cached) && cached != null) return cached;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < height; y++)
            {
                Color row = Color.Lerp(bottom, top, (float)y / Mathf.Max(1, height - 1));
                for (int x = 0; x < width; x++) tex.SetPixel(x, y, row);
            }
            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
            SpriteCache[key] = sprite;
            return sprite;
        }

        /// <summary>Diagonal scan-line overlay for the dark futuristic background. Low alpha.</summary>
        public static Sprite ScanLines(int size = 32)
        {
            string key = "scan" + size;
            Sprite cached;
            if (SpriteCache.TryGetValue(key, out cached) && cached != null) return cached;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool line = ((x + y) % 8) == 0;
                    tex.SetPixel(x, y, new Color(0.19f, 0.55f, 1f, line ? 0.07f : 0f));
                }
            }
            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            SpriteCache[key] = sprite;
            return sprite;
        }

        private static string C(Color c)
        {
            return Mathf.RoundToInt(c.r * 255f) + "-" + Mathf.RoundToInt(c.g * 255f) + "-" + Mathf.RoundToInt(c.b * 255f) + "-" + Mathf.RoundToInt(c.a * 255f);
        }

        // ------------------------------------------------------------------ AR marker

        /// <summary>
        /// Deterministic 6x6 fiducial pattern used for shared AR alignment. The same matrix is written to
        /// Resources/Markers/offgrid_marker.png by the editor setup script. Physical print size: 20 cm x 20 cm.
        /// </summary>
        private static readonly int[] MarkerBits =
        {
            1, 0, 1, 1, 0, 1,
            0, 1, 1, 0, 0, 1,
            1, 0, 0, 1, 0, 0,
            0, 1, 0, 0, 1, 1,
            1, 1, 0, 1, 0, 1,
            0, 0, 1, 1, 1, 0
        };

        public const int MarkerGrid = 6;
        public const float MarkerPhysicalSizeMeters = 0.20f;

        public static bool MarkerBit(int col, int row)
        {
            if (col < 0 || row < 0 || col >= MarkerGrid || row >= MarkerGrid) return false;
            return MarkerBits[row * MarkerGrid + col] != 0;
        }

        /// <summary>
        /// Draws the marker: white quiet zone, black frame, white inner border, 6x6 data cells and four
        /// black corner squares for orientation. The texture is generated so no binary asset is needed at runtime.
        /// </summary>
        public static Texture2D CreateMarkerTexture(int size = 512)
        {
            if (_marker != null) return _marker;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            Color white = new Color(0.96f, 0.97f, 0.98f, 1f);
            Color black = new Color(0.04f, 0.05f, 0.07f, 1f);
            Color blue = new Color(0.18f, 0.55f, 1f, 1f);

            const float quiet = 0.08f;   // white margin
            const float frame = 0.04f;   // black frame
            const float inner = 0.02f;   // white inner border
            float dataStart = quiet + frame + inner;
            float dataSpan = 1f - dataStart * 2f;
            float cell = dataSpan / MarkerGrid;

            for (int y = 0; y < size; y++)
            {
                // Texture rows are bottom-up; normalise to top-down grid coordinates.
                float v = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    Color c = white;
                    bool inFrame = u >= quiet && u <= 1f - quiet && v >= quiet && v <= 1f - quiet;
                    bool inOuterBlack = inFrame && (u < quiet + frame || u > 1f - quiet - frame || v < quiet + frame || v > 1f - quiet - frame);
                    bool inData = u >= dataStart && u <= 1f - dataStart && v >= dataStart && v <= 1f - dataStart;
                    if (inOuterBlack) c = black;
                    else if (inData)
                    {
                        int col = Mathf.Clamp((int)((u - dataStart) / cell), 0, MarkerGrid - 1);
                        int row = Mathf.Clamp((int)((1f - v - dataStart) / cell), 0, MarkerGrid - 1); // top-down row
                        c = MarkerBit(col, row) ? black : white;
                        // Orientation corners: inner 1/3 of the four data corners tinted blue on white cells.
                        bool corner = (col <= 1 || col >= MarkerGrid - 2) && (row <= 1 || row >= MarkerGrid - 2);
                        if (corner && !MarkerBit(col, row))
                        {
                            float cu = (u - dataStart) / cell - col;
                            float cv = (1f - v - dataStart) / cell - row;
                            if (cu > 0.3f && cu < 0.7f && cv > 0.3f && cv < 0.7f) c = blue;
                        }
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            _marker = tex;
            return tex;
        }

        /// <summary>Returns the marker texture as a Sprite for display inside the game (marker board, lobby help).</summary>
        public static Sprite MarkerSprite()
        {
            string key = "marker";
            Sprite cached;
            if (SpriteCache.TryGetValue(key, out cached) && cached != null) return cached;
            Texture2D tex = CreateMarkerTexture(512);
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            SpriteCache[key] = sprite;
            return sprite;
        }
    }
}
