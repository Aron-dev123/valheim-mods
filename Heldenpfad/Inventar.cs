using System;
using HarmonyLib;
using UnityEngine;

namespace Heldenpfad
{
    // Inventar des Helden: keine Abnutzung, unbegrenztes Tragen (Plätze und Stapel wie normal).

    [HarmonyPatch(typeof(Player), nameof(Player.GetMaxCarryWeight))]
    static class Patch_CarryWeight
    {
        static void Postfix(Player __instance, ref float __result)
        {
            if (Plugin.NoWeight.Value && Hero.Is(__instance)) __result = 99999f;
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.IsEncumbered))]
    static class Patch_Encumbered
    {
        static void Postfix(Player __instance, ref bool __result)
        {
            if (__result && Plugin.NoWeight.Value && Hero.Is(__instance)) __result = false;
        }
    }

    [HarmonyPatch(typeof(Player), "Update")]
    static class Patch_Durability
    {
        /// <summary>Jede Ausrüstung im Inventar bleibt auf voller Haltbarkeit.</summary>
        static void Postfix(Player __instance)
        {
            if (__instance != Player.m_localPlayer || !Plugin.NoDurability.Value || !Hero.Is(__instance)) return;
            foreach (var item in __instance.GetInventory().GetAllItems())
            {
                if (!item.m_shared.m_useDurability) continue;
                float max = item.GetMaxDurability();
                if (item.m_durability < max) item.m_durability = max;
            }
        }
    }
}
