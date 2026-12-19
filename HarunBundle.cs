using System;
using System.IO;
using UnityEngine;

namespace HarunShip
{
    internal static class HarunBundle
    {
        private static AssetBundle bundle;
        private static bool tried;

        public static AssetBundle Get(Action<string> log)
        {
            if (tried) return bundle;
            tried = true;
            var path = Path.Combine(Plugin.Dir, "harun");
            if (!File.Exists(path)) { Plugin.Log.LogError("Harun al-Rashid: bundle not found (" + path + ")"); return null; }
            bundle = AssetBundle.LoadFromFile(path);
            if (!bundle) Plugin.Log.LogError("Harun al-Rashid: could not load bundle " + path);
            return bundle;
        }
    }
}
