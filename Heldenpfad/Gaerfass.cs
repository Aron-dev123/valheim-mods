using HarmonyLib;

namespace Heldenpfad
{
    /// <summary>
    /// Gärfässer sind schneller fertig: Standard ein halber Spieltag statt 2400 Sekunden.
    /// Valheim vergleicht die Gärzeit laufend mit diesem Wert, daher gilt es auch für schon befüllte Fässer.
    /// </summary>
    [HarmonyPatch(typeof(Fermenter), "Awake")]
    static class Patch_FermenterDuration
    {
        static void Postfix(Fermenter __instance)
        {
            float days = Plugin.FermentDays.Value;
            if (days <= 0f) return;
            float dayLength = EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 0 ? EnvMan.instance.m_dayLengthSec : 1800f;
            __instance.m_fermentationDuration = days * dayLength;
        }
    }
}
