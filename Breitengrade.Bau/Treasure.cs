using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Breitengrade.Bau
{
    /// <summary>
    /// Schatzkammern in den Hauptgebäuden: Im ersten großen Saal der Stadt (wenn es keinen gibt: im größten
    /// Bau des Wahrzeichens, sonst im größten Haus) stehen Truhen voller Ressourcen des Bioms, dazu je eine
    /// Truhe für jedes frühere Biom und alle Werkbänke (samt Ausbauten) des Bioms und aller früheren.
    /// Vor der Tür wacht der Boss des Bioms; sein Schlüssel öffnet die Tür (Schloss und Schlüssel kommen
    /// aus der Hauptmod). Weitere Säle der Stadt bekommen nur Truhen des Bioms und sind ebenso verschlossen.
    /// Im Tiefen Norden gibt es keinen Boss: dort bewachen starke Gegner die offene Kammer.
    /// </summary>
    public static partial class Builder
    {
        /// <summary>Wachen und Bosse tragen diese Markierung (statt der Bau-Markierung, damit sie verwundbar bleiben).</summary>
        public const string GuardMarker = "breitengrade_wache";
        // gleiche Namen wie in der Hauptmod (BossPlacement), hier wiederholt, damit das Modul allein neu geladen werden kann
        const string BossTag = "breitengrade_schluessel";
        const string LockTag = "breitengrade_schloss";

        // Welcher Boss in welcher Stadt wacht, steht in der Hauptmod (BossPlacement.BossFor).

        /// <summary>Biome in der Reihenfolge des Spiels (Index = Stufe).</summary>
        static readonly int[] BiomeOrder =
            { Latitude.Meadows, Latitude.BlackForest, Latitude.Swamp, Latitude.Mountain, Latitude.Plains, Latitude.Mistlands, Latitude.AshLands, Latitude.DeepNorth };

        static int Tier(int biome) => Math.Max(0, Array.IndexOf(BiomeOrder, biome));

        // Name, Anzahl voller Stapel (0.5 = halber Stapel)
        static readonly Dictionary<int, (string item, float stacks)[]> Loot = new Dictionary<int, (string, float)[]>
        {
            [Latitude.Meadows] = new[]
            {
                ("Wood", 3f), ("Stone", 3f), ("Flint", 2f), ("Resin", 2f), ("LeatherScraps", 2f), ("DeerHide", 2f),
                ("Feathers", 2f), ("RawMeat", 1f), ("DeerMeat", 1f), ("NeckTail", 1f), ("Raspberry", 1f),
                ("Mushroom", 1f), ("Dandelion", 1f), ("Honey", 1f), ("QueenBee", 0.5f), ("BeechSeeds", 1f),
                ("Coins", 0.5f), ("Amber", 1f),
            },
            [Latitude.BlackForest] = new[]
            {
                ("Wood", 2f), ("FineWood", 2f), ("RoundLog", 2f), ("Stone", 2f), ("CopperOre", 3f), ("TinOre", 3f),
                ("Copper", 2f), ("Tin", 2f), ("Bronze", 2f), ("Coal", 2f), ("Resin", 2f), ("TrollHide", 2f),
                ("GreydwarfEye", 2f), ("AncientSeed", 0.5f), ("BoneFragments", 2f), ("SurtlingCore", 1f),
                ("Thistle", 1f), ("Blueberries", 1f), ("Carrot", 1f), ("CarrotSeeds", 1f), ("MushroomYellow", 1f),
                ("PineCone", 1f), ("FirCone", 1f), ("Coins", 0.5f), ("Amber", 1f), ("AmberPearl", 1f),
            },
            [Latitude.Swamp] = new[]
            {
                ("IronScrap", 3f), ("Iron", 2f), ("ElderBark", 3f), ("Guck", 2f), ("Chain", 1f), ("Entrails", 2f),
                ("Bloodbag", 2f), ("Ooze", 2f), ("WitheredBone", 1f), ("Turnip", 1f), ("TurnipSeeds", 1f),
                ("Thistle", 1f), ("Coal", 2f), ("SurtlingCore", 1f), ("Coins", 0.5f), ("Amber", 1f),
                ("AmberPearl", 1f), ("Ruby", 1f),
            },
            [Latitude.Mountain] = new[]
            {
                ("SilverOre", 3f), ("Silver", 2f), ("Obsidian", 3f), ("Crystal", 2f), ("WolfPelt", 2f), ("WolfFang", 2f),
                ("WolfMeat", 1f), ("FreezeGland", 2f), ("WolfHairBundle", 1f), ("Onion", 1f), ("OnionSeeds", 1f),
                ("JuteRed", 1f), ("Iron", 1f), ("Coal", 2f), ("Coins", 0.5f), ("SilverNecklace", 1f), ("Ruby", 1f),
            },
            [Latitude.Plains] = new[]
            {
                ("BlackMetalScrap", 3f), ("BlackMetal", 2f), ("Barley", 2f), ("BarleyFlour", 1f), ("Flax", 2f),
                ("LinenThread", 2f), ("LoxPelt", 2f), ("LoxMeat", 1f), ("Needle", 2f), ("Tar", 2f), ("Cloudberry", 1f),
                ("GoblinTotem", 0.5f), ("Coins", 1f), ("Ruby", 1f), ("AmberPearl", 1f), ("SilverNecklace", 1f),
            },
            [Latitude.Mistlands] = new[]
            {
                ("YggdrasilWood", 3f), ("BlackMarble", 3f), ("Sap", 2f), ("BlackCore", 1f), ("Carapace", 2f),
                ("Mandible", 1f), ("Softtissue", 2f), ("GiantBloodSack", 1f), ("Bilebag", 1f), ("RoyalJelly", 1f),
                ("MushroomJotunPuffs", 1f), ("MushroomMagecap", 1f), ("Eitr", 2f), ("Wisp", 1f), ("ScaleHide", 1f),
                ("BugMeat", 1f), ("HareMeat", 1f), ("Copper", 1f), ("Iron", 1f), ("Coins", 1f),
            },
            [Latitude.AshLands] = new[]
            {
                ("FlametalOreNew", 3f), ("FlametalNew", 2f), ("Blackwood", 3f), ("Grausten", 3f), ("CharredBone", 2f),
                ("CeramicPlate", 2f), ("CharcoalResin", 2f), ("SulfurStone", 2f), ("ProustitePowder", 1f),
                ("MoltenCore", 1f), ("AsksvinHide", 2f), ("AsksvinMeat", 1f), ("MorgenSinew", 1f), ("MorgenHeart", 1f),
                ("CelestialFeather", 1f), ("BonemawSerpentTooth", 1f), ("Vineberry", 1f), ("VineberrySeeds", 1f),
                ("Fiddleheadfern", 1f), ("GemstoneRed", 1f), ("GemstoneGreen", 1f), ("GemstoneBlue", 1f), ("Coins", 1f),
            },
            [Latitude.DeepNorth] = new[]
            {
                ("Frostwood", 3f), ("Ice", 2f), ("GoldOre", 3f), ("Gold", 2f), ("MooseHide", 2f), ("MooseSinew", 1f),
                ("MooseMeat", 1f), ("NornThread", 2f), ("FrostCore", 1f), ("FirConeFrost", 1f), ("SpiceDeepNorth", 1f),
                ("SharpeningStone", 1f), ("FrozenFuel", 2f), ("Coins", 1f), ("Ruby", 1f), ("GemstoneBlue", 1f),
            },
        };

        static int LootBiome(int biome) => Loot.ContainsKey(biome) ? biome : Latitude.Meadows;

        // Stärkste Gegner je Biom (der erste bestimmt die Fraktion: wer nicht dazu passt, fällt weg,
        // sonst kämpfen die Wachen gegeneinander). Nur noch dort, wo es keinen Boss gibt.
        static readonly Dictionary<int, string[]> Guards = new Dictionary<int, string[]>
        {
            [Latitude.Meadows] = new[] { "Greydwarf", "Greydwarf_Shaman", "Neck", "Boar" },
            [Latitude.BlackForest] = new[] { "Greydwarf_Elite", "Troll", "Greydwarf_Shaman", "Greydwarf" },
            [Latitude.Swamp] = new[] { "Draugr_Elite", "Draugr", "Draugr_Ranged", "Abomination", "BlobElite", "Blob" },
            [Latitude.Mountain] = new[] { "Fenring", "Wolf", "Ulv", "StoneGolem", "Fenring_Cultist", "Hatchling" },
            [Latitude.Plains] = new[] { "GoblinBrute", "Goblin", "GoblinShaman", "GoblinArcher", "Lox", "Deathsquito" },
            [Latitude.Mistlands] = new[] { "SeekerBrute", "Seeker", "SeekerSoldier", "Gjall", "Tick" },
            [Latitude.AshLands] = new[] { "Charred_Melee", "Charred_Archer", "Charred_Mage", "Charred_Twitcher", "Morgen", "FallenValkyrie", "Asksvin" },
            // Tiefer Norden (Hardhome, Thenn): kein Boss, dafür sehr starke Wachen vor der offenen Kammer
            [Latitude.DeepNorth] = new[] { "JotunWarrior", "JotunWarriorDualWield", "JotunWitch", "TrollFrost", "Greydwarf_Frozen", "Greydwarf_Shaman_Frozen" },
        };

        /// <summary>Zu groß für die Säle: stehen vor dem Eingang.</summary>
        static readonly HashSet<string> BigGuards = new HashSet<string>
            { "Troll", "Abomination", "StoneGolem", "Lox", "Gjall", "Morgen", "FallenValkyrie", "Asksvin", "Hatchling", "Deathsquito", "TrollFrost" };

        sealed class BoxRec
        {
            public Vector3 C, WC; public float W, D, Y; public int DoorSide; public bool Landmark, Vault;
            public bool Rot; public Vector3 Pivot; public Quaternion Q; public float Yaw;
            public readonly List<ZDO> Doors = new List<ZDO>();
        }

        static readonly List<BoxRec> s_bigBoxes = new List<BoxRec>();
        static BoxRec s_curBox;
        static ZDO s_lastPut;
        static bool s_inLandmark;
        static int s_halls, s_rooms, s_chests, s_guards, s_stations, s_locked;
        static string s_bossName, s_where;
        static bool s_bossDefeated;
        static readonly List<string> s_noRoom = new List<string>();

        static void ResetTreasure()
        {
            s_bigBoxes.Clear();
            s_curBox = null;
            s_lastPut = null;
            s_inLandmark = false;
            s_halls = s_rooms = s_chests = s_guards = s_stations = s_locked = 0;
            s_bossName = null;
            s_where = null;
            s_bossDefeated = false;
            s_noRoom.Clear();
        }

        static BoxRec RecordBox(Vector3 c, float w, float d, float y0, int doorSide)
        {
            if (s_dry) return null;
            var rec = new BoxRec { C = c, WC = Tf(c), W = w, D = d, Y = y0, DoorSide = doorSide, Landmark = s_inLandmark,
                                   Rot = s_rot, Pivot = s_pivot, Q = s_q, Yaw = s_yaw };
            s_bigBoxes.Add(rec);
            return rec;
        }

        /// <summary>Die eben gesetzte Tür gehört zum Bau, der gerade entsteht.</summary>
        static void AddDoor()
        {
            if (s_curBox != null && s_lastPut != null) s_curBox.Doors.Add(s_lastPut);
            s_lastPut = null;
        }

        static string TreasureSummary() =>
            $"Schatzkammer: {s_where ?? "?"}, {s_rooms} Raum/Räume, {s_chests} Truhen, {s_stations} Werkbänke" +
            (s_noRoom.Count > 0 ? $" (kein Platz: {string.Join(", ", s_noRoom)})" : "") +
            (s_bossName != null ? $", Boss {s_bossName}{(s_bossDefeated ? " (schon besiegt, kommt nicht wieder)" : "")}, {s_locked} Tür(en) verschlossen" : $", {s_guards} Wachen") + ".";

        /// <summary>
        /// Stadt ohne abschließbaren Saal: Schatzturm, sonst ein großer Bau des Wahrzeichens mit Tür am Boden,
        /// sonst ein neuer Schatzturm an einem freien Platz nahe der Mitte. Häuser nur als letzte Möglichkeit.
        /// </summary>
        static void FallbackTreasure()
        {
            if (s_halls > 0) return;
            var withDoor = s_bigBoxes.Where(b => b.Doors.Count > 0).ToList();
            var pool = withDoor.Where(b => b.Vault).ToList();
            if (pool.Count > 0) s_where = "Schatzturm";
            if (pool.Count == 0)
            {
                pool = withDoor.Where(b => b.Landmark && b.W >= 7f && b.D >= 7f && b.Y <= s_plan.H + 1.5f).ToList();
                if (pool.Count > 0) s_where = "Wahrzeichen";
            }
            if (pool.Count == 0)
            {
                var spot = FreeTowerSpot();
                if (spot.HasValue)
                {
                    var rec = TreasureTower(spot.Value, KitOf(s_style != null ? s_style.KeepMat : Mat.Stone));
                    if (rec != null) { pool.Add(rec); s_where = "Schatzturm (neu)"; }
                }
            }
            if (pool.Count == 0) { pool = withDoor.Where(b => b.W >= 5f && b.D >= 5f).ToList(); s_where = "Haus"; }
            if (pool.Count == 0) { pool = s_bigBoxes.ToList(); s_where = "Bau ohne Tür"; }
            if (pool.Count == 0)
            {
                // gar keine Gebäude: in die Mitte der Stadt
                s_where = "Stadtmitte";
                Treasure(new Vector3(s_plan.X, s_plan.H, s_plan.Z), 12f, 12f, s_plan.H, 0, true, null, null);
                return;
            }
            // mit Tür zuerst (die lässt sich abschließen), dann die größten
            var ordered = pool.OrderByDescending(b => b.Doors.Count > 0).ThenByDescending(b => b.W * b.D).ToList();
            float best = ordered[0].W * ordered[0].D;
            bool old = s_rot; var op = s_pivot; var oq = s_q; float oy = s_yaw;
            try
            {
                foreach (var b in ordered.Take(ordered[0].Vault ? 1 : 2))
                {
                    if (b != ordered[0] && b.W * b.D < best * 0.7f) break;
                    s_rot = b.Rot; s_pivot = b.Pivot; s_q = b.Q; s_yaw = b.Yaw;
                    ClearFurniture(b);
                    Treasure(b.C, b.W, b.D, b.Y + 0.05f, b.DoorSide, b == ordered[0], b, null);
                }
            }
            finally { s_rot = old; s_pivot = op; s_q = oq; s_yaw = oy; }
        }

        /// <summary>Freier Platz für einen Schatzturm: von der Mitte nach außen, ohne Bauteile im Umkreis.</summary>
        static Vector3? FreeTowerSpot()
        {
            var c = new Vector3(s_plan.X, s_plan.H, s_plan.Z);
            for (float rad = 0f; rad <= s_plan.R * 0.75f; rad += 6f)
            {
                int n = rad < 1f ? 1 : Math.Max(6, (int)(2f * Mathf.PI * rad / 6f));
                for (int i = 0; i < n; i++)
                {
                    float a = i * 2f * Mathf.PI / n;
                    var p = c + new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
                    if (Occupied(p, 11f) || Latitude.CoastDistance(p.x, p.z) > -12f) continue;
                    return p;
                }
            }
            return null;
        }

        /// <summary>Möbel aus einem Haus räumen, das zur Schatzkammer wird (Wände, Böden und Decken bleiben).</summary>
        static void ClearFurniture(BoxRec b)
        {
            var all = HarmonyLib.Traverse.Create(ZDOMan.instance).Field("m_objectsByID").GetValue<IDictionary<ZDOID, ZDO>>();
            if (all == null) return;
            float r = Math.Max(b.W, b.D);
            var inv = Quaternion.Inverse(b.Q);
            long me = ZDOMan.GetSessionID();
            var doomed = new List<ZDO>();
            foreach (var z in all.Values)
            {
                if (!z.GetBool(MageTower.BuildMarker)) continue;
                var p = z.GetPosition();
                if (Flat(p - b.WC).sqrMagnitude > r * r) continue;
                var l = b.Rot ? b.Pivot + inv * (p - b.Pivot) : p; // zurück in die Baukoordinaten
                if (Math.Abs(l.x - b.C.x) > b.W / 2f - 0.7f || Math.Abs(l.z - b.C.z) > b.D / 2f - 0.7f) continue;
                if (l.y < b.Y - 0.02f || l.y > b.Y + 2.6f) continue;
                doomed.Add(z);
            }
            foreach (var z in doomed)
            {
                if (!z.IsOwner()) z.SetOwner(me);
                ZDOMan.instance.DestroyZDO(z);
            }
        }

        // ---------------------------------------------------------------- Raum und Platzverteilung

        /// <summary>
        /// Raum in eigenen Koordinaten: Tür vorne (−z), Breite W entlang der Türwand, Tiefe D.
        /// Ein Raster (0,5 m) merkt sich, was belegt ist.
        /// </summary>
        sealed class Room
        {
            public readonly Vector3 C; public readonly float W, D, Y; public readonly int Side;
            const float Cell = 0.5f;
            readonly int nx, nz;
            readonly bool[,] used;

            public Room(Vector3 c, float w, float d, float y, int side)
            {
                C = c; Y = y; Side = side;
                bool swap = side >= 2;
                W = swap ? d : w; D = swap ? w : d;
                nx = Math.Max(1, Mathf.CeilToInt(W / Cell)); nz = Math.Max(1, Mathf.CeilToInt(D / Cell));
                used = new bool[nx, nz];
            }

            int IX(float x) => Mathf.Clamp(Mathf.FloorToInt((x + W / 2f) / Cell), 0, nx - 1);
            int IZ(float z) => Mathf.Clamp(Mathf.FloorToInt((z + D / 2f) / Cell), 0, nz - 1);

            public void Block(float x0, float z0, float x1, float z1)
            {
                for (int i = IX(x0); i <= IX(x1 - 0.01f); i++)
                    for (int k = IZ(z0); k <= IZ(z1 - 0.01f); k++) used[i, k] = true;
            }

            /// <summary>Belegung merken und zurücksetzen (zum Ausprobieren einer Gruppe).</summary>
            public bool[,] Save() => (bool[,])used.Clone();
            public void Restore(bool[,] saved) => Array.Copy(saved, used, used.Length);

            /// <summary>Rasterpunkte (wie Spots) um (px, pz) bis zum Abstand reach, die nächsten zuerst.</summary>
            public List<(float x, float z)> Near(float px, float pz, float reach)
            {
                var list = new List<(float x, float z)>();
                float x0 = -W / 2f, z0 = -D / 2f;
                int i0 = Math.Max(0, Mathf.FloorToInt((px - reach - x0) / Cell)), i1 = Mathf.CeilToInt((px + reach - x0) / Cell);
                int k0 = Math.Max(0, Mathf.FloorToInt((pz - reach - z0) / Cell)), k1 = Mathf.CeilToInt((pz + reach - z0) / Cell);
                for (int k = k0; k <= k1; k++)
                {
                    float z = z0 + k * Cell; if (z > D / 2f) break;
                    for (int i = i0; i <= i1; i++)
                    {
                        float x = x0 + i * Cell; if (x > W / 2f) break;
                        if ((x - px) * (x - px) + (z - pz) * (z - pz) <= reach * reach) list.Add((x, z));
                    }
                }
                list.Sort((a, b) => ((a.x - px) * (a.x - px) + (a.z - pz) * (a.z - pz)).CompareTo((b.x - px) * (b.x - px) + (b.z - pz) * (b.z - pz)));
                return list;
            }

            public bool Free(float x0, float z0, float x1, float z1, float wall = 0.55f)
            {
                if (x0 < -W / 2f + wall || x1 > W / 2f - wall || z0 < -D / 2f + wall || z1 > D / 2f - wall) return false;
                for (int i = IX(x0); i <= IX(x1 - 0.01f); i++)
                    for (int k = IZ(z0); k <= IZ(z1 - 0.01f); k++) if (used[i, k]) return false;
                return true;
            }

            /// <summary>Raumkoordinaten → Baukoordinaten relativ zur Mitte (eine Drehung um ein Vielfaches von 90°).</summary>
            public (float x, float z) Local(float fx, float fz) =>
                Side == 1 ? (-fx, -fz) : Side == 2 ? (-fz, fx) : Side == 3 ? (fz, -fx) : (fx, fz);

            public float YawOff => Side == 1 ? 180f : Side == 2 ? -90f : Side == 3 ? 90f : 0f;
        }

        static Vector3 RoomPoint(Room r, float fx, float fz, float dy = 0f)
        {
            var (x, z) = r.Local(fx, fz);
            return Tf(new Vector3(r.C.x + x, r.Y + dy, r.C.z + z));
        }

        // Grundfläche eines Bauteils (Mitte und Größe in x/z, aus den festen Collidern)
        static readonly Dictionary<string, (Vector3 mid, float sx, float sz)> s_foot = new Dictionary<string, (Vector3, float, float)>();

        static (Vector3 mid, float sx, float sz) Footprint(string name)
        {
            if (s_foot.TryGetValue(name, out var f)) return f;
            var prefab = ZNetScene.instance.GetPrefab(name);
            Bounds? b = null;
            if (prefab != null)
            {
                var cols = prefab.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger).ToList();
                // einzelne riesige Collider (größer als 5 m) übergehen, wenn es kleinere gibt
                var small = cols.Where(c => LocalSize(prefab, c) <= 5f).ToList();
                if (small.Count > 0) cols = small;
                foreach (var col in cols)
                {
                    Bounds lb;
                    if (col is BoxCollider bc) lb = new Bounds(bc.center, bc.size);
                    else if (col is MeshCollider mc && mc.sharedMesh != null) lb = mc.sharedMesh.bounds;
                    else if (col is CapsuleCollider cc) lb = new Bounds(cc.center, new Vector3(cc.radius * 2f, cc.height, cc.radius * 2f));
                    else if (col is SphereCollider sc) lb = new Bounds(sc.center, Vector3.one * sc.radius * 2f);
                    else continue;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = new Vector3((i & 1) == 0 ? lb.min.x : lb.max.x, (i & 2) == 0 ? lb.min.y : lb.max.y, (i & 4) == 0 ? lb.min.z : lb.max.z);
                        var lp = prefab.transform.InverseTransformPoint(col.transform.TransformPoint(corner));
                        if (b == null) b = new Bounds(lp, Vector3.zero); else { var bb = b.Value; bb.Encapsulate(lp); b = bb; }
                    }
                }
            }
            // Schmelzen, Köhlerei, Raffinerie: vor der Ausgabe Platz lassen (sonst fallen die fertigen Stücke
            // in die Wand oder in eine Truhe). Die Fläche um den Ausgabepunkt gehört zur Grundfläche.
            var sm = prefab != null ? prefab.GetComponent<Smelter>() : null;
            if (b.HasValue && sm != null && sm.m_outputPoint != null)
            {
                var op = prefab.transform.InverseTransformPoint(sm.m_outputPoint.position);
                var bb = b.Value;
                bb.Encapsulate(new Vector3(op.x - 1.2f, 0f, op.z - 1.2f));
                bb.Encapsulate(new Vector3(op.x + 1.2f, 0f, op.z + 1.2f));
                b = bb;
            }
            f = b.HasValue
                ? (new Vector3(b.Value.center.x, 0f, b.Value.center.z), Mathf.Clamp(b.Value.size.x, 0.6f, 8f), Mathf.Clamp(b.Value.size.z, 0.6f, 8f))
                : (Vector3.zero, 1.5f, 1.5f);
            s_foot[name] = f;
            return f;
        }

        /// <summary>Größte waagrechte Ausdehnung eines Colliders im Bauteil (Meter).</summary>
        static float LocalSize(GameObject prefab, Collider col)
        {
            Bounds lb;
            if (col is BoxCollider bc) lb = new Bounds(bc.center, bc.size);
            else if (col is MeshCollider mc && mc.sharedMesh != null) lb = mc.sharedMesh.bounds;
            else if (col is CapsuleCollider cc) lb = new Bounds(cc.center, new Vector3(cc.radius * 2f, cc.height, cc.radius * 2f));
            else if (col is SphereCollider sc) lb = new Bounds(sc.center, Vector3.one * sc.radius * 2f);
            else return 0f;
            Bounds? b = null;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? lb.min.x : lb.max.x, (i & 2) == 0 ? lb.min.y : lb.max.y, (i & 4) == 0 ? lb.min.z : lb.max.z);
                var lp = prefab.transform.InverseTransformPoint(col.transform.TransformPoint(corner));
                if (b == null) b = new Bounds(lp, Vector3.zero); else { var bb = b.Value; bb.Encapsulate(lp); b = bb; }
            }
            return Math.Max(b.Value.size.x, b.Value.size.z);
        }

        static (float sx, float sz) Turned(string name, float frameYaw)
        {
            var f = Footprint(name);
            bool side = Mathf.Abs(Mathf.DeltaAngle(frameYaw, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(frameYaw, 270f)) < 1f;
            return side ? (f.sz, f.sx) : (f.sx, f.sz);
        }

        /// <summary>Bauteil so setzen, dass die Mitte seiner Grundfläche bei (fx, fz) liegt.</summary>
        static ZDO PlaceIn(Room r, string name, float fx, float fz, float frameYaw, float dy = 0f)
        {
            if (s_sim) return null; // nur Platz ausprobieren
            var f = Footprint(name);
            float yaw = TfYaw(frameYaw + r.YawOff);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var center = RoomPoint(r, fx, fz, dy);
            var zdo = MageTower.Spawn(name, center - rot * f.mid, rot);
            if (zdo != null) { Occupy(center); s_count++; }
            return zdo;
        }

        /// <summary>Raster-Kandidaten: hinten zuerst, außen vor innen.</summary>
        static readonly Dictionary<(float, float), List<(float x, float z)>> s_spots = new Dictionary<(float, float), List<(float x, float z)>>();

        static IEnumerable<(float x, float z)> Spots(Room r)
        {
            if (s_spots.TryGetValue((r.W, r.D), out var cached)) return cached;
            var list = new List<(float x, float z)>();
            for (float z = -r.D / 2f; z <= r.D / 2f; z += 0.5f)
                for (float x = -r.W / 2f; x <= r.W / 2f; x += 0.5f) list.Add((x, z));
            cached = list.OrderByDescending(p => p.z).ThenByDescending(p => Math.Abs(p.x)).ToList();
            s_spots[(r.W, r.D)] = cached;
            return cached;
        }

        static bool FindSpot(Room r, float sx, float sz, float margin, IEnumerable<(float x, float z)> cands,
                             Func<float, float, float, float, bool> extraOk, out float fx, out float fz)
        {
            foreach (var (x, z) in cands)
            {
                float x0 = x - sx / 2f - margin, x1 = x + sx / 2f + margin, z0 = z - sz / 2f - margin, z1 = z + sz / 2f + margin;
                if (!r.Free(x0, z0, x1, z1, 0.55f - margin)) continue;
                if (extraOk != null && !extraOk(x0, z0, x1, z1)) continue;
                fx = x; fz = z;
                r.Block(x0, z0, x1, z1);
                return true;
            }
            fx = fz = 0f;
            return false;
        }

        // ---------------------------------------------------------------- Werkbänke

        sealed class Station
        {
            public string Name; public int Tier; public bool Fire; public float MaxDist;
            public readonly List<Station> Ext = new List<Station>();
        }

        static List<Station> s_stationRoots;
        static Dictionary<string, int> s_pieceTier;

        /// <summary>
        /// Feste Stufen (Index in BiomeOrder) für Werkbänke, bei denen die Zutaten täuschen:
        /// den Kunsthandwerkstisch baut man mit Moders Drachentränen, nutzt ihn aber erst ab der Ebene.
        /// </summary>
        static readonly Dictionary<string, int> StationTierOverride = new Dictionary<string, int>
        {
            ["piece_artisanstation"] = 4,
            ["blastfurnace"] = 4, // Schwarzmetall gibt es erst in der Ebene
        };

        /// <summary>Stufe eines Bauteils aus seinen Zutaten (wie bei den Werkbänken), 0 ohne Zutaten.</summary>
        static int PieceTier(string name)
        {
            if (s_pieceTier == null) Stations();
            var piece = ZNetScene.instance.GetPrefab(name)?.GetComponent<Piece>();
            if (piece == null || s_pieceTier == null) return 0;
            int tier = 0;
            foreach (var req in piece.m_resources)
            {
                string n = req?.m_resItem != null ? req.m_resItem.gameObject.name : null;
                if (n == null) continue;
                tier = Math.Max(tier, s_pieceTier.TryGetValue(n, out int t) ? t : BiomeOrder.Length - 1);
            }
            return tier;
        }
        static readonly HashSet<string> SkipStations = new HashSet<string> { "windmill", "piece_windmill" };

        // Zutaten, die in keiner Beuteliste stehen (Boss-Beute, Händler, Zwischenprodukte)
        static readonly Dictionary<string, int> ExtraTier = new Dictionary<string, int>
        {
            ["HardAntler"] = 0, ["TrophyDeer"] = 0, ["BronzeNails"] = 1, ["Thunderstone"] = 1, ["TrophyEikthyr"] = 1,
            ["IronNails"] = 2, ["CryptKey"] = 2, ["Wishbone"] = 2, ["DragonTear"] = 3, ["DragonEgg"] = 3,
            ["YagluthDrop"] = 4, ["TrophyGoblinKing"] = 4, ["QueenDrop"] = 5, ["MechanicalSpring"] = 5, ["DvergrNeedle"] = 5,
            ["Iolite"] = 5, ["CharredCogwheel"] = 6, ["Bell"] = 6, ["BellFragment"] = 6, ["FaderDrop"] = 6, ["Flametal"] = 6,
            ["TrophySkeleton"] = 1, ["TrophyAsksvin"] = 6, ["TrophyFrostKing"] = 7, ["CrownJewel"] = 7,
        };

        /// <summary>Alle Werkbänke des Hammers (Werkbänke, Ausbauten, Öfen, Kochstellen) mit ihrem Biom.</summary>
        static List<Station> Stations()
        {
            if (s_stationRoots != null) return s_stationRoots;
            var tierOf = new Dictionary<string, int>(ExtraTier);
            for (int t = BiomeOrder.Length - 1; t >= 0; t--)
                if (Loot.TryGetValue(BiomeOrder[t], out var list))
                    foreach (var (item, _) in list) tierOf[item] = t; // frühestes Biom gewinnt
            var table = ObjectDB.instance.GetItemPrefab("Hammer")?.GetComponent<ItemDrop>()?.m_itemData.m_shared.m_buildPieces;
            var all = new Dictionary<string, Station>();
            var parentOf = new Dictionary<string, string>();
            var unknown = new HashSet<string>();
            var needs = new Dictionary<string, string>();
            if (table != null)
                foreach (var go in table.m_pieces)
                {
                    if (go == null || SkipStations.Contains(go.name)) continue;
                    var piece = go.GetComponent<Piece>();
                    var cs = go.GetComponent<CraftingStation>();
                    var ext = go.GetComponent<StationExtension>();
                    var cook = go.GetComponent<CookingStation>();
                    bool smelter = go.GetComponent<Smelter>() != null, ferm = go.GetComponent<Fermenter>() != null;
                    if (piece == null || (cs == null && ext == null && cook == null && !smelter && !ferm)) continue;
                    int tier = 0;
                    foreach (var req in piece.m_resources)
                    {
                        string n = req?.m_resItem != null ? req.m_resItem.gameObject.name : null;
                        if (n == null) continue;
                        if (tierOf.TryGetValue(n, out int t)) tier = Math.Max(tier, t);
                        else { unknown.Add(n); tier = BiomeOrder.Length - 1; } // unbekannt: erst im letzten Biom
                    }
                    // an welcher Werkbank man es baut (Ofen, Spinnrad: Kunsthandwerkstisch)
                    if (piece.m_craftingStation != null) needs[go.name] = piece.m_craftingStation.gameObject.name;
                    var st = new Station
                    {
                        Name = go.name, Tier = tier,
                        Fire = (cs != null && cs.m_craftRequireFire) || (cook != null && cook.m_requireFire),
                        MaxDist = ext != null ? ext.m_maxStationDistance : 0f,
                    };
                    all[go.name] = st;
                    if (ext != null && ext.m_craftingStation != null) parentOf[go.name] = ext.m_craftingStation.gameObject.name;
                }
            // Stufe = höchste aus Zutaten, Sonderregeln und der Werkbank, an der man baut (auch über mehrere Stufen)
            foreach (var kv in StationTierOverride)
                if (all.TryGetValue(kv.Key, out var o)) o.Tier = Math.Max(o.Tier, kv.Value);
            for (int pass = 0; pass < 4; pass++)
                foreach (var st in all.Values)
                    if (needs.TryGetValue(st.Name, out var need) && all.TryGetValue(need, out var ns) && ns.Tier > st.Tier)
                        st.Tier = ns.Tier;
            s_pieceTier = tierOf;
            var roots = new List<Station>();
            foreach (var st in all.Values)
            {
                if (parentOf.TryGetValue(st.Name, out var pn))
                {
                    if (all.TryGetValue(pn, out var parent)) parent.Ext.Add(st);
                    continue;
                }
                roots.Add(st);
            }
            foreach (var r in roots) r.Ext.Sort((a, b) => a.Tier != b.Tier ? a.Tier.CompareTo(b.Tier) : string.CompareOrdinal(a.Name, b.Name));
            s_stationRoots = roots.OrderBy(r => r.Tier).ThenBy(r => r.Name).ToList();
            Plugin.Log.LogInfo("[Bau] Werkbänke nach Biom: " + string.Join(" | ", Enumerable.Range(0, BiomeOrder.Length).Select(t =>
                $"{t}: " + string.Join(", ", all.Values.Where(s => s.Tier == t).Select(s => s.Name + (s.Fire ? "*" : ""))))));
            Plugin.Log.LogInfo("[Bau] Ausbauten (Grundfläche, Reichweite): " + string.Join(" | ", roots.Where(r => r.Ext.Count > 0).Select(r =>
                $"{r.Name} {Footprint(r.Name).sx:0.0}×{Footprint(r.Name).sz:0.0}: " + string.Join(", ", r.Ext.Select(e => $"{e.Name} {Footprint(e.Name).sx:0.0}×{Footprint(e.Name).sz:0.0} r{e.MaxDist:0.0}")))));
            if (unknown.Count > 0) Plugin.Log.LogInfo("[Bau] Werkbänke, unbekannte Zutaten (zählen wie Tiefer Norden): " + string.Join(", ", unknown));
            return s_stationRoots;
        }

        /// <summary>Alle Werkbänke bis zur Stufe des Bioms, voll ausgebaut: die Grundwerkbänke zuerst.</summary>
        static void PlaceStations(Room r, int tier, Func<float, float, float, float, bool> ok)
        {
            const float yaw = 180f; // zur Tür hin
            var groups = Stations().Where(s => s.Tier <= tier).OrderBy(s => s.Tier)
                                   .ThenByDescending(s => Footprint(s.Name).sx * Footprint(s.Name).sz).ToList();
            foreach (var st in groups)
            {
                // Ausbauten: die großen zuerst, sie brauchen den meisten Platz in Reichweite
                var exts = st.Ext.Where(e => e.Tier <= tier)
                                 .OrderByDescending(e => Footprint(e.Name).sx * Footprint(e.Name).sz).ToList();
                // erst mit Abstand und abseits des Gangs, dann enger; jeweils so, dass alle Ausbauten passen
                if (!TryGroup(r, st, exts, 0.35f, ok, true, out var spots) &&
                    !TryGroup(r, st, exts, 0.15f, null, true, out spots) &&
                    !TryGroup(r, st, exts, 0.15f, null, false, out spots))
                {
                    s_noRoom.Add(st.Name);
                    continue;
                }
                var (fx, fz) = spots[0];
                if (st.Fire) PlaceIn(r, "fire_pit", fx, fz, 0f);
                if (PlaceIn(r, st.Name, fx, fz, yaw) != null) s_stations++;
                for (int i = 0; i < exts.Count; i++)
                {
                    var p = spots[i + 1];
                    if (float.IsNaN(p.x)) { s_noRoom.Add(exts[i].Name); continue; }
                    if (PlaceIn(r, exts[i].Name, p.x, p.z, yaw) != null) s_stations++;
                }
            }
        }

        /// <summary>
        /// Platz für eine Werkbank samt Ausbauten in deren Reichweite suchen. spots[0] = Werkbank,
        /// spots[i+1] = Ausbau i (NaN, wenn er nicht passt; nur bei all = false möglich).
        /// </summary>
        static bool TryGroup(Room r, Station st, List<Station> exts, float margin,
                             Func<float, float, float, float, bool> ok, bool all, out List<(float x, float z)> spots)
        {
            const float yaw = 180f;
            var (sx, sz) = Turned(st.Name, yaw);
            spots = null;
            int tries = 0;
            foreach (var (x, z) in Spots(r))
            {
                float x0 = x - sx / 2f - margin, x1 = x + sx / 2f + margin, z0 = z - sz / 2f - margin, z1 = z + sz / 2f + margin;
                if (!r.Free(x0, z0, x1, z1, 0.55f - margin)) continue;
                if (ok != null && !ok(x0, z0, x1, z1)) continue;
                if (exts.Count > 0 && ++tries > 250) return false; // Ausbauten passen hier nirgends
                var saved = exts.Count > 0 ? r.Save() : null;
                // Werkbank erst ohne Rand belegen: Ausbauten dürfen direkt anliegen
                r.Block(x - sx / 2f, z - sz / 2f, x + sx / 2f, z + sz / 2f);
                var res = new List<(float x, float z)> { (x, z) };
                bool good = true;
                // Ursprung der Werkbank (das Spiel misst die Reichweite von Ursprung zu Ursprung)
                var mp = Footprint(st.Name).mid;
                float ox = x + mp.x, oz = z + mp.z; // Drehung 180°: Ursprung = Mitte + mid
                foreach (var e in exts)
                {
                    var (ex, ez) = Turned(e.Name, yaw);
                    var me = Footprint(e.Name).mid;
                    float reach = Math.Max(0.8f, e.MaxDist - 0.3f);
                    if (FindSpot(r, ex, ez, 0.05f, r.Near(ox - me.x, oz - me.z, reach), null, out float qx, out float qz)) res.Add((qx, qz));
                    else if (all) { good = false; break; }
                    else res.Add((float.NaN, float.NaN));
                }
                if (!good) { r.Restore(saved); continue; }
                r.Block(x0, z0, x1, z1); // jetzt der Rand zum Laufen
                spots = res;
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- Beute

        static List<ItemDrop.ItemData> LootStacks(int biome, System.Random rng)
        {
            var stacks = new List<ItemDrop.ItemData>();
            if (!Loot.TryGetValue(biome, out var list)) return stacks;
            foreach (var (name, n) in list)
            {
                var prefab = ObjectDB.instance.GetItemPrefab(name);
                var drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                if (drop == null) continue;
                int max = Math.Max(1, drop.m_itemData.m_shared.m_maxStackSize);
                int total = Math.Max(1, (int)Math.Round(max * n * (0.8 + rng.NextDouble() * 0.4)));
                while (total > 0)
                {
                    var item = drop.m_itemData.Clone();
                    item.m_dropPrefab = prefab;
                    item.m_stack = Math.Min(max, total);
                    item.m_quality = 1;
                    item.m_durability = item.GetMaxDurability();
                    stacks.Add(item);
                    total -= item.m_stack;
                }
            }
            return stacks;
        }

        /// <summary>Für eine einzelne Truhe: erst von jeder Sorte einen Stapel, dann die zweiten usw.</summary>
        static List<ItemDrop.ItemData> Interleave(List<ItemDrop.ItemData> stacks)
        {
            var groups = stacks.GroupBy(s => s.m_shared.m_name).Select(g => g.ToList()).ToList();
            var res = new List<ItemDrop.ItemData>();
            for (int i = 0; res.Count < stacks.Count; i++)
                foreach (var g in groups) if (i < g.Count) res.Add(g[i]);
            return res;
        }

        // ---------------------------------------------------------------- Schatzkammer

        /// <summary>Nur Platz ausprobieren (Größe des Schatzhauses berechnen), nichts bauen.</summary>
        static bool s_sim;

        static readonly string[] CoinDecor = { "treasure_pile", "treasure_stack" };
        static readonly string[] BarDecor = { "bar_iron_stack", "bar_silver_stack", "bar_gold_stack" };

        /// <summary>
        /// Schatz in einem Raum (Mitte c, Größe w×d, Boden y, Tür auf Seite doorSide): Truhen des Bioms und
        /// aller früheren, alle Werkbänke bis zu diesem Biom (voll ausgebaut), Goldhaufen, der Wegweiser zum
        /// nächsten Boss. Vor der Tür wacht der Boss, sein Schlüssel öffnet die Tür. Ohne Boss (Hardhome,
        /// Thenn) bleibt die Tür offen und starke Wachen stehen drinnen und davor.
        /// Mit s_sim wird nur ausprobiert, ob alles Platz hat (s_noRoom bleibt leer).
        /// </summary>
        static void Treasure(Vector3 c, float w, float d, float y, int doorSide, bool main, BoxRec rec, HallKind? hall)
        {
            if ((s_dry && !s_sim) || ZNetScene.instance == null || ObjectDB.instance == null) return;
            if (!s_sim) s_rooms++;
            int biome = LootBiome(s_biome);
            int tier = Tier(s_biome);
            var rng = new System.Random(CityBuilder.Seed(s_plan) ^ 0x51A7); // gleich beim Ausprobieren und Bauen
            var boss = BossPlacement.BossFor(s_plan.Name);
            bool hasBoss = boss != null && ZNetScene.instance.GetPrefab(boss.Prefab) != null;
            var r = new Room(c, w, d, y, doorSide);

            // ---- frei halten: Eingang, Gang zur Mitte, Podest, Kamin, bemalter Tisch
            r.Block(-2.8f, -r.D / 2f, 2.8f, -r.D / 2f + 3f);
            if (hall.HasValue)
            {
                float daisW = Math.Min(r.W - 2f, 10f);
                r.Block(-daisW / 2f - 0.3f, r.D / 2f - 5.6f, daisW / 2f + 0.3f, r.D / 2f);
                if (r.W >= 10f) r.Block(r.W / 2f - 3.4f, -1.7f, r.W / 2f, 1.7f);
                if (hall.Value == HallKind.PaintedTable) r.Block(-3.4f, -1.9f, 3.4f, 1.9f);
            }
            Func<float, float, float, float, bool> notAisle = (x0, z0, x1, z1) => x1 <= -0.8f || x0 >= 0.8f;

            // ---- Wegweiser zum nächsten Boss: hinten in der Mitte, gegenüber der Tür
            var next = boss != null ? BossPlacement.Next(boss) : null;
            // Name wie BossPlacement.StoneName (hier nachgebaut, damit das Modul auch mit älterer Haupt-DLL lädt)
            string stoneName = next?.Vegvisir != null ? "BG_Wegstein_" + next.Key.Replace("BG_Key_", "") : null;
            string stone = stoneName != null && ZNetScene.instance.GetPrefab(stoneName) != null ? stoneName : null;
            if (main && stone != null)
            {
                var (vx, vz) = Turned(stone, 180f);
                var back = Spots(r).OrderByDescending(q => q.z).ThenBy(q => Math.Abs(q.x));
                if (FindSpot(r, vx, vz, 0.6f, back, null, out float fx, out float fz)) PlaceIn(r, stone, fx, fz, 180f);
                else s_noRoom.Add(stone);
            }

            // ---- Truhen: das eigene Biom (alles), im Hauptraum dazu je eine Truhe der früheren Biome
            var chests = new List<(string title, List<ItemDrop.ItemData> items, bool single)>();
            chests.Add((BiomeTitle(s_biome), LootStacks(biome, rng), false));
            if (main)
                for (int t = tier - 1; t >= 0; t--)
                {
                    int b = BiomeOrder[t];
                    if (b == biome || !Loot.ContainsKey(b)) continue;
                    chests.Add((BiomeTitle(b), Interleave(LootStacks(b, rng)), true));
                }
            string chestName = new[] { "piece_chest_blackmetal", "piece_chest", "piece_chest_wood" }
                .FirstOrDefault(n => ZNetScene.instance.GetPrefab(n) != null);
            var cont = chestName != null ? ZNetScene.instance.GetPrefab(chestName).GetComponent<Container>() : null;
            if (cont != null)
            {
                int cw = cont.m_width, ch = cont.m_height;
                var access = new List<(float x0, float z0, float x1, float z1)>();
                foreach (var (title, items, single) in chests)
                {
                    int next2 = 0;
                    while (next2 < items.Count)
                    {
                        if (!PlaceChest(r, chestName, main, out float fx, out float fz, out float yaw, access)) { s_noRoom.Add("Truhe " + title); break; }
                        var inv = new Inventory(title, null, cw, ch);
                        while (next2 < items.Count && inv.AddItem(items[next2])) next2++;
                        var zdo = PlaceIn(r, chestName, fx, fz, yaw);
                        if (zdo != null)
                        {
                            var pkg = new ZPackage();
                            inv.Save(pkg);
                            zdo.Set(ZDOVars.s_items, pkg.GetArray());
                            zdo.Set(ZDOVars.s_addedDefaultItems, true);
                            s_chests++;
                        }
                        if (single) break;
                    }
                }
                // vor den Truhen frei lassen (erst jetzt, damit die Truhen dicht an dicht stehen)
                foreach (var (x0, z0, x1, z1) in access) r.Block(x0, z0, x1, z1);
            }

            // ---- Werkbänke (nur im Hauptraum)
            if (main) PlaceStations(r, tier, notAisle);

            // ---- Münzhaufen in freien Ecken (Schmuck, nicht nötig). Barrenstapel nur, wenn ihr Metall zum
            //      Biom der Stadt oder darunter gehört (man kann sie abbauen und bekäme sonst Metall zu früh).
            if (main)
            {
                var coins = CoinDecor.Where(n => ZNetScene.instance.GetPrefab(n) != null).ToList();
                var bars = BarDecor.Where(n => ZNetScene.instance.GetPrefab(n) != null && PieceTier(n) <= tier).ToList();
                var decor = new List<string>();
                for (int i = 0; i < 14 && coins.Count > 0; i++) decor.Add(coins[i % coins.Count]);
                foreach (var b in bars) { decor.Insert(Math.Min(decor.Count, 2 + decor.Count / 3), b); }
                for (int i = 0; i < decor.Count; i++)
                {
                    string n = decor[i];
                    var (sx, sz) = Turned(n, 0f);
                    if (FindSpot(r, Math.Min(sx, 2.5f), Math.Min(sz, 2.5f), 0.2f, Spots(r), notAisle, out float fx, out float fz))
                        PlaceIn(r, n, fx, fz, (float)rng.NextDouble() * 360f);
                }
            }
            if (s_sim) return;

            // ---- Schloss und Boss, ohne Boss die Wachen
            if (hasBoss)
            {
                if (rec != null)
                    foreach (var door in rec.Doors) { door.Set(LockTag, boss.Key); s_locked++; }
                if (main)
                {
                    s_bossName = boss.Name;
                    s_bossDefeated = BossProgress.IsDefeated(s_plan.Name);
                    if (!s_bossDefeated)
                    {
                        float ahead = boss.Prefab == "FrozenKing" ? 12f : 8f;
                        var p = RoomPoint(r, 0f, -r.D / 2f - ahead);
                        // steht dort schon etwas (Bau, Deko), weiter hinaus oder seitlich ausweichen
                        foreach (var (ox, oz) in new[] { (0f, 0f), (0f, -3f), (0f, -6f), (-5f, -2f), (5f, -2f), (-5f, -6f), (5f, -6f), (0f, -10f) })
                        {
                            var q = RoomPoint(r, ox, -r.D / 2f - ahead + oz);
                            if (!Occupied(q, 2.5f)) { p = q; break; }
                        }
                        p.y = Math.Max(p.y, WorldGenerator.instance.GetHeight(p.x, p.z)) + (boss.Prefab == "Dragon" ? 4f : 0.5f);
                        var zdo = SpawnGuard(boss.Prefab, p, 1, rng);
                        zdo?.Set(BossTag, boss.Key);
                    }
                }
            }
            else if (Guards.TryGetValue(biome, out var names)) OldGuards(r, names, rng, biome == Latitude.DeepNorth ? 3 : 0);

            // ---- gut sichtbar: zwei Feuerschalen vor der Tür der Schatzkammer
            if (main && rec != null && rec.Doors.Count > 0) EntranceFires(rec);
        }

        static void EntranceFires(BoxRec rec)
        {
            var mid = Vector3.zero;
            foreach (var dz in rec.Doors) mid += dz.GetPosition();
            mid /= rec.Doors.Count;
            var outward = Flat(mid - rec.WC);
            if (outward.sqrMagnitude < 0.01f) return;
            outward.Normalize();
            var side = new Vector3(outward.z, 0f, -outward.x);
            string name = new[] { "piece_brazierfloor01", "piece_groundtorch" }.FirstOrDefault(n => ZNetScene.instance.GetPrefab(n) != null);
            if (name == null) return;
            foreach (float sg in new[] { -1f, 1f })
            {
                var p = mid + outward * 1.6f + side * (sg * 2.8f);
                if (MageTower.Spawn(name, p, Quaternion.identity) != null) s_count++;
            }
        }

        /// <summary>
        /// Vor dem Neubau: Bosse dieser Stadt suchen (auch weggelaufene) und entfernen. Gab es keinen mehr,
        /// obwohl die Stadt schon stand, wurde er besiegt (für Kills vor dieser Version).
        /// </summary>
        static void ForgetOldBoss(CityBuilder.Plan plan, bool wasBuilt)
        {
            var boss = BossPlacement.BossFor(plan.Name);
            if (boss == null) return;
            var dict = HarmonyLib.Traverse.Create(ZDOMan.instance).Field("m_objectsByID").GetValue<IDictionary<ZDOID, ZDO>>();
            if (dict == null) return;
            float r = plan.R + 400f;
            long me = ZDOMan.GetSessionID();
            var found = dict.Values.Where(z =>
            {
                if (z.GetString(BossTag) != boss.Key) return false;
                var pos = z.GetPosition();
                float dx = pos.x - plan.X, dz = pos.z - plan.Z;
                if (dx * dx + dz * dz > r * r) return false;
                var nearest = CityBuilder.Plans.OrderBy(p => (p.X - pos.x) * (p.X - pos.x) + (p.Z - pos.z) * (p.Z - pos.z)).FirstOrDefault();
                return nearest == null || nearest.Name == plan.Name;
            }).ToList();
            if (found.Count == 0)
            {
                if (wasBuilt) BossProgress.MarkDefeated(plan.Name);
                return;
            }
            foreach (var z in found)
            {
                if (!z.IsOwner()) z.SetOwner(me);
                ZDOMan.instance.DestroyZDO(z);
            }
        }

        static string BiomeTitle(int b) =>
            b == Latitude.Meadows ? "Treasure of the Meadows" : b == Latitude.BlackForest ? "Treasure of the Black Forest" :
            b == Latitude.Swamp ? "Treasure of the Swamp" : b == Latitude.Mountain ? "Treasure of the Mountains" :
            b == Latitude.Plains ? "Treasure of the Plains" : b == Latitude.Mistlands ? "Treasure of the Mistlands" :
            b == Latitude.AshLands ? "Treasure of the Ashlands" : "Treasure of the Deep North";

        /// <summary>Platz für eine Truhe: an den Seitenwänden, dann hinten, dann vorne, zuletzt irgendwo im Raum.</summary>
        static bool PlaceChest(Room r, string chest, bool main, out float fx, out float fz, out float yaw,
                               List<(float, float, float, float)> access)
        {
            var f = Footprint(chest);
            float len = Math.Max(f.sx, f.sz), dep = Math.Min(f.sx, f.sz);
            bool longX = f.sx >= f.sz; // lange Seite entlang x bei Drehung 0
            float wallYaw(bool along) => along == longX ? 0f : 90f; // Drehung, damit die lange Seite entlang der Wand liegt
            var tries = new List<(float x, float z, float yaw, float sx, float sz, float ax0, float az0, float ax1, float az1)>();
            float inX = r.W / 2f - 0.6f - dep / 2f, inZ = r.D / 2f - 0.6f - dep / 2f;
            for (float z = r.D / 2f - 1f; z >= -r.D / 2f + 1f; z -= 0.5f)
            {
                float y0 = wallYaw(false);
                tries.Add((-inX, z, y0, dep, len, -inX + dep / 2f, z - len / 2f, -inX + dep / 2f + 0.8f, z + len / 2f));
                tries.Add((inX, z, y0 + 180f, dep, len, inX - dep / 2f - 0.8f, z - len / 2f, inX - dep / 2f, z + len / 2f));
            }
            for (float x = -r.W / 2f + 1f; x <= r.W / 2f - 1f; x += 0.5f)
                tries.Add((x, inZ, wallYaw(true) + 180f, len, dep, x - len / 2f, inZ - dep / 2f - 0.8f, x + len / 2f, inZ - dep / 2f));
            for (float x = -r.W / 2f + 1f; x <= r.W / 2f - 1f; x += 0.5f)
                tries.Add((x, -inZ, wallYaw(true), len, dep, x - len / 2f, -inZ + dep / 2f, x + len / 2f, -inZ + dep / 2f + 0.8f));
            foreach (var t in tries)
            {
                if (!r.Free(t.x - t.sx / 2f - 0.05f, t.z - t.sz / 2f - 0.05f, t.x + t.sx / 2f + 0.05f, t.z + t.sz / 2f + 0.05f, 0.5f)) continue;
                r.Block(t.x - t.sx / 2f - 0.05f, t.z - t.sz / 2f - 0.05f, t.x + t.sx / 2f + 0.05f, t.z + t.sz / 2f + 0.05f);
                access.Add((t.ax0, t.az0, t.ax1, t.az1));
                fx = t.x; fz = t.z; yaw = t.yaw;
                return true;
            }
            // Wände voll: im Hauptraum frei im Raum (nicht im Gang), sonst keine weitere Truhe
            yaw = wallYaw(true);
            if (main && FindSpot(r, len, dep, 0.3f, Spots(r), (x0, z0, x1, z1) => x1 <= -0.8f || x0 >= 0.8f, out fx, out fz)) return true;
            fx = fz = 0f;
            return false;
        }

        /// <summary>Ohne Boss (Tiefer Norden): fünf Wachen im Raum, zwei große vor dem Eingang. level 0 = zufällig.</summary>
        static void OldGuards(Room r, string[] names, System.Random rng, int level = 0)
        {
            var avail = names.Where(n => ZNetScene.instance.GetPrefab(n)?.GetComponent<Character>() != null).ToList();
            if (avail.Count == 0) return;
            var faction = ZNetScene.instance.GetPrefab(avail[0]).GetComponent<Character>().m_faction;
            avail = avail.Where(n => ZNetScene.instance.GetPrefab(n).GetComponent<Character>().m_faction == faction).ToList();
            var small = avail.Where(n => !BigGuards.Contains(n)).ToList();
            var big = avail.Where(n => BigGuards.Contains(n)).ToList();
            if (small.Count == 0) small = avail;
            for (int i = 0; i < 5; i++)
            {
                string n = i < 2 ? small[0] : small[rng.Next(small.Count)];
                float lx = (float)(rng.NextDouble() - 0.5) * Math.Max(1f, r.W - 5f);
                float lz = (float)(rng.NextDouble() - 0.5) * Math.Max(1f, r.D - 7f) - 1f;
                SpawnGuard(n, RoomPoint(r, lx, lz, 0.3f), level > 0 ? level : RollLevel(rng), rng);
            }
            var outside = big.Count > 0 ? big : small;
            for (int i = 0; i < 2; i++)
            {
                var p = RoomPoint(r, i == 0 ? -3f : 3f, -r.D / 2f - 4.5f);
                p.y = Math.Max(p.y, WorldGenerator.instance.GetHeight(p.x, p.z)) + 0.3f;
                SpawnGuard(outside[rng.Next(outside.Count)], p, level > 0 ? level : RollLevel(rng), rng);
            }
        }

        /// <summary>Etwa ein Drittel normal, gut ein Drittel mit einem Stern, ein Viertel mit zwei Sternen.</summary>
        static int RollLevel(System.Random rng)
        {
            double t = rng.NextDouble();
            return t < 0.35 ? 1 : t < 0.75 ? 2 : 3;
        }

        static ZDO SpawnGuard(string name, Vector3 pos, int level, System.Random rng)
        {
            var prefab = ZNetScene.instance.GetPrefab(name);
            if (prefab == null) return null;
            int hash = prefab.name.GetStableHashCode();
            var zdo = ZDOMan.instance.CreateNewZDO(pos, hash);
            zdo.SetPrefab(hash);
            zdo.SetRotation(Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
            var view = prefab.GetComponent<ZNetView>();
            if (view != null)
            {
                zdo.Persistent = view.m_persistent;
                zdo.Type = view.m_type;
                zdo.Distant = view.m_distant;
            }
            zdo.Set(ZDOVars.s_level, level);
            zdo.Set(GuardMarker, true);
            s_guards++;
            return zdo;
        }
    }
}
