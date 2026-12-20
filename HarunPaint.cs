using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace HarunShip
{
    /// Custom 8-color Mediterranean/Ottoman paint palette for Harun al-Rashid,
    /// plus high-contrast desaturated wood-grain base textures for painted*Mat so plank seams
    /// and grain stay crisp under every paint color, and dynamic 8-swatch row layout in ShipyardUI.
    internal static class HarunPaint
    {
        public static readonly Color[] Palette = new[]
        {
            Hex(0x145C46), // 0: Османский изумруд
            Hex(0x1E7E7A), // 1: Магрибская бирюза
            Hex(0x8C241E), // 2: Венецианский багряный
            Hex(0xA8482B), // 3: Терракота
            Hex(0xC78D24), // 4: Султанская охра / Шафран
            Hex(0xE6DEC8), // 5: Слоновая кость
            Hex(0x232120), // 6: Смоляной чёрный
            Hex(0x4E2C1B), // 7: Ливанский кедр
        };

        static readonly Dictionary<Texture, Texture2D> GrayCache = new Dictionary<Texture, Texture2D>();
        static readonly Dictionary<Texture, Texture2D> BumpCache = new Dictionary<Texture, Texture2D>();

        static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        /// Creates a cloned paintable material whose _MainTex is converted to a crisp high-contrast
        /// grayscale wood-grain texture (preserving plank seams, AO & _BumpMap) so _Color paints cleanly.
        /// If the source material has no _BumpMap (e.g. baked Mat_Xebec_Hull), synthesizes a matching
        /// tangent-space normal map from the grayscale wood grain so plank relief catches sunlight.
        public static Material MakePaintableMaterial(Material src)
        {
            var mat = new Material(src);
            var tex = src.GetTexture("_MainTex");
            if (tex != null)
            {
                Texture2D bump;
                var gray = GetGrayscaleCopy(tex, src.GetTexture("_BumpMap") == null, out bump);
                if (gray != null) mat.SetTexture("_MainTex", gray);
                if (bump != null && src.GetTexture("_BumpMap") == null)
                {
                    mat.SetTexture("_BumpMap", bump);
                    mat.SetFloat("_BumpScale", 0.85f);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }
            mat.color = Color.white;
            return mat;
        }

        static Texture2D GetGrayscaleCopy(Texture src, bool needBump, out Texture2D bumpOut)
        {
            bumpOut = null;
            Texture2D cached;
            if (GrayCache.TryGetValue(src, out cached) && cached != null)
            {
                if (needBump) BumpCache.TryGetValue(src, out bumpOut);
                return cached;
            }

            // Keep up to 2048px so fine plank seams on 4K baked hull atlases stay razor-sharp
            int w = Mathf.Min(src.width, 2048);
            int h = Mathf.Min(src.height, 2048);
            if (w <= 0 || h <= 0) return null;

            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(w, h, TextureFormat.RGBA32, true, false);
                copy.name = src.name + "_paintgray";
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);

                var px = copy.GetPixels32();
                int n = px.Length;
                // Compute mean and std ONLY on non-black content pixels (ignore dark UV atlas padding!)
                double sum = 0.0;
                double sumSq = 0.0;
                int valid = 0;
                for (int i = 0; i < n; i++)
                {
                    var c = px[i];
                    double lum = (0.299 * c.r + 0.587 * c.g + 0.114 * c.b) / 255.0;
                    if (lum < 0.04) continue;
                    sum += lum;
                    sumSq += lum * lum;
                    valid++;
                }
                float mean = valid > 0 ? (float)(sum / valid) : 0.5f;
                float variance = valid > 0 ? Mathf.Max(0f, (float)(sumSq / valid) - mean * mean) : 0.01f;
                float std = Mathf.Max(0.025f, Mathf.Sqrt(variance));

                // Target: bright neutral wood (~0.82 mean) with strong visible plank seams & grain (target std ~0.18)
                float targetMean = 0.82f;
                float gain = Mathf.Clamp(0.18f / std, 1.8f, 4.5f);

                var heights = needBump ? new float[n] : null;
                for (int i = 0; i < n; i++)
                {
                    var c = px[i];
                    float lum = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                    float v = Mathf.Clamp(targetMean + (lum - mean) * gain, 0.22f, 1.0f);
                    if (heights != null) heights[i] = v;
                    byte b = (byte)Mathf.RoundToInt(v * 255f);
                    px[i] = new Color32(b, b, b, 255);
                }
                copy.SetPixels32(px);
                copy.Apply(true, true);
                copy.wrapMode = src.wrapMode;
                copy.anisoLevel = Mathf.Max(src.anisoLevel, 8);
                GrayCache[src] = copy;

                if (needBump && heights != null)
                {
                    var bump = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
                    bump.name = src.name + "_paintbump";
                    var bpx = new Color32[n];
                    const float strength = 2.6f;
                    for (int y = 0; y < h; y++)
                    {
                        int ym = y > 0 ? y - 1 : 0;
                        int yp = y < h - 1 ? y + 1 : h - 1;
                        int row = y * w;
                        int rowM = ym * w;
                        int rowP = yp * w;
                        for (int x = 0; x < w; x++)
                        {
                            int xm = x > 0 ? x - 1 : 0;
                            int xp = x < w - 1 ? x + 1 : w - 1;
                            float dx = (heights[row + xp] - heights[row + xm]) * strength;
                            float dy = (heights[rowP + x] - heights[rowM + x]) * strength;
                            float invLen = 1f / Mathf.Sqrt(dx * dx + dy * dy + 1f);
                            byte nx = (byte)Mathf.RoundToInt((-dx * invLen * 0.5f + 0.5f) * 255f);
                            byte ny = (byte)Mathf.RoundToInt((-dy * invLen * 0.5f + 0.5f) * 255f);
                            byte nz = (byte)Mathf.RoundToInt((invLen * 0.5f + 0.5f) * 255f);
                            // Unity DXTnm / unpacked Standard normal map expects (x, y, z, x)
                            bpx[row + x] = new Color32(nx, ny, nz, nx);
                        }
                    }
                    bump.SetPixels32(bpx);
                    bump.Apply(true, true);
                    bump.wrapMode = src.wrapMode;
                    bump.anisoLevel = Mathf.Max(src.anisoLevel, 8);
                    BumpCache[src] = bump;
                    bumpOut = bump;
                }

                return copy;
            }
            catch
            {
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }

    [HarmonyPatch(typeof(ShipyardUI), "UpdatePaintColorButtons")]
    internal static class HarunShipyardPaintButtonsPatch
    {
        static readonly FieldInfo ButtonsField = AccessTools.Field(typeof(ShipyardUI), "paintColorButtons");

        class RowState
        {
            public readonly List<ShipyardButton> orig = new List<ShipyardButton>();
            public readonly List<Vector3> origPos = new List<Vector3>();
            public readonly List<Vector3> origScale = new List<Vector3>();
            public readonly List<ShipyardButton> extras = new List<ShipyardButton>();
            public bool harunLayout;
        }

        static readonly Dictionary<ShipyardUI, Dictionary<int, RowState>> UiRows = new Dictionary<ShipyardUI, Dictionary<int, RowState>>();

        static Dictionary<int, RowState> GetRows(ShipyardUI ui, ShipyardButton[] buttons)
        {
            Dictionary<int, RowState> rows;
            if (UiRows.TryGetValue(ui, out rows)) return rows;

            rows = new Dictionary<int, RowState>();
            foreach (var btn in buttons)
            {
                if (!btn || btn.index2 < 0) continue;
                RowState rs;
                if (!rows.TryGetValue(btn.index, out rs))
                {
                    rs = new RowState();
                    rows[btn.index] = rs;
                }
                rs.orig.Add(btn);
            }
            foreach (var kv in rows)
            {
                var rs = kv.Value;
                rs.orig.Sort((a, b) => a.index2.CompareTo(b.index2));
                foreach (var b in rs.orig)
                {
                    rs.origPos.Add(b.transform.localPosition);
                    rs.origScale.Add(b.transform.localScale);
                }
                // Clone extra buttons for palette indices beyond vanilla row count (e.g. 6, 7)
                int origCount = rs.orig.Count;
                if (origCount >= 2 && HarunPaint.Palette.Length > origCount)
                {
                    var template = rs.orig[origCount - 1];
                    for (int k = origCount; k < HarunPaint.Palette.Length; k++)
                    {
                        var cloneGo = Object.Instantiate(template.gameObject, template.transform.parent);
                        cloneGo.name = template.gameObject.name + "_harun_" + k;
                        var cb = cloneGo.GetComponent<ShipyardButton>();
                        cb.index = template.index;
                        cb.index2 = k;
                        cb.function = template.function;
                        cloneGo.SetActive(false);
                        rs.extras.Add(cb);
                    }
                }
            }
            UiRows[ui] = rows;
            return rows;
        }

        static void Postfix(ShipyardUI __instance)
        {
            if (GameState.currentShipyard == null) return;
            var buttons = ButtonsField != null ? ButtonsField.GetValue(__instance) as ShipyardButton[] : null;
            if (buttons == null) return;

            bool isHarun = ShipLoader.Boat != null && GameState.currentShipyard.GetCurrentBoat() == ShipLoader.Boat;
            var rows = GetRows(__instance, buttons);

            foreach (var kv in rows)
            {
                var rs = kv.Value;
                int origN = rs.orig.Count;
                if (origN < 2) continue;

                if (isHarun)
                {
                    int total = HarunPaint.Palette.Length;
                    // Original row span from outer edge of button[0] to outer edge of button[origN-1]
                    Vector3 p0 = rs.origPos[0];
                    Vector3 pLast = rs.origPos[origN - 1];
                    Vector3 stepOrig = (pLast - p0) / (origN - 1);
                    Vector3 rowStart = p0 - stepOrig * 0.5f;
                    Vector3 rowSpan = stepOrig * origN;
                    Vector3 stepNew = rowSpan / total;
                    float widthRatio = (float)origN / total;

                    // Determine which local axis corresponds to the row direction (usually X)
                    Vector3 dirLocal = stepOrig.normalized;
                    bool alongX = Mathf.Abs(dirLocal.x) >= Mathf.Abs(dirLocal.y) && Mathf.Abs(dirLocal.x) >= Mathf.Abs(dirLocal.z);
                    bool alongZ = !alongX && Mathf.Abs(dirLocal.z) >= Mathf.Abs(dirLocal.y);

                    for (int i = 0; i < total; i++)
                    {
                        ShipyardButton btn = i < origN ? rs.orig[i] : rs.extras[i - origN];
                        if (!btn) continue;
                        Vector3 baseS = rs.origScale[Mathf.Min(i, origN - 1)];
                        Vector3 newS = alongX ? new Vector3(baseS.x * widthRatio, baseS.y, baseS.z)
                                     : alongZ ? new Vector3(baseS.x, baseS.y, baseS.z * widthRatio)
                                              : new Vector3(baseS.x, baseS.y * widthRatio, baseS.z);
                        btn.transform.localPosition = rowStart + stepNew * (i + 0.5f);
                        btn.transform.localScale = newS;
                        var r = btn.GetComponent<Renderer>();
                        if (r && r.material) r.material.color = HarunPaint.Palette[i];
                        btn.gameObject.SetActive(true);
                    }
                    rs.harunLayout = true;
                }
                else if (rs.harunLayout)
                {
                    // Restore vanilla button positions/scales and hide extra Harun buttons
                    for (int i = 0; i < origN; i++)
                    {
                        if (!rs.orig[i]) continue;
                        rs.orig[i].transform.localPosition = rs.origPos[i];
                        rs.orig[i].transform.localScale = rs.origScale[i];
                    }
                    for (int i = 0; i < rs.extras.Count; i++)
                        if (rs.extras[i]) rs.extras[i].gameObject.SetActive(false);
                    rs.harunLayout = false;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Shipyard), "ChangeCustomColor")]
    internal static class HarunShipyardChangeColorPatch
    {
        static readonly FieldInfo CurrentShipField = AccessTools.Field(typeof(Shipyard), "currentShip");
        static readonly MethodInfo UpdateOrderMethod = AccessTools.Method(typeof(Shipyard), "UpdateOrder");

        static bool Prefix(Shipyard __instance, int partIndex, int buttonIndex)
        {
            if (ShipLoader.Boat == null || buttonIndex < 0) return true;
            var ship = CurrentShipField != null ? CurrentShipField.GetValue(__instance) as GameObject : null;
            if (ship != ShipLoader.Boat) return true;
            if (buttonIndex >= HarunPaint.Palette.Length) return false;

            var bcc = ship.GetComponent<BoatCustomColors>();
            if (bcc) bcc.ApplyColor(partIndex, buttonIndex);
            if (UpdateOrderMethod != null) UpdateOrderMethod.Invoke(__instance, null);
            return false;
        }
    }

    [HarmonyPatch(typeof(BoatCustomColors), "ApplyPartColor")]
    internal static class HarunApplyPartColorPatch
    {
        static void Postfix(BoatCustomColors __instance, int colorIndex, Material paintedMat)
        {
            if (ShipLoader.Boat == null || __instance.gameObject != ShipLoader.Boat) return;
            if (paintedMat == null || colorIndex < 0 || colorIndex >= HarunPaint.Palette.Length) return;
            paintedMat.color = HarunPaint.Palette[colorIndex];
        }
    }

    [HarmonyPatch(typeof(BoatCustomColors), "ApplyMainHullColor")]
    internal static class HarunApplyMainHullColorPatch
    {
        static void Postfix(BoatCustomColors __instance, int colorIndex)
        {
            if (ShipLoader.Boat == null || __instance.gameObject != ShipLoader.Boat) return;
            if (__instance.paintedMainHullMat == null || colorIndex < 0 || colorIndex >= HarunPaint.Palette.Length) return;
            __instance.paintedMainHullMat.color = HarunPaint.Palette[colorIndex];
        }
    }
}
