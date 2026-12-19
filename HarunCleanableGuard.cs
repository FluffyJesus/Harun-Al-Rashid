using HarmonyLib;
using UnityEngine;

namespace HarunShip
{
    [HarmonyPatch(typeof(CleanableObject), "ApplyNewDirtTexture")]
    internal static class HarunCleanableGuard
    {
        static readonly AccessTools.FieldRef<CleanableObject, Material> DirtMat =
            AccessTools.FieldRefAccess<CleanableObject, Material>("dirtMaterial");

        static void Prefix(CleanableObject __instance)
        {
            if (DirtMat(__instance) != null || !ShipLoader.Boat || !__instance.transform.IsChildOf(ShipLoader.Boat.transform)) return;
            var r = __instance.GetComponent<Renderer>();
            if (r) DirtMat(__instance) = r.materials[0];
        }
    }
}
