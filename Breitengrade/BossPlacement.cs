using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Breitengrade
{
    /// <summary>
    /// Planetos: Die Bosse leben in den Städten ihres Bioms (das Stadtbau-Modul setzt sie vor die
    /// Schatzkammer) und nur dort. Jeder Boss lässt beim Tod zusätzlich einen Schlüssel fallen, der die
    /// Schatzkammern der Städte dieses Bioms öffnet.
    ///
    /// Hier: die Schlüssel als eigene Gegenstände, das Schloss an den Türen, der Schlüssel als Beute,
    /// und die alten Boss-Altäre: nicht gebaute fallen weg, schon gebaute rufen keinen Boss mehr,
    /// Vegvisir-Steine zeigen auf die nächste Stadt mit dem Boss.
    /// </summary>
    internal static class BossPlacement
    {
        /// <summary>Am Boss: Name des Schlüssels, den er fallen lässt.</summary>
        public const string BossTag = "breitengrade_schluessel";
        /// <summary>An einer Tür: Name des Schlüssels, der sie öffnet.</summary>
        public const string LockTag = "breitengrade_schloss";

        public sealed class Boss
        {
            public int Biome;
            public string Prefab, Key, KeyName, Location, Name;
        }

        public static readonly Boss[] Bosses =
        {
            new Boss { Biome = Latitude.Meadows, Prefab = "Eikthyr", Key = "BG_Key_Eikthyr", KeyName = "Eikthyrs Schlüssel", Location = "Eikthyrnir", Name = "Eikthyr" },
            new Boss { Biome = Latitude.BlackForest, Prefab = "gd_king", Key = "BG_Key_Elder", KeyName = "Schlüssel des Ältesten", Location = "GDKing", Name = "Der Älteste" },
            new Boss { Biome = Latitude.Swamp, Prefab = "Bonemass", Key = "BG_Key_Bonemass", KeyName = "Bonemass-Schlüssel", Location = "Bonemass", Name = "Bonemass" },
            new Boss { Biome = Latitude.Mountain, Prefab = "Dragon", Key = "BG_Key_Moder", KeyName = "Moders Schlüssel", Location = "Dragonqueen", Name = "Moder" },
            new Boss { Biome = Latitude.Plains, Prefab = "GoblinKing", Key = "BG_Key_Yagluth", KeyName = "Yagluths Schlüssel", Location = "GoblinKing", Name = "Yagluth" },
            new Boss { Biome = Latitude.Mistlands, Prefab = "SeekerQueen", Key = "BG_Key_Queen", KeyName = "Schlüssel der Königin", Location = "Mistlands_DvergrBossEntrance1", Name = "Die Königin" },
            new Boss { Biome = Latitude.AshLands, Prefab = "Fader", Key = "BG_Key_Fader", KeyName = "Faders Schlüssel", Location = "FaderLocation", Name = "Fader" },
        };

        public static string BiomeName(int b) =>
            b == Latitude.Meadows ? "Wiesen" : b == Latitude.BlackForest ? "Schwarzwald" : b == Latitude.Swamp ? "Sumpf" :
            b == Latitude.Mountain ? "Berge" : b == Latitude.Plains ? "Ebenen" : b == Latitude.Mistlands ? "Nebellande" :
            b == Latitude.AshLands ? "Aschlande" : b == Latitude.DeepNorth ? "Tiefer Norden" : "?";

        public static bool IsBossLocation(string prefab) => prefab != null && Bosses.Any(b => b.Location == prefab);

        // ------------------------------------------------------------ Schlüssel als Gegenstände

        static readonly Dictionary<string, GameObject> s_keys = new Dictionary<string, GameObject>();
        static GameObject s_holder;

        public static GameObject KeyPrefab(string name) => !string.IsNullOrEmpty(name) && s_keys.TryGetValue(name, out var go) ? go : null;

        /// <summary>Schlüssel einmal als Kopien des Krypta-Schlüssels anlegen (inaktiv, damit nichts startet).</summary>
        static void EnsureKeys(GameObject src)
        {
            if (s_keys.Count > 0 || src == null) return;
            s_holder = new GameObject("Breitengrade_Prefabs");
            s_holder.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(s_holder);
            foreach (var b in Bosses)
            {
                var go = UnityEngine.Object.Instantiate(src, s_holder.transform);
                go.name = b.Key;
                var drop = go.GetComponent<ItemDrop>();
                var shared = drop.m_itemData.m_shared;
                shared.m_name = b.KeyName;
                shared.m_description = $"Fällt, wenn {b.Name} stirbt. Öffnet die Schatzkammern der Städte im Biom {BiomeName(b.Biome)}.";
                shared.m_teleportable = true;
                shared.m_maxStackSize = 1;
                drop.m_itemData.m_dropPrefab = go;
                s_keys[b.Key] = go;
            }
            Plugin.Log.LogInfo($"[Bosse] {s_keys.Count} Schlüssel angelegt.");
        }

        static readonly System.Reflection.MethodInfo s_updateRegisters = AccessTools.Method(typeof(ObjectDB), "UpdateRegisters");

        internal static void Register(ObjectDB db)
        {
            if (db == null) return;
            EnsureKeys(db.GetItemPrefab("CryptKey"));
            bool changed = false;
            foreach (var go in s_keys.Values)
                if (!db.m_items.Contains(go)) { db.m_items.Add(go); changed = true; }
            if (changed) s_updateRegisters?.Invoke(db, null);
        }

        static readonly AccessTools.FieldRef<ZNetScene, Dictionary<int, GameObject>> s_named =
            AccessTools.FieldRefAccess<ZNetScene, Dictionary<int, GameObject>>("m_namedPrefabs");

        internal static void Register(ZNetScene scene)
        {
            if (scene == null) return;
            var named = s_named(scene);
            if (named.TryGetValue("CryptKey".GetStableHashCode(), out var src)) EnsureKeys(src);
            foreach (var go in s_keys.Values)
            {
                int h = go.name.GetStableHashCode();
                if (named.ContainsKey(h)) continue;
                named[h] = go;
                scene.m_prefabs.Add(go);
            }
        }

        // ------------------------------------------------------------ alte Boss-Altäre

        /// <summary>Nicht gebaute Boss-Altäre aus der Liste der Orte nehmen (läuft bei jedem Laden).</summary>
        public static void Fix(ZoneSystem zs)
        {
            if (!Planetos.Enabled || zs == null) return;
            var removed = new Dictionary<string, int>();
            int kept = 0;
            foreach (var kv in zs.m_locationInstances.ToList())
            {
                string prefab = kv.Value.m_location?.m_prefabName;
                if (!IsBossLocation(prefab)) continue;
                if (kv.Value.m_placed) { kept++; continue; }
                try
                {
                    CityBuilder.RemoveInstance(zs, kv.Key, kv.Value);
                    removed[prefab] = removed.TryGetValue(prefab, out int n) ? n + 1 : 1;
                }
                catch (Exception e) { Plugin.Log.LogWarning($"[Bosse] {prefab}: {e.Message}"); }
            }
            if (removed.Count > 0 || kept > 0)
                Plugin.Log.LogInfo("[Bosse] Alte Boss-Altäre entfernt: " +
                                   (removed.Count > 0 ? string.Join(", ", removed.Select(kv => $"{kv.Key} {kv.Value}")) : "keine") +
                                   (kept > 0 ? $"; {kept} schon gebaut (rufen keinen Boss mehr)" : "") + ".");
        }

        /// <summary>Alle Städte eines Bioms.</summary>
        public static List<CityBuilder.Plan> CitiesOf(int biome)
        {
            var names = new HashSet<string>(Planetos.Places.Where(p => p.biome == biome).Select(p => p.name));
            return CityBuilder.Plans.Where(p => names.Contains(p.Name)).ToList();
        }

        public static CityBuilder.Plan NearestCity(int biome, Vector3 from) =>
            CitiesOf(biome).OrderBy(p => (p.X - from.x) * (p.X - from.x) + (p.Z - from.z) * (p.Z - from.z)).FirstOrDefault();

        public static Boss ForBowl(OfferingBowl bowl)
        {
            if (bowl == null || bowl.m_bossPrefab == null) return null;
            string n = bowl.m_bossPrefab.name;
            return Bosses.FirstOrDefault(b => b.Prefab == n);
        }
    }

    [HarmonyPatch(typeof(ObjectDB), "Awake")]
    static class Patch_KeysObjectDB
    {
        static void Postfix(ObjectDB __instance) => BossPlacement.Register(__instance);
    }

    [HarmonyPatch(typeof(ObjectDB), "CopyOtherDB")]
    static class Patch_KeysObjectDBCopy
    {
        static void Postfix(ObjectDB __instance) => BossPlacement.Register(__instance);
    }

    [HarmonyPatch(typeof(ZNetScene), "Awake")]
    static class Patch_KeysZNetScene
    {
        static void Postfix(ZNetScene __instance) => BossPlacement.Register(__instance);
    }

    /// <summary>Türen der Schatzkammern: brauchen den Schlüssel des Bosses (er wird nicht verbraucht).</summary>
    [HarmonyPatch(typeof(Door), "Awake")]
    static class Patch_LockedDoor
    {
        static void Postfix(Door __instance)
        {
            var view = __instance.GetComponent<ZNetView>();
            var zdo = view != null && view.IsValid() ? view.GetZDO() : null;
            if (zdo == null) return;
            var key = BossPlacement.KeyPrefab(zdo.GetString(BossPlacement.LockTag));
            if (key == null) return;
            __instance.m_keyItem = key.GetComponent<ItemDrop>();
            __instance.m_consumeKey = false;
        }
    }

    /// <summary>Bosse in den Städten lassen beim Tod ihren Schlüssel fallen (zusätzlich zur normalen Beute).</summary>
    [HarmonyPatch(typeof(Character), "OnDeath")]
    static class Patch_BossKeyDrop
    {
        static void Prefix(Character __instance)
        {
            var view = __instance.GetComponent<ZNetView>();
            if (view == null || !view.IsValid() || !view.IsOwner()) return;
            var key = BossPlacement.KeyPrefab(view.GetZDO().GetString(BossPlacement.BossTag));
            if (key == null) return;
            var pos = __instance.transform.position + Vector3.up * 1.5f;
            UnityEngine.Object.Instantiate(key, pos, Quaternion.identity);
            Plugin.Log.LogInfo($"[Bosse] {__instance.m_name} hat {key.name} fallen lassen bei ({pos.x:0}, {pos.z:0}).");
            // besiegt merken (kommt beim Neubau der Stadt nicht wieder) und die Schatzkammer auf die Karte
            var boss = BossPlacement.Bosses.FirstOrDefault(b => b.Key == key.name);
            var city = boss != null ? BossPlacement.NearestCity(boss.Biome, pos) : null;
            if (city == null) return;
            BossProgress.MarkDefeated(city.Name);
            try { Patch_TreasurePins.Pin(boss, city.Name); }
            catch (Exception e) { Plugin.Log.LogWarning($"[Bosse] Schatzkammer-Pin {city.Name}: {e.Message}"); }
        }
    }

    /// <summary>Alte Boss-Altäre rufen keinen Boss mehr: der lebt jetzt in den Städten.</summary>
    [HarmonyPatch(typeof(OfferingBowl), nameof(OfferingBowl.Interact))]
    static class Patch_BowlInteract
    {
        static bool Prefix(OfferingBowl __instance, Humanoid user, bool hold, ref bool __result)
        {
            if (!Planetos.Enabled || hold) return true;
            var boss = BossPlacement.ForBowl(__instance);
            if (boss == null) return true;
            Patch_BowlUse.Tell(user, boss, __instance.transform.position);
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(OfferingBowl), nameof(OfferingBowl.UseItem))]
    static class Patch_BowlUse
    {
        static bool Prefix(OfferingBowl __instance, Humanoid user, ref bool __result)
        {
            if (!Planetos.Enabled) return true;
            var boss = BossPlacement.ForBowl(__instance);
            if (boss == null) return true;
            Tell(user, boss, __instance.transform.position);
            __result = true;
            return false;
        }

        internal static void Tell(Humanoid user, BossPlacement.Boss boss, Vector3 at)
        {
            var city = BossPlacement.NearestCity(boss.Biome, at);
            string where = city != null ? $" Die nächste: {city.Name}." : "";
            user?.Message(MessageHud.MessageType.Center,
                $"Hier erscheint kein Boss mehr. {boss.Name} wacht in den Städten im Biom {BossPlacement.BiomeName(boss.Biome)}.{where}");
        }
    }

    /// <summary>Vegvisir-Steine zu Boss-Altären markieren stattdessen die nächste Stadt mit dem Boss.</summary>
    [HarmonyPatch(typeof(Game), nameof(Game.DiscoverClosestLocation))]
    static class Patch_VegvisirToCity
    {
        static bool Prefix(string name, Vector3 point, string pinName, int pinType, bool showMap, bool discoverAll)
        {
            if (!Planetos.Enabled || Minimap.instance == null) return true;
            var boss = BossPlacement.Bosses.FirstOrDefault(b => b.Location == name);
            if (boss == null) return true;
            var cities = (discoverAll ? BossPlacement.CitiesOf(boss.Biome)
                                      : new List<CityBuilder.Plan> { BossPlacement.NearestCity(boss.Biome, point) })
                         .Where(c => c != null).ToList();
            if (cities.Count == 0) return true; // keine Stadt: wie bisher
            for (int i = 0; i < cities.Count; i++)
                Minimap.instance.DiscoverLocation(new Vector3(cities[i].X, cities[i].H, cities[i].Z), (Minimap.PinType)pinType, pinName, showMap && i == 0);
            Plugin.Log.LogInfo($"[Bosse] Vegvisir {name}: {string.Join(", ", cities.Select(c => c.Name))}");
            return false;
        }
    }
}

