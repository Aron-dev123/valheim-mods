using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Bootstrap;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Breitengrade
{
    /// <summary>
    /// Eigenes Intro für Planetos-Welten: bei der ersten Ankunft eines Charakters in einer Planetos-Welt erklären
    /// Folien mit Beispielbildern die Regeln der Mods (Bosse in den Städten, Schlüssel und Schatzhäuser,
    /// Wegweiser-Steine, die Mauer, Heldenregeln). Valheim selbst zeigt sein Intro (Video/Walküre) nur beim ersten
    /// Spawn eines neuen Charakters; dort ersetzen die Folien es. Für alle anderen merkt sich die Mod im Charakter
    /// (m_customData „Breitengrade.Intro.&lt;Welt-ID&gt;“), ob er das Intro in dieser Welt schon gesehen hat. Überspringen:
    /// Esc öffnet das Menü mit „Skip intro“. Blättern mit Pfeiltasten, A/D, Leertaste, Enter oder Maustasten.
    /// Solange die Folien offen sind, wartet die Walküre (TextViewer.IsShowingIntro).
    /// Ingame-Texte englisch. Konsolenbefehl bg_intro zeigt es jederzeit noch einmal.
    /// </summary>
    public class PlanetosIntro : MonoBehaviour
    {
        struct Slide { public string Image, Title, Text; }

        static PlanetosIntro s_instance;
        /// <summary>Welt, in der das Intro in dieser Sitzung schon gezeigt wurde.</summary>
        static long s_shownWorld = long.MinValue;

        static string SeenKey(long world) => "Breitengrade.Intro." + world;

        /// <summary>Erste Ankunft dieses Charakters in dieser Planetos-Welt: Intro zeigen und merken.</summary>
        internal static void OnLocalSpawn(Player p)
        {
            if (!Planetos.Enabled || p == null || p != Player.m_localPlayer || ZNet.instance == null) return;
            long world = ZNet.instance.GetWorldUID();
            string key = SeenKey(world);
            if (p.m_customData.ContainsKey(key)) return;
            p.m_customData[key] = "1";
            if (s_shownWorld != world) Show();
        }
        /// <summary>Folien sind offen (auch wenn gerade das Menü darüber liegt).</summary>
        public static bool Active => s_instance != null;

        List<Slide> m_slides;
        int m_page;
        float m_fade;
        bool m_closing;
        CanvasGroup m_group;
        RawImage m_picture;
        TMP_Text m_title, m_text, m_footer;
        readonly Dictionary<string, Texture2D> m_textures = new Dictionary<string, Texture2D>();

        /// <summary>Zeigt die Folien (falls noch nicht offen).</summary>
        public static void Show()
        {
            if (ZNet.instance != null) s_shownWorld = ZNet.instance.GetWorldUID();
            if (s_instance != null) return;
            var go = new GameObject("PlanetosIntro");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<PlanetosIntro>();
            Plugin.Log.LogInfo("[Intro] Planetos-Intro gestartet.");
        }

        /// <summary>Schließt die Folien sofort (Skip intro).</summary>
        public static void Close()
        {
            if (s_instance == null) return;
            Destroy(s_instance.gameObject);
            s_instance = null;
        }

        /// <summary>Für die Fernsteuerung: Anzahl Folien und eine Folie direkt zeigen.</summary>
        internal static int PageCount => s_instance != null ? s_instance.m_slides.Count : 0;
        internal static void GoTo(int i) { if (s_instance != null && i >= 0 && i < PageCount) s_instance.ShowPage(i); }

        void Awake()
        {
            m_slides = BuildSlides();
            BuildUi();
            ShowPage(0);
        }

        void OnDestroy()
        {
            foreach (var t in m_textures.Values) if (t != null) Destroy(t);
            if (s_instance == this) s_instance = null;
        }

        void Update()
        {
            // Spiel beendet / zurück im Hauptmenü
            if (Game.instance == null) { Close(); return; }
            bool menu = Menu.IsVisible();
            m_fade = Mathf.MoveTowards(m_fade, m_closing || menu ? 0f : 1f, Time.unscaledDeltaTime * 3f);
            m_group.alpha = m_fade;
            if (m_closing)
            {
                if (m_fade <= 0f) Close();
                return;
            }
            if (menu || global::Console.IsVisible() || m_fade < 0.5f) return;

            bool next = ZInput.GetKeyDown(KeyCode.RightArrow, false) || ZInput.GetKeyDown(KeyCode.D, false) ||
                        ZInput.GetKeyDown(KeyCode.Space, false) || ZInput.GetKeyDown(KeyCode.Return, false) ||
                        ZInput.GetMouseButtonDown(0) || ZInput.GetButtonDown("JoyButtonA");
            bool back = ZInput.GetKeyDown(KeyCode.LeftArrow, false) || ZInput.GetKeyDown(KeyCode.A, false) ||
                        ZInput.GetMouseButtonDown(1) || ZInput.GetButtonDown("JoyButtonX");
            if (next)
            {
                if (m_page + 1 < m_slides.Count) ShowPage(m_page + 1);
                else m_closing = true; // letzte Folie: los geht's, die Walküre fliegt
            }
            else if (back && m_page > 0) ShowPage(m_page - 1);
        }

        void ShowPage(int i)
        {
            m_page = i;
            var s = m_slides[i];
            m_picture.texture = Texture(s.Image);
            m_picture.color = m_picture.texture != null ? Color.white : new Color(0f, 0f, 0f, 0f);
            m_title.text = s.Title;
            m_text.text = s.Text;
            string dots = string.Join(" ", Enumerable.Range(0, m_slides.Count).Select(k => k == i ? "<color=#ffcf6b>●</color>" : "○"));
            string more = i + 1 < m_slides.Count ? "Next: <b>→</b> / <b>Space</b>" : "<b>Space</b>: begin your journey";
            m_footer.text = $"{dots}\n{more}     Back: <b>←</b>     Skip: <b>Esc</b> → <b>Skip intro</b>";
        }

        Texture2D Texture(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (m_textures.TryGetValue(name, out var t)) return t;
            t = null;
            try
            {
                using (var s = typeof(PlanetosIntro).Assembly.GetManifestResourceStream("Breitengrade.Intro." + name + ".jpg"))
                {
                    if (s != null)
                    {
                        var ms = new MemoryStream();
                        s.CopyTo(ms);
                        t = new Texture2D(2, 2, TextureFormat.RGB24, false);
                        if (!t.LoadImage(ms.ToArray())) { Destroy(t); t = null; }
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning($"[Intro] Bild {name}: {e.Message}"); }
            m_textures[name] = t;
            return t;
        }

        // ------------------------------------------------------------------ Oberfläche

        void BuildUi()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            m_group = gameObject.AddComponent<CanvasGroup>();
            m_group.alpha = 0f;
            m_group.blocksRaycasts = true;

            var bg = Child("Background", transform);
            Stretch(bg, Vector2.zero, Vector2.one);
            bg.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.02f, 0.03f, 1f);

            // Bild links (16:9), Text rechts
            var pic = Child("Picture", transform);
            Place(pic, new Vector2(0f, 0.5f), new Vector2(60f, 30f), new Vector2(1120f, 630f));
            var frame = Child("Frame", pic);
            Stretch(frame, Vector2.zero, Vector2.one, -4f);
            frame.gameObject.AddComponent<Image>().color = new Color(0.55f, 0.42f, 0.22f, 1f);
            frame.SetAsFirstSibling();
            var inner = Child("Image", pic);
            Stretch(inner, Vector2.zero, Vector2.one);
            m_picture = inner.gameObject.AddComponent<RawImage>();

            var src = FontSource();
            m_title = Text("Title", new Vector2(0f, 0.5f), new Vector2(1230f, 290f), new Vector2(630f, 110f), 50f, src, FontStyles.Bold);
            m_title.color = new Color(1f, 0.81f, 0.42f);
            m_title.alignment = TextAlignmentOptions.BottomLeft;
            m_text = Text("Text", new Vector2(0f, 0.5f), new Vector2(1230f, -45f), new Vector2(630f, 560f), 27f, src, FontStyles.Normal);
            m_text.alignment = TextAlignmentOptions.TopLeft;
            m_text.lineSpacing = 8f;
            m_text.color = new Color(0.92f, 0.9f, 0.86f);
            m_footer = Text("Footer", new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(1800f, 110f), 24f, src, FontStyles.Normal);
            m_footer.alignment = TextAlignmentOptions.Center;
            m_footer.color = new Color(0.75f, 0.72f, 0.66f);
        }

        /// <summary>Schrift aus Valheims eigener Oberfläche (Intro-Text, sonst irgendein Text im Spiel).</summary>
        static TMP_Text FontSource()
        {
            TMP_Text t = null;
            try { t = TextViewer.instance != null ? TextViewer.instance.m_introText : null; } catch { }
            if (t == null || t.font == null) t = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().FirstOrDefault(x => x.font != null);
            return t;
        }

        TMP_Text Text(string name, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize, TMP_Text src, FontStyles style)
        {
            var rt = Child(name, transform);
            Place(rt, anchor, pos, size);
            // erst inaktiv anlegen und die Schrift setzen: sonst sucht TextMeshPro beim Anlegen seine
            // Standardschrift (gibt es im Spiel nicht) und warnt im Log
            rt.gameObject.SetActive(false);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (src != null && src.font != null) t.font = src.font;
            else Plugin.Log.LogWarning("[Intro] Keine Schrift im Spiel gefunden, Text bleibt evtl. leer.");
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.richText = true;
            t.enableWordWrapping = true;
            t.overflowMode = TextOverflowModes.Overflow;
            rt.gameObject.SetActive(true);
            return t;
        }

        static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform rt, Vector2 min, Vector2 max, float inset = 0f)
        {
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>Feste Größe; anchor ist zugleich der Bezugspunkt am linken/unteren Rand bzw. in der Mitte.</summary>
        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(anchor.x == 0f ? 0f : 0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }

        // ------------------------------------------------------------------ Inhalt

        static string Num(float v) => v == Mathf.Round(v) ? v.ToString("0") : v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        static List<Slide> BuildSlides()
        {
            var list = new List<Slide>();
            float hp = Plugin.EnemyHealth.Value, dmg = Plugin.EnemyDamage.Value;
            float wall = Plugin.WallTop.Value;

            list.Add(new Slide
            {
                Image = "1_world",
                Title = "Welcome to Planetos",
                Text = "This world follows the map of <b>Planetos</b>: Westeros, Essos and the lands beyond. " +
                       "You start in the middle of Westeros.\n\n" +
                       "Every city of the map is built: walls, towers, houses and a landmark from the lore, " +
                       "like the Red Keep of King's Landing.\n\n" +
                       "Each city has one pin on your map. Roads connect the cities, and signposts show the way and the distance.\n\n" +
                       "<color=#bbbbbb>The next pages explain everything that is different from normal Valheim.</color>"
            });
            list.Add(new Slide
            {
                Image = "2_harder",
                Title = "A harder world",
                Text = (hp != 1f || dmg != 1f
                           ? $"All enemies and animals, bosses included, have <b>{Num(hp)}× health</b> and deal <b>{Num(dmg)}× damage</b>.\n\n"
                           : "") +
                       "The biomes follow the map: Ashlands in the far south, the Deep North beyond the Wall.\n\n" +
                       "Cities are safe: no enemies spawn inside, and their buildings cannot be damaged."
            });
            list.Add(new Slide
            {
                Image = "3_bosses",
                Title = "Bosses live in the cities",
                Text = "There are no boss altars to summon. Every boss waits <b>in the cities of its biome</b>, " +
                       "in front of the city's treasury:\n\n" +
                       "Eikthyr (Meadows) → The Elder (Black Forest) → Bonemass (Swamp) → Moder (Mountain) → " +
                       "Yagluth (Plains) → The Queen (Mistlands) → Fader (Ashlands)\n\n" +
                       "The finale is <b>Kall Fimbulbringer</b> in the Lands of Always Winter.\n\n" +
                       "A boss icon on the map shows where a boss is waiting. Defeated bosses stay defeated."
            });
            list.Add(new Slide
            {
                Image = "4_key",
                Title = "Keys open the treasuries",
                Text = "Every boss drops a key, for example <b>Moder's Key</b>. " +
                       "It opens the treasury in <b>every</b> city of that boss and is never used up.\n\n" +
                       "The sign above the treasury gate tells you which key you need.\n\n" +
                       "After a kill, the city's map pin moves to the treasury door.\n\n" +
                       "Hardhome and Thenn have no boss: their treasuries are open, but strong guards keep watch."
            });
            list.Add(new Slide
            {
                Image = "5_treasury",
                Title = "Inside a treasury",
                Text = "• Chests full of the biome's resources, plus one chest for every earlier biome\n" +
                       "• All crafting stations of this biome and the earlier ones, fully upgraded\n" +
                       "• Coins\n" +
                       "• A <b>waystone</b> that reveals the cities of the next boss on your map\n\n" +
                       "The waystone at the start reveals all Eikthyr cities. The old Vegvisir stones in the world " +
                       "show the cities of their boss, too."
            });
            list.Add(new Slide
            {
                Image = "6_wall",
                Title = "The Wall",
                Text = $"A giant wall, <b>{Num(wall)} m</b> high, runs across the north of Westeros from coast to coast. " +
                       "North of it lies the Deep North.\n\n" +
                       "At <b>Castle Black</b> a wooden staircase leads up to the top.\n\n" +
                       "A tunnel leads through the Wall. Its gates open only with <b>Fader's Key</b>."
            });
            var hero = HeroSlide();
            if (hero.HasValue) list.Add(hero.Value);
            list.Add(new Slide
            {
                Image = "8_finale",
                Title = "Your journey",
                Text = "Start with Eikthyr in the Meadows cities near you, take the key, open the treasury " +
                       "and follow the waystones from boss to boss, all the way to the Lands of Always Winter.\n\n" +
                       "Good luck, and have fun!\n\n" +
                       "<color=#bbbbbb>Press <b>Space</b> to begin.</color>"
            });
            return list;
        }

        /// <summary>Heldenregeln, wenn die Mod Heldenpfad geladen ist (Werte aus ihrer Einstellung).</summary>
        static Slide? HeroSlide()
        {
            try
            {
                if (!Chainloader.PluginInfos.TryGetValue("aron.valheim.heldenpfad", out var info) || info.Instance == null) return null;
                var cfg = info.Instance.Config;
                T Get<T>(string section, string key, T fallback)
                {
                    foreach (var kv in cfg)
                        if (kv.Key.Section == section && kv.Key.Key == key && kv.Value.BoxedValue is T v) return v;
                    return fallback;
                }
                string names = Get("Allgemein", "Namen", "Held");
                var nameList = names.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
                string me = Game.instance != null && Game.instance.GetPlayerProfile() != null ? Game.instance.GetPlayerProfile().GetName() : "";
                // gleiche Regel wie Hero.IsName in Heldenpfad: Name allein oder mit Leerzeichen und Zusatzwort ("Held b")
                string meT = me.Trim();
                bool isHero = nameList.Any(n =>
                    string.Equals(n, meT, StringComparison.OrdinalIgnoreCase) ||
                    (meT.Length > n.Length + 1 && meT.StartsWith(n + " ", StringComparison.OrdinalIgnoreCase) &&
                     meT.Substring(n.Length + 1).Trim() is string rest && rest.Length > 0 && rest.All(char.IsLetterOrDigit)));
                float b1 = Get("Bonus pro Kill", "Meadows", 1f), b8 = Get("Bonus pro Kill", "DeepNorth", 8f);

                var lines = new List<string> { "• <b>Skills have no level cap</b>. Every level costs the same, and damage keeps growing past 100" };
                bool keepSkills = Get("Skills", "BeimTodBehalten", true), keepItems = Get("Inventar", "BeimTodBehalten", true);
                if (keepSkills && keepItems) lines.Add("• <b>Dying</b> costs no items and no skill levels, only the progress to the next level");
                else if (keepSkills) lines.Add("• Dying does not cost skill levels, only the progress to the next level");
                else if (keepItems) lines.Add("• <b>Dying</b> costs no items: you keep everything you carry");
                lines.Add($"• <b>Every kill permanently adds health, stamina and eitr</b>: +{Num(b1)} in the Meadows up to +{Num(b8)} in the Deep North, double for one-star and triple for two-star enemies");
                if (Get("Allgemein", "KraefteDauerhaft", true))
                    lines.Add("• <b>Boss powers</b>: activate a power once and it lasts forever, even after death" +
                              (Get("Allgemein", "KraefteStapeln", true) ? ". Activate the next one and both stay active" : ""));
                if (Get("Tausch", "Statue", true))
                    lines.Add($"• At the <b>Hero Statue</b> next to the spawn, trade {Get("Tausch", "PunkteProLevel", 10)} of these points for +1 level in every skill (down to {Num(Get("Tausch", "Mindestwert", 200f))})");
                var extra = new List<string>();
                if (Get("Allgemein", "ImmerAusgeruht", true)) extra.Add("always rested");
                if (Get("Regeneration", "LebenProzent", 4f) > 0f) extra.Add("health regenerates without food");
                if (Get("Inventar", "KeineHaltbarkeit", true)) extra.Add("no durability loss");
                if (Get("Inventar", "UnbegrenztTragen", true)) extra.Add("unlimited carry weight");
                if (extra.Count > 0) lines.Add("• " + char.ToUpper(extra[0][0]) + string.Join(", ", extra).Substring(1));

                string who = $"Characters named <b>{string.Join(", ", nameList)}</b> (also with a letter, e.g. <b>{nameList.FirstOrDefault() ?? "Held"} b</b>) follow the hero rules." +
                             (me.Length > 0 ? (isHero ? $" <color=#9be08f>{me} is a hero.</color>" : $" <color=#e0a08f>{me} plays by the normal rules.</color>") : "");
                return new Slide
                {
                    Image = "7_hero",
                    Title = "Hero rules",
                    Text = who + "\n\n" + string.Join("\n", lines)
                };
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[Intro] Heldenregeln: " + e.Message);
                return null;
            }
        }
    }

    // ---------------------------------------------------------------------- Einbindung ins Spiel

    /// <summary>Statt Valheims Video bei der ersten Ankunft in einer neuen Welt: die Planetos-Folien.</summary>
    [HarmonyPatch]
    static class Patch_IntroVideo
    {
        static System.Reflection.MethodBase TargetMethod() =>
            AccessTools.GetDeclaredMethods(typeof(CinematicsManager))
                .First(m => m.Name == "Play" && m.IsStatic && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType.IsEnum);

        static bool Prefix(object[] __args, ref bool __result)
        {
            // Settings 2 = Intro bei neuer Welt (so ruft Game.Update es auf)
            if (!Planetos.Enabled || Convert.ToInt32(__args[0]) != 2 || Game.instance == null || !Game.instance.InIntro(true)) return true;
            PlanetosIntro.Show();
            __result = true; // Game.Update zeigt dann auch nicht den Intro-Text
            return false;
        }
    }

    /// <summary>Ohne Video zeigt Valheim den Intro-Text: auch den ersetzen.</summary>
    [HarmonyPatch(typeof(Game), "ShowIntro")]
    static class Patch_IntroText
    {
        static readonly AccessTools.FieldRef<Game, bool> s_inIntro = AccessTools.FieldRefAccess<Game, bool>("m_inIntro");

        static bool Prefix(Game __instance)
        {
            if (!Planetos.Enabled) return true;
            s_inIntro(__instance) = true;
            PlanetosIntro.Show();
            return false;
        }
    }

    /// <summary>Die Walküre wartet, solange die Folien offen sind.</summary>
    [HarmonyPatch(typeof(TextViewer), "IsShowingIntro")]
    static class Patch_IntroShowing
    {
        static void Postfix(ref bool __result)
        {
            if (PlanetosIntro.Active) __result = true;
        }
    }

    /// <summary>Erste Ankunft in der Welt (auch mit einem schon gespielten Charakter): Intro.</summary>
    [HarmonyPatch(typeof(Player), "OnSpawned")]
    static class Patch_IntroOnSpawn
    {
        static void Postfix(Player __instance) => PlanetosIntro.OnLocalSpawn(__instance);
    }

    /// <summary>Solange die Folien offen sind, steuern Tasten und Maus nicht die Figur (Leertaste = springen).</summary>
    [HarmonyPatch(typeof(Player), "TakeInput")]
    static class Patch_IntroBlocksInput
    {
        static void Postfix(ref bool __result)
        {
            if (PlanetosIntro.Active) __result = false;
        }
    }

    /// <summary>„Skip intro“ im Menü auch zeigen, wenn nur die Folien laufen (Charakter ohne Walküre).</summary>
    [HarmonyPatch(typeof(Menu), "SetButtonsEnabled")]
    static class Patch_IntroSkipButton
    {
        static void Postfix(Menu __instance)
        {
            if (PlanetosIntro.Active && __instance.m_skipButton != null) __instance.m_skipButton.gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// Ohne Valheims eigenes Intro nur die Folien schließen: Game.SkipIntro würde die Figur sonst neu
    /// spawnen lassen (RequestRespawn).
    /// </summary>
    [HarmonyPatch(typeof(Menu), "OnSkip")]
    static class Patch_IntroMenuSkip
    {
        static bool Prefix(Menu __instance)
        {
            if (!PlanetosIntro.Active) return true;
            bool vanilla = (Game.instance != null && Game.instance.InIntro(true)) ||
                           (Player.m_localPlayer != null && Player.m_localPlayer.InIntro());
            if (vanilla) return true;
            PlanetosIntro.Close();
            AccessTools.Method(typeof(Menu), "Hide")?.Invoke(__instance, null);
            return false;
        }
    }

    /// <summary>„Skip intro“ im Menü schließt auch die Folien.</summary>
    [HarmonyPatch(typeof(Game), "SkipIntro")]
    static class Patch_IntroSkip
    {
        static void Postfix() => PlanetosIntro.Close();
    }
}
