using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Heldenpfad
{
    /// <summary>
    /// Eigene Regeln für Charaktere mit bestimmten Namen ("Helden"):
    /// - Skills ohne Obergrenze (über 100 hinaus)
    /// - jedes Skill-Level kostet gleich viel Erfahrung (so viel wie ein festes Level, Standard 10)
    /// - jeder Gegner-Kill gibt dauerhaft Leben, Ausdauer und Eitr, je nach Biom des Kills
    /// Alle anderen Charaktere spielen nach den normalen Regeln.
    /// </summary>
    [BepInPlugin(Guid, ModName, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "aron.valheim.heldenpfad";
        public const string ModName = "Heldenpfad";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<string> Names;
        internal static ConfigEntry<int> XpLevel;
        internal static ConfigEntry<float> EffectMax, RegenHealth, RegenEitr, BarHealth, BarStamina, BarEitr, FermentDays;
        internal static ConfigEntry<bool> DamagePerLevel, Rested, NoDurability, NoWeight, PermanentPowers, StackPowers, KeepSkills, KeepItems;
        internal static ConfigEntry<bool> TradeStatue, PointsHud;
        internal static ConfigEntry<int> TradeRate;
        internal static ConfigEntry<float> TradeMin;
        internal static readonly Dictionary<Heightmap.Biome, ConfigEntry<float>> Bonus = new Dictionary<Heightmap.Biome, ConfigEntry<float>>();

        void Awake()
        {
            Log = Logger;
            Names = Config.Bind("Allgemein", "Namen", "Held",
                "Charaktere mit diesen Namen spielen nach den Helden-Regeln (mehrere mit Komma trennen, Groß/Klein egal). " +
                "Jeder Name gilt auch mit Leerzeichen und einem Buchstaben dahinter: Held, Held a, Held b …");
            XpLevel = Config.Bind("Skills", "XpWieLevel", 5,
                "Jedes Skill-Level braucht so viel Erfahrung wie dieses Level im normalen Spiel.");
            EffectMax = Config.Bind("Skills", "WirkungGrenzwert", 2f,
                "Über Level 100 wirken Skills stärker (weniger Ausdauer, schneller laufen, schneller bauen …). " +
                "Die Wirkung nähert sich diesem Vielfachen von Level 100 an (Level 200: halber Weg, Level 300: zwei Drittel). " +
                "Höher als 2 nicht empfohlen: Kosten könnten auf null fallen.");
            DamagePerLevel = Config.Bind("Skills", "SchadenLinear", true,
                "Schaden (und Holz/Stein abbauen) wächst über Level 100 ohne Grenze mit: Level 200 = doppelter Schaden von Level 100.");
            Rested = Config.Bind("Allgemein", "ImmerAusgeruht", true, "Der Held ist immer ausgeruht (Rested-Buff dauerhaft).");
            KeepSkills = Config.Bind("Skills", "BeimTodBehalten", true,
                "Der Held verliert beim Tod keine Skill-Level, nur den Fortschritt zum nächsten Level.");
            PermanentPowers = Config.Bind("Allgemein", "KraefteDauerhaft", true,
                "Boss-Kräfte (am Opferstein gewählt, mit F gewirkt) laufen beim Helden nie ab, auch nicht nach Tod oder Neuladen.");
            StackPowers = Config.Bind("Allgemein", "KraefteStapeln", true,
                "Wirkt der Held eine andere Boss-Kraft, bleiben die früheren ebenfalls dauerhaft (aus: die neue ersetzt die alte).");
            NoDurability = Config.Bind("Inventar", "KeineHaltbarkeit", true, "Ausrüstung des Helden nutzt sich nicht ab.");
            NoWeight = Config.Bind("Inventar", "UnbegrenztTragen", true, "Der Held kann beliebig viel tragen (nie überladen).");
            KeepItems = Config.Bind("Inventar", "BeimTodBehalten", true,
                "Der Held behält beim Tod alles, was er dabei hat (kein Grabstein, Ausrüstung bleibt angelegt).");
            RegenHealth = Config.Bind("Regeneration", "LebenProzent", 4f,
                "Leben, das auch ohne Essen alle 10 Sekunden zurückkommt, in Prozent vom Maximum (4 % von 25 = 1). Essen kommt obendrauf.");
            RegenEitr = Config.Bind("Regeneration", "EitrProzent", 4f,
                "Eitr, das alle 10 Sekunden zusätzlich zur normalen Eitr-Regeneration zurückkommt, in Prozent vom Maximum.");

            BarHealth = Config.Bind("Anzeige", "LebenBalkenMax", 300f,
                "Der Lebensbalken wird nur bis zu so vielen Punkten länger, darüber rücken die Striche enger zusammen (0 = wie im normalen Spiel).");
            BarStamina = Config.Bind("Anzeige", "AusdauerBalkenMax", 300f,
                "Wie LebenBalkenMax, für den Ausdauerbalken (gleicher Wert = gleich lange Balken).");
            BarEitr = Config.Bind("Anzeige", "EitrBalkenMax", 300f,
                "Wie LebenBalkenMax, für den Eitr-Balken.");

            TradeStatue = Config.Bind("Tausch", "Statue", true,
                "Am Startplatz steht außerhalb des Rings der Bosssteine eine Statue: Dort tauscht der Held Ressourcenpunkte " +
                "(dauerhafter Bonus aus Kills auf Leben, Ausdauer und Eitr) gegen Skill-Level.");
            TradeRate = Config.Bind("Tausch", "PunkteProLevel", 10,
                "So viele Ressourcenpunkte kostet ein Level mehr in jedem Skill.");
            TradeMin = Config.Bind("Tausch", "Mindestwert", 200f,
                "Unter so viele Ressourcenpunkte (Grundwert ohne Essen) kann man nicht tauschen.");
            PointsHud = Config.Bind("Anzeige", "RessourcenAnzeige", true,
                "Oben rechts (unter der Minikarte) steht in schwacher Schrift, wie viele Ressourcenpunkte der Held hat.");

            FermentDays = Config.Bind("Gaerfass", "DauerTage", 0.5f,
                "So viele Spieltage braucht ein Gärfass für Met und Tränke (normales Spiel: etwa 1,3). Gilt für alle Gärfässer, 0 = normal.");

            void B(Heightmap.Biome b, string key, float v) =>
                Bonus[b] = Config.Bind("Bonus pro Kill", key, v, $"Dauerhaft +Leben, +Ausdauer und +Eitr pro Gegner-Kill in {key}.");
            B(Heightmap.Biome.Meadows, "Meadows", 1f);
            B(Heightmap.Biome.BlackForest, "BlackForest", 2f);
            B(Heightmap.Biome.Swamp, "Swamp", 3f);
            B(Heightmap.Biome.Ocean, "Ocean", 3f);
            B(Heightmap.Biome.Mountain, "Mountain", 4f);
            B(Heightmap.Biome.Plains, "Plains", 5f);
            B(Heightmap.Biome.Mistlands, "Mistlands", 6f);
            B(Heightmap.Biome.AshLands, "Ashlands", 7f);
            B(Heightmap.Biome.DeepNorth, "DeepNorth", 8f);

            new Harmony(Guid).PatchAll();
            Log.LogInfo($"{ModName} {Version} geladen. Helden: {Names.Value}");
        }
    }

    internal static class Hero
    {
        const string KeyHp = "Heldenpfad.Leben", KeySt = "Heldenpfad.Ausdauer", KeyEi = "Heldenpfad.Eitr", KeyKills = "Heldenpfad.Kills";

        public static bool Is(Player p)
        {
            if (p == null) return false;
            return IsName(p.GetPlayerName());
        }

        /// <summary>
        /// Gilt der Name als Held? Jeder Name aus der Config zählt allein oder mit Leerzeichen und einem Zusatzwort
        /// aus Buchstaben oder Ziffern dahinter ("Held", "Held a", "Held b"; Valheim lässt keine Ziffern im Namen zu),
        /// Groß/Klein egal. Dieselbe Regel steht in Breitengrade/PlanetosIntro.cs.
        /// </summary>
        public static bool IsName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            name = name.Trim();
            foreach (var raw in Plugin.Names.Value.Split(','))
            {
                string n = raw.Trim();
                if (n.Length == 0) continue;
                if (string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) return true;
                if (name.Length > n.Length + 1 && name.StartsWith(n + " ", StringComparison.OrdinalIgnoreCase))
                {
                    string rest = name.Substring(n.Length + 1).Trim();
                    if (rest.Length > 0 && rest.All(char.IsLetterOrDigit)) return true;
                }
            }
            return false;
        }

        public static bool Local => Is(Player.m_localPlayer);

        /// <summary>Erfahrung pro Level: so viel wie das eingestellte Level im normalen Spiel.</summary>
        public static float LevelCost
        {
            get
            {
                float lvl = Mathf.Max(0, Plugin.XpLevel.Value);
                return Mathf.Pow(Mathf.Floor(lvl + 1f), 1.5f) * 0.5f + 0.5f;
            }
        }

        static float Get(Player p, string key)
        {
            return p.m_customData.TryGetValue(key, out var s) &&
                   float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0f;
        }

        static void Set(Player p, string key, float v) => p.m_customData[key] = v.ToString(CultureInfo.InvariantCulture);

        public static void Bonus(Player p, out float hp, out float st, out float ei)
        {
            hp = Get(p, KeyHp); st = Get(p, KeySt); ei = Get(p, KeyEi);
        }

        public static float Kills(Player p) => Get(p, KeyKills);

        /// <summary>
        /// Ressourcenpunkte: der dauerhafte Bonus aus Kills (Leben, Ausdauer und Eitr wachsen gleich, gezählt wird
        /// der kleinste der drei Werte).
        /// </summary>
        public static float Points(Player p)
        {
            Bonus(p, out float h, out float s, out float e);
            return Mathf.Min(h, Mathf.Min(s, e));
        }

        /// <summary>Zieht Ressourcenpunkte ab (von Leben, Ausdauer und Eitr gleich viel).</summary>
        public static void Spend(Player p, float v)
        {
            Set(p, KeyHp, Get(p, KeyHp) - v);
            Set(p, KeySt, Get(p, KeySt) - v);
            Set(p, KeyEi, Get(p, KeyEi) - v);
        }

        /// <summary>Bonus für einen Kill. Sterne-Gegner zählen mehr: 1 Stern doppelt, 2 Sterne dreifach.</summary>
        public static void AddKill(Player p, Heightmap.Biome biome, string enemy, int stars)
        {
            if (!Plugin.Bonus.TryGetValue(biome, out var cfg)) return;
            float v = cfg.Value * (1 + Mathf.Max(0, stars));
            if (v <= 0f) return;
            if (stars > 0) enemy += " " + new string('*', stars);
            Set(p, KeyHp, Get(p, KeyHp) + v);
            Set(p, KeySt, Get(p, KeySt) + v);
            Set(p, KeyEi, Get(p, KeyEi) + v);
            Set(p, KeyKills, Get(p, KeyKills) + 1f);
            p.Message(MessageHud.MessageType.TopLeft, $"{enemy} ({biome}): +{v:0} health, stamina and eitr");
        }
    }

    // ------------------------------------------------------------------ Skills

    [HarmonyPatch(typeof(Skills.Skill), nameof(Skills.Skill.Raise))]
    static class Patch_SkillRaise
    {
        /// <summary>Ohne Obergrenze, mit fester Erfahrung pro Level.</summary>
        static bool Prefix(Skills.Skill __instance, float factor, ref bool __result)
        {
            if (!Hero.Local) return true;
            __instance.m_accumulator += __instance.m_info.m_increseStep * factor * Game.m_skillGainRate;
            float cost = Hero.LevelCost;
            if (__instance.m_accumulator >= cost)
            {
                __instance.m_level = Mathf.Max(0f, __instance.m_level + 1f);
                __instance.m_accumulator = 0f;
                __result = true;
            }
            else __result = false;
            return false;
        }
    }

    /// <summary>Tod: keine Skill-Level weg, nur der Fortschritt zum nächsten Level fällt auf null.</summary>
    [HarmonyPatch(typeof(Skills), nameof(Skills.OnDeath))]
    static class Patch_SkillsOnDeath
    {
        static readonly AccessTools.FieldRef<Skills, Player> s_player = AccessTools.FieldRefAccess<Skills, Player>("m_player");

        static bool Prefix(Skills __instance)
        {
            if (!Plugin.KeepSkills.Value || !Hero.Is(s_player(__instance))) return true;
            foreach (var skill in __instance.GetSkillList()) skill.m_accumulator = 0f;
            Plugin.Log.LogInfo("Tod: Skill-Level bleiben, nur der Fortschritt zum nächsten Level ist weg.");
            return false;
        }
    }

    /// <summary>
    /// Tod: Der Held behält sein Inventar. Valheim legt im Tod (Player.OnDeath → CreateTombStone) alles in einen
    /// Grabstein; das fällt für den Helden weg, so wie bei der Weltregel „Death penalty: Casual“.
    /// </summary>
    [HarmonyPatch(typeof(Player), "CreateTombStone")]
    static class Patch_KeepItems
    {
        internal static bool Active(Player p) => Plugin.KeepItems.Value && Hero.Is(p);

        static bool Prefix(Player __instance)
        {
            if (!Active(__instance)) return true;
            Plugin.Log.LogInfo("Tod: Inventar bleibt beim Helden, kein Grabstein.");
            return false;
        }
    }

    /// <summary>
    /// Ohne Grabstein auch keine Todesmarkierung auf der Karte (sie verschwindet sonst erst, wenn man den
    /// Grabstein leert, bliebe also für immer stehen). Valheim setzt sie in Player.OnDeath über Minimap.AddPin.
    /// </summary>
    [HarmonyPatch(typeof(Player), "OnDeath")]
    static class Patch_DeathNoPin
    {
        internal static bool s_dying;

        static void Prefix(Player __instance) => s_dying = Patch_KeepItems.Active(__instance);
        static void Finalizer() => s_dying = false;
    }

    [HarmonyPatch(typeof(Minimap), nameof(Minimap.AddPin))]
    static class Patch_DeathPin
    {
        static bool Prefix(Minimap.PinType type, ref Minimap.PinData __result)
        {
            if (!Patch_DeathNoPin.s_dying || type != Minimap.PinType.Death) return true;
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(Skills.Skill), "GetNextLevelRequirement")]
    static class Patch_SkillRequirement
    {
        static void Postfix(ref float __result)
        {
            if (Hero.Local) __result = Hero.LevelCost;
        }
    }

    [HarmonyPatch(typeof(Skills.Skill), nameof(Skills.Skill.GetLevelPercentage))]
    static class Patch_SkillPercentage
    {
        /// <summary>Fortschrittsbalken auch über Level 100.</summary>
        static void Postfix(Skills.Skill __instance, ref float __result)
        {
            if (Hero.Local) __result = Mathf.Clamp01(__instance.m_accumulator / Hero.LevelCost);
        }
    }

    /// <summary>
    /// Wirkung über Level 100. Valheim rechnet mit Faktor = Level/100, begrenzt auf 1.
    /// Für den Helden steigt der Faktor weiter, nähert sich aber dem Grenzwert an. So fallen Kosten
    /// (Ausdauer pro Schlag, Bauen, Bogen spannen …) nie unter null.
    /// </summary>
    [HarmonyPatch(typeof(Skills), nameof(Skills.GetSkillFactor))]
    static class Patch_SkillFactor
    {
        internal static readonly AccessTools.FieldRef<Skills, Player> Owner = AccessTools.FieldRefAccess<Skills, Player>("m_player");

        static void Postfix(Skills __instance, Skills.SkillType skillType, ref float __result)
        {
            if (skillType == Skills.SkillType.None || !Hero.Is(Owner(__instance))) return;
            float level = __instance.GetSkillLevel(skillType);
            if (level <= 100f) return;
            float max = Mathf.Max(1f, Plugin.EffectMax.Value);
            __result = 1f + (max - 1f) * (1f - 100f / level);
        }

        /// <summary>Schaden-Multiplikator über Level 100 (1 bis Level 100).</summary>
        internal static float DamageScale(Skills skills, Skills.SkillType type)
        {
            if (!Plugin.DamagePerLevel.Value || type == Skills.SkillType.None || !Hero.Is(Owner(skills))) return 1f;
            float level = skills.GetSkillLevel(type);
            return level > 100f ? level / 100f : 1f;
        }
    }

    [HarmonyPatch(typeof(Skills), nameof(Skills.GetRandomSkillFactor))]
    static class Patch_RandomSkillFactor
    {
        static void Postfix(Skills __instance, Skills.SkillType skillType, ref float __result) =>
            __result *= Patch_SkillFactor.DamageScale(__instance, skillType);
    }

    [HarmonyPatch(typeof(Skills), nameof(Skills.GetRandomSkillRange))]
    static class Patch_RandomSkillRange
    {
        static void Postfix(Skills __instance, Skills.SkillType skillType, ref float min, ref float max)
        {
            float s = Patch_SkillFactor.DamageScale(__instance, skillType);
            min *= s; max *= s;
        }
    }

    // ------------------------------------------------------------------ Immer ausgeruht

    [HarmonyPatch(typeof(Player), "Update")]
    static class Patch_Rested
    {
        static float s_next;

        static void Postfix(Player __instance)
        {
            if (__instance != Player.m_localPlayer || Time.time < s_next) return;
            s_next = Time.time + 1f;
            if (!Plugin.Rested.Value || !Hero.Is(__instance) || __instance.IsDead()) return;
            var seman = __instance.GetSEMan();
            var se = seman.GetStatusEffect(SEMan.s_statusEffectRested) ?? seman.AddStatusEffect(SEMan.s_statusEffectRested, true);
            se?.ResetTime();
        }
    }

    // ------------------------------------------------------------------ Grundregeneration

    /// <summary>
    /// Leben und Eitr regenerieren auch ohne Essen: alle 10 Sekunden ein Anteil am Maximum (wie die
    /// Essens-Regeneration, die zusätzlich läuft). Buffs wie Rested oder Met verstärken sie.
    /// </summary>
    [HarmonyPatch(typeof(Player), "Update")]
    static class Patch_Regen
    {
        static float s_next;

        static void Postfix(Player __instance)
        {
            if (__instance != Player.m_localPlayer) return;
            if (s_next == 0f || Time.time < s_next - 20f) s_next = Time.time + 10f; // Start oder Zeitsprung
            if (Time.time < s_next) return;
            s_next = Time.time + 10f;
            if (!Hero.Is(__instance) || __instance.IsDead()) return;
            var seman = __instance.GetSEMan();

            float hp = __instance.GetMaxHealth() * Plugin.RegenHealth.Value / 100f;
            if (hp > 0f && __instance.GetHealth() < __instance.GetMaxHealth())
            {
                float mult = 1f;
                seman.ModifyHealthRegen(ref mult);
                __instance.Heal(hp * mult, true);
            }

            float ei = __instance.GetMaxEitr() * Plugin.RegenEitr.Value / 100f;
            if (ei > 0f && __instance.GetEitr() < __instance.GetMaxEitr())
            {
                float mult = 1f;
                seman.ModifyEitrRegen(ref mult);
                __instance.AddEitr(ei * mult);
            }
        }
    }

    // ------------------------------------------------------------------ Lebenspunkte, Ausdauer, Eitr

    [HarmonyPatch(typeof(Player), "GetTotalFoodValue")]
    static class Patch_FoodValue
    {
        static void Postfix(Player __instance, ref float hp, ref float stamina, ref float eitr)
        {
            if (!Hero.Is(__instance)) return;
            Hero.Bonus(__instance, out float h, out float s, out float e);
            hp += h; stamina += s; eitr += e;
        }
    }

    /// <summary>
    /// Merkt sich, welche Gegner der Held zuletzt getroffen hat. So zählt ein Kill auch dann, wenn der letzte
    /// Schaden nicht direkt vom Helden kam (Brand, Gift, Frost über Zeit, Sturz, eigene Wachen …).
    /// </summary>
    [HarmonyPatch(typeof(Character), nameof(Character.Damage))]
    static class Patch_TrackHits
    {
        internal static readonly Dictionary<Character, float> LastHitByMe = new Dictionary<Character, float>();

        static void Prefix(Character __instance, HitData hit)
        {
            var me = Player.m_localPlayer;
            if (me == null || hit == null || __instance == null || __instance == me) return;
            if (hit.GetAttacker() != me) return;
            if (LastHitByMe.Count > 500)
                foreach (var dead in LastHitByMe.Where(kv => kv.Key == null || Time.time - kv.Value > 60f).Select(kv => kv.Key).ToList())
                    LastHitByMe.Remove(dead);
            LastHitByMe[__instance] = Time.time;
        }
    }

    [HarmonyPatch(typeof(Character), "OnDeath")]
    static class Patch_Kill
    {
        static readonly AccessTools.FieldRef<Character, HitData> LastHit = AccessTools.FieldRefAccess<Character, HitData>("m_lastHit");

        /// <summary>Keine Gegner: Spieler, eigene Tiere und Diener, Trainingspuppen. Wildtiere (Hasen, Hirsche …) zählen.</summary>
        static readonly HashSet<Character.Faction> NoEnemy = new HashSet<Character.Faction>
        {
            Character.Faction.Players, Character.Faction.PlayerSpawned, Character.Faction.TrainingDummy,
        };

        /// <summary>So lange nach dem letzten eigenen Treffer zählt ein Kill noch (Sekunden).</summary>
        const float Grace = 20f;

        static void Prefix(Character __instance)
        {
            try
            {
                var me = Player.m_localPlayer;
                if (me == null || __instance == null || __instance.IsPlayer() || !Hero.Is(me)) return;
                bool hitByMe = Patch_TrackHits.LastHitByMe.TryGetValue(__instance, out float t) && Time.time - t < Grace;
                Patch_TrackHits.LastHitByMe.Remove(__instance);
                var hit = LastHit(__instance);
                bool lastByMe = hit != null && hit.GetAttacker() == me;
                string name = Localization.instance.Localize(__instance.m_name);
                if (!lastByMe && !hitByMe) return; // nicht vom Helden
                if (__instance.IsTamed() || NoEnemy.Contains(__instance.GetFaction()))
                {
                    Plugin.Log.LogInfo($"Kill ohne Bonus: {name} (Fraktion {__instance.GetFaction()}, gezähmt {__instance.IsTamed()})");
                    return;
                }
                var biome = KillBiome(__instance.transform.position);
                if (!Plugin.Bonus.ContainsKey(biome))
                {
                    Plugin.Log.LogInfo($"Kill ohne Bonus: {name} bei {__instance.transform.position}, Biom {biome} hat keinen Bonus");
                    return;
                }
                // GetLevel: 1 = ohne Stern, 2 = ein Stern, 3 = zwei Sterne
                Hero.AddKill(me, biome, name, __instance.GetLevel() - 1);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Kill-Bonus: " + e.Message); }
        }

        /// <summary>
        /// Biom am Ort des Kills: erst aus dem geladenen Gelände, sonst aus dem Weltgenerator. Bei mehreren
        /// Biomen (Rand) zählt das schwerste.
        /// </summary>
        static Heightmap.Biome KillBiome(Vector3 pos)
        {
            var b = Heightmap.FindBiome(pos);
            if (Plugin.Bonus.ContainsKey(b)) return b;
            if (WorldGenerator.instance != null)
            {
                var wb = WorldGenerator.instance.GetBiome(pos);
                if (Plugin.Bonus.ContainsKey(wb)) return wb;
                b = wb;
            }
            // mehrere Flags: das mit dem höchsten Bonus
            Heightmap.Biome best = b;
            float bestV = -1f;
            foreach (var kv in Plugin.Bonus)
                if ((b & kv.Key) != 0 && kv.Value.Value > bestV) { best = kv.Key; bestV = kv.Value.Value; }
            return best;
        }
    }

    // ------------------------------------------------------------------ Konsole

    [HarmonyPatch(typeof(Terminal), "InitTerminal")]
    static class Patch_Commands
    {
        static bool s_done;

        static void Postfix()
        {
            if (s_done) return;
            s_done = true;
            new Terminal.ConsoleCommand("held", "Heldenpfad: show the hero's bonus and skills",
                args =>
                {
                    var p = Player.m_localPlayer;
                    if (p == null) return;
                    if (!Hero.Is(p)) { args.Context?.AddString($"{p.GetPlayerName()} is not a hero (names in the config: {Plugin.Names.Value})"); return; }
                    Hero.Bonus(p, out float h, out float s, out float e);
                    args.Context?.AddString($"Hero {p.GetPlayerName()}: {Hero.Kills(p):0} kills, bonus +{h:0} health, +{s:0} stamina, +{e:0} eitr");
                    args.Context?.AddString($"Resource points: {Hero.Points(p):0}, tradeable for up to {Trade.MaxLevels(p)} levels in every skill");
                    args.Context?.AddString($"Experience per skill level: {Hero.LevelCost:0.0} (like level {Plugin.XpLevel.Value})");
                    var pw = Powers.Get(p);
                    args.Context?.AddString("Permanent boss powers: " + (pw.Count > 0 ? string.Join(", ", pw) : "none"));
                    foreach (var sk in p.GetSkills().GetSkillList().OrderByDescending(x => x.m_level))
                        args.Context?.AddString($"  {sk.m_info.m_skill}: {sk.m_level:0} ({sk.GetLevelPercentage() * 100f:0}%)");
                },
                false, false, false, false, false, false, null, false, false, false);
        }
    }
}
