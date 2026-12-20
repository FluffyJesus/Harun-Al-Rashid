using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace HarunShip
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "harun.ship";
        public const string Name = "HarunShip";
        public const string Version = "1.0.1";
        internal static ManualLogSource Log;
        internal static Plugin Instance;
        internal static string Dir => Path.GetDirectoryName(typeof(Plugin).Assembly.Location);

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<int> ShipIndex;
        internal static ConfigEntry<int> ShipPrice;
        internal static ConfigEntry<string> SpawnIsland;
        internal static ConfigEntry<Vector3> SpawnLocal;
        internal static ConfigEntry<float> SpawnHeading;
        internal static ConfigEntry<float> SpawnRootY;
        internal static ConfigEntry<string> MoorFront, MoorBack;

        private Harmony _harmony;

        private void Awake()
        {
            Log = Logger;
            Instance = this;
            Enabled = Config.Bind("Ship", "Enabled", true, "Enable the Harun al-Rashid xebec mod");
            ShipIndex = Config.Bind("Ship", "SceneIndex", 280, "Save slot of Harun al-Rashid; mooring ropes use +1..+4, anchor +5");
            ShipPrice = Config.Bind("Ship", "Price", 160, "Purchase price of Harun al-Rashid (gold lions)");
            SpawnIsland = Config.Bind("Ship", "SpawnIsland", "WORLD", "Island node under _shifting world, or WORLD for direct coordinates");
            // 31.08N, 4.85W (near Gold Rock City harbor): x = -4.85 * 9000 = -43650, z = (31.08 - 36) * 9000 = -44280
            SpawnLocal = Config.Bind("Ship", "SpawnLocal", new Vector3(-43650f, -0.425f, -44280f), "Ship spawn coordinates (default: 31.08N, 4.85W near Gold Rock City)");
            SpawnHeading = Config.Bind("Ship", "SpawnHeading", 0f, "Ship spawn heading in degrees");
            SpawnRootY = Config.Bind("Ship", "SpawnRootY", -1.6f, "Height of the boat root above sea level (when using an island node)");
            MoorFront = Config.Bind("Ship", "MoorFront", "", "Optional bow bollard path under _shifting world; empty = none");
            MoorBack = Config.Bind("Ship", "MoorBack", "", "Optional stern bollard path under _shifting world; empty = none");
            _harmony = Harmony.CreateAndPatchAll(typeof(Plugin).Assembly, Guid);
            Log.LogInfo(Name + " " + Version + " loaded");
        }

        private void Start()
        {
            // Runs after all plugins' Awake(), so DangerousWaters (if installed) is already loaded.
            if (Enabled.Value && _harmony != null)
                HarunGunPorts.TryInstall(_harmony);
        }
    }

    [HarmonyPatch(typeof(FloatingOriginManager), "Start")]
    internal static class WorldStartPatch
    {
        private static void Prefix(FloatingOriginManager __instance)
        {
            if (__instance.name != "_shifting world" || !Plugin.Enabled.Value) return;
            ShipLoader.Build(__instance.transform);
        }
    }

    /// Expands SaveLoadManager.currentObjects so save slots 280..285 fit cleanly alongside other ship mods.
    [HarmonyPatch(typeof(SaveLoadManager), "Awake")]
    internal static class SaveArrayPatch
    {
        private static void Postfix(SaveLoadManager __instance)
        {
            var f = AccessTools.Field(typeof(SaveLoadManager), "currentObjects");
            var arr = (SaveableObject[])f.GetValue(__instance);
            int need = System.Math.Max(300, Plugin.ShipIndex.Value + 10);
            if (arr != null && arr.Length >= need) return;
            var n = new SaveableObject[need];
            if (arr != null) System.Array.Copy(arr, n, arr.Length);
            f.SetValue(__instance, n);
        }
    }
}
