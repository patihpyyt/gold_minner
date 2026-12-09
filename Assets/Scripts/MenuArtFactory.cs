using UnityEngine;

namespace TambangEmas
{
    public enum PlankVariant
    {
        Brass,
        Wood,
        Danger
    }

    /// <summary>
    /// Menghasilkan Sprite UI resolusi tajam yang meniru gaya low-poly tambang, bingkai kayu,
    /// lentera gantung, kristal biru, bongkahan emas, papan kayu berpinggiran kuningan, dan bintang.
    /// </summary>
    public static class MenuArtFactory
    {
        public static Sprite CreateSolidSprite(Color col)
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var pixels = new Color[16];
            for (int i = 0; i < 16; i++) pixels[i] = col;
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
        }

        public static Sprite CreateLowPolyCaveWallSprite(int w = 960, int h = 540)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color32[] buf = new Color32[w * h];

            int cols = 18;
            int rows = 10;
            Vector2[,] pts = new Vector2[cols + 1, rows + 1];
            var rng = new System.Random(20261209);

            for (int r = 0; r <= rows; r++)
            {
                for (int c = 0; c <= cols; c++)
                {
                    float fx = (float)c / cols;
                    float fy = (float)r / rows;
                    float jx = (c == 0 || c == cols) ? 0f : ((float)rng.NextDouble() - 0.5f) * (0.72f / cols);
                    float jy = (r == 0 || r == rows) ? 0f : ((float)rng.NextDouble() - 0.5f) * (0.72f / rows);
                    pts[c, r] = new Vector2((fx + jx) * w, (fy + jy) * h);
                }
            }

            Color[] browns =
            {
                new Color(0.11f, 0.085f, 0.075f),
                new Color(0.15f, 0.11f, 0.09f),
                new Color(0.19f, 0.14f, 0.105f),
                new Color(0.24f, 0.175f, 0.125f),
                new Color(0.14f, 0.105f, 0.085f),
                new Color(0.27f, 0.195f, 0.135f)
            };
            Color oliveGold = new Color(0.32f, 0.29f, 0.13f);
            Color tealSlate = new Color(0.12f, 0.28f, 0.35f);

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Vector2 p00 = pts[c, r];
                    Vector2 p10 = pts[c + 1, r];
                    Vector2 p01 = pts[c, r + 1];
                    Vector2 p11 = pts[c + 1, r + 1];

