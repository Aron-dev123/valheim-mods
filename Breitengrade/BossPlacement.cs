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
    public static class BossPlacement
    {
        /// <summary>Am Boss: Name des Schlüssels, den er fallen lässt.</summary>
        public const string BossTag = "breitengrade_schluessel";
        /// <summary>An einer Tür: Name des Schlüssels, der sie öffnet.</summary>
        public const string LockTag = "breitengrade_schloss";

        public sealed class Boss
        {
            public int Biome;
            public string Prefab, Key, KeyName, Location, Name;
            /// <summary>Wegweiser-Stein (Vegvisir), der zu den Städten dieses Bosses führt.</summary>
            public string Vegvisir;
            /// <summary>Nur in diesen Städten (null = alle Städte des Bioms).</summary>
            public string[] Cities;
        }

        /// <summary>Reihenfolge = Spielfortschritt. Ingame-Texte englisch.</summary>
        public static readonly Boss[] Bosses =
        {
            new Boss { Biome = Latitude.Meadows, Prefab = "Eikthyr", Key = "BG_Key_Eikthyr", KeyName = "Eikthyr's Key", Location = "Eikthyrnir", Name = "Eikthyr", Vegvisir = "Vegvisir_Eikthyr" },
            new Boss { Biome = Latitude.BlackForest, Prefab = "gd_king", Key = "BG_Key_Elder", KeyName = "The Elder's Key", Location = "GDKing", Name = "The Elder", Vegvisir = "Vegvisir_GDKing" },
            new Boss { Biome = Latitude.Swamp, Prefab = "Bonemass", Key = "BG_Key_Bonemass", KeyName = "Bonemass Key", Location = "Bonemass", Name = "Bonemass", Vegvisir = "Vegvisir_Bonemass" },
            new Boss { Biome = Latitude.Mountain, Prefab = "Dragon", Key = "BG_Key_Moder", KeyName = "Moder's Key", Location = "Dragonqueen", Name = "Moder", Vegvisir = "Vegvisir_DragonQueen" },
            new Boss { Biome = Latitude.Plains, Prefab = "GoblinKing", Key = "BG_Key_Yagluth", KeyName = "Yagluth's Key", Location = "GoblinKing", Name = "Yagluth", Vegvisir = "Vegvisir_GoblinKing" },
            new Boss { Biome = Latitude.Mistlands, Prefab = "SeekerQueen", Key = "BG_Key_Queen", KeyName = "The Queen's Key", Location = "Mistlands_DvergrBossEntrance1", Name = "The Queen", Vegvisir = "Vegvisir_SeekerQueen" },
            new Boss { Biome = Latitude.AshLands, Prefab = "Fader", Key = "BG_Key_Fader", KeyName = "Fader's Key", Location = "FaderLocation", Name = "Fader", Vegvisir = "Vegvisir_Fader" },
            // Finale: nur im Land des ewigen Winters. Den Namen des Altars liest Register() aus dem Vegvisir.
            new Boss { Biome = Latitude.DeepNorth, Prefab = "FrozenKing", Key = "BG_Key_Kall", KeyName = "Kall's Key", Location = null, Name = "Kall Fimbulbringer", Vegvisir = "Vegvisir_DNBoss",
                       Cities = new[] { "Lands of Always Winter" } },
        };

        /// <summary>Der Boss der Stadt, oder null (z. B. Hardhome und Thenn: dort wacht kein Boss).</summary>
        public static Boss BossFor(string city)
        {
            if (string.IsNullOrEmpty(city)) return null;
            int i = Array.FindIndex(Planetos.Places, p => p.name == city);
            if (i < 0) return null;
            int biome = Planetos.Places[i].biome;
            foreach (var b in Bosses)
                if (b.Biome == biome && (b.Cities == null || b.Cities.Contains(city))) return b;
            return null;
        }

        /// <summary>Der Boss nach diesem (für den Wegweiser-Stein in seiner Schatzkammer), oder null.</summary>
        public static Boss Next(Boss b)
        {
            int i = Array.IndexOf(Bosses, b);
            return i >= 0 && i + 1 < Bosses.Length ? Bosses[i + 1] : null;
        }

        public static string BiomeName(int b) =>
            b == Latitude.Meadows ? "the Meadows" : b == Latitude.BlackForest ? "the Black Forest" : b == Latitude.Swamp ? "the Swamp" :
            b == Latitude.Mountain ? "the Mountains" : b == Latitude.Plains ? "the Plains" : b == Latitude.Mistlands ? "the Mistlands" :
            b == Latitude.AshLands ? "the Ashlands" : b == Latitude.DeepNorth ? "the Deep North" : "?";

        public static bool IsBossLocation(string prefab) => prefab != null && Bosses.Any(b => b.Location == prefab);

        /// <summary>Gilt das Ding als Boss dieser Art (Kall hat drei Phasen: FrozenKing, _p2, _p3)?</summary>
        public static bool IsKall(string prefab) => prefab != null && prefab.StartsWith("FrozenKing");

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
                shared.m_description = b.Cities != null ? $"Dropped by {b.Name}. Opens the treasury of {string.Join(", ", b.Cities)}."
                                                         : $"Dropped by {b.Name}. Opens the treasuries of the cities of {BiomeName(b.Biome)}.";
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

        /// <summary>Alle Städte dieses Bosses.</summary>
        public static List<CityBuilder.Plan> CitiesOf(Boss boss) =>
            CityBuilder.Plans.Where(p => BossFor(p.Name) == boss).ToList();

        public static CityBuilder.Plan NearestCity(Boss boss, Vector3 from) =>
            CitiesOf(boss).OrderBy(p => (p.X - from.x) * (p.X - from.x) + (p.Z - from.z) * (p.Z - from.z)).FirstOrDefault();

        public static Boss ForBowl(OfferingBowl bowl)
        {
            if (bowl == null || bowl.m_bossPrefab == null) return null;
            string n = bowl.m_bossPrefab.name;
            return Bosses.FirstOrDefault(b => b.Prefab == n);
        }

        /// <summary>Zu welchem Boss führt dieser Wegweiser-Stein? (nach Bauteil-Name oder Ziel-Ort)</summary>
        public static Boss ForVegvisir(Vegvisir v)
        {
            if (v == null) return null;
            string prefab = Utils.GetPrefabName(v.gameObject);
            var b = Bosses.FirstOrDefault(x => x.Vegvisir == prefab || StoneName(x) == prefab);
            if (b != null) return b;
            foreach (var l in v.m_locations)
            {
                b = Bosses.FirstOrDefault(x => x.Location != null && x.Location == l.m_locationName);
                if (b != null) return b;
            }
            return null;
        }

        // ------------------------------------------------------------ Wegweiser-Steine

        /// <summary>Name des eigenen, speicherbaren Wegweiser-Steins zu diesem Boss.</summary>
        public static string StoneName(Boss b) => b?.Vegvisir == null ? null : "BG_Wegstein_" + b.Key.Replace("BG_Key_", "");

        static GameObject s_stoneHolder;
        static readonly Dictionary<string, GameObject> s_stones = new Dictionary<string, GameObject>();

        /// <summary>Name eines Orts: m_prefabName, falls noch leer der Name der Prefab-Referenz.</summary>
        static string LocName(ZoneSystem.ZoneLocation l)
        {
            if (l == null) return null;
            if (!string.IsNullOrEmpty(l.m_prefabName)) return l.m_prefabName;
            try { return l.m_prefab.name; } catch (Exception) { return null; }
        }

        // Gefundene Vegvisire: Ziel-Ort (Altar) → Stein; irgendeiner als Ersatz (alle sehen gleich aus,
        // wohin ein Stein führt, entscheidet sein Name, siehe ForVegvisir)
        static Dictionary<string, Vegvisir> s_vegByAltar;
        static Vegvisir s_anyVeg;

        static string VegCacheFile() =>
            System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "Breitengrade", "wegstein_orte.txt");

        /// <summary>
        /// Vegvisire im Spiel suchen. Sie sind keine eigenen Orte, sondern stecken in anderen Orten. Beim ersten
        /// Mal werden alle Orte durchsucht (dauert einen Moment), die Namen der Orte mit Vegvisir werden
        /// gemerkt; danach werden nur diese geladen.
        /// </summary>
        static void FindVegvisirs(ZoneSystem zs)
        {
            if (s_vegByAltar != null) return;
            s_vegByAltar = new Dictionary<string, Vegvisir>();
            var all = zs.m_locations.Where(l => l != null && l.m_prefab.IsValid).ToList();
            List<ZoneSystem.ZoneLocation> list = null;
            string cache = VegCacheFile();
            if (System.IO.File.Exists(cache))
            {
                var names = new HashSet<string>(System.IO.File.ReadAllLines(cache).Select(x => x.Trim()).Where(x => x.Length > 0));
                list = all.Where(l => names.Contains(LocName(l))).ToList();
                if (list.Count == 0) list = null;
            }
            bool full = list == null;
            if (full) list = all;
            var t0 = DateTime.Now;
            var withVeg = new List<string>();
            foreach (var l in list)
            {
                GameObject asset;
                try { l.m_prefab.Load(); asset = l.m_prefab.Asset; }
                catch (Exception) { continue; }
                bool keep = false;
                if (asset != null)
                    foreach (var v in asset.GetComponentsInChildren<Vegvisir>(true))
                    {
                        if (s_anyVeg == null) { s_anyVeg = v; keep = true; }
                        foreach (var loc in v.m_locations)
                            if (!string.IsNullOrEmpty(loc.m_locationName) && !s_vegByAltar.ContainsKey(loc.m_locationName))
                            { s_vegByAltar[loc.m_locationName] = v; keep = true; }
                    }
                if (keep) withVeg.Add(LocName(l));
                else l.m_prefab.Release(); // nicht gebraucht: wieder freigeben (die Kopien brauchen die übrigen)
            }
            if (full && withVeg.Count > 0) System.IO.File.WriteAllLines(cache, withVeg);
            Plugin.Log.LogInfo($"[Bosse] Vegvisire gesucht in {list.Count} Orten ({(DateTime.Now - t0).TotalSeconds:0.0} s): " +
                               $"in {string.Join(", ", withVeg)}; Ziele {string.Join(", ", s_vegByAltar.Keys)}.");
        }

        /// <summary>
        /// Die Vegvisir-Steine des Spiels sind Teil von Orten (keine eigenen Netz-Objekte). Hier wird je Boss
        /// ein Stein aus einem Ort kopiert und als speicherbares Objekt angemeldet. Muss vor dem Erzeugen der
        /// ersten Objekte laufen, sonst löscht das Spiel gespeicherte Steine als „ungültig“.
        /// </summary>
        internal static void EnsureStones(ZoneSystem zs)
        {
            var scene = ZNetScene.instance;
            if (zs == null || scene == null) return;
            var named = s_named(scene);
            if (Bosses.All(b => StoneName(b) == null || (s_stones.TryGetValue(StoneName(b), out var g0) && g0 != null)))
            {
                foreach (var kv in s_stones) { int h0 = kv.Key.GetStableHashCode(); if (!named.ContainsKey(h0)) { named[h0] = kv.Value; scene.m_prefabs.Add(kv.Value); } }
                return;
            }
            FindVegvisirs(zs);
            int made = 0;
            foreach (var b in Bosses)
            {
                string name = StoneName(b);
                if (name == null) continue;
                if (!s_stones.TryGetValue(name, out var go) || go == null)
                {
                    Vegvisir v = null;
                    if (b.Location != null) s_vegByAltar.TryGetValue(b.Location, out v);
                    if (v == null && b.Location == null)
                    {
                        // Kall: Altar aus dem Stein im Tiefen Norden
                        var dn = s_vegByAltar.FirstOrDefault(kv => kv.Key.StartsWith("DN", StringComparison.OrdinalIgnoreCase));
                        if (dn.Value != null) { v = dn.Value; b.Location = dn.Key; Plugin.Log.LogInfo($"[Bosse] Altar von {b.Name}: {b.Location}"); }
                    }
                    if (v == null) v = s_anyVeg; // gleiches Aussehen, Ziel kommt aus dem Namen
                    if (v == null) { Plugin.Log.LogWarning($"[Bosse] Kein Vegvisir im Spiel gefunden, kein Wegweiser zu {b.Name}."); continue; }
                    if (s_stoneHolder == null)
                    {
                        s_stoneHolder = new GameObject("BG_Wegsteine");
                        s_stoneHolder.SetActive(false);
                        UnityEngine.Object.DontDestroyOnLoad(s_stoneHolder);
                    }
                    go = UnityEngine.Object.Instantiate(v.gameObject, s_stoneHolder.transform);
                    go.name = name;
                    go.transform.localPosition = Vector3.zero;
                    go.transform.localRotation = Quaternion.identity;
                    // Teile des Orts, die selbst Netz-Objekte sind oder den Ort steuern, gehören nicht dazu
                    foreach (var nv in go.GetComponentsInChildren<ZNetView>(true))
                        if (nv.gameObject != go) UnityEngine.Object.DestroyImmediate(nv.gameObject);
                    foreach (var c in go.GetComponentsInChildren<Location>(true)) UnityEngine.Object.DestroyImmediate(c);
                    foreach (var c in go.GetComponentsInChildren<LocationProxy>(true)) UnityEngine.Object.DestroyImmediate(c);
                    var view = go.GetComponent<ZNetView>() ?? go.AddComponent<ZNetView>();
                    view.m_persistent = true;
                    view.m_type = ZDO.ObjectType.Default;
                    s_stones[name] = go;
                    made++;
                }
                int h = name.GetStableHashCode();
                if (!named.ContainsKey(h)) { named[h] = go; scene.m_prefabs.Add(go); }
            }
            if (made > 0) Plugin.Log.LogInfo($"[Bosse] {made} Wegweiser-Steine angelegt.");
        }

        static readonly System.Reflection.MethodInfo s_explore =
            AccessTools.Method(typeof(Minimap), "Explore", new[] { typeof(Vector3), typeof(float) });

        /// <summary>Halbmesser der aufgedeckten Fläche um jede Stadt (Meter).</summary>
        public const float RevealRadius = 320f;

        /// <summary>Deckt die Karte um alle Städte dieses Bosses auf und zeigt die nächste.</summary>
        public static void Reveal(Boss boss, Humanoid user, Vector3 from)
        {
            var map = Minimap.instance;
            var cities = CitiesOf(boss);
            if (map == null || cities.Count == 0)
            {
                user?.Message(MessageHud.MessageType.Center, $"The runes are silent. {boss.Name} dwells nowhere in this world.");
                return;
            }
            foreach (var c in cities)
                s_explore?.Invoke(map, new object[] { new Vector3(c.X, 0f, c.Z), RevealRadius + c.R * 0.5f });
            var near = cities.OrderBy(c => (c.X - from.x) * (c.X - from.x) + (c.Z - from.z) * (c.Z - from.z)).First();
            map.ShowPointOnMap(new Vector3(near.X, 0f, near.Z));
            string where = cities.Count == 1 ? near.Name : $"{cities.Count} cities";
            user?.Message(MessageHud.MessageType.Center, $"The runes reveal where {boss.Name} awaits: {where}");
            Plugin.Log.LogInfo($"[Bosse] Wegweiser {boss.Name}: {string.Join(", ", cities.Select(c => c.Name))} aufgedeckt.");
        }

        /// <summary>
        /// Einmal je Welt: Wegweiser zu Eikthyr am Startplatz (neben dem Tempel). Die weiteren Steine
        /// stehen in den Schatzkammern (baut das Stadtbau-Modul).
        /// </summary>
        public static void PlaceSpawnStone(Vector3 temple)
        {
            if (!Planetos.Enabled || ZNet.instance == null || !ZNet.instance.IsServer() || ZNetScene.instance == null) return;
            string flag = CityBuilder.SaveFile() + ".wegstein";
            if (System.IO.File.Exists(flag)) return;
            var first = Bosses[0];
            string stone = StoneName(first);
            if (ZNetScene.instance.GetPrefab(stone) == null)
            {
                Plugin.Log.LogWarning($"[Bosse] Wegweiser {stone} nicht gefunden, kein Stein am Startplatz.");
                return;
            }
            // 18 m südlich vom Tempel, mit Blick zum Tempel
            var pos = temple + new Vector3(0f, 0f, -18f);
            pos.y = WorldGenerator.instance.GetHeight(pos.x, pos.z);
            MageTower.Spawn(stone, pos, Quaternion.Euler(0f, 0f, 0f));
            System.IO.File.WriteAllText(flag, $"{pos.x:0.0};{pos.y:0.0};{pos.z:0.0}");
            Plugin.Log.LogInfo($"[Bosse] Wegweiser zu {first.Name} am Startplatz aufgestellt ({pos.x:0}, {pos.z:0}).");
        }

        // ------------------------------------------------------------ Schatzkammern und Karten-Pins

        static Dictionary<string, Vector3> s_treasuries;
        static long s_treasuryWorld = long.MinValue;

        static string TreasuryFile() => CityBuilder.SaveFile() + ".schatz";

        static Dictionary<string, Vector3> Treasuries()
        {
            long uid = ZNet.instance != null ? ZNet.instance.GetWorldUID() : 0L;
            if (s_treasuries != null && uid == s_treasuryWorld) return s_treasuries;
            s_treasuryWorld = uid;
            s_treasuries = new Dictionary<string, Vector3>();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string f = TreasuryFile();
            if (System.IO.File.Exists(f))
                foreach (var line in System.IO.File.ReadAllLines(f))
                {
                    var p = line.Split(';');
                    if (p.Length < 4) continue;
                    if (float.TryParse(p[1], System.Globalization.NumberStyles.Float, inv, out float x) &&
                        float.TryParse(p[2], System.Globalization.NumberStyles.Float, inv, out float y) &&
                        float.TryParse(p[3], System.Globalization.NumberStyles.Float, inv, out float z))
                        s_treasuries[p[0]] = new Vector3(x, y, z);
                }
            return s_treasuries;
        }

        /// <summary>Tür der Schatzkammer einer Stadt merken (ruft das Stadtbau-Modul beim Bauen).</summary>
        public static void SetTreasury(string city, Vector3 door)
        {
            var t = Treasuries();
            t[city] = door;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            System.IO.File.WriteAllLines(TreasuryFile(), t.Select(kv => string.Format(inv, "{0};{1:0.0};{2:0.0};{3:0.0}", kv.Key, kv.Value.x, kv.Value.y, kv.Value.z)));
        }

        public static bool TryGetTreasury(string city, out Vector3 door) => Treasuries().TryGetValue(city, out door);

        static readonly AccessTools.FieldRef<Minimap, List<Minimap.PinData>> s_pins =
            AccessTools.FieldRefAccess<Minimap, List<Minimap.PinData>>("m_pins");

        /// <summary>Frühere Namen von Städten (umbenannt oder entfernt): deren Pins kommen weg.</summary>
        public static readonly HashSet<string> OldCityNames =
            new HashSet<string>(Planetos.Renamed.Keys.Concat(Planetos.Removed));

        /// <summary>
        /// Genau ein Pin je Stadt: Boss-Symbol für Städte mit Boss, Haus für Städte ohne (Hardhome, Thenn).
        /// Nach dem Sieg über den Boss sitzt der Pin (abgehakt) an der Schatzkammer-Tür: "&lt;Stadt&gt; Treasury".
        /// <paramref name="move"/>: auch schon vorhandene Pins an die richtige Stelle setzen.
        /// </summary>
        public static void RefreshPins(string onlyCity = null, bool move = false)
        {
            var map = Minimap.instance;
            if (map == null || !Planetos.Enabled) return;
            var pins = s_pins(map);
            if (pins == null) return;
            int added = 0, removed = 0;

            // alte Schatzkammer-Pins (frühere Version, deutsch) und Pins umbenannter/entfernter Städte
            if (onlyCity == null)
                foreach (var old in pins.Where(p => p.m_name != null &&
                                                    (p.m_name.StartsWith("Schatzkammer") ||
                                                     (OldCityNames.Contains(p.m_name) && (p.m_type == Minimap.PinType.Icon1 || p.m_type == Minimap.PinType.Boss)))).ToList())
                { map.RemovePin(old); removed++; }

            foreach (var plan in CityBuilder.Plans)
            {
                if (onlyCity != null && plan.Name != onlyCity) continue;
                if (!Planetos.Places.Any(p => p.name == plan.Name)) continue;
                var boss = BossFor(plan.Name);
                bool won = boss != null && BossProgress.IsDefeated(plan.Name) && TryGetTreasury(plan.Name, out _);
                var type = boss != null ? Minimap.PinType.Boss : Minimap.PinType.Icon1;
                string name = won ? $"{plan.Name} Treasury" : plan.Name;
                Vector3 pos;
                if (won) TryGetTreasury(plan.Name, out pos);
                else if (!PointsOfInterest.PinPositions.TryGetValue(plan.Name, out pos)) pos = new Vector3(plan.X, plan.H, plan.Z);

                // alle Pins dieser Stadt (eigener Name, Schatzkammer-Name, Boss-Pins vom Vegvisir in der Stadt)
                float r2 = (plan.R + 40f) * (plan.R + 40f);
                Minimap.PinData keep = null;
                foreach (var pin in pins.ToList())
                {
                    bool ours = pin.m_name == plan.Name || pin.m_name == $"{plan.Name} Treasury";
                    bool near = (pin.m_pos.x - plan.X) * (pin.m_pos.x - plan.X) + (pin.m_pos.z - plan.Z) * (pin.m_pos.z - plan.Z) < r2;
                    if (!ours && !(near && pin.m_type == Minimap.PinType.Boss)) continue;
                    if (keep == null && pin.m_name == name && pin.m_type == type) { keep = pin; continue; }
                    map.RemovePin(pin);
                    removed++;
                }
                if (keep == null)
                {
                    keep = map.AddPin(pos, type, name, true, won, 0L, default);
                    added++;
                }
                else if (move) keep.m_pos = pos;
                keep.m_checked = won;
            }
            if (added > 0 || removed > 0)
                Plugin.Log.LogInfo($"[Karte] Stadt-Pins: {added} gesetzt, {removed} entfernt" + (onlyCity != null ? $" ({onlyCity})." : "."));
        }

        // ------------------------------------------------------------ Sieg über einen Boss

        /// <summary>Boss besiegt: Schlüssel fallen lassen, Stadt merken, Pin an die Schatzkammer.</summary>
        internal static void Defeated(Boss boss, Vector3 pos)
        {
            var key = KeyPrefab(boss.Key);
            if (key != null)
            {
                UnityEngine.Object.Instantiate(key, pos + Vector3.up * 1.5f, Quaternion.identity);
                Plugin.Log.LogInfo($"[Bosse] {boss.Name} hat {key.name} fallen lassen bei ({pos.x:0}, {pos.z:0}).");
            }
            var city = NearestCity(boss, pos);
            if (city == null) return;
            BossProgress.MarkDefeated(city.Name);
            try
            {
                RefreshPins(city.Name, true);
                if (TryGetTreasury(city.Name, out _))
                    Player.m_localPlayer?.Message(MessageHud.MessageType.Center, $"{boss.Name} is defeated. The treasury of {city.Name} is marked on your map.");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"[Bosse] Schatzkammer-Pin {city.Name}: {e.Message}"); }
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

    /// <summary>
    /// Bosse in den Städten lassen beim Tod ihren Schlüssel fallen (zusätzlich zur normalen Beute).
    /// Kall hat drei Phasen (FrozenKing, _p2, _p3): erst wenn nach dem Tod keine Phase mehr lebt,
    /// gilt er als besiegt.
    /// </summary>
    [HarmonyPatch(typeof(Character), "OnDeath")]
    static class Patch_BossKeyDrop
    {
        static void Prefix(Character __instance)
        {
            var view = __instance.GetComponent<ZNetView>();
            if (view == null || !view.IsValid() || !view.IsOwner()) return;
            var pos = __instance.transform.position;
            string prefab = Utils.GetPrefabName(__instance.gameObject);
            var boss = BossPlacement.Bosses.FirstOrDefault(b => b.Key == view.GetZDO().GetString(BossPlacement.BossTag));
            if (BossPlacement.IsKall(prefab))
            {
                // auch die späteren Phasen (ohne Markierung), aber nur am Finale-Ort
                var kall = BossPlacement.Bosses.First(b => b.Prefab == "FrozenKing");
                var city = BossPlacement.NearestCity(kall, pos);
                if (city == null || (city.X - pos.x) * (city.X - pos.x) + (city.Z - pos.z) * (city.Z - pos.z) > (city.R + 150f) * (city.R + 150f)) return;
                Patch_BossWatch.KallDied(kall, pos, prefab);
                return;
            }
            if (boss != null) BossPlacement.Defeated(boss, pos);
        }
    }

    /// <summary>Wartet nach Kalls Tod kurz, ob eine nächste Phase erscheint.</summary>
    [HarmonyPatch(typeof(Player), "Update")]
    static class Patch_BossWatch
    {
        static BossPlacement.Boss s_boss;
        static Vector3 s_pos;
        static float s_at = -1f;

        internal static void KallDied(BossPlacement.Boss boss, Vector3 pos, string phase)
        {
            s_boss = boss; s_pos = pos; s_at = Time.time;
            Plugin.Log.LogInfo($"[Bosse] {phase} tot bei ({pos.x:0}, {pos.z:0}), warte auf nächste Phase …");
        }

        static void Postfix(Player __instance)
        {
            if (s_boss == null || __instance != Player.m_localPlayer || Time.time - s_at < 6f) return;
            var boss = s_boss;
            s_boss = null;
            bool alive = Character.GetAllCharacters().Any(c => c != null && !c.IsDead() && BossPlacement.IsKall(Utils.GetPrefabName(c.gameObject)) &&
                                                                (c.transform.position - s_pos).sqrMagnitude < 150f * 150f);
            if (alive) { Plugin.Log.LogInfo("[Bosse] Kall lebt weiter (nächste Phase)."); return; }
            BossPlacement.Defeated(boss, s_pos);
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
            var city = BossPlacement.NearestCity(boss, at);
            string where = city != null ? $" The nearest: {city.Name}." : "";
            user?.Message(MessageHud.MessageType.Center,
                $"No boss answers here anymore. {boss.Name} dwells in the cities of {BossPlacement.BiomeName(boss.Biome)}.{where}");
        }
    }

    /// <summary>
    /// Wegweiser-Steine (Vegvisir) zu einem Boss decken die Karte um alle Städte dieses Bosses auf
    /// (statt einen Altar zu markieren). Gilt für die Steine in den Schatzkammern, am Startplatz und
    /// die alten in der Welt.
    /// </summary>
    /// <summary>Wegweiser-Steine anmelden, sobald die Orte bekannt sind (vor den ersten Objekten).</summary>
    [HarmonyPatch(typeof(ZoneSystem), "SetupLocations")]
    static class Patch_RegisterStones
    {
        static void Postfix(ZoneSystem __instance)
        {
            try { BossPlacement.EnsureStones(__instance); }
            catch (Exception e) { Plugin.Log.LogError("[Bosse] Wegweiser-Steine: " + e); }
        }
    }

    /// <summary>Zweiter Versuch am Ende von ZoneSystem.Start (falls die Ortsnamen erst dann stehen).</summary>
    [HarmonyPatch(typeof(ZoneSystem), "Start")]
    static class Patch_RegisterStonesStart
    {
        static void Postfix(ZoneSystem __instance)
        {
            try { BossPlacement.EnsureStones(__instance); }
            catch (Exception e) { Plugin.Log.LogError("[Bosse] Wegweiser-Steine: " + e); }
        }
    }

    [HarmonyPatch(typeof(Vegvisir), nameof(Vegvisir.Interact))]
    static class Patch_VegvisirToCity
    {
        static bool Prefix(Vegvisir __instance, Humanoid character, bool hold, ref bool __result)
        {
            if (!Planetos.Enabled || hold || Minimap.instance == null) return true;
            var boss = BossPlacement.ForVegvisir(__instance);
            if (boss == null) return true;
            BossPlacement.Reveal(boss, character, __instance.transform.position);
            __result = true;
            return false;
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
                    if (!string.IsNullOrWhiteSpace(line))
                        s_set.Add(Planetos.Renamed.TryGetValue(line.Trim(), out var nn) ? nn : line.Trim());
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