namespace Breitengrade
{
    /// <summary>
    /// Wer einen Boss-Schlüssel trägt, bekommt die Schatzkammern dieses Bosses auf der Karte markiert
    /// (Pin an der Tür, eine pro Stadt). Prüft alle paar Sekunden; jeder Schlüssel nur einmal pro Sitzung.
    /// </summary>
    [HarmonyPatch(typeof(Player), "Update")]
    static class Patch_TreasurePins
    {
        static readonly AccessTools.FieldRef<ZDOMan, Dictionary<ZDOID, ZDO>> s_objects =
            AccessTools.FieldRefAccess<ZDOMan, Dictionary<ZDOID, ZDO>>("m_objectsByID");
        static readonly HashSet<string> s_done = new HashSet<string>();
        static float s_timer;

        static void Postfix(Player __instance)
        {
            if (!Planetos.Enabled || __instance != Player.m_localPlayer || Minimap.instance == null || ZDOMan.instance == null) return;
            if ((s_timer += Time.deltaTime) < 5f) return;
            s_timer = 0f;
            var inv = __instance.GetInventory();
            foreach (var boss in BossPlacement.Bosses)
            {
                if (s_done.Contains(boss.Key)) continue;
                var drop = BossPlacement.KeyPrefab(boss.Key)?.GetComponent<ItemDrop>();
                if (drop == null || !inv.HaveItem(drop.m_itemData.m_shared.m_name)) continue;
                s_done.Add(boss.Key);
                try { Pin(boss); }
                catch (Exception e) { Plugin.Log.LogWarning($"[Bosse] Schatzkammer-Pins für {boss.Name}: {e.Message}"); }
            }
        }