                    bool flip = ((r + c) % 2 == 0);
                    if (flip)
                    {
                        FillTriangle(buf, w, h, p00, p10, p11, PickFacetColor(rng, browns, oliveGold, tealSlate, (p00 + p10 + p11) / 3f, w, h));
                        FillTriangle(buf, w, h, p00, p11, p01, PickFacetColor(rng, browns, oliveGold, tealSlate, (p00 + p11 + p01) / 3f, w, h));
                    }
                    else
                    {
                        FillTriangle(buf, w, h, p00, p10, p01, PickFacetColor(rng, browns, oliveGold, tealSlate, (p00 + p10 + p01) / 3f, w, h));
                        FillTriangle(buf, w, h, p10, p11, p01, PickFacetColor(rng, browns, oliveGold, tealSlate, (p10 + p11 + p01) / 3f, w, h));
                    }
                }
            }

            tex.SetPixels32(buf);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }

        private static Color32 PickFacetColor(System.Random rng, Color[] browns, Color oliveGold, Color tealSlate, Vector2 center, int w, int h)
        {
            double roll = rng.NextDouble();
            Color baseCol = browns[rng.Next(browns.Length)];
            if (roll < 0.08) baseCol = Color.Lerp(baseCol, oliveGold, 0.72f);
            else if (roll < 0.14 && center.y < h * 0.65f) baseCol = Color.Lerp(baseCol, tealSlate, 0.78f);

            float nx = (center.x / w - 0.5f) * 2f;
            float ny = (center.y / h - 0.5f) * 2f;
            float vig = Mathf.Clamp01(1f - (nx * nx * 0.25f + ny * ny * 0.22f));
            return (Color32)(baseCol * Mathf.Lerp(0.62f, 1.05f, vig));
        }

        public static Sprite CreateLanternGlowSprite(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            Vector2 mid = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float maxR = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), mid) / maxR;
                    float a = 0f;
                    if (d < 0.42f) a = 0.22f;
                    else if (d < 0.70f) a = 0.12f;
                    else if (d < 0.98f) a = 0.05f;
                    tex.SetPixel(x, y, new Color(1f, 0.72f, 0.24f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        public static Sprite CreateLanternSprite(int w = 96, int h = 220)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            ClearTex(tex, w, h);

            Color iron = new Color(0.10f, 0.08f, 0.07f, 1f);
            Color brass = new Color(0.68f, 0.50f, 0.18f, 1f);
            Color glowCore = new Color(1f, 0.85f, 0.36f, 1f);
            Color glowWarm = new Color(0.96f, 0.62f, 0.16f, 1f);

            // Rantai/kabel gantung dari balok atas
            FillRect(tex, w / 2 - 2, 76, 4, h - 76, new Color(0.24f, 0.22f, 0.20f, 1f));
            // Tutup atas lentera
            FillRect(tex, 24, 68, w - 48, 10, iron);
            FillRect(tex, 32, 78, w - 64, 6, brass);
            // Kaca & cahaya lentera
            FillRect(tex, 28, 22, w - 56, 46, glowWarm);
            FillRect(tex, 34, 28, w - 68, 34, glowCore);
            // Jeruji lentera
            FillRect(tex, 26, 20, 5, 50, iron);
            FillRect(tex, w - 31, 20, 5, 50, iron);
            FillRect(tex, w / 2 - 2, 20, 4, 50, iron);
            // Dasar lentera
            FillRect(tex, 22, 12, w - 44, 10, iron);

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 1f));
        }

        public static Sprite CreateCrystalClusterSprite(int w = 260, int h = 240)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            Color32[] buf = new Color32[w * h];

            Color cDark = new Color(0.06f, 0.34f, 0.56f, 1f);
            Color cMid = new Color(0.14f, 0.58f, 0.84f, 1f);
            Color cBright = new Color(0.45f, 0.84f, 0.98f, 1f);
            Color cSpec = new Color(0.75f, 0.95f, 1f, 1f);

            DrawCrystalShard(buf, w, h, new Vector2(28, 0), new Vector2(72, 0), new Vector2(46, 130), cDark, cMid);
            DrawCrystalShard(buf, w, h, new Vector2(62, 0), new Vector2(126, 0), new Vector2(96, 228), cMid, cSpec);
            DrawCrystalShard(buf, w, h, new Vector2(114, 0), new Vector2(168, 0), new Vector2(146, 152), cDark, cBright);
            DrawCrystalShard(buf, w, h, new Vector2(160, 0), new Vector2(210, 0), new Vector2(190, 96), cMid, cBright);
            DrawCrystalShard(buf, w, h, new Vector2(198, 0), new Vector2(238, 0), new Vector2(222, 62), cDark, cMid);

            tex.SetPixels32(buf);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 0f));
        }

        private static void DrawCrystalShard(Color32[] buf, int w, int h, Vector2 leftBase, Vector2 rightBase, Vector2 tip, Color darkCol, Color lightCol)
        {
            Vector2 midBase = (leftBase + rightBase) * 0.5f;
            FillTriangle(buf, w, h, leftBase, midBase, tip, lightCol);
            FillTriangle(buf, w, h, midBase, rightBase, tip, darkCol);
        }

        public static Sprite CreateGoldNuggetClusterSprite(int w = 320, int h = 160)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            Color32[] buf = new Color32[w * h];

            Color gDark = new Color(0.68f, 0.44f, 0.08f, 1f);
            Color gMid = new Color(0.90f, 0.66f, 0.14f, 1f);
            Color gBright = new Color(1.00f, 0.85f, 0.34f, 1f);
            Color gLight = new Color(1.00f, 0.94f, 0.65f, 1f);

            DrawHexNugget(buf, w, h, new Vector2(46, 22), 24f, gDark, gMid, gBright);
            DrawHexNugget(buf, w, h, new Vector2(104, 48), 32f, gMid, gBright, gLight);
            DrawHexNugget(buf, w, h, new Vector2(166, 36), 44f, gDark, gBright, gLight);
            DrawHexNugget(buf, w, h, new Vector2(234, 28), 34f, gDark, gMid, gBright);
            DrawHexNugget(buf, w, h, new Vector2(276, 76), 24f, gMid, gBright, gLight);
            DrawHexNugget(buf, w, h, new Vector2(126, 16), 28f, gDark, gMid, gBright);
            DrawHexNugget(buf, w, h, new Vector2(204, 14), 24f, gDark, gMid, gLight);

            tex.SetPixels32(buf);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(1f, 0f));
        }

        private static void DrawHexNugget(Color32[] buf, int w, int h, Vector2 c, float r, Color dark, Color mid, Color bright)
        {
            Vector2[] pts = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float ang = (i * 60f + 15f) * Mathf.Deg2Rad;
                pts[i] = c + new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r * 0.88f);
            }
            Color[] cols = { bright, bright, mid, dark, dark, mid };
            for (int i = 0; i < 6; i++)
            {
                FillTriangle(buf, w, h, c, pts[i], pts[(i + 1) % 6], cols[i]);
            }
        }

        public static Sprite CreateWoodBeamSprite(int w = 128, int h = 64)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            Color woodTop = new Color(0.28f, 0.17f, 0.08f, 1f);
            Color woodBot = new Color(0.20f, 0.12f, 0.055f, 1f);
            Color edgeDark = new Color(0.09f, 0.05f, 0.02f, 1f);

            for (int y = 0; y < h; y++)
            {
                float t = (float)y / (h - 1);
                Color row = Color.Lerp(woodBot, woodTop, t);
                if (y < 4 || y >= h - 4) row = edgeDark;
                else if (y % 11 == 0) row *= 0.86f;
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, row);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(8, 8, 8, 8));
        }

        public static Sprite CreateSignboardSprite(int w = 160, int h = 160)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            Color brass = new Color(0.84f, 0.63f, 0.20f, 1f);
            Color darkRim = new Color(0.14f, 0.08f, 0.03f, 1f);
            Color woodTop = new Color(0.38f, 0.23f, 0.11f, 1f);
            Color woodBot = new Color(0.29f, 0.17f, 0.08f, 1f);

            int pad = 6;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool outer = (x < 2 || x >= w - 2 || y < 2 || y >= h - 2);
                    bool border = (x < pad || x >= w - pad || y < pad || y >= h - pad);
                    bool innerRim = (x == pad || x == w - pad - 1 || y == pad || y == h - pad - 1);

                    if (outer) tex.SetPixel(x, y, darkRim);
                    else if (border) tex.SetPixel(x, y, brass);
                    else if (innerRim) tex.SetPixel(x, y, darkRim);
                    else
                    {
                        float t = (float)y / (h - 1);
                        Color c = Color.Lerp(woodBot, woodTop, t);
                        if (y % 14 == 0) c *= 0.90f;
                        tex.SetPixel(x, y, c);
                    }
                }
            }

            // 4 paku keling emas di sudut papan
            Color rivetLight = new Color(0.98f, 0.84f, 0.38f, 1f);
            Color rivetDark = new Color(0.45f, 0.30f, 0.08f, 1f);
            DrawCircle(tex, 18, 18, 5, rivetDark, rivetLight);
            DrawCircle(tex, w - 19, 18, 5, rivetDark, rivetLight);
            DrawCircle(tex, 18, h - 19, 5, rivetDark, rivetLight);
            DrawCircle(tex, w - 19, h - 19, 5, rivetDark, rivetLight);

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(28, 28, 28, 28));
        }

        public static Sprite CreatePlankButtonSprite(PlankVariant variant, int w = 180, int h = 56)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };

            Color top, bot, border, rivetRim, rivetCenter;
            switch (variant)
            {
                case PlankVariant.Brass:
                    top = new Color(0.90f, 0.68f, 0.22f, 1f);
                    bot = new Color(0.76f, 0.54f, 0.14f, 1f);
                    border = new Color(0.16f, 0.10f, 0.03f, 1f);
                    rivetRim = new Color(0.28f, 0.18f, 0.05f, 1f);
                    rivetCenter = new Color(0.55f, 0.38f, 0.10f, 1f);
                    break;
                case PlankVariant.Danger:
                    top = new Color(0.50f, 0.14f, 0.12f, 1f);
                    bot = new Color(0.37f, 0.09f, 0.08f, 1f);
                    border = new Color(0.14f, 0.04f, 0.03f, 1f);
                    rivetRim = new Color(0.18f, 0.05f, 0.04f, 1f);
                    rivetCenter = new Color(0.32f, 0.10f, 0.08f, 1f);
                    break;
                default:
                    top = new Color(0.36f, 0.22f, 0.11f, 1f);
                    bot = new Color(0.26f, 0.15f, 0.07f, 1f);
                    border = new Color(0.11f, 0.06f, 0.02f, 1f);
                    rivetRim = new Color(0.12f, 0.07f, 0.03f, 1f);
                    rivetCenter = new Color(0.24f, 0.15f, 0.07f, 1f);
                    break;
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (x < 3 || x >= w - 3 || y < 3 || y >= h - 3)
                    {
                        tex.SetPixel(x, y, border);
                    }
                    else
                    {
                        float t = (float)y / (h - 1);
                        Color c = Color.Lerp(bot, top, t);
                        if (y == h - 4) c = Color.Lerp(c, Color.white, 0.15f);
                        if (y % 9 == 0) c *= 0.91f;
                        tex.SetPixel(x, y, c);
                    }
                }
            }

            DrawCircle(tex, 15, h / 2, 4, rivetRim, rivetCenter);
            DrawCircle(tex, w - 16, h / 2, 4, rivetRim, rivetCenter);

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(24, 12, 24, 12));
        }

        public static Sprite CreateStarSprite(bool filled, int size = 128)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            ClearTex(tex, size, size);

            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float outerR = size * 0.44f;
            float innerR = size * 0.19f;

            Vector2[] ring = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float r = (i % 2 == 0) ? outerR : innerR;
                float ang = (90f + i * 36f) * Mathf.Deg2Rad;
                ring[i] = center + new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r);
            }

            Color32[] buf = tex.GetPixels32();
            Color borderCol = filled ? new Color(0.68f, 0.45f, 0.08f, 1f) : new Color(0.45f, 0.34f, 0.14f, 1f);
            Color fillA = filled ? new Color(0.98f, 0.78f, 0.22f, 1f) : new Color(0.16f, 0.10f, 0.05f, 1f);
            Color fillB = filled ? new Color(0.86f, 0.62f, 0.12f, 1f) : new Color(0.12f, 0.08f, 0.04f, 1f);

            // Outer rim slightly larger
            Vector2[] rimRing = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                rimRing[i] = center + (ring[i] - center) * 1.07f;
            }
            for (int i = 0; i < 10; i++)
            {
                FillTriangle(buf, size, size, center, rimRing[i], rimRing[(i + 1) % 10], borderCol);
            }
            for (int i = 0; i < 10; i++)
            {
                FillTriangle(buf, size, size, center, ring[i], ring[(i + 1) % 10], (i % 2 == 0) ? fillA : fillB);
            }

            tex.SetPixels32(buf);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        public static Sprite CreateCircleSprite(int size, Color fill, Color rim)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            ClearTex(tex, size, size);
            DrawCircle(tex, size / 2, size / 2, size / 2 - 2, rim, fill);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        public static Sprite CreateChainSprite(int w = 24, int h = 90)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            ClearTex(tex, w, h);
            Color steel = new Color(0.62f, 0.66f, 0.72f, 1f);
            Color dark = new Color(0.22f, 0.24f, 0.28f, 1f);
            for (int y = 4; y < h - 4; y += 14)
            {
                FillRect(tex, w / 2 - 5, y, 10, 11, steel);
                FillRect(tex, w / 2 - 2, y + 3, 4, 5, dark);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }

        private static void ClearTex(Texture2D tex, int w, int h)
        {
            Color32[] clear = new Color32[w * h];
            tex.SetPixels32(clear);
        }

        private static void FillRect(Texture2D tex, int rx, int ry, int rw, int rh, Color col)
        {
            for (int y = Mathf.Max(0, ry); y < Mathf.Min(tex.height, ry + rh); y++)
            {
                for (int x = Mathf.Max(0, rx); x < Mathf.Min(tex.width, rx + rw); x++)
                {
                    tex.SetPixel(x, y, col);
                }
            }
        }

        private static void DrawCircle(Texture2D tex, int cx, int cy, int r, Color rimCol, Color fillCol)
        {
            for (int y = -r; y <= r; y++)
            {
                for (int x = -r; x <= r; x++)
                {
                    float d = Mathf.Sqrt(x * x + y * y);
                    if (d <= r)
                    {
                        int px = cx + x;
                        int py = cy + y;
                        if (px >= 0 && px < tex.width && py >= 0 && py < tex.height)
                            tex.SetPixel(px, py, (d > r - 1.7f) ? rimCol : fillCol);
                    }
                }
            }
        }

        private static void FillTriangle(Color32[] buf, int w, int h, Vector2 a, Vector2 b, Vector2 c, Color32 col)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));

            float area = Edge(a, b, c);
            if (Mathf.Abs(area) < 0.001f) return;

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float w0 = Edge(b, c, p);
                    float w1 = Edge(c, a, p);
                    float w2 = Edge(a, b, p);
                    if ((area > 0f && w0 >= -0.01f && w1 >= -0.01f && w2 >= -0.01f) ||
                        (area < 0f && w0 <= 0.01f && w1 <= 0.01f && w2 <= 0.01f))
                    {
                        buf[y * w + x] = col;
                    }
                }
            }
        }

        private static float Edge(Vector2 a, Vector2 b, Vector2 c)
        {
            return (c.x - a.x) * (b.y - a.y) - (c.y - a.y) * (b.x - a.x);
        }
    }
}
