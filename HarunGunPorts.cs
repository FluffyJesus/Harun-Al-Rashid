using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace HarunShip
{
    /// Gunport seating, recoil clamping, aiming limits, slew-back, and procedural breeching ropes
    /// for Dangerous Waters (DW 0.1.4+) deck guns aboard Harun al-Rashid.
    /// Uses Harmony + reflection only (soft integration: zero hard reference to DangerousWaters.dll).
    internal static class HarunGunPorts
    {
        struct GunStationRow
        {
            public string Port;
            public Vector3 PosPlat;
            public Vector3 PosDeck;
            public Vector3 Dir;
            public Vector3 RingA;
            public Vector3 RingF;

            public GunStationRow(
                string port,
                float ppx, float ppy, float ppz,
                float pdx, float pdy, float pdz,
                float dx, float dy, float dz,
                float rax, float ray, float raz,
                float rfx, float rfy, float rfz)
            {
                Port = port;
                PosPlat = new Vector3(ppx, ppy, ppz);
                PosDeck = new Vector3(pdx, pdy, pdz);
                Dir = new Vector3(dx, dy, dz).normalized;
                RingA = new Vector3(rax, ray, raz);
                RingF = new Vector3(rfx, rfy, rfz);
            }
        }

        public struct GunStation
        {
            public string Port;
            public Vector3 PosLocal;
            public Vector3 DirLocal;
            public Vector3 RingALocal;
            public Vector3 RingFLocal;
        }

        // Measured in harun_frame (+X starboard, +Y up, +Z bow, metres) from HarunElRascid_baked.blend
        static readonly GunStationRow[] Rows =
        {
            new GunStationRow("P1", -3.235f, 2.905f, -4.346f, -3.197f, 2.679f, -4.346f, -0.9972f, 0f, -0.0752f, -3.258f, 3.500f, -4.864f, -3.323f, 3.477f, -3.823f),
            new GunStationRow("P2", -3.422f, 2.881f, -1.331f, -3.382f, 2.654f, -1.331f, -0.9992f, 0f, -0.0405f, -3.457f, 3.473f, -1.849f, -3.503f, 3.460f, -0.809f),
            new GunStationRow("P3", -3.481f, 2.884f,  1.685f, -3.438f, 2.658f,  1.685f, -0.9998f, 0f,  0.0213f, -3.562f, 3.463f,  1.164f, -3.544f, 3.478f,  2.204f),
            new GunStationRow("P4", -3.382f, 2.938f,  4.700f, -3.335f, 2.712f,  4.700f, -0.9981f, 0f,  0.0614f, -3.484f, 3.504f,  4.178f, -3.431f, 3.544f,  5.218f),
            new GunStationRow("P5", -3.160f, 3.048f,  7.715f, -3.106f, 2.822f,  7.715f, -0.9933f, 0f,  0.1152f, -3.287f, 3.600f,  7.192f, -3.188f, 3.675f,  8.230f),
            new GunStationRow("S1",  3.235f, 2.905f, -4.346f,  3.197f, 2.679f, -4.346f,  0.9972f, 0f, -0.0752f,  3.257f, 3.500f, -4.864f,  3.323f, 3.478f, -3.823f),
            new GunStationRow("S2",  3.422f, 2.881f, -1.331f,  3.382f, 2.654f, -1.331f,  0.9992f, 0f, -0.0405f,  3.457f, 3.473f, -1.849f,  3.503f, 3.460f, -0.809f),
            new GunStationRow("S3",  3.481f, 2.884f,  1.685f,  3.438f, 2.658f,  1.685f,  0.9998f, 0f,  0.0213f,  3.562f, 3.463f,  1.164f,  3.545f, 3.478f,  2.204f),
            new GunStationRow("S4",  3.382f, 2.938f,  4.700f,  3.335f, 2.712f,  4.700f,  0.9981f, 0f,  0.0614f,  3.483f, 3.504f,  4.178f,  3.431f, 3.544f,  5.218f),
            new GunStationRow("S5",  3.160f, 3.048f,  7.715f,  3.106f, 2.822f,  7.715f,  0.9933f, 0f,  0.1152f,  3.290f, 3.600f,  7.192f,  3.193f, 3.674f,  8.230f),
        };

        const float SnapRadius = 1.2f;
        const float MaxVertDist = 0.9f;
        const float InboardMargin = 0.10f; // slight inboard setback from inner bulwark face
        const float MaxTraverseDeg = 14f;
        const float MaxElevationDeg = 14f;
        const float MaxDepressionDeg = 7f;
        const float Recoil4Pdr = 0.65f;
        const float Recoil12Pdr = 0.76f;

        // DangerousWaters GunType enum values
        const int GunTypeFalcon = 0;  // 4-pdr
        const int GunTypeChaser = 1;  // 12-pdr

        static bool _installed;
        static bool _allowHarunPose;
        static Type _deckGun;
        static MethodInfo _remember;
        static MethodInfo _snapProxy;
        static MethodInfo _backOff;
        static MethodInfo _startPoseMove;
        static FieldInfo _typeField;
        static FieldInfo _atUnreadyField;
        static FieldInfo _layElevField;
        static FieldInfo _layTravField;
        static FieldInfo _elevateField;
        static PropertyInfo _isAimingProp;

        // Optional soft integration with Swan-class Sloop-of-War 6-pounder (Swan.Guns.SwanGunItem)
        static Type _swanGunType;
        static Type _swanCarronadeType;
        static Type _swanStationType;
        static FieldInfo _swanAtStationField;
        static FieldInfo _swanBoatField;
        static FieldInfo _swanStField;
        static FieldInfo _swanStPort, _swanStPos, _swanStDir, _swanStHaul, _swanStElev, _swanStDep;
        static MethodInfo _swanHoldMethod;

        static Transform _cachedBoat;
        static Transform _cachedModelRoot;
        static GameObject _cachedPortsMarker;
        static GameObject _cachedPlatformsObj;

        public static bool TryInstall(Harmony h)
        {
            if (_installed) return true;
            try
            {
                _deckGun = AccessTools.TypeByName("DangerousWaters.DWDeckGun");
                var gunType = AccessTools.TypeByName("DangerousWaters.GunType");
                if (_deckGun == null || gunType == null) return false; // DW not installed

                var adopt = AccessTools.Method(_deckGun, "Adopt", new[] { gunType, typeof(Transform) });
                if (adopt == null)
                {
                    Plugin.Log.LogWarning("HarunGunPorts: DWDeckGun.Adopt not found, skipping");
                    return false;
                }

                _remember = AccessTools.Method(_deckGun, "RememberRestHeading");
                _snapProxy = AccessTools.Method(_deckGun, "SnapProxy");
                _backOff = AccessTools.Method(_deckGun, "BackOffFor");
                _startPoseMove = AccessTools.Method(_deckGun, "StartPoseMove", new[] { typeof(bool), typeof(float), typeof(string) });
                _typeField = AccessTools.Field(_deckGun, "type");
                _atUnreadyField = AccessTools.Field(_deckGun, "_atUnready");
                _layElevField = AccessTools.Field(_deckGun, "_layElevDeg");
                _layTravField = AccessTools.Field(_deckGun, "_layTravDeg");
                _elevateField = AccessTools.Field(_deckGun, "_elevate");
                _isAimingProp = AccessTools.Property(_deckGun, "IsAiming");

                h.Patch(adopt, postfix: new HarmonyMethod(typeof(HarunGunPorts), nameof(AfterAdopt)));

                if (_backOff != null)
                    h.Patch(_backOff, postfix: new HarmonyMethod(typeof(HarunGunPorts), nameof(AfterBackOffFor)));
                else
                    Plugin.Log.LogWarning("HarunGunPorts: DWDeckGun.BackOffFor not found");

                var maxTrav = AccessTools.PropertyGetter(_deckGun, "MaxTraverse");
                if (maxTrav != null)
                    h.Patch(maxTrav, postfix: new HarmonyMethod(typeof(HarunGunPorts), nameof(AfterMaxTraverse)));

                var maxElev = AccessTools.PropertyGetter(_deckGun, "MaxElevation");
                if (maxElev != null)
                    h.Patch(maxElev, postfix: new HarmonyMethod(typeof(HarunGunPorts), nameof(AfterMaxElevation)));

                var layToLook = AccessTools.Method(_deckGun, "LayToLook", new[] { typeof(Camera) });
                if (layToLook != null)
                    h.Patch(layToLook, postfix: new HarmonyMethod(typeof(HarunGunPorts), nameof(AfterLayToLook)));

                if (_startPoseMove != null)
                {
                    h.Patch(_startPoseMove,
                        prefix: new HarmonyMethod(typeof(HarunGunPorts), nameof(BeforeStartPoseMove)),
                        postfix: new HarmonyMethod(typeof(HarunGunPorts), nameof(AfterStartPoseMove)));
                }

                var stowedGet = AccessTools.PropertyGetter(_deckGun, "Stowed");
                if (stowedGet != null)
                    h.Patch(stowedGet, postfix: new HarmonyMethod(typeof(HarunGunPorts), nameof(AfterStowedGet)));

                var stowPrefix = new HarmonyMethod(typeof(HarunGunPorts), nameof(BeforeStowCarriage)) { priority = Priority.First };
                var stowCarriage = AccessTools.Method(_deckGun, "StowCarriage");
                if (stowCarriage != null)
                    h.Patch(stowCarriage, prefix: stowPrefix);

                var swingOnPin = AccessTools.Method(_deckGun, "SwingOnPin", new[] { typeof(Vector3) });
                if (swingOnPin != null)
                    h.Patch(swingOnPin, prefix: stowPrefix);

                _installed = true;
                Plugin.Log.LogInfo("HarunGunPorts: Dangerous Waters integration active (4-pdr recoil 0.65m, 12-pdr recoil 0.76m)");
                TryInstallSwan(h);
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("HarunGunPorts: install failed: " + e.Message);
                return false;
            }
        }

        static void TryInstallSwan(Harmony h)
        {
            try
            {
                _swanGunType = AccessTools.TypeByName("Swan.Guns.SwanGunItem");
                _swanStationType = AccessTools.TypeByName("Swan.Guns.GunStation");
                if (_swanGunType == null || _swanStationType == null) return; // Swan mod not installed

                _swanCarronadeType = AccessTools.TypeByName("Swan.Guns.SwanCarronadeItem");
                var bindMethod = AccessTools.Method(_swanGunType, "Bind", new[] { typeof(bool) });
                if (bindMethod == null)
                {
                    Plugin.Log.LogWarning("HarunGunPorts: SwanGunItem.Bind not found, skipping Swan 6-pdr integration");
                    return;
                }

                _swanAtStationField = AccessTools.Field(_swanGunType, "_atStation");
                _swanBoatField = AccessTools.Field(_swanGunType, "_boat");
                _swanStField = AccessTools.Field(_swanGunType, "_st");
                _swanHoldMethod = AccessTools.Method(_swanGunType, "Hold");

                _swanStPort = AccessTools.Field(_swanStationType, "Port");
                _swanStPos = AccessTools.Field(_swanStationType, "PosLocal");
                _swanStDir = AccessTools.Field(_swanStationType, "DirLocal");
                _swanStHaul = AccessTools.Field(_swanStationType, "HaulMin");
                _swanStElev = AccessTools.Field(_swanStationType, "ElevClampDeg");
                _swanStDep = AccessTools.Field(_swanStationType, "DepressMaxDeg");

                h.Patch(bindMethod, prefix: new HarmonyMethod(typeof(HarunGunPorts), nameof(BeforeSwanBind)));

                // Prevent SwanBreeching from spawning duplicate ropes/ring-bolts on Harun
                var swanBreeching = AccessTools.TypeByName("Swan.Guns.SwanBreeching");
                if (swanBreeching != null)
                {
                    foreach (var m in swanBreeching.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                    {
                        if (m.Name == "Attach" && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(Transform))
                        {
                            h.Patch(m, prefix: new HarmonyMethod(typeof(HarunGunPorts), nameof(BeforeSwanBreechingAttach)));
                            break;
                        }
                    }
                }

                // Prevent SwanGunStow from swinging 6-pdr sideways on Harun (our BeforeStowCarriage rolls it straight back)
                var swanStow = AccessTools.TypeByName("Swan.Guns.SwanGunStow");
                if (swanStow != null)
                {
                    var toggle = AccessTools.Method(swanStow, "Toggle");
                    if (toggle != null)
                        h.Patch(toggle, prefix: new HarmonyMethod(typeof(HarunGunPorts), nameof(BeforeSwanGunStowToggle)));
                }

                Plugin.Log.LogInfo("HarunGunPorts: Swan 6-pounder integration active (platforms only, recoil 0.65m)");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("HarunGunPorts: Swan integration failed: " + e.Message);
            }
        }

        static bool BeforeSwanBind(object __instance, bool snap)
        {
            try
            {
                var si = __instance as ShipItem;
                if (si == null) return true;
                var b = si.currentActualBoat;
                if (b == null || !IsMyShip(b)) return true; // Not Harun: let Swan handle normally

                // Reset Swan station state first
                if (_swanAtStationField != null) _swanAtStationField.SetValue(__instance, false);
                if (_swanBoatField != null) _swanBoatField.SetValue(__instance, b);

                // Skip Swan's 12-pdr carronade (manual placement only)
                if (_swanCarronadeType != null && _swanCarronadeType.IsInstanceOfType(__instance))
                    return false;

                // Swan's 6-pdr snaps only on Harun's gun platforms
                if (!si.sold || !AreGunportsActive() || !AreGunPlatformsActive())
                    return false;

                RefreshCache();
                float radius = snap ? SnapRadius : 1.0f;
                if (!Nearest(b, _cachedModelRoot, si.transform.position, radius, true, out var st))
                    return false;

                var dirFlat = new Vector3(st.DirLocal.x, 0f, st.DirLocal.z).normalized;
                var posWithMargin = st.PosLocal - dirFlat * InboardMargin;

                object swanSt = Activator.CreateInstance(_swanStationType);
                _swanStPort?.SetValue(swanSt, st.Port);
                _swanStPos?.SetValue(swanSt, posWithMargin);
                _swanStDir?.SetValue(swanSt, st.DirLocal);
                _swanStHaul?.SetValue(swanSt, Recoil4Pdr);
                _swanStElev?.SetValue(swanSt, MaxElevationDeg);
                _swanStDep?.SetValue(swanSt, MaxDepressionDeg);

                _swanStField?.SetValue(__instance, swanSt);
                _swanAtStationField?.SetValue(__instance, true);
                try { _swanHoldMethod?.Invoke(__instance, null); } catch { }

                si.transform.position = b.TransformPoint(posWithMargin);
                si.transform.rotation = Quaternion.LookRotation(b.TransformDirection(st.DirLocal), b.up);
                try { si.itemRigidbodyC?.ForceRigidbodyToWalkCol(); } catch { }

                return false; // Bound to Harun; SwanGunItem will now call SwanDWBridge.TryAdopt -> HarunGunPorts.AfterAdopt
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("HarunGunPorts.BeforeSwanBind: " + e.Message);
                return true;
            }
        }

        static bool BeforeSwanBreechingAttach(Transform boat)
        {
            // Suppress Swan's own breeching rope on Harun (HarunBreechingRope handles it)
            return !IsMyShip(boat);
        }

        static bool BeforeSwanGunStowToggle(object __instance)
        {
            var c = __instance as Component;
            if (c == null) return true;
            var ap = c.GetComponent<AtPort>();
            return ap == null || !ap.AtStation; // Block Swan's 90-deg stow swing on Harun
        }

        static void RefreshCache()
        {
            var boat = ShipLoader.Boat ? ShipLoader.Boat.transform : null;
            if (boat == _cachedBoat && _cachedModelRoot != null) return;
            _cachedBoat = boat;
            _cachedModelRoot = null;
            _cachedPortsMarker = null;
            _cachedPlatformsObj = null;
            if (boat == null) return;

            foreach (var t in boat.GetComponentsInChildren<Transform>(true))
            {
                if (_cachedModelRoot == null && t.name == "harun_frame") _cachedModelRoot = t;
                if (_cachedPortsMarker == null && t.name == "Xebec_Gunports_Trim") _cachedPortsMarker = t.gameObject;
                if (_cachedPlatformsObj == null && t.name == "Xebec_Gun_Platforms") _cachedPlatformsObj = t.gameObject;
            }
        }

        static bool IsMyShip(Transform b)
        {
            if (b == null || ShipLoader.Boat == null) return false;
            var root = ShipLoader.Boat.transform;
            return b == root || b.IsChildOf(root);
        }

        static bool AreGunportsActive()
        {
            RefreshCache();
            return _cachedPortsMarker != null && _cachedPortsMarker.activeInHierarchy;
        }

        static bool AreGunPlatformsActive()
        {
            RefreshCache();
            return _cachedPlatformsObj != null && _cachedPlatformsObj.activeInHierarchy;
        }

        static bool Nearest(Transform b, Transform modelRoot, Vector3 world, float radius, bool usePlatforms, out GunStation st)
        {
            st = default(GunStation);
            if (modelRoot == null) return false;
            bool got = false;
            float best = radius;
            var up = b.up;

            foreach (var r in Rows)
            {
                var srcPos = usePlatforms ? r.PosPlat : r.PosDeck;
                var w = modelRoot.TransformPoint(srcPos);
                var d = w - world;
                float plan = Vector3.ProjectOnPlane(d, up).magnitude;
                if (plan > best || Mathf.Abs(Vector3.Dot(d, up)) > MaxVertDist) continue;
                best = plan;
                got = true;
                st = new GunStation
                {
                    Port = r.Port,
                    PosLocal = b.InverseTransformPoint(w),
                    DirLocal = b.InverseTransformDirection(modelRoot.TransformDirection(r.Dir)).normalized,
                    RingALocal = b.InverseTransformPoint(modelRoot.TransformPoint(r.RingA)),
                    RingFLocal = b.InverseTransformPoint(modelRoot.TransformPoint(r.RingF)),
                };
            }
            return got;
        }

        static int GetGunType(object deckGun, object[] args = null)
        {
            try
            {
                if (args != null && args.Length > 0 && args[0] != null)
                    return Convert.ToInt32(args[0]);
                if (_typeField != null && deckGun != null)
                    return Convert.ToInt32(_typeField.GetValue(deckGun));
            }
            catch { }
            return -1;
        }

        static float RecoilForType(int gunType)
        {
            if (gunType == GunTypeFalcon) return Recoil4Pdr;
            if (gunType == GunTypeChaser) return Recoil12Pdr;
            return Recoil4Pdr;
        }

        static void AfterAdopt(object __instance, object[] __args)
        {
            try
            {
                var c = __instance as Component;
                if (c == null) return;
                var si = c.GetComponent<ShipItem>();
                var b = si != null ? si.currentActualBoat : null;
                if (b == null || !IsMyShip(b)) return;
                if (!AreGunportsActive()) return;

                int gt = GetGunType(__instance, __args);
                bool platformsOn = AreGunPlatformsActive();

                // Only 4-pdr (Falcon) and 12-pdr (Chaser) fit Harun's ports;
                // when gun platforms are installed, 12-pdrs do not snap to ports.
                if (gt != GunTypeFalcon && gt != GunTypeChaser) return;
                if (platformsOn && gt == GunTypeChaser) return;

                RefreshCache();
                if (!Nearest(b, _cachedModelRoot, c.transform.position, SnapRadius, platformsOn, out var st))
                    return;

                var t = c.transform;
                var up = b.up;
                var dir = Vector3.ProjectOnPlane(b.TransformDirection(st.DirLocal), up).normalized;
                t.rotation = Quaternion.LookRotation(dir, up);

                // Check muzzle direction: DW's Falcon can have its muzzle along -Z
                Transform mz = null, pv = null;
                foreach (var x in c.GetComponentsInChildren<Transform>(true))
                {
                    if (mz == null && x.name == "Muzzle") mz = x;
                    if (pv == null && (x.name == "DW_ELEVATE" || x.name == "DW_Pivot")) pv = x;
                }
                bool flip = false;
                if (mz != null && t.InverseTransformPoint(mz.position).z < (pv != null ? t.InverseTransformPoint(pv.position).z : 0f))
                {
                    t.rotation = Quaternion.LookRotation(-dir, up);
                    flip = true;
                }
                float s = flip ? -1f : 1f;

                // Measure carriage front and bottom from meshes outside elevating parts
                float front = float.NegativeInfinity, bottom = float.PositiveInfinity;
                foreach (var mf in c.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || (pv != null && mf.transform.IsChildOf(pv))) continue;
                    var bb = mf.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = bb.center + Vector3.Scale(bb.extents, new Vector3(
                            (i & 1) == 0 ? -1 : 1,
                            (i & 2) == 0 ? -1 : 1,
                            (i & 4) == 0 ? -1 : 1));
                        var q = t.InverseTransformPoint(mf.transform.TransformPoint(corner));
                        front = Mathf.Max(front, s * q.z);
                        bottom = Mathf.Min(bottom, q.y);
                    }
                }
                if (float.IsInfinity(front)) { front = 0f; bottom = 0f; }

                t.position = b.TransformPoint(st.PosLocal)
                    - dir * InboardMargin
                    - t.TransformVector(new Vector3(0f, bottom, s * front));

                // Tell DW its new rest heading and snap its physics stand-in
                try { _remember?.Invoke(__instance, null); } catch { }
                try
                {
                    if (_snapProxy != null) _snapProxy.Invoke(__instance, null);
                    else si.itemRigidbodyC?.ForceRigidbodyToWalkCol();
                }
                catch { }

                var ap = c.GetComponent<AtPort>() ?? c.gameObject.AddComponent<AtPort>();
                ap.boat = b;
                ap.st = st;
                ap.flip = flip;
                ap.gunType = gt;
                ap.recoilDist = RecoilForType(gt);
                ap.deckGun = __instance;

                if (c.GetComponent<HoldAtPort>() == null)
                    c.gameObject.AddComponent<HoldAtPort>();

                var rope = c.GetComponent<HarunBreechingRope>() ?? c.gameObject.AddComponent<HarunBreechingRope>();
                rope.Bind(ap, mz, pv);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("HarunGunPorts.AfterAdopt: " + e.Message);
            }
        }

        static void AfterBackOffFor(object __instance, ref float __result)
        {
            var c = __instance as Component;
            if (c == null) return;
            var ap = c.GetComponent<AtPort>();
            if (ap == null || !ap.AtStation) return;
            __result = ap.recoilDist;
        }

        static void AfterMaxTraverse(object __instance, ref float __result)
        {
            var c = __instance as Component;
            if (c == null) return;
            var ap = c.GetComponent<AtPort>();
            if (ap != null && ap.AtStation)
                __result = Mathf.Min(__result, MaxTraverseDeg);
        }

        static void AfterMaxElevation(object __instance, ref float __result)
        {
            var c = __instance as Component;
            if (c == null) return;
            var ap = c.GetComponent<AtPort>();
            if (ap != null && ap.AtStation)
                __result = Mathf.Min(__result, MaxElevationDeg);
        }

        static void AfterLayToLook(object __instance)
        {
            var c = __instance as Component;
            if (c == null || _layElevField == null) return;
            var ap = c.GetComponent<AtPort>();
            if (ap == null || !ap.AtStation) return;

            try
            {
                float elev = (float)_layElevField.GetValue(__instance);
                if (elev < -MaxDepressionDeg)
                {
                    _layElevField.SetValue(__instance, -MaxDepressionDeg);
                    var pv = _elevateField != null ? _elevateField.GetValue(__instance) as Transform : null;
                    if (pv != null)
                        pv.localRotation = Quaternion.Euler(MaxDepressionDeg, 0f, 0f);
                }
            }
            catch { }
        }

        static bool BeforeStowCarriage(object __instance)
        {
            var c = __instance as Component;
            if (c == null) return true;
            var ap = c.GetComponent<AtPort>();
            if (ap == null || !ap.AtStation) return true; // Not at a Harun port: let DW / Swan handle normally

            if (_startPoseMove == null) return true;
            try
            {
                ap.stowed = !ap.stowed;
                _allowHarunPose = true;
                try
                {
                    _startPoseMove.Invoke(__instance, new object[] { ap.stowed, 0.9f, ap.stowed ? "Harun: stow" : "Harun: run out" });
                }
                finally { _allowHarunPose = false; }
                return false; // Roll straight back / run straight out without swinging 90 deg
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("HarunGunPorts.BeforeStowCarriage: " + e.Message);
                return true;
            }
        }

        static bool BeforeStartPoseMove(object __instance)
        {
            if (_allowHarunPose) return true;
            var c = __instance as Component;
            if (c == null) return true;
            var ap = c.GetComponent<AtPort>();
            return ap == null || !ap.AtStation || !ap.stowed; // Keep stowed gun pulled back until player presses Alt+S again
        }

        static void AfterStowedGet(object __instance, ref bool __result)
        {
            var c = __instance as Component;
            if (c == null) return;
            var ap = c.GetComponent<AtPort>();
            if (ap != null && ap.AtStation && ap.stowed)
                __result = true;
        }

        static void AfterStartPoseMove(object __instance, bool toUnready, float seconds, string why)
        {
            if (!toUnready || string.IsNullOrEmpty(why)) return;
            if (why.IndexOf("recoil", StringComparison.OrdinalIgnoreCase) < 0) return;

            var c = __instance as Component;
            if (c == null) return;
            var ap = c.GetComponent<AtPort>();
            if (ap == null || !ap.AtStation) return;

            ap.BeginSlewBack(seconds + 0.05f);
        }

        static bool IsGunAiming(object deckGun)
        {
            if (_isAimingProp == null || deckGun == null) return false;
            try { return (bool)_isAimingProp.GetValue(deckGun, null); }
            catch { return false; }
        }

        static void SetLayTravDeg(object deckGun, float deg)
        {
            if (_layTravField == null || deckGun == null) return;
            try { _layTravField.SetValue(deckGun, deg); }
            catch { }
        }

        // =========================================================================
        // Components attached to a seated DW gun
        // =========================================================================

        public class AtPort : MonoBehaviour
        {
            public Transform boat;
            public GunStation st;
            public bool flip;
            public int gunType;
            public float recoilDist = Recoil4Pdr;
            public bool stowed;
            public object deckGun;

            float _nextCheck;
            Coroutine _slewRoutine;

            public bool AtStation =>
                boat != null &&
                Vector3.ProjectOnPlane(transform.position - boat.TransformPoint(st.PosLocal), boat.up).magnitude < 1.5f;

            void Update()
            {
                if (Time.time < _nextCheck) return;
                _nextCheck = Time.time + 1f;
                if (!AtStation)
                {
                    var hold = GetComponent<HoldAtPort>();
                    if (hold != null) Destroy(hold);
                    var rope = GetComponent<HarunBreechingRope>();
                    if (rope != null) Destroy(rope);
                    Destroy(this);
                }
            }

            public void BeginSlewBack(float delay)
            {
                if (_slewRoutine != null) StopCoroutine(_slewRoutine);
                _slewRoutine = StartCoroutine(SlewBackRoutine(delay));
            }

            IEnumerator SlewBackRoutine(float delay)
            {
                yield return new WaitForSeconds(delay);
                if (!AtStation || IsGunAiming(deckGun)) { _slewRoutine = null; yield break; }

                var up = boat.up;
                var targetDir = Vector3.ProjectOnPlane(boat.TransformDirection(st.DirLocal), up).normalized;
                if (flip) targetDir = -targetDir;
                var startDir = Vector3.ProjectOnPlane(transform.forward, up).normalized;
                float startAngle = Vector3.SignedAngle(targetDir, startDir, up);
                if (Mathf.Abs(startAngle) < 0.25f) { _slewRoutine = null; yield break; }

                const float duration = 1.5f;
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    if (!AtStation || IsGunAiming(deckGun)) { _slewRoutine = null; yield break; }
                    elapsed += Time.deltaTime;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                    float ang = Mathf.Lerp(startAngle, 0f, k);

                    var curUp = boat.up;
                    var curTarget = Vector3.ProjectOnPlane(boat.TransformDirection(st.DirLocal), curUp).normalized;
                    if (flip) curTarget = -curTarget;
                    var curDir = Quaternion.AngleAxis(ang, curUp) * curTarget;
                    transform.rotation = Quaternion.LookRotation(curDir, curUp);
                    SetLayTravDeg(deckGun, ang);
                    yield return null;
                }

                if (AtStation && !IsGunAiming(deckGun))
                {
                    var curUp = boat.up;
                    var curTarget = Vector3.ProjectOnPlane(boat.TransformDirection(st.DirLocal), curUp).normalized;
                    if (flip) curTarget = -curTarget;
                    transform.rotation = Quaternion.LookRotation(curTarget, curUp);
                    SetLayTravDeg(deckGun, 0f);
                }
                _slewRoutine = null;
            }
        }

        public class HoldAtPort : MonoBehaviour
        {
            ShipItem _si;
            AtPort _ap;

            void Start()
            {
                _si = GetComponent<ShipItem>();
                _ap = GetComponent<AtPort>();
            }

            void LateUpdate()
            {
                if (_si == null || _ap == null) { Destroy(this); return; }
                var ir = _si.itemRigidbodyC;
                if (ir == null) return;

                bool hold = _ap.AtStation && !_si.held && _si.currentActualBoat != null && _si.currentWalkCol != null;
                if (ir.debugForceKinematic != hold) ir.debugForceKinematic = hold;
                if (!hold) return;

                ir.ForceRigidbodyToWalkCol();
                var rb = ir.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.position = ir.transform.position;
                    rb.rotation = ir.transform.rotation;
                }
            }

            void OnDestroy()
            {
                if (_si != null && _si.itemRigidbodyC != null)
                    _si.itemRigidbodyC.debugForceKinematic = false;
            }
        }

        /// Procedural visual breeching rope connecting Harun's two hanging iron ring bolts,
        /// routed cleanly through the carriage's side & rear iron rings and wrapped around the cascabel neck,
        /// with 3D rope knots/collars on both bulwark rings and the cascabel.
        /// Taut at full recoil (0.65m for 4-pdr, 0.76m for 12-pdr), hangs slack when run out.
        public class HarunBreechingRope : MonoBehaviour
        {
            const float RopeRadius = 0.015f;
            const int Sides = 6;
            const int CatenarySegs = 12;
            const int CheekSegs = 4;
            const int RearToCascabelSegs = 6;
            const int CascabelWrapSegs = 10;
            const int KnotCollarSegs = 10;
            const float MoveThresholdSq = 0.003f * 0.003f; // 3 mm

            AtPort _ap;
            Transform _muzzle;
            Transform _pivot;

            // Carriage geometry measured once in gun-local space (relative to transform)
            float _carrFront;
            float _carrBack;
            float _carrBottom;
            float _carrTop;
            float _carrHalfW;
            MeshFilter _barrelMf;
            Vector3 _cascabelLocalInBarrel; // exact cascabel neck in _barrelMf.transform local space
            Vector3 _barrelBackLocal;       // backward bore axis in _barrelMf.transform local space
            float _cascabelRadius;

            GameObject _ropeGo;
            Mesh _mesh;
            System.Collections.Generic.List<Vector3> _vBuf = new System.Collections.Generic.List<Vector3>(512);
            System.Collections.Generic.List<Vector2> _uvBuf = new System.Collections.Generic.List<Vector2>(512);
            System.Collections.Generic.List<int> _tBuf = new System.Collections.Generic.List<int>(2048);

            float _catLenA;
            float _catLenF;
            Vector3 _lastAnchorLocal = new Vector3(float.NaN, 0f, 0f);
            bool _ready;

            static Material _sharedRopeMat;

            public void Bind(AtPort ap, Transform muzzle, Transform pivot)
            {
                _ap = ap;
                _muzzle = muzzle;
                _pivot = pivot;
                _lastAnchorLocal = new Vector3(float.NaN, 0f, 0f);
                MeasureGunGeometry();
                EnsureSetup();
                CalibrateLengths();
                RebuildIfNeeded(true);
            }

            void MeasureGunGeometry()
            {
                float s = _ap.flip ? -1f : 1f;
                float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
                float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
                float minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity;

                foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || (_pivot != null && mf.transform.IsChildOf(_pivot))) continue;
                    var bb = mf.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = bb.center + Vector3.Scale(bb.extents, new Vector3(
                            (i & 1) == 0 ? -1 : 1,
                            (i & 2) == 0 ? -1 : 1,
                            (i & 4) == 0 ? -1 : 1));
                        var q = transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                        minX = Mathf.Min(minX, q.x); maxX = Mathf.Max(maxX, q.x);
                        minY = Mathf.Min(minY, q.y); maxY = Mathf.Max(maxY, q.y);
                        float fz = s * q.z;
                        minZ = Mathf.Min(minZ, fz); maxZ = Mathf.Max(maxZ, fz);
                    }
                }

                if (float.IsInfinity(minX))
                {
                    _carrHalfW = 0.36f; _carrBottom = 0f; _carrTop = 0.62f; _carrBack = -1.0f; _carrFront = 0.12f;
                }
                else
                {
                    _carrHalfW = 0.5f * (maxX - minX);
                    _carrBottom = minY;
                    _carrTop = maxY;
                    _carrBack = minZ;
                    _carrFront = maxZ;
                }

                // Measure exact cascabel neck directly from the barrel mesh's true geometric centerline
                // (avoids downward offset from trunnion pivot being below bore axis)
                _barrelMf = null;
                _cascabelLocalInBarrel = Vector3.zero;
                _barrelBackLocal = Vector3.back;
                _cascabelRadius = 0.022f;
                if (_pivot != null && _muzzle != null)
                {
                    Vector3 approxBackW = (_pivot.position - _muzzle.position);
                    if (approxBackW.sqrMagnitude > 0.0025f)
                    {
                        approxBackW.Normalize();
                        // Pick the largest mesh under _pivot (the gun barrel)
                        float bestVol = -1f;
                        foreach (var mf in _pivot.GetComponentsInChildren<MeshFilter>(true))
                        {
                            if (mf.sharedMesh == null) continue;
                            var sz = mf.sharedMesh.bounds.size;
                            float vol = sz.x * sz.y * sz.z;
                            if (vol > bestVol) { bestVol = vol; _barrelMf = mf; }
                        }

                        if (_barrelMf != null)
                        {
                            var bb = _barrelMf.sharedMesh.bounds;
                            // Snap barrel backward axis to the mesh's exact local principal axis (zero tilt!)
                            Vector3 rawBackL = _barrelMf.transform.InverseTransformDirection(approxBackW);
                            float ax = Mathf.Abs(rawBackL.x), ay = Mathf.Abs(rawBackL.y), az = Mathf.Abs(rawBackL.z);
                            float halfLenL, crossRadL;
                            if (ax >= ay && ax >= az)
                            {
                                _barrelBackLocal = new Vector3(Mathf.Sign(rawBackL.x), 0f, 0f);
                                halfLenL = bb.extents.x;
                                crossRadL = 0.5f * (bb.extents.y + bb.extents.z);
                            }
                            else if (ay >= ax && ay >= az)
                            {
                                _barrelBackLocal = new Vector3(0f, Mathf.Sign(rawBackL.y), 0f);
                                halfLenL = bb.extents.y;
                                crossRadL = 0.5f * (bb.extents.x + bb.extents.z);
                            }
                            else
                            {
                                _barrelBackLocal = new Vector3(0f, 0f, Mathf.Sign(rawBackL.z));
                                halfLenL = bb.extents.z;
                                crossRadL = 0.5f * (bb.extents.x + bb.extents.y);
                            }

                            // Cascabel tip is at bb.center + _barrelBackLocal * halfLenL;
                            // cascabel neck groove sits ~5.5% of half-length ahead of the tip
                            float worldHalfLen = _barrelMf.transform.TransformVector(_barrelBackLocal * halfLenL).magnitude;
                            float neckInsetWorld = Mathf.Clamp(worldHalfLen * 0.055f, 0.032f, 0.055f);
                            float neckInsetLocal = worldHalfLen > 1e-4f ? halfLenL * (neckInsetWorld / worldHalfLen) : 0f;
                            _cascabelLocalInBarrel = bb.center + _barrelBackLocal * (halfLenL - neckInsetLocal);

                            float worldCrossRad = _barrelMf.transform.TransformVector(
                                (Mathf.Abs(_barrelBackLocal.x) < 0.5f ? Vector3.right : Vector3.up) * crossRadL).magnitude;
                            _cascabelRadius = Mathf.Clamp(worldCrossRad * 0.22f, 0.018f, 0.032f);
                        }
                    }
                }
            }

            void EnsureSetup()
            {
                if (_ready) return;
                if (_ap == null || _ap.boat == null) return;

                if (_sharedRopeMat == null)
                {
                    _sharedRopeMat = Resources.FindObjectsOfTypeAll<Material>()
                        .FirstOrDefault(m => m && m.name == "rope static");
                    if (_sharedRopeMat == null)
                        _sharedRopeMat = Resources.FindObjectsOfTypeAll<Material>()
                            .FirstOrDefault(m => m && m.name == "Mat_Xebec_Rope");
                    if (_sharedRopeMat == null)
                    {
                        _sharedRopeMat = new Material(Shader.Find("Standard"));
                        _sharedRopeMat.color = new Color(0.55f, 0.45f, 0.30f);
                    }
                }

                _ropeGo = new GameObject("HarunBreechingRope_" + _ap.st.Port);
                _ropeGo.transform.SetParent(_ap.boat, false);
                _ropeGo.transform.localPosition = Vector3.zero;
                _ropeGo.transform.localRotation = Quaternion.identity;
                _ropeGo.transform.localScale = Vector3.one;

                var mf = _ropeGo.AddComponent<MeshFilter>();
                var mr = _ropeGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _sharedRopeMat;

                _mesh = new Mesh { name = "HarunBreechingRopeMesh" };
                _mesh.MarkDynamic();
                mf.sharedMesh = _mesh;

                _ready = true;
            }

            // Hanging iron ring bottom wire in boat-local space (exact geometry of Xebec_Gunports_RingBolts:
            // hang_dir = down_t*0.96 + n*0.28 -> at distance 0.120m from eye_center: down=0.104m, inward=0.054m)
            Vector3 HangingRingLocal(Vector3 eyeLocal)
            {
                Vector3 inward = -_ap.st.DirLocal;
                return eyeLocal + Vector3.down * 0.104f + inward * 0.054f;
            }

            // Carriage ring in boat-local space using proportional ratios measured from DW carriage mesh
            Vector3 CarriagePointLocal(float sideSign, float widthFrac, float fromFrontFrac, float heightFrac)
            {
                float s = _ap.flip ? -1f : 1f;
                float carrW = _carrHalfW * 2f;
                float carrL = _carrFront - _carrBack;
                float carrH = _carrTop - _carrBottom;

                Vector3 gunLocal = new Vector3(
                    sideSign * widthFrac * carrW,
                    _carrBottom + heightFrac * carrH,
                    s * (_carrFront - fromFrontFrac * carrL)
                );
                return _ap.boat.InverseTransformPoint(transform.TransformPoint(gunLocal));
            }

            void ComputeCascabelLocal(out Vector3 neckLocal, out Vector3 axisBackLocal, out Vector3 upLocal)
            {
                Vector3 neckW, backW, upW;
                if (_barrelMf != null)
                {
                    neckW = _barrelMf.transform.TransformPoint(_cascabelLocalInBarrel);
                    backW = _barrelMf.transform.TransformDirection(_barrelBackLocal).normalized;
                    upW = Vector3.ProjectOnPlane(transform.up, backW).normalized;
                    if (upW.sqrMagnitude < 0.01f) upW = Vector3.up;
                }
                else if (_pivot != null && _muzzle != null)
                {
                    neckW = _pivot.position - 0.75f * (_muzzle.position - _pivot.position);
                    backW = (_pivot.position - _muzzle.position).normalized;
                    upW = Vector3.ProjectOnPlane(transform.up, backW).normalized;
                    if (upW.sqrMagnitude < 0.01f) upW = Vector3.up;
                }
                else
                {
                    float s = _ap.flip ? -1f : 1f;
                    backW = -transform.forward * s;
                    neckW = transform.position + transform.up * (_carrTop - 0.02f) + backW * ((_carrFront - _carrBack) * 0.78f);
                    upW = transform.up;
                }
                neckLocal = _ap.boat.InverseTransformPoint(neckW);
                axisBackLocal = _ap.boat.InverseTransformDirection(backW).normalized;
                upLocal = _ap.boat.InverseTransformDirection(upW).normalized;
            }

            float SideSignForRing(Vector3 ringLocal)
            {
                Vector3 ringW = _ap.boat.TransformPoint(ringLocal);
                float dot = Vector3.Dot(ringW - transform.position, transform.right);
                return dot >= 0f ? 1f : -1f;
            }

            void CalibrateLengths()
            {
                if (_ap == null || _ap.boat == null) return;
                Vector3 rA = HangingRingLocal(_ap.st.RingALocal);
                Vector3 rF = HangingRingLocal(_ap.st.RingFLocal);
                float signA = SideSignForRing(rA);
                float signF = -signA;

                // Side carriage rings at run-out, shifted straight back by recoilDist along -DirLocal
                Vector3 sideAOut = CarriagePointLocal(signA, 0.335f, 0.560f, 0.675f);
                Vector3 sideFOut = CarriagePointLocal(signF, 0.335f, 0.560f, 0.675f);
                Vector3 recoilShift = -_ap.st.DirLocal * _ap.recoilDist;

                _catLenA = Vector3.Distance(rA, sideAOut + recoilShift);
                _catLenF = Vector3.Distance(rF, sideFOut + recoilShift);
            }

            void LateUpdate()
            {
                if (!_ready || _ap == null || !_ap.AtStation)
                {
                    if (_ropeGo != null) _ropeGo.SetActive(false);
                    return;
                }
                if (_ropeGo != null && !_ropeGo.activeSelf) _ropeGo.SetActive(true);
                RebuildIfNeeded(false);
            }

            void RebuildIfNeeded(bool force)
            {
                if (!_ready || _ap == null || _ap.boat == null) return;
                ComputeCascabelLocal(out var cascNeck, out var cascBack, out var cascUp);
                if (!force && !float.IsNaN(_lastAnchorLocal.x) && (cascNeck - _lastAnchorLocal).sqrMagnitude < MoveThresholdSq)
                    return;
                _lastAnchorLocal = cascNeck;

                _vBuf.Clear();
                _uvBuf.Clear();
                _tBuf.Clear();

                Vector3 ringA = HangingRingLocal(_ap.st.RingALocal);
                Vector3 ringF = HangingRingLocal(_ap.st.RingFLocal);
                float signA = SideSignForRing(ringA);
                float signF = -signA;

                // Carriage iron ring HOLE centers (offset outward/upward from ring mounting bases):
                // - Side breeching ring hole on cheek: widthFrac=0.335, fromFront=0.560, height=0.675
                // - Rear cheek ring hole:              widthFrac=0.255, fromFront=0.915, height=0.545
                Vector3 sideA = CarriagePointLocal(signA, 0.335f, 0.560f, 0.675f);
                Vector3 rearA = CarriagePointLocal(signA, 0.255f, 0.915f, 0.545f);
                Vector3 rearF = CarriagePointLocal(signF, 0.255f, 0.915f, 0.545f);
                Vector3 sideF = CarriagePointLocal(signF, 0.335f, 0.560f, 0.675f);

                // Cascabel wrap entry/exit points tightly around the thin cascabel knob neck
                Vector3 cascSide = Vector3.Cross(cascUp, cascBack).normalized;
                if (Vector3.Dot(cascSide, rearA - cascNeck) < 0f) cascSide = -cascSide;
                float wrapR = _cascabelRadius + RopeRadius * 0.65f;
                Vector3 cascEntryA = cascNeck + cascSide * wrapR - cascUp * (wrapR * 0.20f);
                Vector3 cascEntryF = cascNeck - cascSide * wrapR - cascUp * (wrapR * 0.20f);

                // 1. Slack catenary leg A: Bulwark Ring A -> Carriage Side Ring A
                AddCatenaryTube(ringA, sideA, _catLenA, CatenarySegs, RopeRadius);

                // 2. Along outside of carriage cheek A: Side Ring A -> Rear Ring A
                AddCatenaryTube(sideA, rearA, Vector3.Distance(sideA, rearA) * 1.015f, CheekSegs, RopeRadius);

                // 3. Up from Rear Ring A -> Cascabel Neck A
                AddBezierTube(rearA,
                    Vector3.Lerp(rearA, cascEntryA, 0.50f) + cascSide * 0.02f + cascBack * 0.03f,
                    cascEntryA, RearToCascabelSegs, RopeRadius);

                // 4. Tight wrap + seizing knot around the thin Cascabel Neck
                AddCollarTorus(cascNeck, cascBack, wrapR, RopeRadius * 1.05f, CascabelWrapSegs);
                AddKnotBulge(cascNeck - cascUp * (wrapR + RopeRadius * 0.45f), cascBack, RopeRadius * 1.65f, 0.045f);

                // 5. Down from Cascabel Neck F -> Rear Ring F
                AddBezierTube(cascEntryF,
                    Vector3.Lerp(cascEntryF, rearF, 0.50f) - cascSide * 0.02f + cascBack * 0.03f,
                    rearF, RearToCascabelSegs, RopeRadius);

                // 6. Along outside of carriage cheek F: Rear Ring F -> Side Ring F
                AddCatenaryTube(rearF, sideF, Vector3.Distance(rearF, sideF) * 1.015f, CheekSegs, RopeRadius);

                // 7. Slack catenary leg F: Carriage Side Ring F -> Bulwark Ring F
                AddCatenaryTube(sideF, ringF, _catLenF, CatenarySegs, RopeRadius);

                // 8. 3D rope knots / eye-splices tied directly around both hanging bulwark rings
                Vector3 dirA = (sideA - ringA).normalized;
                Vector3 dirF = (sideF - ringF).normalized;
                AddRingKnot(ringA, dirA, _ap.st.DirLocal);
                AddRingKnot(ringF, dirF, _ap.st.DirLocal);

                _mesh.Clear();
                _mesh.SetVertices(_vBuf);
                _mesh.SetUVs(0, _uvBuf);
                _mesh.SetTriangles(_tBuf, 0);
                _mesh.RecalculateNormals();
                _mesh.RecalculateBounds();
            }

            void AddRingKnot(Vector3 ringPt, Vector3 ropeDir, Vector3 outDir)
            {
                // Tight loop wrapping around the iron ring cross-section (r ≈ 0.013m)
                Vector3 ringTangent = Vector3.Cross(Vector3.up, outDir).normalized;
                AddCollarTorus(ringPt, ringTangent, 0.017f, RopeRadius * 0.90f, KnotCollarSegs);
                // Seizing / hitch knot right where the rope leaves the ring
                AddKnotBulge(ringPt + ropeDir * 0.022f, ropeDir, RopeRadius * 1.55f, 0.045f);
            }

            void AddKnotBulge(Vector3 center, Vector3 axis, float maxRadius, float length)
            {
                const int segs = 4;
                axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.forward;
                Vector3 refUp = Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right;
                Vector3 sx = Vector3.Cross(refUp, axis).normalized;
                Vector3 sy = Vector3.Cross(axis, sx).normalized;

                int baseV = _vBuf.Count;
                for (int s = 0; s <= segs; s++)
                {
                    float t = (float)s / segs;
                    float profile = Mathf.Sin(t * Mathf.PI); // 0 -> 1 -> 0 smooth barrel knot
                    float r = Mathf.Lerp(RopeRadius * 0.85f, maxRadius, profile);
                    Vector3 pt = center + axis * ((t - 0.5f) * length);
                    for (int k = 0; k < Sides; k++)
                    {
                        float a = 2f * Mathf.PI * k / Sides;
                        _vBuf.Add(pt + (sx * Mathf.Cos(a) + sy * Mathf.Sin(a)) * r);
                        _uvBuf.Add(new Vector2(t * 1.5f, (float)k / Sides));
                    }
                }
                AppendTubeTris(baseV, segs);
            }

            void AddCollarTorus(Vector3 center, Vector3 axis, float majorR, float minorR, int majSegs)
            {
                axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.forward;
                Vector3 refUp = Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right;
                Vector3 sx = Vector3.Cross(refUp, axis).normalized;
                Vector3 sy = Vector3.Cross(axis, sx).normalized;

                int baseV = _vBuf.Count;
                for (int i = 0; i <= majSegs; i++)
                {
                    float theta = 2f * Mathf.PI * i / majSegs;
                    Vector3 rDir = sx * Mathf.Cos(theta) + sy * Mathf.Sin(theta);
                    Vector3 cPt = center + rDir * majorR;
                    for (int k = 0; k < Sides; k++)
                    {
                        float phi = 2f * Mathf.PI * k / Sides;
                        Vector3 off = (rDir * Mathf.Cos(phi) + axis * Mathf.Sin(phi)) * minorR;
                        _vBuf.Add(cPt + off);
                        _uvBuf.Add(new Vector2((float)i / majSegs * 2f, (float)k / Sides));
                    }
                }
                AppendTubeTris(baseV, majSegs);
            }

            void AddCatenaryTube(Vector3 p0, Vector3 p1, float ropeLen, int segs, float radius)
            {
                float dist = Vector3.Distance(p0, p1);
                float excess = Mathf.Max(0f, ropeLen * ropeLen - dist * dist);
                float sag = 0.375f * Mathf.Sqrt(excess);
                Vector3 down = Vector3.down;

                int baseV = _vBuf.Count;
                float uvLen = 0f;
                Vector3 prevPt = p0;

                for (int s = 0; s <= segs; s++)
                {
                    float t = (float)s / segs;
                    Vector3 pt = Vector3.Lerp(p0, p1, t) + down * (4f * t * (1f - t) * sag);
                    if (s > 0) uvLen += Vector3.Distance(prevPt, pt);
                    prevPt = pt;

                    Vector3 tan = (p1 - p0) + down * (4f * (1f - 2f * t) * sag);
                    AppendRingVerts(pt, tan, radius, uvLen * 3f);
                }
                AppendTubeTris(baseV, segs);
            }

            void AddBezierTube(Vector3 p0, Vector3 ctrl, Vector3 p1, int segs, float radius)
            {
                int baseV = _vBuf.Count;
                float uvLen = 0f;
                Vector3 prevPt = p0;

                for (int s = 0; s <= segs; s++)
                {
                    float t = (float)s / segs;
                    float omt = 1f - t;
                    Vector3 pt = omt * omt * p0 + 2f * omt * t * ctrl + t * t * p1;
                    if (s > 0) uvLen += Vector3.Distance(prevPt, pt);
                    prevPt = pt;

                    Vector3 tan = 2f * omt * (ctrl - p0) + 2f * t * (p1 - ctrl);
                    AppendRingVerts(pt, tan, radius, uvLen * 3f);
                }
                AppendTubeTris(baseV, segs);
            }

            void AppendRingVerts(Vector3 pt, Vector3 tan, float radius, float uCoord)
            {
                if (tan.sqrMagnitude < 1e-6f) tan = Vector3.forward;
                tan.Normalize();
                Vector3 refUp = Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right;
                Vector3 sx = Vector3.Cross(refUp, tan).normalized;
                Vector3 sy = Vector3.Cross(tan, sx).normalized;

                for (int k = 0; k < Sides; k++)
                {
                    float a = 2f * Mathf.PI * k / Sides;
                    _vBuf.Add(pt + (sx * Mathf.Cos(a) + sy * Mathf.Sin(a)) * radius);
                    _uvBuf.Add(new Vector2(uCoord, (float)k / Sides));
                }
            }

            void AppendTubeTris(int baseV, int segs)
            {
                for (int s = 0; s < segs; s++)
                {
                    int r0 = baseV + s * Sides;
                    int r1 = baseV + (s + 1) * Sides;
                    for (int k = 0; k < Sides; k++)
                    {
                        int kn = (k + 1) % Sides;
                        _tBuf.Add(r0 + k); _tBuf.Add(r1 + k); _tBuf.Add(r1 + kn);
                        _tBuf.Add(r0 + k); _tBuf.Add(r1 + kn); _tBuf.Add(r0 + kn);
                    }
                }
            }

            void OnDestroy()
            {
                if (_mesh != null) Destroy(_mesh);
                if (_ropeGo != null) Destroy(_ropeGo);
            }
        }
    }
}
