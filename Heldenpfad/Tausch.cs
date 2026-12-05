using System;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace Heldenpfad
{
    /// <summary>
    /// Tausch von Ressourcenpunkten (dauerhafter Bonus aus Kills) gegen Skill-Level:
    /// PunkteProLevel Punkte = +1 Level in jedem Skill. Unter den Mindestwert (Grundwert ohne Essen) geht es nicht.
    /// </summary>
    internal static class Trade
    {
        static readonly Func<Skills, Skills.SkillType, Skills.Skill> s_getSkill =
            AccessTools.MethodDelegate<Func<Skills, Skills.SkillType, Skills.Skill>>(AccessTools.Method(typeof(Skills), "GetSkill"));

        static int Rate => Mathf.Max(1, Plugin.TradeRate.Value);

        /// <summary>So viele Level kann der Held gerade höchstens kaufen.</summary>
        public static int MaxLevels(Player p) =>
            Mathf.Max(0, Mathf.FloorToInt((Hero.Points(p) - Plugin.TradeMin.Value) / Rate + 0.0001f));

        /// <summary>Kauft bis zu <paramref name="wanted"/> Level in jedem Skill. Gibt die gekauften Level zurück.</summary>
        public static int Buy(Player p, int wanted)
        {
            int n = Mathf.Min(wanted, MaxLevels(p));
            if (n <= 0) return 0;
            var skills = p.GetSkills();
            int count = 0;
            foreach (var def in skills.m_skills)
            {
                if (def == null || def.m_skill == Skills.SkillType.None || def.m_skill == Skills.SkillType.All) continue;
                var sk = s_getSkill(skills, def.m_skill);
                if (sk == null) continue;
                sk.m_level += n;
                count++;
            }
            Hero.Spend(p, n * Rate);
            Plugin.Log.LogInfo($"[Tausch] {p.GetPlayerName()}: {n * Rate} Ressourcenpunkte gegen +{n} Level in {count} Skills, " +
                               $"übrig {Hero.Points(p):0}.");
            return n;
        }
    }

    /// <summary>Nimmt die Zahl aus dem Eingabefeld entgegen (wie ein Schild).</summary>
    internal class TradeInput : TextReceiver
    {
        public string GetText() => "";

        public void SetText(string text)
        {
            var p = Player.m_localPlayer;
            if (p == null || !Hero.Is(p)) return;
            if (!int.TryParse((text ?? "").Trim(), out int wanted) || wanted <= 0)
            {
                p.Message(MessageHud.MessageType.Center, "Enter a number of skill levels.");
                return;
            }
            int max = Trade.MaxLevels(p);
            int got = Trade.Buy(p, wanted);
            if (got <= 0)
            {
                p.Message(MessageHud.MessageType.Center, NotEnough(p));
                return;
            }
            int rate = Mathf.Max(1, Plugin.TradeRate.Value);
            string capped = got < wanted ? $" (only {max} possible)" : "";
            p.Message(MessageHud.MessageType.Center,
                $"+{got} level{(got == 1 ? "" : "s")} in every skill{capped}\n-{got * rate} resource points, {Hero.Points(p):0} left");
        }

        internal static string NotEnough(Player p) =>
            $"Not enough resource points: you have {Hero.Points(p):0}, " +
            $"trading needs more than {Plugin.TradeMin.Value + Mathf.Max(1, Plugin.TradeRate.Value) - 1:0}.";
    }

    /// <summary>Die Statue: Hover-Text und Interaktion (E öffnet das Eingabefeld).</summary>
    internal class TradeStatue : MonoBehaviour, Hoverable, Interactable
    {
        static readonly TradeInput s_input = new TradeInput();

        public string GetHoverName() => "Hero Statue";

        public float GetHoverOffset() => 0f;

        public string GetHoverText()
        {
            var p = Player.m_localPlayer;
            string head = "<b>Hero Statue</b>";
            if (p == null || !Hero.Is(p)) return head + "\n<color=#a0a0a0>Only heroes can trade here.</color>";
            int rate = Mathf.Max(1, Plugin.TradeRate.Value);
            return head + "\n" + Localization.instance.Localize("[<color=yellow><b>$KEY_Use</b></color>] Trade resource points for skill levels") +
                   $"\n{rate} points = +1 level in every skill" +
                   $"\nYou have {Hero.Points(p):0} points (minimum {Plugin.TradeMin.Value:0}), up to {Trade.MaxLevels(p)} levels";
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || user != Player.m_localPlayer) return false;
            var p = Player.m_localPlayer;
            if (!Hero.Is(p))
            {
                p.Message(MessageHud.MessageType.Center, "Only heroes can trade resource points.");
                return false;
            }
            int max = Trade.MaxLevels(p);
            if (max <= 0)
            {
                p.Message(MessageHud.MessageType.Center, TradeInput.NotEnough(p));
                return false;
            }
            int rate = Mathf.Max(1, Plugin.TradeRate.Value);
            TextInput.instance.RequestText(s_input, $"Skill levels to buy ({rate} points each, max {max})", 6);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;
    }

    /// <summary>
    /// Stellt die Statue am Startplatz auf: nur auf diesem Rechner (nicht gespeichert, nicht im Netz), jeder
    /// Spieler baut sie sich selbst, sobald er in der Nähe ist. Sie steht 16 m westlich vom Tempel, außerhalb des
    /// Rings der Bosssteine (südlich steht bei Planetos der Wegweiser, nördlich und nordöstlich Portale).
    /// </summary>
    [HarmonyPatch(typeof(Player), "Update")]
    static class Patch_StatuePlacement
    {
        const float Offset = 16f, ShowRange = 200f, HideRange = 300f;

        static float s_next;
        static GameObject s_statue;
        static bool s_haveTemple, s_loggedNames;
        static Vector3 s_temple;
        static ZoneSystem s_zs;

        static void Postfix(Player __instance)
        {
            if (__instance != Player.m_localPlayer || Time.time < s_next) return;
            s_next = Time.time + 1f;
            try { Tick(__instance); }
            catch (Exception e) { Plugin.Log.LogWarning("[Tausch] Statue: " + e.Message); s_next = Time.time + 30f; }
        }

        static void Tick(Player p)
        {
            if (!Plugin.TradeStatue.Value || ZoneSystem.instance == null || ZNetScene.instance == null)
            {
                if (s_statue != null) UnityEngine.Object.Destroy(s_statue);
                return;
            }
            if (s_zs != ZoneSystem.instance) { s_zs = ZoneSystem.instance; s_haveTemple = false; s_statue = null; }
            if (!s_haveTemple && !(s_haveTemple = FindTemple(out s_temple))) return;

            Vector3 spot = s_temple + new Vector3(-Offset, 0f, 0f);
            float d = Vector2.Distance(new Vector2(p.transform.position.x, p.transform.position.z), new Vector2(spot.x, spot.z));
            if (s_statue != null)
            {
                if (d > HideRange) { UnityEngine.Object.Destroy(s_statue); s_statue = null; }
                return;
            }
            if (d > ShowRange || !Heightmap.GetHeight(spot, out float h)) return; // Gelände noch nicht geladen
            spot.y = h;
            s_statue = Build(spot);
        }

        static bool FindTemple(out Vector3 pos)
        {
            pos = Vector3.zero;
            var zs = ZoneSystem.instance;
            foreach (var li in zs.m_locationInstances.Values)
                if (li.m_location != null && li.m_location.m_prefabName == "StartTemple") { pos = li.m_position; return true; }
            return zs.GetLocationIcon("StartTemple", out pos); // Mitspieler ohne Ortsliste
        }

        /// <summary>Sockel aus Grausten und darauf ein großer Runenstein, beides nur als Bild (ohne Netz und Bauteil-Logik).</summary>
        static GameObject Build(Vector3 pos)
        {
            if (!s_loggedNames)
            {
                s_loggedNames = true;
                var names = ZNetScene.instance.m_prefabs.Where(g => g != null && g.name.IndexOf("statue", StringComparison.OrdinalIgnoreCase) >= 0)
                    .Select(g => g.name).ToList();
                Plugin.Log.LogInfo($"[Tausch] Statuen im Spiel: {(names.Count > 0 ? string.Join(", ", names) : "keine")}");
            }
            var root = new GameObject("Heldenpfad_Statue");
            root.transform.position = pos;
            // Blick zum Tempel (Osten)
            var rot = Quaternion.Euler(0f, 90f, 0f);
            root.transform.rotation = rot;
            Visual("Piece_grausten_pillarbase_medium", root.transform, Vector3.zero, new Vector3(2.4f, 1.2f, 2.4f));
            Visual("guard_stone", root.transform, new Vector3(0f, 1.2f, 0f), Vector3.one * 1.8f);
            root.AddComponent<TradeStatue>();
            Plugin.Log.LogInfo($"[Tausch] Statue am Startplatz aufgestellt ({pos.x:0}, {pos.y:0}, {pos.z:0}).");
            return root;
        }

        static void Visual(string prefabName, Transform parent, Vector3 localPos, Vector3 scale)
        {
            var prefab = ZNetScene.instance.GetPrefab(prefabName);
            if (prefab == null) { Plugin.Log.LogWarning($"[Tausch] Bauteil {prefabName} fehlt."); return; }
            GameObject go;
            ZNetView.m_forceDisableInit = true;
            try { go = UnityEngine.Object.Instantiate(prefab, parent); }
            finally { ZNetView.m_forceDisableInit = false; }
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = scale;
            // Nur das Bild behalten: Netz-, Bauteil- und Effekt-Logik abschalten und entfernen
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                mb.enabled = false;
                UnityEngine.Object.Destroy(mb);
            }
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.Destroy(rb);
        }
    }

    /// <summary>Oben rechts, unter der Minikarte, in schwacher Schrift: Ressourcenpunkte des Helden.</summary>
    [HarmonyPatch(typeof(Hud), "Update")]
    static class Patch_PointsHud
    {
        static TextMeshProUGUI s_text;
        static float s_next;
        static readonly Vector3[] s_corners = new Vector3[4];

        static void Postfix(Hud __instance)
        {
            if (Time.time < s_next) return;
            s_next = Time.time + 0.25f;
            try { Tick(__instance); }
            catch (Exception e) { Plugin.Log.LogWarning("[Tausch] Anzeige: " + e.Message); s_next = Time.time + 30f; }
        }

        static void Tick(Hud hud)
        {
            var p = Player.m_localPlayer;
            bool show = Plugin.PointsHud.Value && p != null && Hero.Is(p) && hud.m_rootObject != null;
            if (!show) { if (s_text != null) s_text.gameObject.SetActive(false); return; }
            if (s_text == null && !Create(hud)) return;
            s_text.gameObject.SetActive(true);
            s_text.text = $"Resource points: {Hero.Points(p):0}";

            var rt = s_text.rectTransform;
            var map = Minimap.instance != null && Minimap.instance.m_smallRoot != null ? Minimap.instance.m_smallRoot.transform as RectTransform : null;
            if (map != null && map.gameObject.activeInHierarchy)
            {
                // rechts unter der Minikarte
                map.GetWorldCorners(s_corners);
                rt.position = s_corners[3];
                rt.localPosition += new Vector3(-6f, -4f, 0f);
            }
            else
            {
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-20f, -16f);
            }
        }

        static bool Create(Hud hud)
        {
            var font = hud.m_rootObject.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t => t.font != null);
            var go = new GameObject("Heldenpfad_Ressourcen", typeof(RectTransform));
            go.transform.SetParent(hud.m_rootObject.transform, false);
            s_text = go.AddComponent<TextMeshProUGUI>();
            if (font != null) { s_text.font = font.font; s_text.fontSharedMaterial = font.fontSharedMaterial; }
            s_text.fontSize = 16f;
            s_text.color = new Color(1f, 1f, 1f, 0.45f);
            s_text.alignment = TextAlignmentOptions.TopRight;
            s_text.textWrappingMode = TextWrappingModes.NoWrap;
            s_text.raycastTarget = false;
            var rt = s_text.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(300f, 24f);
            return true;
        }
    }
}
