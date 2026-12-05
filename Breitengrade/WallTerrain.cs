using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Breitengrade
{
    /// <summary>
    /// Gelände an der Mauer (Planetos):
    /// - Berge nahe der Mauer bleiben etwa auf der Höhe von Castle Black (weiche Obergrenze, steigt langsam
    ///   mit dem Abstand und läuft zwischen 500 und 800 m aus); nie höher als 25 m unter der Krone.
    /// - Nördlich der Mauer kein Absturz: das Land steigt bis an die Mauer auf die Höhe der Südseite
    ///   und fällt dann über einige hundert Meter sanft ab.
    /// - Ferne Landschaft (grobes Gitter): die Mauer wird etwas schmaler abgetastet und nach Valheims
    ///   Glättung neu berechnet, damit sie nie vor der echten Mauer herausragt und trotzdem voll hoch ist.
    /// </summary>
    public static class WallTerrain
    {
        /// <summary>Bis zu diesem Abstand von der Mauer wirkt die Obergrenze (ab CapFull läuft sie aus).</summary>
        const float CapBand = 800f, CapFull = 500f;
        /// <summary>So viel steigt die Obergrenze je Meter Abstand von der Mauer.</summary>
        const float CapSlope = 0.15f;
        /// <summary>Bezugshöhe, solange Castle Black noch nicht geplant ist (neue Welt).</summary>
        const float DefaultRef = 150f;
        /// <summary>Länge der Rampe nördlich der Mauer (ab dem Fuß der Flanke).</summary>
        const float RampLength = 350f;
        /// <summary>So weit liegt die Obergrenze direkt an der Mauer unter der Krone.</summary>
        const float CapBelowTop = 25f;

        /// <summary>Punktabstand des Gitters, das gerade gebaut wird (0 = normal, nah).</summary>
        [ThreadStatic] internal static float t_lodScale;
        [ThreadStatic] static bool t_inside;
        /// <summary>Zum Vergleichen: Gelände ohne diese Änderungen berechnen.</summary>
        [ThreadStatic] internal static bool t_off;

        // Höhe der Südseite je x (gilt für den aktuellen Satz Einebnungen)
        static PointsOfInterest.Plateau[] s_cacheFor;
        static ConcurrentDictionary<int, float> s_south = new ConcurrentDictionary<int, float>();

        public static void Shape(WorldGenerator wg, float x, float z, ref float h)
        {
            if (t_inside || t_off) return;
            float s = Planetos.WallSigned(x, z);
            if (float.IsNaN(s)) return;
            float a = Math.Abs(s);
            if (a > CapBand) return;
            float top = Plugin.WallTop.Value;

            // Nordseite: Rampe von der Mauer herunter (nur auf Land, an der Küste ausgeblendet)
            if (s > 0f && s < Planetos.WallOuter + RampLength && h > 28f)
            {
                float target = Math.Min(SouthHeight(wg, x), top - 60f);
                if (target > h)
                {
                    float t = Smooth((s - Planetos.WallOuter) / RampLength);
                    float coast = Clamp01(-Latitude.CoastDistance(x, z) / 80f);
                    h += (target - h) * (1f - t) * coast;
                }
            }

            // Obergrenze: direkt an der Mauer 25 m unter der Krone, weiter weg höher
            h = Cap(h, a, top);
        }

        static float Cap(float h, float dist, float top)
        {
            float cap = Math.Min(top - CapBelowTop, RefHeight() + CapSlope * Math.Max(0f, dist - Planetos.WallOuter));
            if (h <= cap) return h;
            float capped = cap + 20f * (1f - (float)Math.Exp(-(h - cap) / 20f));
            float t = Smooth((dist - CapFull) / (CapBand - CapFull)); // weich auslaufen, keine Kante bei CapBand
            return capped + (h - capped) * t;
        }

        sealed class RefH { public long Uid; public float H; }
        static volatile RefH s_ref;

        /// <summary>
        /// Bezugshöhe für die Berge an der Mauer: Höhe von Castle Black aus dem gespeicherten Stadtplan dieser
        /// Welt (einmal je Sitzung gelesen, damit das Gelände in der Sitzung gleich bleibt).
        /// </summary>
        public static float RefHeight()
        {
            long uid = ZNet.instance != null ? ZNet.instance.GetWorldUID() : 0L;
            var r = s_ref;
            if (r != null && r.Uid == uid) return r.H;
            float h = DefaultRef;
            try
            {
                string f = CityBuilder.SaveFile();
                if (System.IO.File.Exists(f))
                    foreach (var line in System.IO.File.ReadAllLines(f))
                    {
                        var p = line.Split(';');
                        if (p.Length >= 5 && p[0] == "Castle Black" &&
                            float.TryParse(p[4], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                        { h = v; break; }
                    }
            }
            catch (Exception) { }
            s_ref = new RefH { Uid = uid, H = h };
            return h;
        }

        /// <summary>Gelände am Südfuß der Mauer bei dieser x-Position (mit Obergrenze), zwischengespeichert.</summary>
        static float SouthHeight(WorldGenerator wg, float x)
        {
            var plateaus = PointsOfInterest.Plateaus;
            if (!ReferenceEquals(plateaus, s_cacheFor))
            {
                s_south = new ConcurrentDictionary<int, float>();
                s_cacheFor = plateaus;
            }
            var cache = s_south;
            int key = (int)Math.Floor(x / 4f);
            if (cache.TryGetValue(key, out float v)) return v;
            float dz = Planetos.WallOuter + 40f;
            float zs = Planetos.WallCenterZ - dz, xs = key * 4f + 2f;
            float h;
            t_inside = true;
            try { h = wg.GetHeight(xs, zs); }
            finally { t_inside = false; }
            h = Cap(h, dz, Plugin.WallTop.Value);
            cache[key] = h;
            return h;
        }

        /// <summary>
        /// Einmal je Welt: Bäume, Steine und andere nicht gebaute Dinge im Bereich der Änderung auf den
        /// neuen Boden setzen (Zonen, die vor der Änderung erzeugt wurden). Vom Spieler Gebautes bleibt.
        /// </summary>
        public static void AdjustObjects()
        {
            if (!Planetos.Enabled || ZNet.instance == null || !ZNet.instance.IsServer() || ZDOMan.instance == null) return;
            string flag = CityBuilder.SaveFile() + ".mauergelaende";
            if (System.IO.File.Exists(flag)) return;
            var wg = WorldGenerator.instance;
            var dict = Traverse.Create(ZDOMan.instance).Field("m_objectsByID").GetValue<IDictionary<ZDOID, ZDO>>();
            if (wg == null || dict == null) return;
            int player = "Player".GetStableHashCode(), moved = 0, seen = 0;
            long me = ZDOMan.GetSessionID();
            foreach (var z in dict.Values.ToList())
            {
                var p = z.GetPosition();
                if (p.y > 1000f) continue; // Dungeons
                float s = Planetos.WallSigned(p.x, p.z);
                if (float.IsNaN(s) || Math.Abs(s) > CapBand) continue;
                if (z.GetBool(MageTower.BuildMarker) || z.GetPrefab() == player || z.GetLong(ZDOVars.s_creator) != 0L) continue;
                seen++;
                float before, now;
                t_off = true;
                try { before = wg.GetHeight(p.x, p.z); }
                finally { t_off = false; }
                now = wg.GetHeight(p.x, p.z);
                float d = now - before;
                if (Math.Abs(d) < 0.05f) continue;
                if (!z.IsOwner()) z.SetOwner(me);
                var np = new Vector3(p.x, p.y + d, p.z);
                z.SetPosition(np);
                var inst = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(z) : null;
                if (inst != null) inst.transform.position = np;
                moved++;
            }
            System.IO.File.WriteAllText(flag, moved.ToString());
            Plugin.Log.LogInfo($"[Mauer] Gelände an der Mauer angepasst: {moved} von {seen} Dingen auf den neuen Boden gesetzt.");
        }

        /// <summary>
        /// Nach jeder Änderung von Mauerhöhe oder Bezugshöhe: Bäume, Büsche und Steine nahe der Mauer, die
        /// nicht mehr auf dem Boden stehen (schweben oder stecken im Berg), auf den Boden setzen.
        /// Gebautes, Ruinen, Tiere und alles im Wasser bleibt.
        /// </summary>
        public static void SnapVegetation()
        {
            if (!Planetos.Enabled || ZNet.instance == null || !ZNet.instance.IsServer() || ZDOMan.instance == null || ZNetScene.instance == null) return;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string flag = CityBuilder.SaveFile() + ".mauerboden";
            string want = string.Format(inv, "{0:0.0};{1:0.0}", Plugin.WallTop.Value, RefHeight());
            if (System.IO.File.Exists(flag) && System.IO.File.ReadAllText(flag).Trim() == want) return;
            var wg = WorldGenerator.instance;
            var dict = Traverse.Create(ZDOMan.instance).Field("m_objectsByID").GetValue<IDictionary<ZDOID, ZDO>>();
            if (wg == null || dict == null) return;
            var isVeg = new Dictionary<int, bool>();
            long me = ZDOMan.GetSessionID();
            int moved = 0;
            foreach (var z in dict.Values.ToList())
            {
                var p = z.GetPosition();
                if (p.y > 1000f) continue;
                float s = Planetos.WallSigned(p.x, p.z);
                if (float.IsNaN(s) || Math.Abs(s) > CapBand) continue;
                if (z.GetBool(MageTower.BuildMarker) || z.GetLong(ZDOVars.s_creator) != 0L) continue;
                int hash = z.GetPrefab();
                if (!isVeg.TryGetValue(hash, out bool veg))
                {
                    var go = ZNetScene.instance.GetPrefab(hash);
                    veg = go != null && go.GetComponent<Piece>() == null && go.GetComponent<Character>() == null &&
                          (go.GetComponent<TreeBase>() != null || go.GetComponent<TreeLog>() != null ||
                           go.GetComponent<Destructible>() != null || go.GetComponent<MineRock>() != null ||
                           go.GetComponent<MineRock5>() != null || go.GetComponent<Pickable>() != null);
                    isVeg[hash] = veg;
                }
                if (!veg) continue;
                float ground = wg.GetHeight(p.x, p.z);
                if (ground < 30.5f || Math.Abs(ground - p.y) < 0.3f) continue; // Wasser / steht schon richtig
                if (!z.IsOwner()) z.SetOwner(me);
                var np = new Vector3(p.x, ground, p.z);
                z.SetPosition(np);
                var obj = ZNetScene.instance.FindInstance(z);
                if (obj != null) obj.transform.position = np;
                moved++;
            }
            System.IO.File.WriteAllText(flag, want);
            Plugin.Log.LogInfo($"[Mauer] Mauer {Plugin.WallTop.Value:0} m, Berge bis etwa {RefHeight():0} m (Castle Black): " +
                               $"{moved} Bäume/Steine auf den Boden gesetzt.");
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        static float Smooth(float t) { t = Clamp01(t); return t * t * (3f - 2f * t); }
    }

    /// <summary>Merkt sich den Punktabstand des Gitters, das gerade gebaut wird (ferne Landschaft = grob).</summary>
    [HarmonyPatch(typeof(HeightmapBuilder), "Build")]
    static class Patch_HeightmapLodScale
    {
        static readonly AccessTools.FieldRef<HeightmapBuilder.HMBuildData, float> s_scale =
            AccessTools.FieldRefAccess<HeightmapBuilder.HMBuildData, float>("m_scale");
        static readonly AccessTools.FieldRef<HeightmapBuilder.HMBuildData, bool> s_distant =
            AccessTools.FieldRefAccess<HeightmapBuilder.HMBuildData, bool>("m_distantLod");

        static readonly AccessTools.FieldRef<HeightmapBuilder.HMBuildData, int> s_width =
            AccessTools.FieldRefAccess<HeightmapBuilder.HMBuildData, int>("m_width");
        static readonly AccessTools.FieldRef<HeightmapBuilder.HMBuildData, Vector3> s_center =
            AccessTools.FieldRefAccess<HeightmapBuilder.HMBuildData, Vector3>("m_center");
        static readonly AccessTools.FieldRef<HeightmapBuilder.HMBuildData, List<float>> s_heights =
            AccessTools.FieldRefAccess<HeightmapBuilder.HMBuildData, List<float>>("m_baseHeights");
        static readonly AccessTools.FieldRef<HeightmapBuilder.HMBuildData, WorldGenerator> s_worldGen =
            AccessTools.FieldRefAccess<HeightmapBuilder.HMBuildData, WorldGenerator>("m_worldGen");

        static void Prefix(HeightmapBuilder.HMBuildData data)
        {
            WallTerrain.t_lodScale = data != null && s_distant(data) ? s_scale(data) : 0f;
        }

        /// <summary>
        /// Valheim glättet im fernen Gitter jeden Punkt, der mehr als 10 m von einem Nachbarn abweicht.
        /// An der Mauer macht das die Krone niedriger und den Fuß bis zu 10 m breiter: aus der Nähe ragt die
        /// ferne Mauer dann vor der echten heraus (zu dick, verdeckt die Treppe), aus der Ferne ist sie zu
        /// niedrig (Stufe). Darum werden die Punkte an der Mauer danach noch einmal genau berechnet.
        /// </summary>
        static void Postfix(HeightmapBuilder.HMBuildData data)
        {
            try
            {
                if (data == null || !Planetos.Enabled || !s_distant(data)) return;
                float scale = s_scale(data);
                int w = s_width(data);
                var hs = s_heights(data);
                var wg = s_worldGen(data);
                if (hs == null || wg == null || hs.Count < (w + 1) * (w + 1)) return;
                var c = s_center(data);
                float x0 = c.x - w * scale * 0.5f, z0 = c.z - w * scale * 0.5f;
                float margin = 2f * scale; // die Glättung wirkt auch auf die Nachbarpunkte
                WallTerrain.t_lodScale = scale;
                for (int iy = 0; iy <= w; iy++)
                {
                    float z = z0 + iy * scale;
                    for (int ix = 0; ix <= w; ix++)
                    {
                        float x = x0 + ix * scale;
                        if (!Planetos.IsOnWall(x, z, margin)) continue;
                        hs[iy * (w + 1) + ix] = wg.GetHeight(x, z);
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Mauer] Fernsicht: " + e.Message); }
            finally { WallTerrain.t_lodScale = 0f; }
        }
    }
}
