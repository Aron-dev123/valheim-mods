using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Breitengrade.Bau
{
    /// <summary>
    /// Schatzhaus: jede Stadt bekommt ein eigenes Gebäude für den Schatz (statt eines Saals oder Turms).
    /// Es ist so groß, dass alle Truhen, Werkbänke, der Schmuck und der Wegweiser Platz haben
    /// (vorher ausprobiert, dann ein Stück größer), steht frei neben dem Wahrzeichen, abseits der
    /// Hauptstraßen, mit der Tür zur Stadtmitte. Davor ist Platz für den Boss.
    /// </summary>
    public static partial class Builder
    {
        // Wo die Wahrzeichen Teile setzen (auch beim Trockenlauf), damit das Schatzhaus frei steht.
        static readonly HashSet<long> s_lmOcc = new HashSet<long>();
        static bool s_lmRec;

        static void RecordLandmark(Vector3 worldPos)
        {
            if (!s_lmRec) return;
            int x = Mathf.FloorToInt(worldPos.x / 2f), z = Mathf.FloorToInt(worldPos.z / 2f);
            s_lmOcc.Add(((long)x << 32) ^ (uint)z);
        }

        static bool LandmarkInRect(Vector3 c, float hw, float hd)
        {
            int x0 = Mathf.FloorToInt((c.x - hw) / 2f), x1 = Mathf.FloorToInt((c.x + hw) / 2f);
            int z0 = Mathf.FloorToInt((c.z - hd) / 2f), z1 = Mathf.FloorToInt((c.z + hd) / 2f);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                    if (s_lmOcc.Contains(((long)x << 32) ^ (uint)z)) return true;
            return false;
        }

        /// <summary>Fester Platz für das Schatzhaus (Castle Black: in der Burg), sonst null = selbst suchen.</summary>
        static Func<float, float, (Vector3 pos, int side)> s_treasurySpot;

        // Größe je Stadt (das Ausprobieren dauert etwas)
        static readonly Dictionary<string, (float w, float d)> s_thSize = new Dictionary<string, (float, float)>();

        static Kit TreasuryKit(Style s)
        {
            var m = s.KeepMat == Mat.Wood || s.KeepMat == Mat.Dark ? Mat.Stone : s.KeepMat;
            var k = KitOf(m);
            return k.Wall != null && k.Door != null ? k : KitOf(Mat.Stone);
        }

        /// <summary>Schatzhaus planen (Trockenlauf: nur Platz freihalten) oder bauen.</summary>
        static void TreasuryHouse(Style s, Vector3 c, float R)
        {
            if (s_plan == null) return;
            // Biom der Stadt (beim Trockenlauf ist s_biome sonst noch von der zuletzt gebauten Stadt)
            int pi = Array.FindIndex(Planetos.Places, q => q.name == s_plan.Name);
            if (pi < 0) return; // entfernte Stadt: kein Schatzhaus
            s_biome = Planetos.Places[pi].biome;
            var k = TreasuryKit(s);
            var (w, d) = TreasurySize(k, c);
            Vector3 pos; int side; string note;
            if (s_treasurySpot != null) { (pos, side) = s_treasurySpot(w, d); note = "in der Burg"; }
            else if (!FindTreasurySpot(c, R, w, d, out pos, out side, out note))
            {
                // gar kein Platz (sehr kleine Stadt): an den Rand der Stadtmitte, Tür nach Süden
                pos = c + new Vector3(0f, 0f, 14f + d / 2f);
                side = 0;
                note = "Notlösung";
            }
            float hd = 0.5f * Mathf.Sqrt(w * w + d * d);
            Reserve(pos, hd + 2f);
            var (sdx, sdz) = SideDir(side);
            float depth = side < 2 ? d : w;
            var front = pos + new Vector3(sdx, 0f, sdz) * (depth / 2f + 9f);
            Reserve(front, 7f);
            if (s_dry) return;

            BoxRec rec = null;
            WithRuin(-1f, () =>
            {
                Box(pos, w, d, pos.y, 2, k, door: true, pitched: false, merlons: true, doorSide: side);
                rec = s_bigBoxes.LastOrDefault(b => Flat(b.WC - Tf(pos)).sqrMagnitude < 0.5f);
                FloorAt(pos, w - 0.6f, d - 0.6f, pos.y + 0.05f, k.Floor);
                // Licht innen, Feuerschalen oben
                // Wandfackeln an den beiden Seitenwänden (nicht an der Türwand)
                float fy = pos.y + 0.05f;
                if (side < 2) WallTorches(pos, w, d, fy, 5f);
                else
                    for (float x = -w / 2f + 2.5f; x < w / 2f - 1.5f; x += 5f)
                    {
                        Decor(new[] { "piece_walltorch" }, new Vector3(pos.x + x, fy + 2.4f, pos.z + d / 2f - 0.45f), 90f);
                        Decor(new[] { "piece_walltorch" }, new Vector3(pos.x + x, fy + 2.4f, pos.z - d / 2f + 0.45f), 270f);
                    }
                float top = pos.y + 2 * LevelHeight(k);
                foreach (var (sx, sz) in Corners)
                    Decor(new[] { "piece_brazierfloor01", "piece_groundtorch" }, new Vector3(pos.x + sx * (w / 2f - 1.2f), top + 0.1f, pos.z + sz * (d / 2f - 1.2f)));
            });
            if (rec == null) { Plugin.Log.LogWarning($"[Bau] {s_plan.Name}: Schatzhaus ohne Raum."); return; }
            s_where = $"Schatzhaus {w:0}×{d:0} m{(note != null ? $" ({note})" : "")}";
            s_halls++;
            Treasure(pos, w - 1f, d - 1f, pos.y + 0.05f, side, true, rec, null);
            if (rec.Doors.Count > 0)
            {
                var mid = Vector3.zero;
                foreach (var z in rec.Doors) mid += z.GetPosition();
                mid /= rec.Doors.Count;
                BossPlacement.SetTreasury(s_plan.Name, mid);
                TreasurySign(mid, Tf(pos), k.Wall);
                var wc = Tf(pos);
                Plugin.Log.LogInfo($"[Bau] {s_plan.Name}: Schatzhaus Mitte {wc.x:0.0} {wc.y:0.0} {wc.z:0.0}, Tür {mid.x:0.0} {mid.y:0.0} {mid.z:0.0}");
            }
        }

        /// <summary>Größe: ausprobieren, bis alles Platz hat, dann ein Wandstück breiter (Luft zum Laufen).</summary>
        static (float w, float d) TreasurySize(Kit k, Vector3 c)
        {
            float ww = Math.Max(1f, k.Wall.Width);
            if (s_thSize.TryGetValue(s_plan.Name, out var cached)) return cached;
            if (ObjectDB.instance == null || ZNetScene.instance == null)
                return (Mathf.Ceil(24f / ww) * ww, Mathf.Ceil(20f / ww) * ww);
            // Startgröße aus der geschätzten Fläche, dann wachsen, bis alles passt
            float side0 = Math.Max(12f, Mathf.Sqrt(EstimateArea()));
            int nw = Mathf.CeilToInt(side0 / ww), nd = Math.Max(2, Mathf.CeilToInt(side0 / ww) - 1);
            var res = (w: nw * ww, d: nd * ww);
            bool fit = false;
            string lastMiss = null; int same = 0; var firstSame = res;
            for (int i = 0; i < 40; i++)
            {
                float w = nw * ww, d = nd * ww;
                if (SimFits(c, w, d, out string miss)) { res = (w + ww, d); fit = true; break; }
                // dieselben Teile passen trotz Wachsen nicht: Größe hilft nicht, nicht weiter wachsen
                if (miss == lastMiss) { if (++same >= 4) { res = (firstSame.w + ww, firstSame.d); break; } }
                else { lastMiss = miss; same = 0; firstSame = (w, d); }
                if (w <= d) nw++; else nd++;
                res = (nw * ww, nd * ww);
            }
            if (!fit) Plugin.Log.LogWarning($"[Bau] {s_plan.Name}: Schatzhaus {res.w:0}×{res.d:0} m, trotzdem kein Platz für: {lastMiss}");
            s_thSize[s_plan.Name] = res;
            return res;
        }

        /// <summary>Grobe Fläche (m²) für Truhen, Werkbänke, Schmuck, Stein und Wege.</summary>
        static float EstimateArea()
        {
            int tier = Tier(s_biome), biome = LootBiome(s_biome);
            float area = 30f; // Eingang
            string chestName = new[] { "piece_chest_blackmetal", "piece_chest", "piece_chest_wood" }.FirstOrDefault(n => ZNetScene.instance.GetPrefab(n) != null);
            var cont = chestName != null ? ZNetScene.instance.GetPrefab(chestName).GetComponent<Container>() : null;
            if (cont != null)
            {
                var f = Footprint(chestName);
                float one = Math.Max(f.sx, f.sz) * (Math.Min(f.sx, f.sz) + 0.9f);
                int n = Mathf.CeilToInt(LootStacks(biome, new System.Random(1)).Count / (float)Math.Max(1, cont.m_width * cont.m_height)) + tier;
                area += n * one;
            }
            foreach (var st in Stations().Where(x => x.Tier <= tier))
            {
                var f = Footprint(st.Name);
                area += (f.sx + 0.8f) * (f.sz + 0.8f);
                foreach (var e in st.Ext.Where(e => e.Tier <= tier)) { var g = Footprint(e.Name); area += (g.sx + 0.4f) * (g.sz + 0.4f); }
            }
            area += 8f * 2.5f + 12f; // Schmuck, Wegweiser
            return area * 1.4f;
        }

        static bool SimFits(Vector3 c, float w, float d, out string miss)
        {
            int rooms = s_rooms, chests = s_chests, stations = s_stations;
            var oldNoRoom = s_noRoom.ToList();
            bool dry = s_dry;
            s_noRoom.Clear();
            s_sim = true;
            s_dry = true;
            // beide Ausrichtungen (Tür an der langen oder an der kurzen Seite)
            try
            {
                Treasure(c, w - 1f, d - 1f, c.y, 0, true, null, null);
                Treasure(c, w - 1f, d - 1f, c.y, 2, true, null, null);
            }
            finally { s_sim = false; s_dry = dry; }
            bool ok = s_noRoom.Count == 0;
            miss = string.Join(", ", s_noRoom.Distinct().OrderBy(n => n));
            s_noRoom.Clear(); s_noRoom.AddRange(oldNoRoom);
            s_rooms = rooms; s_chests = chests; s_stations = stations;
            return ok;
        }

        /// <summary>Tür zur Stadtmitte: 0 = Süd, 1 = Nord, 2 = Ost, 3 = West.</summary>
        static int SideTowards(Vector3 from, Vector3 to)
        {
            var v = to - from;
            return Math.Abs(v.x) > Math.Abs(v.z) ? (v.x > 0f ? 2 : 3) : (v.z > 0f ? 1 : 0);
        }

        /// <summary>
        /// Freier Platz, von innen nach außen. Stufen: erst abseits der Hauptstraßen mit Abstand, dann
        /// auch an den Straßen, dann mit wenig Abstand, zuletzt bis an die Stadtmauer.
        /// </summary>
        static bool FindTreasurySpot(Vector3 c, float R, float w, float d, out Vector3 pos, out int side, out string note)
        {
            float inner = Layout(s_plan).inner;
            float hd = 0.5f * Mathf.Sqrt(w * w + d * d);
            float a0 = (float)((uint)CityBuilder.Seed(s_plan) % 360u) * Mathf.Deg2Rad;
            string[] notes = { null, "an einer Hauptstraße", "eng", "am Stadtrand" };
            for (int level = 0; level < 4; level++)
            {
                float margin = level < 2 ? 3f : 1f;
                float maxR = level < 3 ? inner - hd * 0.7f : R - 6f - hd;
                for (float rad = 12f + hd * 0.7f; rad <= maxR; rad += 3f)
                {
                    int n = Math.Max(8, (int)(2f * Mathf.PI * rad / 3f));
                    for (int i = 0; i < n; i++)
                    {
                        float a = a0 + i * 2f * Mathf.PI / n;
                        var p = c + new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
                        int sd = SideTowards(p, c);
                        if (!TreasuryOk(c, R, p, w, d, sd, margin, level == 0)) continue;
                        pos = p; side = sd; note = notes[level];
                        if (note != null) Plugin.Log.LogInfo($"[Bau] {s_plan.Name}: Schatzhaus {note}.");
                        return true;
                    }
                }
            }
            pos = c; side = 0; note = null;
            return false;
        }

        /// <summary>Halbe Seitenlänge der freien Fläche vor der Schatzhaus-Tür (Platz für den Boss).</summary>
        const float BossRoom = 8f;

        /// <summary>
        /// Schild über der Tür außen: Name des Schlüssels, der die Tür öffnet (z. B. "Eikthyr's Key").
        /// Ohne Boss (offene Kammer) kein Schild.
        /// </summary>
        static void TreasurySign(Vector3 doorMid, Vector3 houseMid, PieceBox wall)
        {
            var boss = BossPlacement.BossFor(s_plan.Name);
            if (boss == null || string.IsNullOrEmpty(boss.KeyName) || ZNetScene.instance.GetPrefab("sign") == null)
            {
                Plugin.Log.LogInfo($"[Bau] {s_plan.Name}: kein Schild über dem Schatzhaus (Boss {(boss == null ? "keiner" : boss.KeyName ?? "ohne Schlüssel")}).");
                return;
            }
            var outward = Flat(doorMid - houseMid);
            if (outward.sqrMagnitude < 0.01f) return;
            outward.Normalize();
            // vor die Wand: halbe Wanddicke plus etwas Luft (Steinwände sind dick, sonst steckt das Schild darin)
            float thick = wall != null ? (wall.AlongX ? wall.Max.z - wall.Min.z : wall.Max.x - wall.Min.x) : 1f;
            var p = doorMid + outward * (Mathf.Clamp(thick, 0.2f, 2f) / 2f + 0.25f) + Vector3.up * 4.6f;
            // zwei Schilder Rücken an Rücken: die Schrift ist dann von außen lesbar, egal auf welcher Seite
            // des Schilds sie steht
            foreach (var dir in new[] { outward, -outward })
            {
                var zdo = MageTower.Spawn("sign", p, Quaternion.LookRotation(dir, Vector3.up));
                if (zdo == null) continue;
                zdo.Set(ZDOVars.s_text, boss.KeyName);
                s_count++;
            }
            Plugin.Log.LogInfo($"[Bau] {s_plan.Name}: Schild „{boss.KeyName}“ bei {p.x:0.0} {p.y:0.0} {p.z:0.0}.");
        }

        static bool TreasuryOk(Vector3 c, float R, Vector3 p, float w, float d, int side, float margin, bool avoidAxes)
        {
            float hw = w / 2f + margin, hdp = d / 2f + margin;
            if (avoidAxes && (Math.Abs(p.x - c.x) < w / 2f + 15f || Math.Abs(p.z - c.z) < d / 2f + 15f)) return false;
            // reservierte Flächen der Wahrzeichen, innere Mauerringe
            foreach (var (q, r) in s_reserved)
            {
                float dx = Math.Max(0f, Math.Abs(q.x - p.x) - hw), dz = Math.Max(0f, Math.Abs(q.z - p.z) - hdp);
                if (dx * dx + dz * dz < r * r) return false;
            }
            float diag = Mathf.Sqrt(hw * hw + hdp * hdp);
            foreach (var (rc, r0, r1) in s_rings)
            {
                float dist = Flat(rc - p).magnitude;
                if (!(dist + diag < r0 || dist - diag > r1)) return false;
            }
            if (LandmarkInRect(p, hw, hdp)) return false;
            // Boden: kein Wasser, kein Hügel, keine Mauer
            var (sdx, sdz) = SideDir(side);
            float depth = side < 2 ? d : w;
            var front = p + new Vector3(sdx, 0f, sdz) * (depth / 2f + 9f);
            // vor der Tür steht der Boss: dort darf kein Bau des Wahrzeichens stehen (große Bosse wie The Elder)
            if (LandmarkInRect(front, BossRoom, BossRoom)) return false;
            if (Flat(front - c).magnitude > R - 4f) return false;
            foreach (var q in new[] { p, p + new Vector3(hw, 0f, hdp), p + new Vector3(-hw, 0f, hdp), p + new Vector3(hw, 0f, -hdp), p + new Vector3(-hw, 0f, -hdp), front })
            {
                if (Latitude.CoastDistance(q.x, q.z) > -8f) return false;
                if (HillHeight(s_plan, q) > 0f) return false;
                if (Flat(q - c).magnitude > R - 3f) return false;
            }
            if (Planetos.IsOnWall(p.x, p.z, diag + 10f) || Planetos.InTunnel(p.x, p.z, diag + 10f)) return false;
            return true;
        }
    }
}
