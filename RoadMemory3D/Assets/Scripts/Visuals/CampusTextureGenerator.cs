using UnityEngine;

namespace RoadMemory.Visuals
{
    /// <summary>
    /// Generates stylised procedural Texture2Ds for VIT Vellore roads, ground, and reference-based building facades.
    /// </summary>
    public static class CampusTextureGenerator
    {
        public static Texture2D CreateAsphaltRoadTexture(bool withCenterLine)
        {
            const int w = 64;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = withCenterLine ? "Tex_AsphaltMain" : "Tex_AsphaltInternal",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
            };

            var rng = new System.Random(101);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float n = ((float)rng.NextDouble() - 0.5f) * 0.04f;
                    Color c = new Color(0.18f + n, 0.19f + n, 0.22f + n, 1f);
                    if (x <= 2 || x >= w - 3) c = new Color(0.88f, 0.89f, 0.90f, 1f);
                    else if (withCenterLine && x >= w / 2 - 1 && x <= w / 2 + 1 && (y % 32) < 18)
                        c = new Color(0.95f, 0.80f, 0.25f, 1f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreatePaverTexture()
        {
            const int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true)
            {
                name = "Tex_PedestrianPavers",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
            };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    bool mortar = (y % 8 == 0) || ((x + (y / 8) * 4) % 8 == 0);
                    Color c = mortar
                        ? new Color(0.55f, 0.53f, 0.50f, 1f)
                        : (((x / 8 + y / 8) % 2 == 0) ? new Color(0.72f, 0.68f, 0.63f, 1f) : new Color(0.66f, 0.62f, 0.58f, 1f));
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateGrassTexture(Color baseColor, string texName)
        {
            const int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true)
            {
                name = texName,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
            };
            var rng = new System.Random(texName.GetHashCode());
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = ((float)rng.NextDouble() - 0.5f) * 0.08f;
                    tex.SetPixel(x, y, new Color(Mathf.Clamp01(baseColor.r + d), Mathf.Clamp01(baseColor.g + d), Mathf.Clamp01(baseColor.b + d), 1f));
                }
            tex.Apply();
            return tex;
        }

        public static Texture2D CreateBuildingFacadeTexture(
            string texName,
            Color wallColor,
            Color trimColor,
            Color windowColor,
            bool curtainWall = false,
            bool horizontalRibbon = false,
            bool balconyRail = false,
            bool acousticFins = false,
            bool clerestoryOnly = false,
            bool greenAccentMullion = false
        )
        {
            const int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true)
            {
                name = texName,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
            };

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    Color c = wallColor;
                    bool floorBand = (y <= 2 || y >= s - 2);
                    bool pillar = (x <= 1 || x >= s - 2);

                    if (acousticFins)
                    {
                        c = (x % 8 <= 1) ? trimColor : wallColor;
                        if (floorBand) c = trimColor * 0.9f;
                    }
                    else if (clerestoryOnly)
                    {
                        if (y >= 22 && y <= 27 && x >= 3 && x <= s - 4) c = windowColor;
                        else if (floorBand || pillar) c = trimColor;
                    }
                    else if (floorBand || pillar)
                    {
                        c = (greenAccentMullion && pillar) ? new Color(0.24f, 0.52f, 0.28f, 1f) : trimColor;
                    }
                    else if (curtainWall)
                    {
                        bool mullion = (x % 8 == 0) || (y % 8 == 0);
                        c = mullion ? trimColor : windowColor;
                    }
                    else if (horizontalRibbon)
                    {
                        bool inRibbon = (y >= 9 && y <= 22);
                        bool mullion = (x % 8 == 0);
                        if (inRibbon) c = mullion ? trimColor : windowColor;
                    }
                    else
                    {
                        bool inWinY = (y >= 9 && y <= 23);
                        bool inWinX = (x >= 4 && x <= 12) || (x >= 19 && x <= 27);
                        if (balconyRail && y >= 4 && y <= 8)
                        {
                            c = (y == 8 || x % 4 == 0) ? trimColor * 0.78f : wallColor * 0.9f;
                        }
                        else if (inWinY && inWinX)
                        {
                            bool frame = (y == 9 || y == 23 || x == 4 || x == 12 || x == 19 || x == 27);
                            c = frame ? trimColor * 0.85f : windowColor;
                        }
                    }

                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
