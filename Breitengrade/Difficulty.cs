using HarmonyLib;

namespace Breitengrade
{
    /// <summary>
    /// Planetos ist schwerer: Alle Gegner und Tiere (auch Bosse) haben mehr Lebenspunkte und machen mehr
    /// Schaden (Einstellungen GegnerLeben und GegnerSchaden, Standard je 3). Spieler bleiben normal.
    /// </summary>
    [HarmonyPatch(typeof(Character), nameof(Character.SetMaxHealth))]
    static class Patch_EnemyHealth
    {
        // Bei Gegnern ruft nur SetupMaxHealth das auf (Grundwert × Sterne), daher wirkt der Faktor genau einmal.
        static void Prefix(Character __instance, ref float health)
        {
            if (!Planetos.Enabled || __instance is Player) return;
            health *= UnityEngine.Mathf.Max(0.01f, Plugin.EnemyHealth.Value);
        }
    }

    [HarmonyPatch(typeof(Character), "RPC_Damage")]
    static class Patch_EnemyDamage
    {
        static void Prefix(HitData hit)
        {
            if (!Planetos.Enabled || hit == null) return;
            var attacker = hit.GetAttacker();
            if (attacker == null || attacker.IsPlayer()) return;
            hit.ApplyModifier(UnityEngine.Mathf.Max(0.01f, Plugin.EnemyDamage.Value));
        }
    }
}
