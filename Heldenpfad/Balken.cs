using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Heldenpfad
{
    /// <summary>
    /// Die Balken für Leben, Ausdauer und Eitr wachsen nur bis zu einem Höchstwert (Standard je 300).
    /// Darüber bleibt der Balken gleich lang, die Striche (je 25 Punkte einer) rücken enger zusammen.
    /// Gilt für alle Charaktere; Valheim zeichnet 32 Pixel pro 25 Punkte.
    /// </summary>
    static class Balken
    {
        const float PxPerPoint = 32f / 25f;
        static readonly AccessTools.FieldRef<GuiBar, RectTransform> s_bar = AccessTools.FieldRefAccess<GuiBar, RectTransform>("m_bar");

        sealed class State
        {
            public readonly List<GuiBar> TiledBars = new List<GuiBar>();
            public readonly List<RectTransform> Overlays = new List<RectTransform>();
            public readonly List<(Transform T, int Axis, Vector3 Orig)> Texts = new List<(Transform, int, Vector3)>();
            public readonly Dictionary<RectTransform, Vector2> OrigSize = new Dictionary<RectTransform, Vector2>();
            public float LastFactor = 1f, LastSize = -1f;
        }
        static readonly Dictionary<RectTransform, State> s_states = new Dictionary<RectTransform, State>();

        /// <summary>Kürzt die Breite auf den Höchstwert; gibt zurück, wie viel enger die Striche werden müssen.</summary>
        internal static float Cap(ref float size, float maxPoints)
        {
            float full = Mathf.Ceil(size), capPx = maxPoints * PxPerPoint;
            if (maxPoints <= 0f || full <= capPx) return 1f;
            size = capPx;
            return full / capPx;
        }

        /// <summary>Nach dem Vanilla-Code: gekachelte Bilder (die Striche) breiter ziehen und wieder auf die Balkenlänge stauchen.</summary>
        internal static void Ticks(string label, RectTransform root, float size, float factor, params GuiBar[] bars)
        {
            if (root == null) return;
            if (!s_states.TryGetValue(root, out var st)) s_states[root] = st = Scan(label, root, bars);

            // Füllbalken: die volle Breite rechnen lassen, dann auf die gekappte Länge stauchen.
            foreach (var bar in st.TiledBars)
            {
                if (bar == null) continue;
                bar.SetWidth(size * factor);
                var rt = s_bar(bar);
                if (rt != null && !Mathf.Approximately(rt.localScale.x, 1f / factor)) rt.localScale = new Vector3(1f / factor, 1f, 1f);
            }
            // Zahlen und andere Nicht-Bilder im gestauchten Balken wieder auf normale Breite bringen.
            // Der Text kann gedreht sein (der Lebensbalken steht senkrecht), daher die Achse, die längs zum Balken liegt.
            foreach (var (t, axis, orig) in st.Texts)
            {
                if (t == null) continue;
                var want = orig;
                want[axis] *= factor;
                if (t.localScale != want) t.localScale = want;
            }

            if (Mathf.Approximately(factor, st.LastFactor) && Mathf.Approximately(size, st.LastSize)) return;
            st.LastFactor = factor;
            st.LastSize = size;
            foreach (var rt in st.Overlays)
            {
                if (rt == null) continue;
                rt.localScale = Vector3.one;
                rt.sizeDelta = st.OrigSize[rt];
                if (factor <= 1f) continue;
                rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, rt.rect.width * factor);
                rt.localScale = new Vector3(1f / factor, 1f, 1f);
            }
        }

        static State Scan(string label, RectTransform root, GuiBar[] bars)
        {
            var st = new State();
            var barRoots = new HashSet<Transform>();
            foreach (var bar in bars)
            {
                var rt = bar != null ? s_bar(bar) : null;
                if (rt == null) continue;
                barRoots.Add(rt);
                bool tiled = false;
                foreach (var img in rt.GetComponentsInChildren<Image>(true))
                    if (img.type == Image.Type.Tiled) { tiled = true; break; }
                if (!tiled) continue;
                st.TiledBars.Add(bar);
                var found = new HashSet<Transform>();
                foreach (var g in rt.GetComponentsInChildren<Graphic>(true))
                    if (!(g is Image) && g.transform != rt) found.Add(g.transform);
                foreach (var t in found)
                    if (!UnderAny(t.parent, found))
                    {
                        var along = t.InverseTransformDirection(rt.TransformDirection(Vector3.right));
                        int axis = Mathf.Abs(along.y) > Mathf.Abs(along.x) ? 1 : 0;
                        st.Texts.Add((t, axis, t.localScale));
                    }
            }
            foreach (var img in root.GetComponentsInChildren<Image>(true))
            {
                if (img.type != Image.Type.Tiled || UnderAny(img.transform, barRoots)) continue;
                var rt = img.rectTransform;
                st.Overlays.Add(rt);
                st.OrigSize[rt] = rt.sizeDelta;
            }

            // Einmal ins Log, damit sich nachprüfen lässt, welche Bilder die Striche sind.
            var sb = new StringBuilder($"Balken {label}: {st.TiledBars.Count} gekachelte Füllbalken, {st.Overlays.Count} gekachelte Überlagerungen, {st.Texts.Count} Texte im Balken");
            foreach (var x in st.Texts) sb.Append($"\n   Text {Path(x.T, root)} (Achse {(x.Axis == 0 ? "x" : "y")})");
            foreach (var img in root.GetComponentsInChildren<Image>(true))
                sb.Append($"\n   {Path(img.transform, root)} [{img.type}, {(img.sprite ? img.sprite.name : "-")}, Pivot {img.rectTransform.pivot}]");
            Plugin.Log.LogInfo(sb.ToString());
            return st;
        }

        static bool UnderAny(Transform t, HashSet<Transform> roots)
        {
            for (; t != null; t = t.parent) if (roots.Contains(t)) return true;
            return false;
        }

        static string Path(Transform t, Transform root)
        {
            string p = t.name;
            for (t = t.parent; t != null && t != root.parent; t = t.parent) p = t.name + "/" + p;
            return p;
        }
    }

    [HarmonyPatch(typeof(Hud), "SetHealthBarSize")]
    static class Patch_HealthBarSize
    {
        static void Prefix(ref float size, out float __state) => __state = Balken.Cap(ref size, Plugin.BarHealth.Value);
        static void Postfix(Hud __instance, float size, float __state) =>
            Balken.Ticks("Leben", __instance.m_healthBarRoot, size, __state, __instance.m_healthBarSlow, __instance.m_healthBarFast);
    }

    [HarmonyPatch(typeof(Hud), "SetStaminaBarSize")]
    static class Patch_StaminaBarSize
    {
        static void Prefix(ref float size, out float __state) => __state = Balken.Cap(ref size, Plugin.BarStamina.Value);
        static void Postfix(Hud __instance, float size, float __state) =>
            Balken.Ticks("Ausdauer", __instance.m_staminaBar2Root, size, __state, __instance.m_staminaBar2Slow, __instance.m_staminaBar2Fast);
    }

    [HarmonyPatch(typeof(Hud), "SetEitrBarSize")]
    static class Patch_EitrBarSize
    {
        static void Prefix(ref float size, out float __state) => __state = Balken.Cap(ref size, Plugin.BarEitr.Value);
        static void Postfix(Hud __instance, float size, float __state) =>
            Balken.Ticks("Eitr", __instance.m_eitrBarRoot, size, __state, __instance.m_eitrBarSlow, __instance.m_eitrBarFast);
    }
}
