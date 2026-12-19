using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace HarunShip
{
    /// Half-muffling while any door or opening hatch of the player's space (hold or cabin) is open.
    [HarmonyPatch(typeof(InteriorEffectsTrigger), "FadeToInterior")]
    internal static class HarunInteriorSound
    {
        static bool Prefix(InteriorEffectsTrigger __instance)
        {
            if (!ShipLoader.Boat || !__instance.transform.IsChildOf(ShipLoader.Boat.transform)) return true;
            var col = __instance.GetComponent<Collider>();
            var player = GameObject.FindWithTag("Player");
            if (col && player && (col.ClosestPoint(player.transform.position) - player.transform.position).sqrMagnitude > 0.01f
                && !col.bounds.Intersects(player.GetComponent<Collider>() ? player.GetComponent<Collider>().bounds : new Bounds(player.transform.position, Vector3.zero)))
                return false;
            bool open = (__instance.doors ?? new GPButtonTrapdoor[0]).Any(d => d && d.gameObject.activeInHierarchy && d.IsOpen())
                     || (__instance.houseDoors ?? new GPButtonHouseDoor[0]).Any(d => d && d.gameObject.activeInHierarchy && d.IsOpen());
            __instance.semiIndoor = open;
            (open ? AudioMixers.instance.semiIndoorSnapshot : AudioMixers.instance.indoorSnapshot).TransitionTo(2f);
            return false;
        }
    }
}
