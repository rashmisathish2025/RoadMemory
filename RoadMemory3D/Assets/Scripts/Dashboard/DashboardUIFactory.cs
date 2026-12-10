using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace RoadMemory.Dashboard
{
    public enum DashboardFontWeight
    {
        Regular,
        Medium,
        Bold
    }

    /// <summary>
    /// Native Unity UI builders & crisp static-TTF Roboto SDF TextMeshPro system
    /// styled to match a modern dark-navy fleet-monitoring digital twin interface.
    /// </summary>
    public static class DashboardUIFactory
    {
        public static readonly Color BgDark = new Color(0.043f, 0.071f, 0.125f, 0.97f);       // #0B1220
        public static readonly Color CardBg = new Color(0.082f, 0.122f, 0.188f, 0.99f);       // #151F30
        public static readonly Color CardSubBg = new Color(0.055f, 0.086f, 0.141f, 1.00f);    // #0E1624
        public static readonly Color CardBorder = new Color(0.133f, 0.827f, 0.933f, 0.22f);
        public static readonly Color CyanAccent = new Color(0.133f, 0.827f, 0.933f, 1.00f);   // #22D3EE
        public static readonly Color BlueAccent = new Color(0.231f, 0.510f, 0.965f, 1.00f);   // #3B82F6
        public static readonly Color GreenOnline = new Color(0.133f, 0.773f, 0.369f, 1.00f);  // #22C55E
        public static readonly Color AmberWarn = new Color(0.961f, 0.620f, 0.043f, 1.00f);    // #F59E0B
        public static readonly Color RedRisk = new Color(0.937f, 0.267f, 0.267f, 1.00f);      // #EF4444
        public static readonly Color TextPrimary = new Color(0.945f, 0.961f, 0.976f, 1.00f);  // #F1F5F9
        public static readonly Color TextMuted = new Color(0.580f, 0.639f, 0.722f, 1.00f);    // #94A3B8

        private static Sprite _roundedSprite;
        private static Sprite _ringSprite;
        private static TMP_FontAsset _fontRegular;
        private static TMP_FontAsset _fontMedium;
        private static TMP_FontAsset _fontBold;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            _roundedSprite = null;
            _ringSprite = null;
            _fontRegular = null;
            _fontMedium = null;
            _fontBold = null;
        }

        public static TMP_FontAsset GetFont(DashboardFontWeight weight = DashboardFontWeight.Regular)
        {
            switch (weight)
            {
                case DashboardFontWeight.Bold:
                    if (_fontBold == null) _fontBold = CreateSharpSdfFont("Fonts/Roboto-Bold", "Roboto_Bold_TMP");
                    return _fontBold ?? GetFont(DashboardFontWeight.Regular);
                case DashboardFontWeight.Medium:
                    if (_fontMedium == null) _fontMedium = CreateSharpSdfFont("Fonts/Roboto-Medium", "Roboto_Medium_TMP");
                    return _fontMedium ?? GetFont(DashboardFontWeight.Regular);
                default:
                    if (_fontRegular == null) _fontRegular = CreateSharpSdfFont("Fonts/Roboto-Regular", "Roboto_Regular_TMP");
                    return _fontRegular;
            }
        }

        private static TMP_FontAsset CreateSharpSdfFont(string resourcePath, string assetName)
        {
            Font ttf = Resources.Load<Font>(resourcePath);
            if (ttf == null) return TMP_Settings.defaultFontAsset;

            TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(
                ttf, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true
            );
            if (fa != null)
            {
                fa.name = assetName;
                if (fa.atlasTextures != null)
                {
                    foreach (var tex in fa.atlasTextures)
                    {
                        if (tex != null)
                        {
                            tex.filterMode = FilterMode.Bilinear;
                            tex.anisoLevel = 4;
                        }
                    }
                }
                if (fa.material != null)
                {
                    var fullSdf = Shader.Find("TextMeshPro/Distance Field");
                    if (fullSdf != null) fa.material.shader = fullSdf;
                    if (fa.material.HasProperty(ShaderUtilities.ID_Sharpness))
                        fa.material.SetFloat(ShaderUtilities.ID_Sharpness, 0.25f);
                }
                if (TMP_Settings.defaultFontAsset != null)
                {
                    fa.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };
                }
            }
            return fa;
        }

        public static Sprite GetRoundedSprite()
        {
            if (_roundedSprite != null) return _roundedSprite;
            int size = 64;
            float r = 10f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x < r ? r - x : (x >= size - r ? x - (size - r - 1f) : 0f);
                    float dy = y < r ? r - y : (y >= size - r ? y - (size - r - 1f) : 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(r + 0.5f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            int b = 12;
            _roundedSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            return _roundedSprite;
        }

        public static Sprite GetRingSprite()
        {
            if (_ringSprite != null) return _ringSprite;
            int size = 128;
            float outer = size * 0.46f;
            float inner = size * 0.34f;
            float center = size * 0.5f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    float alpha = Mathf.Clamp01(outer + 0.5f - d) * Mathf.Clamp01(d - inner + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            _ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _ringSprite;
        }

        public static RectTransform CreatePanel(Transform parent, string name, Color color, bool rounded = true, bool withBorder = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            if (rounded)
            {
                img.sprite = GetRoundedSprite();
                img.type = Image.Type.Sliced;
            }
            if (withBorder)
            {
                var ol = go.AddComponent<Outline>();
                ol.effectColor = CardBorder;
                ol.effectDistance = new Vector2(1f, -1f);
            }
            return go.GetComponent<RectTransform>();
        }

        public static TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            string text,
            float size,
            Color color,
            DashboardFontWeight weight = DashboardFontWeight.Regular,
            TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            var font = GetFont(weight);
            if (font != null)
            {
                tmp.font = font;
                if (font.material != null) tmp.fontSharedMaterial = font.material;
            }
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.fontStyle = FontStyles.Normal;
            tmp.extraPadding = true;
            tmp.characterSpacing = 0f;
            tmp.wordSpacing = 0f;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Truncate;
            return tmp;
        }

        public static Button CreateButton(
            Transform parent,
            string name,
            string label,
            Color bgColor,
            Color textColor,
            float fontSize = 14.5f,
            DashboardFontWeight weight = DashboardFontWeight.Medium)
        {
            var rt = CreatePanel(parent, name, bgColor, true);
            var btn = rt.gameObject.AddComponent<Button>();
            var cols = btn.colors;
            cols.highlightedColor = Color.Lerp(bgColor, CyanAccent, 0.22f);
            cols.pressedColor = Color.Lerp(bgColor, BlueAccent, 0.38f);
            btn.colors = cols;

            var tmp = CreateText(rt, "Label", label, fontSize, textColor, weight, TextAlignmentOptions.Center);
            Stretch(tmp.rectTransform, 6f, 2f);
            return btn;
        }

        public static void Stretch(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        public static RectTransform CreateCard(Transform parent, string name, string title)
        {
            var card = CreatePanel(parent, name, CardBg, true, withBorder: true);
            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 10, 10);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            if (!string.IsNullOrEmpty(title))
            {
                var header = CreateText(card, "CardTitle", title, 15.5f, CyanAccent, DashboardFontWeight.Medium);
                var le = header.gameObject.AddComponent<LayoutElement>();
                le.minHeight = 21f;
                le.preferredHeight = 21f;
                le.flexibleHeight = 0f;
            }
            return card;
        }

        public static TextMeshProUGUI AddKeyValueRow(Transform parent, string key, string initialVal = "--")
        {
            var row = new GameObject($"Row_{key}", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(parent, false);
            var hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.spacing = 8f;
            var rowLe = row.AddComponent<LayoutElement>();
            rowLe.minHeight = 22f;
            rowLe.preferredHeight = 22f;
            rowLe.flexibleHeight = 0f;

            var kTmp = CreateText(row.transform, "Key", key, 13.5f, TextMuted, DashboardFontWeight.Medium);
            var kLe = kTmp.gameObject.AddComponent<LayoutElement>();
            kLe.preferredWidth = 148f;

            var vTmp = CreateText(row.transform, "Val", initialVal, 14.5f, TextPrimary, DashboardFontWeight.Medium, TextAlignmentOptions.Right);
            var vLe = vTmp.gameObject.AddComponent<LayoutElement>();
            vLe.flexibleWidth = 1f;
            return vTmp;
        }
    }
}
