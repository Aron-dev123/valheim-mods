using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Breitengrade.Bau
{
    /// <summary>
    /// Castle Black wie in der Serie: die Burg steht direkt am Fuß der Mauer vor dem Tunnel, die ganze Stadt
    /// ist die Burg (kein Dorf davor). Eine Ringmauer aus Stein läuft von der Mauer nach Süden um den Burghof
    /// und an beiden Seiten wieder in die Mauer hinein. Im Hof: King's Tower (rund) neben dem Tunnel, die
    /// Holztreppe im Zickzack die Mauer hinauf bis auf die Krone, das Schatzhaus mit Moder davor, Speisesaal,
    /// Kaserne, Turm des Lord Commanders, Turm des Maesters, Waffenkammer, Küche, Ställe und die Ruine von
    /// Hardin's Tower.
    /// Die Lage (Fuß der Mauer auf Stadthöhe) und den ebenen Burghof liefert die Hauptmod
    /// (CityBuilder.KeepArea; die Stadt Castle Black liegt dort auf der Burg).
    /// </summary>
    public static partial class Builder
    {
        /// <summary>Rechteck der Burg (Welt-x/z) mit Rand, zum Abräumen.</summary>
        static bool KeepRect(out float x0, out float x1, out float z0, out float z1)
        {
            x0 = x1 = z0 = z1 = 0f;
            if (!CityBuilder.KeepArea(out float kx, out float kz, out _)) return false;
            x0 = kx - CityBuilder.KeepHalfW - 8f; x1 = kx + CityBuilder.KeepHalfW + 8f;
            z0 = kz - CityBuilder.KeepDepth - 8f; z1 = kz + 6f;
            return true;
        }

        static bool InKeep(Vector3 p, float x0, float x1, float z0, float z1) =>
            p.x >= x0 && p.x <= x1 && p.z >= z0 && p.z <= z1;

        static readonly Dictionary<int, bool> s_vegetation = new Dictionary<int, bool>();

        /// <summary>Bäume, Büsche, Steine, Pflanzen (vom Spiel erzeugt, nicht gebaut)?</summary>
        static bool IsVegetation(ZDO z)
        {
            int hash = z.GetPrefab();
            if (s_vegetation.TryGetValue(hash, out bool v)) return v;
            var go = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(hash) : null;
            v = go != null && go.GetComponent<Piece>() == null && go.GetComponent<Character>() == null &&
                (go.GetComponent<TreeBase>() != null || go.GetComponent<TreeLog>() != null ||
                 go.GetComponent<Destructible>() != null || go.GetComponent<MineRock>() != null ||
                 go.GetComponent<MineRock5>() != null || go.GetComponent<Pickable>() != null);
            s_vegetation[hash] = v;
            return v;
        }

        /// <summary>
        /// Bäume und Steine im Burghof entfernen (das Gelände wurde dort eingeebnet; in schon erkundeten
        /// Gebieten stehen sie sonst schief oder schweben). Vom Spieler Gebautes bleibt.
        /// </summary>
        static int ClearKeepVegetation()
        {
            if (!KeepRect(out float x0, out float x1, out float z0, out float z1)) return 0;
            var dict = HarmonyLib.Traverse.Create(ZDOMan.instance).Field("m_objectsByID").GetValue<IDictionary<ZDOID, ZDO>>();
            if (dict == null) return 0;
            long me = ZDOMan.GetSessionID();
            var doomed = dict.Values.Where(z =>
            {
                var p = z.GetPosition();
                return p.y < 1000f && InKeep(p, x0, x1, z0, z1) && !z.GetBool(MageTower.BuildMarker) &&
                       z.GetLong(ZDOVars.s_creator) == 0L && IsVegetation(z);
            }).ToList();
            foreach (var z in doomed)
            {
                if (!z.IsOwner()) z.SetOwner(me);
                ZDOMan.instance.DestroyZDO(z);
            }
            if (doomed.Count > 0) Plugin.Log.LogInfo($"[Bau] Castle Black: {doomed.Count} Bäume/Steine im Burghof entfernt.");
            return doomed.Count;
        }

        /// <summary>
        /// Die Burg an der Mauer (Wahrzeichen von Castle Black). Legt auch fest, wo das Schatzhaus steht:
        /// im Westen des Hofs, Tür zur Straße (Osten), davor Platz für Moder.
        /// </summary>
        static void CastleBlackKeep()
        {
            if (!CityBuilder.KeepArea(out float tx, out float zf, out float y)) return;
            var stone = KitOf(Mat.Stone);
            var wood = KitOf(Mat.Wood);
            if (stone.Wall == null || wood.Wall == null) return;
            int before = s_count;
            bool water = s_water;
            s_water = false; // liegt im Landesinneren
            try
            {
                WithRuin(-1f, () =>
                {
                    KeepWalls(tx, zf, y, stone);
                    KeepBuildings(tx, zf, y, stone, wood);
                    WallStair(tx, zf, y);
                });
                // Hardin's Tower: halb verfallen in der Südwestecke
                WithRuin(0.6f, () => TowerAt(new Vector3(tx - 50f, y, zf - 90f), 8f, 6, stone, false));
            }
            finally { s_water = water; }

            // Schatzhaus: Tür nach Osten bei x = tx - 22 (zur Straße), Mitte auf halber Tiefe
            s_treasurySpot = (w, d) => (new Vector3(tx - 22f - w / 2f, y, zf - 46f), 2);
            if (!s_dry) LogTerrainLod();
            if (!s_dry)
                Plugin.Log.LogInfo($"[Bau] Castle Black: Burg an der Mauer mit {s_count - before} Teilen " +
                                   $"(Fuß der Mauer z {zf:0}, Höhe {y:0} m).");
        }

        /// <summary>
        /// Zum Prüfen der Mauer: Höhenprofil quer zur Mauer (x = Tunnel + 60 m) im nahen und im fernen Gelände.
        /// </summary>
        static void LogTerrainLod()
        {
            try
            {
                var bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var fH = typeof(Heightmap).GetField("m_heights", bf);
                var fW = typeof(Heightmap).GetField("m_width", bf);
                var fS = typeof(Heightmap).GetField("m_scale", bf);
                var fD = typeof(Heightmap).GetField("m_isDistantLod", bf);
                float wx = Planetos.TunnelX + 60f, wc = Planetos.WallCenterZ;
                foreach (var hm in UnityEngine.Object.FindObjectsOfType<Heightmap>())
                {
                    int w = (int)fW.GetValue(hm); float sc = (float)fS.GetValue(hm); bool far = (bool)fD.GetValue(hm);
                    var hs = fH.GetValue(hm) as List<float>;
                    if (hs == null || hs.Count < (w + 1) * (w + 1)) continue;
                    var c = hm.transform.position;
                    float half = w * sc / 2f;
                    if (Math.Abs(wx - c.x) > half || Math.Abs(wc - c.z) > half) continue;
                    int ix = Mathf.RoundToInt((wx - c.x + half) / sc);
                    var sb = new System.Text.StringBuilder();
                    var wg = WorldGenerator.instance;
                    for (int iy = 0; iy <= w; iy++)
                    {
                        float z = c.z - half + iy * sc;
                        if (Math.Abs(z - wc) > 45f) continue;
                        float x = c.x - half + ix * sc;
                        float lodWall = Planetos.WallHeight(x, z, Planetos.WallProfile(0f), sc);
                        sb.Append($" {z - wc:0}:{hs[iy * (w + 1) + ix] + c.y:0}/wg{wg.GetHeight(x, z):0}/lod{(float.IsNaN(lodWall) ? 0f : lodWall):0}");
                    }
                    Plugin.Log.LogInfo($"[Mauer] Profil {(far ? "fern" : "nah")} (Raster {sc:0.#} m, Mitte {c.x:0}/{c.z:0}, y {c.y:0}):{sb}");
                    if (far)
                    {
                        // Gegenprobe abseits der Mauer (300 m südlich): Fernraster gegen Punktwerte
                        var sb2 = new System.Text.StringBuilder();
                        int iy2 = Mathf.RoundToInt((wc - 300f - c.z + half) / sc);
                        if (iy2 >= 0 && iy2 <= w)
                            for (int jx = 0; jx <= w; jx += 4)
                            {
                                float x = c.x - half + jx * sc, z = c.z - half + iy2 * sc;
                                sb2.Append($" {x:0}:{hs[iy2 * (w + 1) + jx] + c.y:0}/wg{wg.GetHeight(x, z):0}");
                            }
                        Plugin.Log.LogInfo($"[Mauer] Gegenprobe fern:{sb2}");
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Mauer] Profil: " + e.Message); }
        }

        /// <summary>
        /// Ringmauer: Südmauer mit Tor zwischen zwei Tortürmen, Ecktürme, Seitenmauern bis in die Mauer.
        /// </summary>
        static void KeepWalls(float tx, float zf, float y, Kit k)
        {
            const int rows = 4; // 8 m hoch
            float hw = CityBuilder.KeepHalfW, south = zf - CityBuilder.KeepDepth;
            float north = zf + 4f; // reicht in die Flanke der Mauer hinein
            const float corner = 8f, gateTower = 4f;
            float gx = gateTower / 2f + 2f; // Mitte der Tortürme: Innenkante bei ±2 (Tor 4 m breit)

            // Südmauer links und rechts des Tores, Seitenmauern
            foreach (float s in new[] { -1f, 1f })
            {
                CurtainRun(new Vector3(tx + s * (gx + gateTower / 2f), y, south), new Vector3(tx + s * (hw - corner / 2f), y, south), y, rows, k);
                CurtainRun(new Vector3(tx + s * hw, y, south + corner / 2f), new Vector3(tx + s * hw, y, north), y, rows, k);
            }

            // Ecktürme mit Leuchtfeuer, Tür zum Hof (Norden)
            foreach (float s in new[] { -1f, 1f })
            {
                var c = new Vector3(tx + s * hw, y, south);
                Box(c, corner, corner, y, 4, k, door: true, pitched: false, merlons: true, doorSide: 1);
                Decor(new[] { "piece_brazierfloor02", "piece_brazierfloor01" }, new Vector3(c.x, y + 4 * LevelHeight(k) + 0.2f, c.z));
            }
            // Tortürme
            foreach (float s in new[] { -1f, 1f })
                Box(new Vector3(tx + s * gx, y, south), gateTower, gateTower, y, 3, k, door: true, pitched: false, merlons: true, doorSide: 1);

            // Tor: Doppeltor aus dunklem Holz (nicht verschlossen), darüber Mauer bis zur Krone
            if (k.Door != null)
            {
                Put(k.Door, new Vector3(tx + k.Door.Width / 2f, y, south), 0f, 0.2f);
                Put(k.Door, new Vector3(tx - k.Door.Width / 2f, y, south), 180f, 0.2f);
            }
            float doorH = k.Door != null ? k.Door.Height : 4f;
            for (float yy = y + Math.Max(4f, doorH); yy < y + rows * k.Wall.Height - 0.05f; yy += k.Wall.Height)
                Put(k.Wall, new Vector3(tx, yy, south), 0f, 0.8f);
            if (k.Merlon != null)
                foreach (float s in new[] { -1.5f, 1.5f })
                    Put(k.Merlon, new Vector3(tx + s, y + rows * k.Wall.Height, south), 0f, 1f);
        }

        /// <summary>Gerade Ringmauer mit Zinnen.</summary>
        static void CurtainRun(Vector3 a, Vector3 b, float y0, int rows, Kit k)
        {
            Run(a, b, y0, rows, k.Wall, null);
            var delta = Flat(b - a);
            float len = delta.magnitude;
            if (len < 1f) return;
            var dir = delta / len;
            float yaw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
            float top = y0 + rows * k.Wall.Height;
            if (k.Merlon != null)
                for (float t = k.Merlon.Width / 2f; t < len; t += 2f * Math.Max(1f, k.Merlon.Width))
                {
                    var p = a + dir * t;
                    // nicht dort, wo die Mauer schon in der Eismauer steckt
                    if (Planetos.WallProfile(Math.Abs(p.z - Planetos.WallCenterZ)) > top) continue;
                    Put(k.Merlon, new Vector3(p.x, top, p.z), yaw, 1f);
                }
        }

        /// <summary>
        /// Bauten im Burghof. Frei bleiben: die Straße vom Tor zum Tunnel (x ±8), der Platz vor dem Schatzhaus
        /// (Westen, z um -46) und die Treppe an der Mauer (Osten, ganz im Norden).
        /// </summary>
        static void KeepBuildings(float tx, float zf, float y, Kit stone, Kit wood)
        {
            Vector3 At(float dx, float dz) => new Vector3(tx + dx, y, zf + dz);

            // King's Tower: runder Steinturm direkt neben dem Tunnel, Leuchtfeuer oben
            RoundTower(At(-16f, -12f), 5f, 8, stone, beacon: true, door: true);

            // Speisesaal (Common Hall) mit langen Tafeln, Tür nach Süden
            Box(At(-32f, -78f), 20f, 10f, y, 1, wood, door: true, pitched: true, merlons: false);
            GreatHall(At(-32f, -78f), 20f, 10f, y, wood, HallKind.Common);

            // Ställe, Tür nach Norden
            Box(At(-16f, -92f), 12f, 6f, y, 1, wood, door: true, pitched: true, merlons: false, doorSide: 1);

            // Kaserne mit Betten, Tür zur Straße (Westen)
            var barracks = At(28f, -24f);
            Box(barracks, 16f, 8f, y, 1, wood, door: true, pitched: true, merlons: false, doorSide: 3);
            for (float x = -6f; x <= 6f; x += 3f)
                Decor(new[] { "bed", "piece_bed02" }, barracks + new Vector3(x, 0.05f, 2.4f), 180f);

            // Turm des Maesters (Rabenturm) mit Leuchtfeuer
            TowerAt(At(46f, -24f), 8f, 6, stone, true);

            // Waffenkammer: Tür zur Straße (Westen), Waffenständer
            var armory = At(26f, -48f);
            Box(armory, 12f, 8f, y, 1, wood, door: true, pitched: true, merlons: false, doorSide: 3);
            foreach (float x in new[] { -3f, 0f, 3f })
                Decor(new[] { "piece_weaponrack", "piece_itemstand" }, armory + new Vector3(x, 0.05f, 3.3f), 180f);

            // Turm des Lord Commanders (Stein)
            TowerAt(At(46f, -48f), 8f, 5, stone, false);

            // Küche und Vorräte, Tür zur Straße (Westen)
            Box(At(26f, -76f), 14f, 8f, y, 1, wood, door: true, pitched: true, merlons: false, doorSide: 3);

            // Fackeln an der Straße vom Tor zum Tunnel
            for (float dz = -94f; dz <= -16f; dz += 13f)
                foreach (float s in new[] { -1f, 1f })
                    Decor(new[] { "piece_groundtorch_wood", "piece_groundtorch" }, At(s * 6.5f, dz));
        }

        /// <summary>
        /// Holztreppe im Zickzack an der Südseite der Mauer bis auf die Krone (wie in der Serie).
        /// Zwei Bahnen nebeneinander (abwechselnd nach Osten und Westen), an den Enden Absätze; jede Bahn
        /// liegt knapp vor der Mauerflanke auf der Höhe ihres unteren Endes. Oben ein Steg auf die Krone.
        /// </summary>
        static void WallStair(float tx, float zf, float y0)
        {
            var stair = Pick("wood_stair");
            var floor = Pick("wood_floor");
            if (stair == null || floor == null) return;
            float rise = Math.Max(0.2f, stair.Height), run = Math.Max(0.5f, stair.Run);
            float wz = Planetos.WallCenterZ, crest = Planetos.WallProfile(0f);
            if (crest <= y0 + 2f) return;
            const int perFlight = 10;
            float xA = tx + 12f, xB = xA + perFlight * run; // Bahnen zwischen xA und xB
            const float lane = 2f;
            // Mitte der Bahn vor der Mauerflanke (innere Bahn: gerade, äußere: ungerade Läufe)
            float LaneZ(float h, int i) => wz - Planetos.FootDistance(h) - 0.3f - lane / 2f - (i % 2 == 1 ? lane : 0f);

            float hNow = y0;
            int flight = 0, pieces = s_count;
            float lastZ = 0f, lastEnd = xA, lastDir = 1f;
            while (hNow < crest - 0.05f && flight < 60)
            {
                int steps = Math.Min(perFlight, (int)Math.Ceiling((crest - hNow) / rise - 0.01f));
                float dir = flight % 2 == 0 ? 1f : -1f;
                float start = dir > 0f ? xA : xB;
                float z = LaneZ(hNow, flight);
                var riseDir = dir > 0f ? Vector3.right : Vector3.left;
                for (int s = 0; s < steps; s++)
                    PutSloped(stair, new Vector3(start + dir * run * (s + 0.5f), hNow + s * rise, z), riseDir, 0.3f);
                float top = hNow + steps * rise;
                float end = start + dir * steps * run;

                // Absatz am Ende: über beide Bahnen (diese und die nächste), 2 m über das Ende hinaus
                if (top < crest - 0.05f)
                {
                    float zNext = LaneZ(top, flight + 1);
                    float zMin = Math.Min(z, zNext) - lane / 2f, zMax = Math.Max(z, zNext) + lane / 2f;
                    Tiles(new Vector3(end + dir * floor.Width / 2f, top - floor.Height, (zMin + zMax) / 2f),
                          floor.Width, zMax - zMin, top - floor.Height, floor);
                }
                lastZ = z; lastEnd = end; lastDir = dir;
                hNow = top;
                flight++;
            }

            // Steg vom oberen Ende der Treppe bis auf die Krone
            float crestEdge = wz - Planetos.WallCrestHalf + 1f;
            float zs = lastZ - lane / 2f;
            if (crestEdge > zs)
                Tiles(new Vector3(lastEnd + lastDir * floor.Width / 2f, crest - floor.Height, (zs + crestEdge) / 2f),
                      floor.Width, crestEdge - zs, crest - floor.Height, floor);
            if (!s_dry)
                Plugin.Log.LogInfo($"[Bau] Castle Black: Treppe an der Mauer, {flight} Läufe, {s_count - pieces} Teile, " +
                                   $"von {y0:0} m bis zur Krone {crest:0} m.");
        }
    }
}
