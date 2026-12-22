using System;
using UnityEngine;

namespace DodgeCounter.Presentation
{
    /// <summary>
    /// Placeholder art generated at runtime so the prototype is fully playable with zero imported assets.
    /// Replace with real sprites later; nothing in gameplay depends on these.
    /// </summary>
    public static class ProceduralSprites
    {
        private static Sprite squareCenter, squareTop, squareBottom, circle, softCircle, ring, triangle, slash;
        private static Material spriteMaterial;

        /// <summary>White square, pivot centre. 1 world unit at scale 1.</summary>
        public static Sprite Square => squareCenter ??= Make(Solid(8, 8), new Vector2(0.5f, 0.5f), 8, FilterMode.Point);
        /// <summary>White square, pivot top-centre (limbs hanging from a joint).</summary>
        public static Sprite SquareTop => squareTop ??= Make(Solid(8, 8), new Vector2(0.5f, 1f), 8, FilterMode.Point);
        /// <summary>White square, pivot bottom-centre (torsos, blades).</summary>
        public static Sprite SquareBottom => squareBottom ??= Make(Solid(8, 8), new Vector2(0.5f, 0f), 8, FilterMode.Point);
        public static Sprite Circle => circle ??= Make(Shape(32, (x, y) => Disc(x, y, 0.48f, 0.04f)), new Vector2(0.5f, 0.5f), 32, FilterMode.Bilinear);
        public static Sprite SoftCircle => softCircle ??= Make(Shape(32, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Radius(x, y) / 0.5f), 1.8f)), new Vector2(0.5f, 0.5f), 32, FilterMode.Bilinear);
        public static Sprite Ring => ring ??= Make(Shape(64, (x, y) => { float r = Radius(x, y); return Mathf.Clamp01(1f - Mathf.Abs(r - 0.45f) / 0.035f); }), new Vector2(0.5f, 0.5f), 64, FilterMode.Bilinear);
        /// <summary>Arrow head pointing right.</summary>
        public static Sprite Triangle => triangle ??= Make(Shape(32, (x, y) => { float ax = x + 0.5f; return (ax >= 0.05f && Mathf.Abs(y) <= (0.95f - ax) * 0.55f) ? 1f : 0f; }), new Vector2(0.5f, 0.5f), 32, FilterMode.Bilinear);
        /// <summary>Crescent used for sword slash arcs.</summary>
        public static Sprite Slash => slash ??= Make(Shape(64, (x, y) =>
        {
            float outer = Disc(x, y, 0.48f, 0.03f);
            float inner = Disc(x - 0.12f, y + 0.08f, 0.44f, 0.03f);
            return Mathf.Clamp01(outer - inner);
        }), new Vector2(0.5f, 0.5f), 64, FilterMode.Bilinear);

        /// <summary>Default sprite material (used for TrailRenderers / LineRenderers).</summary>
        public static Material SpriteMaterial
        {
            get
            {
                if (spriteMaterial != null) return spriteMaterial;
                var shader = Shader.Find("Sprites/Default");
                if (shader != null) spriteMaterial = new Material(shader);
                else
                {
                    var tmp = new GameObject("tmp").AddComponent<SpriteRenderer>();
                    spriteMaterial = tmp.sharedMaterial;
                    UnityEngine.Object.Destroy(tmp.gameObject);
                }
                return spriteMaterial;
            }
        }

        private static float Radius(float x, float y) => Mathf.Sqrt(x * x + y * y);

        private static float Disc(float x, float y, float r, float soft)
        {
            return Mathf.Clamp01((r - Radius(x, y)) / soft);
        }

        private static Texture2D Solid(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        /// <summary>f(x,y) with x,y in [-0.5, 0.5] returns alpha.</summary>
        private static Texture2D Shape(int size, Func<float, float, float> alpha)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = (x + 0.5f) / size - 0.5f;
                float fy = (y + 0.5f) / size - 0.5f;
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(fx, fy)));
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        private static Sprite Make(Texture2D tex, Vector2 pivot, float ppu, FilterMode filter)
        {
            tex.filterMode = filter;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu);
        }

        /// <summary>Creates a pixel-art style dark forest backdrop (fog, layered pine silhouettes, snow-dusted ground).</summary>
        public static Sprite ForestBackground(int width, int height, int seed)
        {
            var rng = new System.Random(seed);
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[width * height];

            Color skyTop = new Color(0.16f, 0.2f, 0.27f);
            Color skyBottom = new Color(0.42f, 0.47f, 0.52f);
            for (int y = 0; y < height; y++)
            {
                float t = (float)y / height;
                Color c = Color.Lerp(skyBottom, skyTop, Mathf.SmoothStep(0.25f, 1f, t));
                for (int x = 0; x < width; x++) px[y * width + x] = c;
            }

            // Three layers of pines, far (light, foggy) to near (dark).
            Color[] layerColors = { new Color(0.33f, 0.38f, 0.43f), new Color(0.22f, 0.27f, 0.32f), new Color(0.12f, 0.15f, 0.19f) };
            float[] baseLines = { 0.5f, 0.42f, 0.36f };
            for (int layer = 0; layer < 3; layer++)
            {
                int trees = 7 + layer * 3;
                for (int i = 0; i < trees; i++)
                {
                    int cx = (int)((i + (float)rng.NextDouble() * 0.8f) * width / trees);
                    int baseY = (int)(height * (baseLines[layer] + (float)rng.NextDouble() * 0.04f));
                    int h = (int)(height * (0.3f + layer * 0.08f + (float)rng.NextDouble() * 0.15f));
                    int halfW = (int)(width * (0.05f + layer * 0.015f + (float)rng.NextDouble() * 0.02f));
                    for (int y = 0; y < h; y++)
                    {
                        float k = 1f - (float)y / h;
                        // jagged tiers
                        float tier = 0.75f + 0.25f * Mathf.Abs(Mathf.Sin(y * 0.35f));
                        int w = Mathf.Max(1, (int)(halfW * k * tier));
                        for (int dx = -w; dx <= w; dx++) Put(px, width, height, cx + dx, baseY + y, layerColors[layer]);
                    }
                    for (int y = baseY - (int)(height * 0.4f); y < baseY; y++)
                        for (int dx = -1; dx <= 1; dx++) Put(px, width, height, cx + dx, y, layerColors[layer] * 0.9f);
                }
            }

            // Ground: dark, mottled, snow specks.
            int groundTop = (int)(height * 0.36f);
            for (int y = 0; y < groundTop; y++)
            for (int x = 0; x < width; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.09f, y * 0.09f);
                Color g = Color.Lerp(new Color(0.12f, 0.14f, 0.17f), new Color(0.25f, 0.28f, 0.32f), n);
                if (rng.NextDouble() < 0.025) g = new Color(0.55f, 0.6f, 0.65f);
                px[y * width + x] = g;
            }

            // Mist band.
            for (int y = 0; y < height; y++)
            {
                float m = Mathf.Exp(-Mathf.Pow((y - height * 0.45f) / (height * 0.06f), 2f)) * 0.35f;
                for (int x = 0; x < width; x++) px[y * width + x] = Color.Lerp(px[y * width + x], new Color(0.6f, 0.65f, 0.7f), m);
            }

            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), height / 16f);
        }

        private static void Put(Color[] px, int w, int h, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            px[y * w + x] = c;
        }
    }
}