        /// <summary>Pins an die Schatzkammer-Türen dieses Bosses (nur in einer Stadt, wenn angegeben).</summary>
        internal static void Pin(BossPlacement.Boss boss, string onlyCity = null)
        {
            if (Minimap.instance == null || ZDOMan.instance == null) return;
            // Türen mit dem Schloss dieses Schlüssels, je Stadt die erste
            var perCity = new Dictionary<string, Vector3>();
            foreach (var zdo in s_objects(ZDOMan.instance).Values)
            {
                if (zdo.GetString(BossPlacement.LockTag) != boss.Key) continue;
                var pos = zdo.GetPosition();
                var city = CityBuilder.Plans.OrderBy(p => (p.X - pos.x) * (p.X - pos.x) + (p.Z - pos.z) * (p.Z - pos.z)).FirstOrDefault();
                string name = city?.Name ?? "?";
                if (onlyCity != null && name != onlyCity) continue;
                if (!perCity.ContainsKey(name)) perCity[name] = pos;
            }
            foreach (var kv in perCity)
                Minimap.instance.DiscoverLocation(kv.Value, Minimap.PinType.Boss, $"Schatzkammer {boss.Name}", false);
            if (perCity.Count > 0)
                Player.m_localPlayer?.Message(MessageHud.MessageType.Center,
                    onlyCity != null ? $"Schatzkammer in {onlyCity} auf der Karte markiert" : $"Schatzkammer von {boss.Name} auf der Karte markiert");
            Plugin.Log.LogInfo($"[Bosse] Schatzkammer-Pins für {boss.Name}: " +
                (perCity.Count == 0 ? "keine Tür gefunden" : string.Join(", ", perCity.Select(kv => $"{kv.Key} ({kv.Value.x:0}, {kv.Value.z:0})"))));
        }
    }
}

