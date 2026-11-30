using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Heldenpfad
{
    /// <summary>
    /// Boss-Kräfte (Forsaken Powers) des Helden halten dauerhaft: Einmal gewirkt, läuft die Kraft nie ab,
    /// auch nicht nach dem Tod oder dem Neuladen. Wird eine andere Kraft gewirkt, bleiben die früheren
    /// (Einstellung KraefteStapeln) oder die neue ersetzt sie.
    /// </summary>
    internal static class Powers
    {
        const string Key = "Heldenpfad.Kraefte";

        public static List<string> Get(Player p) =>
            p.m_customData.TryGetValue(Key, out var s) && !string.IsNullOrEmpty(s)
                ? s.Split(',').Where(x => x.Length > 0).ToList()
                : new List<string>();

        public static void Add(Player p, string name)
        {
            var list = Plugin.StackPowers.Value ? Get(p) : new List<string>();
            if (!list.Contains(name)) list.Add(name);
            p.m_customData[Key] = string.Join(",", list);
            Plugin.Log.LogInfo($"Dauerhafte Kräfte von {p.GetPlayerName()}: {string.Join(", ", list)}");
        }

        public static void Clear(Player p) => p.m_customData.Remove(Key);
    }

    [HarmonyPatch(typeof(Player), nameof(Player.ActivateGuardianPower))]
    static class Patch_ActivatePower
    {
        static readonly AccessTools.FieldRef<Player, StatusEffect> GuardianSE = AccessTools.FieldRefAccess<Player, StatusEffect>("m_guardianSE");
        static readonly AccessTools.FieldRef<Player, float> Cooldown = AccessTools.FieldRefAccess<Player, float>("m_guardianPowerCooldown");

        static void Prefix(Player __instance, out bool __state) =>
            __state = Cooldown(__instance) <= 0f && GuardianSE(__instance) != null;

        static void Postfix(Player __instance, bool __state)
        {
            if (!__state || !Plugin.PermanentPowers.Value || !Hero.Is(__instance)) return;
            var se = GuardianSE(__instance);
            if (se != null) Powers.Add(__instance, se.name);
        }
    }

    [HarmonyPatch(typeof(Player), "Update")]
    static class Patch_KeepPowers
    {
        static float s_next;

        static void Postfix(Player __instance)
        {
            if (__instance != Player.m_localPlayer || Time.time < s_next) return;
            s_next = Time.time + 1f;
            if (!Plugin.PermanentPowers.Value || !Hero.Is(__instance) || __instance.IsDead()) return;
            var seman = __instance.GetSEMan();
            foreach (var name in Powers.Get(__instance))
            {
                int hash = name.GetStableHashCode();
                var se = seman.GetStatusEffect(hash) ?? seman.AddStatusEffect(hash, true);
                se?.ResetTime();
            }
        }
    }
}