namespace Breitengrade
{
    /// <summary>
    /// Besiegte Stadt-Bosse je Welt (Datei neben den Stadtplänen). Beim Neubau einer Stadt kommt ein
    /// besiegter Boss nicht wieder; in einer neuen Welt ist die Liste leer, dort wacht wieder jeder Boss.
    /// Öffentlich, damit das Stadtbau-Modul es nutzen kann.
    /// </summary>
    public static class BossProgress
    {
        static HashSet<string> s_set;
        static long s_world = long.MinValue;

        static string FilePath() => CityBuilder.SaveFile() + ".bosse";

        static HashSet<string> Set()
        {
            long uid = ZNet.instance != null ? ZNet.instance.GetWorldUID() : 0L;
            if (s_set != null && uid == s_world) return s_set;
            s_world = uid;
            s_set = new HashSet<string>();
            string f = FilePath();
            if (System.IO.File.Exists(f))
                foreach (var line in System.IO.File.ReadAllLines(f))
                    if (!string.IsNullOrWhiteSpace(line)) s_set.Add(line.Trim());
            return s_set;
        }

        public static bool IsDefeated(string city) => !string.IsNullOrEmpty(city) && Set().Contains(city);

        public static void MarkDefeated(string city)
        {
            if (string.IsNullOrEmpty(city) || !Set().Add(city)) return;
            System.IO.File.AppendAllText(FilePath(), city + System.Environment.NewLine);
            Plugin.Log.LogInfo($"[Bosse] Boss in {city} besiegt (kommt beim Neubau nicht wieder).");
        }
    }
}
