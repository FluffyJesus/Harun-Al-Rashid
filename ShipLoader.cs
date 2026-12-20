using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Audio;

namespace HarunShip
{
    internal static class ShipLoader
    {
        public static GameObject Boat;
        public static int PartCount;
        static readonly StringBuilder log = new StringBuilder();
        internal static void L(string s) { log.AppendLine(s); }

        public static void Build(Transform world)
        {
            log.Length = 0;
            try { BuildInner(world); }
            catch (Exception e) { L("FAILED: " + e); Plugin.Log.LogError("Harun al-Rashid failed: " + e); }
        }

        static void BuildInner(Transform world)
        {
            var bundle = HarunBundle.Get(L);
            if (bundle == null) return;
            var prefab = bundle.LoadAsset<GameObject>("Assets/Harun/HARUN.prefab");
            var linksTa = bundle.LoadAsset<TextAsset>("Assets/Harun/HARUN_links.json");
            var tagsTa = bundle.LoadAsset<TextAsset>("Assets/Harun/HARUN_tags.txt");
            if (prefab == null) { Plugin.Log.LogError("Harun al-Rashid: HARUN.prefab not in bundle"); return; }

            int index = Plugin.ShipIndex.Value;
            if (SaveLoadManager.instance != null && SaveLoadManager.instance.GetObject(index) != null)
            { Plugin.Log.LogError("Harun al-Rashid: sceneIndex " + index + " already used by " + SaveLoadManager.instance.GetObject(index).name); return; }

            var hold = new GameObject("Harun hold"); hold.SetActive(false);
            Boat = UnityEngine.Object.Instantiate(prefab, hold.transform);
            Boat.name = "BOAT HARUN AL-RASHID (" + index + ")";
            var so = Boat.GetComponent<SaveableObject>(); so.sceneIndex = index;

            int k = 1;
            foreach (var r in Boat.GetComponentsInChildren<PickupableBoatMooringRope>(true))
            { var rs = r.GetComponent<SaveableObject>(); if (rs) rs.sceneIndex = index + k++; }
            foreach (var mra in Boat.GetComponentsInChildren<MooringRopeLengthAdjuster>(true))
            { var re = mra.GetComponent<RopeEffect>(); if (re) re.enabled = true; }
            var an = Boat.transform.Find("anchor (harun)");
            var asv = an ? an.GetComponent<SaveableObject>() : null; if (asv) asv.sceneIndex = index + 5;
            var ast = Boat.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Harun anchor stowed");
            if (an && ast)
            {
                var st = an.gameObject.AddComponent<HarunAnchorStow>();
                st.point = ast;
                st.hint = "hang on the beakhead";
                st.cable = Boat.GetComponentsInChildren<RopeControllerAnchor>(true).FirstOrDefault(c => c.name == "rope controller anchor");
            }

            var pb = Boat.GetComponent<PurchasableBoat>(); if (pb) pb.price = Plugin.ShipPrice.Value;
            var parts = Boat.GetComponent<BoatCustomParts>(); if (parts) PartCount = parts.availableParts.Count;

            if (tagsTa) Tags(Boat.transform, tagsTa.text);
            if (linksTa) Links(Boat.transform, linksTa.text);
            FixBundleShaders(Boat.transform);

            foreach (var tm in Boat.GetComponentsInChildren<TextMesh>(true))
                if (tm.font) { var r = tm.GetComponent<MeshRenderer>(); if (r) r.sharedMaterial = tm.font.material; }

            Particles(Boat.transform);
            Flags(Boat.transform);
            SetupTopmastSync(Boat.transform);
            SetupSquareLiftBlocks(Boat.transform);
			Boat.AddComponent<HarunDefaultRig>();
            SetupShroudSideSync(Boat.transform);
            SetupHullDirtSync(Boat.transform);
            HarunHelmRopes.Attach(Boat.transform);
            foreach (var rd in Boat.GetComponentsInChildren<Rudder>(true)) rd.gameObject.AddComponent<HarunRudderReset>();
            SetupOutlines(Boat.transform);

            // Paintable shipyard color slots (agreed mapping):
            //   mainHulls  <- Mat_Xebec_Hull
            //   upperHulls <- Mat_Xebec_Hull_1 (including gunport lid exteriors & stern balcony)
            //   roofs      <- Mat_Xebec_Hull_2
            //   trims      <- Mat_Xebec_Trim
            //   masts      <- all masts + topmasts + bowsprit (Mat_Xebec_Mast)
            var upperHulls = new List<string> {
                "Xebec_Hull__paint_upperHull", "Xebec_Hull_Ports__paint_upperHull", "Xebec_Stern_Balcony__paint_upperHull"
            };
            foreach (var side in new[] { "P", "S" })
                for (int i = 1; i <= 5; i++)
                    upperHulls.Add("Xebec_Gunport_Lid_" + side + i + "__paint_upperHull");

            AttachCustomColors(
                Boat,
                new[] { "Xebec_Hull__paint_mainHull", "Xebec_Hull_Ports__paint_mainHull" },
                upperHulls.ToArray(),
                new[] { "Xebec_Hull__paint_roof", "Xebec_Hull_Ports__paint_roof", "Xebec_Stern_Balcony__paint_roof" },
                new[] { "Xebec_Bulwark_Stanchions", "Xebec_Keel", "Xebec_Ladder_Hull_P__paint_trim", "Xebec_Ladder_Hull_S__paint_trim", "Xebec_Trim__paint_trim" },
                new[] {
                    "Xebec_Bowsprit",
                    "Xebec_Mast_Fore", "Xebec_Mast_Fore_Polacca", "Xebec_Topmast_Fore", "Xebec_Topgallant_Fore",
                    "Xebec_Mast_Main", "Xebec_Mast_Main_Polacca", "Xebec_Topmast_Main", "Xebec_Topgallant_Main",
                    "Xebec_Mast_Mizzen", "Xebec_Mast_Mizzen_Polacca", "Xebec_Topmast_Mizzen", "Xebec_Topgallant_Mizzen"
                }
            );

            var islName = Plugin.SpawnIsland.Value;
            var isl = (string.IsNullOrEmpty(islName) || islName == "WORLD") ? null : world.Find(islName);
            Vector3 pos; Quaternion rot;
            if (islName == "WORLD" || isl == null)
            {
                pos = world.position + Plugin.SpawnLocal.Value;
                rot = Quaternion.Euler(0f, Plugin.SpawnHeading.Value, 0f);
            }
            else
            {
                var lp = Plugin.SpawnLocal.Value; lp.y = Plugin.SpawnRootY.Value;
                pos = isl.TransformPoint(lp);
                rot = isl.rotation * Quaternion.Euler(0f, Plugin.SpawnHeading.Value, 0f);
            }

            var walk = Boat.transform.Find("WALK HARUN");
            var walkCols = GameObject.Find("walk cols");
            Boat.transform.position = pos; Boat.transform.rotation = rot;
            if (walk && walkCols)
            {
                walk.SetParent(walkCols.transform, false);
                walk.localPosition = new Vector3(-850f, 0f, -100f);
                walk.localRotation = Quaternion.identity;
            }

            var bmr = Boat.GetComponentInChildren<BoatMooringRopes>(true);
            if (bmr)
            {
                Func<string, Transform> Bollard = p =>
                {
                    if (string.IsNullOrEmpty(p) || p.Trim().Length == 0) return null;
                    var b = world.Find(p.Trim());
                    return b && b.GetComponent<GPButtonDockMooring>() ? b : null;
                };
                bmr.mooringFront = Bollard(Plugin.MoorFront.Value);
                bmr.mooringBack = Bollard(Plugin.MoorBack.Value);
            }

            Boat.transform.SetParent(world, true);
            if (an) an.SetParent(world, true);
            UnityEngine.Object.Destroy(hold);
            Plugin.Log.LogInfo("Harun al-Rashid spawned at " + pos + " (slot " + index + ", " + PartCount + " shipyard parts)");
        }

        static readonly Dictionary<string, Dictionary<string, UnityEngine.Object>> cache = new Dictionary<string, Dictionary<string, UnityEngine.Object>>();
        static UnityEngine.Object Asset(string kind, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            Type t = KindType(kind);
            if (t == null) return null;
            Dictionary<string, UnityEngine.Object> d;
            if (!cache.TryGetValue(kind, out d))
            {
                d = new Dictionary<string, UnityEngine.Object>();
                foreach (var o in Resources.FindObjectsOfTypeAll(t))
                {
                    if (o == null) continue;
                    if (kind == "GameObject" && ((GameObject)o).scene.IsValid()) continue;
                    string n = o.name.Replace(" (Instance)", "");
                    if (kind == "AudioMixerGroup") { var g = (AudioMixerGroup)o; n = (g.audioMixer ? g.audioMixer.name : "") + "/" + g.name; }
                    if (!d.ContainsKey(n)) d[n] = o;
                }
                cache[kind] = d;
            }
            UnityEngine.Object r; d.TryGetValue(name, out r); return r;
        }

        static Type KindType(string kind)
        {
            switch (kind)
            {
                case "Mesh": return typeof(Mesh);
                case "Material": return typeof(Material);
                case "AudioClip": return typeof(AudioClip);
                case "Font": return typeof(Font);
                case "Avatar": return typeof(Avatar);
                case "Texture2D": return typeof(Texture2D);
                case "GameObject": return typeof(GameObject);
                case "PhysicMaterial": return typeof(PhysicMaterial);
                case "AudioMixerGroup": return typeof(AudioMixerGroup);
                case "AnimatorController": case "RuntimeAnimatorController": return typeof(RuntimeAnimatorController);
                default: return null;
            }
        }

        internal static void Links(Transform root, string json)
        {
            foreach (Match m in Regex.Matches(json, "\\{[^{}]*\\}"))
            {
                string s = m.Value;
                string path = Str(s, "path"), comp = Str(s, "comp"), field = Str(s, "field"), kind = Str(s, "kind"), asset = Str(s, "asset");
                int ci = int.Parse(Regex.Match(s, "\"ci\":(\\d+)").Groups[1].Value);
                if (kind == "clone") continue;
                var t = ByPath(root, path); if (t == null) continue;
                var comps = t.GetComponents<Component>().Where(c => c != null && c.GetType().Name == comp).ToArray();
                if (ci >= comps.Length) continue;
                var c0 = comps[ci];
                UnityEngine.Object val;
                if (kind.StartsWith("ext:"))
                {
                    var g = GameObject.Find(asset);
                    if (g == null) continue;
                    string tn = kind.Substring(4);
                    val = tn == "GameObject" ? (UnityEngine.Object)g : tn == "Transform" ? (UnityEngine.Object)g.transform : g.GetComponents<Component>().FirstOrDefault(x => x && x.GetType().Name == tn);
                }
                else val = Asset(kind, asset);
                if (val == null) continue;
                try { Apply(c0, field, val); } catch { }
            }
        }

        static bool Apply(Component c, string field, UnityEngine.Object v)
        {
            var mi = Regex.Match(field, "^sharedMaterials\\[(\\d+)\\]$");
            if (mi.Success && c is Renderer)
            {
                var r = (Renderer)c; var ms = r.sharedMaterials; int i = int.Parse(mi.Groups[1].Value);
                if (i >= ms.Length) Array.Resize(ref ms, i + 1);
                ms[i] = v as Material; r.sharedMaterials = ms; return true;
            }
            if (field == "sharedMesh") { if (c is MeshFilter) ((MeshFilter)c).sharedMesh = v as Mesh; else if (c is MeshCollider) ((MeshCollider)c).sharedMesh = v as Mesh; else if (c is SkinnedMeshRenderer) ((SkinnedMeshRenderer)c).sharedMesh = v as Mesh; return true; }
            if (field == "sharedMaterial" && c is Collider) { ((Collider)c).sharedMaterial = v as PhysicMaterial; return true; }
            if (c is AudioSource)
            {
                if (field == "clip") { ((AudioSource)c).clip = v as AudioClip; return true; }
                if (field == "outputAudioMixerGroup") { ((AudioSource)c).outputAudioMixerGroup = v as AudioMixerGroup; return true; }
            }
            if (c is TextMesh && field == "font") { ((TextMesh)c).font = v as Font; return true; }
            if (c is Animator)
            {
                if (field == "runtimeAnimatorController") { ((Animator)c).runtimeAnimatorController = v as RuntimeAnimatorController; return true; }
                if (field == "avatar") { ((Animator)c).avatar = v as Avatar; return true; }
            }
            return SetPath(c, field, v);
        }

        static bool SetPath(object o, string path, object v)
        {
            var parts = path.Split('.').Where(p => p.Length > 0).ToArray();
            object cur = o;
            for (int k = 0; k < parts.Length; k++)
            {
                var m = Regex.Match(parts[k], "^(\\w+)(?:\\[(\\d+)\\])?$");
                var f = Fld(cur.GetType(), m.Groups[1].Value);
                if (f == null) return false;
                bool last = k == parts.Length - 1;
                if (m.Groups[2].Success)
                {
                    var list = f.GetValue(cur) as IList; int i = int.Parse(m.Groups[2].Value);
                    if (list == null || i >= list.Count) return false;
                    if (last) { list[i] = v; return true; }
                    cur = list[i];
                }
                else
                {
                    if (last) { f.SetValue(cur, v); return true; }
                    cur = f.GetValue(cur);
                }
                if (cur == null) return false;
            }
            return false;
        }

        static FieldInfo Fld(Type t, string n)
        {
            for (var tt = t; tt != null && tt != typeof(object); tt = tt.BaseType)
            {
                var f = tt.GetField(n, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            return null;
        }

        static string Str(string s, string key)
        {
            var m = Regex.Match(s, "\"" + key + "\":\"((?:[^\"\\\\]|\\\\.)*)\"");
            return m.Success ? Regex.Unescape(m.Groups[1].Value) : null;
        }

        static Transform ByPath(Transform r, string path)
        {
            if (string.IsNullOrEmpty(path)) return r;
            var t = r;
            foreach (var s in path.Split('/')) { int i = int.Parse(s); if (i >= t.childCount) return null; t = t.GetChild(i); }
            return t;
        }

        internal static void Tags(Transform root, string text)
        {
            foreach (var line in text.Split('\n'))
            {
                var p = line.Split('\t'); if (p.Length < 2) continue;
                Transform t = root;
                foreach (var i in p[0].Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)) { int k = int.Parse(i); t = t && k < t.childCount ? t.GetChild(k) : null; }
                if (!t) continue;
                try { t.gameObject.tag = p[1].Trim(); } catch { }
            }
        }

        /// Replaces AssetBundle-compiled Standard shaders with Sailwind's runtime Standard shader
        /// so fog variants (FOG_LINEAR/EXP/EXP2) and game lighting/depth passes match vanilla ships.
        internal static void FixBundleShaders(Transform root)
        {
            Shader std = Shader.Find("Standard");
            if (std == null)
            {
                foreach (var s in Resources.FindObjectsOfTypeAll<Shader>())
                    if (s && s.name == "Standard") { std = s; break; }
            }
            if (std == null) { L("FixBundleShaders: runtime Standard shader not found"); return; }

            var seen = new HashSet<Material>();
            int fixedCount = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!r) continue;
                var mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !seen.Add(m)) continue;
                    if (m.shader != null && m.shader.name == "Standard" && m.shader != std)
                    {
                        int rq = m.renderQueue;
                        m.shader = std;
                        m.renderQueue = rq;
                        fixedCount++;
                    }
                }
            }
            L("FixBundleShaders: reassigned runtime Standard shader on " + fixedCount + " materials");
        }

        internal static void Flags(Transform root)
        {
            // Крути длину и высоту независимо от родного флага dhow (1.42 ? 0.27 м, 81 вершина):
            const float LengthMult = 2.80f; // 1.80 ? 2.56 м длиной
            const float HeightMult = 1.28f; // 1.30 ? 0.35 м высотой у мачты
            var EmeraldColor = new Color(0.02f, 0.42f, 0.25f, 1f);

            var srcs = Resources.FindObjectsOfTypeAll<Cloth>()
                .Where(c => c && c.gameObject.scene.IsValid() && c.name.StartsWith("flag") && !c.transform.IsChildOf(root))
                .ToList();

            Func<Cloth, float, float, bool> MatchSize = (c, wantLen, tol) =>
            {
                var r = c.GetComponent<SkinnedMeshRenderer>();
                var m = r ? r.sharedMesh : null;
                return m != null && m.bounds.size.y < 0.05f && Mathf.Abs(m.bounds.size.x - wantLen) < tol;
            };

            Cloth src = srcs.FirstOrDefault(c => MatchSize(c, 1.42f, 0.15f))
                     ?? srcs.FirstOrDefault(c => c.GetComponentInParent<Mast>());
            if (src == null) return;

            var smr = src.GetComponent<SkinnedMeshRenderer>();
            var srcMesh = smr ? smr.sharedMesh : null;
            var srcCoeffs = src.coefficients;

            Vector3 pinCenter = Vector3.zero; int pinCount = 0;
            Mesh customMesh = srcMesh;
            if (srcMesh != null)
            {
                var vs = srcMesh.vertices;
                if (srcCoeffs != null)
                {
                    for (int i = 0; i < vs.Length && i < srcCoeffs.Length; i++)
                        if (srcCoeffs[i].maxDistance < 0.001f) { pinCenter += vs[i]; pinCount++; }
                    if (pinCount > 0) pinCenter /= pinCount;
                }
                // В меше dhow: X = длина (1.42), Z = высота (0.27), Y = 0
                customMesh = UnityEngine.Object.Instantiate(srcMesh);
                for (int i = 0; i < vs.Length; i++)
                    vs[i] = new Vector3(vs[i].x * LengthMult, vs[i].y, vs[i].z * HeightMult);
                customMesh.vertices = vs;
                customMesh.RecalculateNormals();
                customMesh.RecalculateBounds();
                pinCenter = new Vector3(pinCenter.x * LengthMult, pinCenter.y, pinCenter.z * HeightMult);
            }

            Material emeraldMat = null;
            if (smr && smr.sharedMaterial)
            {
                emeraldMat = new Material(smr.sharedMaterial) { name = "Harun_emerald_flag" };
                if (emeraldMat.HasProperty("_MainTex")) emeraldMat.SetTexture("_MainTex", null);
                if (emeraldMat.HasProperty("_Color")) emeraldMat.SetColor("_Color", EmeraldColor);
                if (emeraldMat.HasProperty("_BaseColor")) emeraldMat.SetColor("_BaseColor", EmeraldColor);
                if (emeraldMat.HasProperty("_Glossiness")) emeraldMat.SetFloat("_Glossiness", 0.12f);
                if (emeraldMat.HasProperty("_Metallic")) emeraldMat.SetFloat("_Metallic", 0f);
            }

            foreach (var pt in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Harun flag point")).ToArray())
            {
                pt.localScale = Vector3.one;

                var f = UnityEngine.Object.Instantiate(src.gameObject, pt, false);
                f.name = "flag";
                f.transform.localPosition = -pinCenter;
                f.transform.localRotation = Quaternion.identity;
                f.transform.localScale = Vector3.one; // строго (1,1,1) — родная физика Cloth!

                var fSmr = f.GetComponent<SkinnedMeshRenderer>();
                var fCloth = f.GetComponent<Cloth>();
                if (fCloth) fCloth.enabled = false;
                if (fSmr)
                {
                    if (customMesh != null) fSmr.sharedMesh = customMesh;
                    if (emeraldMat != null) fSmr.sharedMaterial = emeraldMat;
                }
                if (fCloth)
                {
                    // Все родные параметры Cloth (maxD=?, bnd=0, str=0.99, dmp=0) не трогаем — только убираем лишний вес
                    if (srcCoeffs != null && srcCoeffs.Length > 0)
                        fCloth.coefficients = (ClothSkinningCoefficient[])srcCoeffs.Clone();
                    fCloth.useGravity = true;
                    fCloth.enabled = true;
                    fCloth.ClearTransformMotion();
                }
            }
        }

        internal static void Particles(Transform root)
        {
            var sources = Resources.FindObjectsOfTypeAll<ParticleSystem>().Where(p => p && p.gameObject.scene.IsValid() && !p.transform.IsChildOf(root)).ToList();
            foreach (var node in root.GetComponentsInChildren<Transform>(true).ToArray())
            {
                if (!node) continue;
                bool needs = node.GetComponent<HullSplash8>() || node.GetComponent<WaveSplashZone>() || node.GetComponent<LitParticles>() || node.name == "splash";
                if (!needs || node.GetComponent<ParticleSystem>()) continue;
                var src = sources.FirstOrDefault(p => p.name == node.name);
                if (src == null && node.GetComponent<HullSplash8>() && node.GetComponent<AudioSource>() && !node.name.StartsWith("hull_splash")) continue;
                if (src == null)
                {
                    foreach (var c in new Component[] { node.GetComponent<HullSplash8>(), node.GetComponent<WaveSplashZone>(), node.GetComponent<LitParticles>() })
                        if (c) UnityEngine.Object.DestroyImmediate(c);
                    node.gameObject.SetActive(false); continue;
                }
                var clone = UnityEngine.Object.Instantiate(src.gameObject, node.parent);
                clone.name = node.name; clone.transform.localPosition = node.localPosition; clone.transform.localRotation = node.localRotation;
                clone.transform.localScale = node.localScale; clone.transform.SetSiblingIndex(node.GetSiblingIndex());
                UnityEngine.Object.DestroyImmediate(node.gameObject);
            }
        }

        internal static void AttachCustomColors(GameObject boat, string[] mainHulls, string[] upperHulls, string[] roofs, string[] trims, string[] masts)
        {
            var ccType = Type.GetType("BoatCustomColors, Assembly-CSharp");
            if (ccType == null || boat.GetComponent(ccType) != null) return;
            var allR = boat.GetComponentsInChildren<MeshRenderer>(true);
            Func<string[], MeshRenderer[]> FindR = (names) =>
                allR.Where(r => r && names.Contains(r.name) && r.sharedMaterial != null).ToArray();

            var mainR = FindR(mainHulls);
            var upperR = FindR(upperHulls);
            var roofR = FindR(roofs);
            var trimR = FindR(trims);
            var mastR = FindR(masts);

            var cc = boat.AddComponent(ccType);
            Action<string, object> Set = (fn, val) => { var fi = ccType.GetField(fn, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance); if (fi != null) fi.SetValue(cc, val); };
            Set("mainHulls", mainR);
            Set("upperHulls", upperR);
            Set("roofs", roofR);
            Set("trims", trimR);
            Set("masts", mastR);
            Set("mainHullsExtra", new MeshRenderer[0]);

            if (mainR.Length > 0) Set("paintedMainHullMat", HarunPaint.MakePaintableMaterial(mainR[0].sharedMaterial));
            if (upperR.Length > 0) Set("paintedUpperHullMat", HarunPaint.MakePaintableMaterial(upperR[0].sharedMaterial));
            if (roofR.Length > 0) Set("paintedRoofMat", HarunPaint.MakePaintableMaterial(roofR[0].sharedMaterial));
            if (trimR.Length > 0) Set("paintedTrimMat", HarunPaint.MakePaintableMaterial(trimR[0].sharedMaterial));
            if (mastR.Length > 0) Set("paintedMastMat", HarunPaint.MakePaintableMaterial(mastR[0].sharedMaterial));
        }

        static void SetupOutlines(Transform boat)
        {
            var all = boat.GetComponentsInChildren<Transform>(true);
            Func<string, GameObject> Find = (n) => { var t = all.FirstOrDefault(x => x && x.name == n); return t ? t.gameObject : null; };
            var tillerCtrl = Find("tiller control");
            if (tillerCtrl)
                tillerCtrl.AddComponent<HarunOutlineProxy>().Init(new[] { Find("Xebec_Tiller") }, true);
            var hammockCtrl = Find("hammock control");
            if (hammockCtrl)
                hammockCtrl.AddComponent<HarunOutlineProxy>().Init(new[] { Find("Xebec_Captain_Hammock_Cloth") }, false);
            var bedCtrl = Find("bed control");
            if (bedCtrl)
                bedCtrl.AddComponent<HarunOutlineProxy>().Init(new[] { Find("Xebec_Captain_Bed_Bedding") }, false);
            var ladP = Find("BoardingSteps_P");
            if (ladP)
                ladP.AddComponent<HarunOutlineProxy>().Init(new[] { Find("Xebec_Ladder_Hull_P__paint_trim"), Find("Xebec_Ladder_Hull_P__other") }, false);
            var ladS = Find("BoardingSteps_S");
            if (ladS)
                ladS.AddComponent<HarunOutlineProxy>().Init(new[] { Find("Xebec_Ladder_Hull_S__paint_trim"), Find("Xebec_Ladder_Hull_S__other") }, false);
        }

        static void SetupShroudSideSync(Transform boat)
        {
            var allT = boat.GetComponentsInChildren<Transform>(true);
            var allR = boat.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var m in new[] { "Fore", "Main", "Mizzen" })
            {
                string optName = "option " + m + " Shrouds: Port Only";
                var optPort = allT.FirstOrDefault(t => t && t.name == optName);
                if (!optPort) continue;
                string tag = "_" + m;
                var stbdRenderers = allR
                    .Where(r => r && r.name.Contains("Shroud") && r.name.Contains(tag) && r.name.EndsWith("__Stbd"))
                    .ToArray();
                var sync = optPort.gameObject.AddComponent<HarunShroudSideSync>();
                sync.stbdRenderers = stbdRenderers;
            }
        }

        static void SetupTopmastSync(Transform boat)
        {
            var all = boat.GetComponentsInChildren<Transform>(true);
            Func<string, Transform> FindT = (n) => all.FirstOrDefault(x => x && x.name == n);
            foreach (var m in new[] { "fore", "main", "mizzen" })
            {
                var tm = FindT("mast " + m + "_topmast");
                var pol = FindT("mast " + m + "_polacca");
                if (tm && pol) tm.gameObject.AddComponent<HarunTopmastVisualSync>().lowerPolacca = pol;
                var tg = FindT("mast " + m + "_topgallant");
                if (tg)
                {
                    var tgMast = tg.GetComponent<Mast>();
                    if (tgMast)
                    {
                        tgMast.onlySquareSails = false; // prevent Sailwind spritsail height-lock
                        tgMast.extraBottomHeight = 2.0f; // allow square sail foot below doubling so yard moves freely down
                    }
                    if (tm) tg.gameObject.AddComponent<HarunTopmastVisualSync>().lowerPolacca = tm;
                }
            }
        }

        /// Wires Mast.mastReefAttExtension on every non-stay mast so square sails' two yardarm lifts
        /// attach to BOTH port & starboard masthead blocks (dhow template had empty mastReefAttExtension).
        static void SetupSquareLiftBlocks(Transform boat)
        {
            foreach (var mast in boat.GetComponentsInChildren<Mast>(true))
            {
                if (!mast || mast.onlyStaysails || mast.mastReefAtt == null || mast.mastReefAtt.Length == 0) continue;
                if (mast.mastReefAttExtension != null && mast.mastReefAttExtension.Length >= mast.mastReefAtt.Length
                    && mast.mastReefAttExtension.All(t => t != null)) continue;

                int n = mast.mastReefAtt.Length;
                var ext = new Transform[n];
                if (n >= 2 && mast.mastReefAtt[0] && mast.mastReefAtt[1])
                {
                    // Swap port & starboard blocks so each sail's two lifts go to opposite sides of the masthead
                    for (int i = 0; i < n; i++)
                        ext[i] = mast.mastReefAtt[(i + 1) % n];
                }
                else if (mast.mastReefAtt[0])
                {
                    // Single-sail mast (e.g. topgallant): mirror the single block across the ship's centerline (boat local X=0)
                    var src = mast.mastReefAtt[0];
                    Vector3 bp = boat.InverseTransformPoint(src.position);
                    bp.x = -bp.x;
                    var opp = new GameObject(src.name + " (opp)").transform;
                    opp.SetParent(src.parent, false);
                    opp.position = boat.TransformPoint(bp);
                    opp.rotation = src.rotation;
                    ext[0] = opp;
                }
                mast.mastReefAttExtension = ext;
            }
        }

        static void SetupHullDirtSync(Transform boat)
        {
            var all = boat.GetComponentsInChildren<Transform>(true);
            var portsRef = all.FirstOrDefault(x => x && x.name == "hull_dirt_ports_ref");
            if (!portsRef || !portsRef.parent) return;
            var hullT = portsRef.parent;
            var mf = hullT.GetComponent<MeshFilter>();
            var mc = hullT.GetComponent<MeshCollider>();
            var refMf = portsRef.GetComponent<MeshFilter>();
            if (!mf || !refMf || !mf.sharedMesh || !refMf.sharedMesh) return;

            var bcp = boat.GetComponent<BoatCustomParts>();
            if (!bcp || bcp.availableParts == null) return;
            BoatPartOption portsOpt = null;
            foreach (var part in bcp.availableParts)
            {
                if (part == null || part.partOptions == null) continue;
                portsOpt = part.partOptions.FirstOrDefault(o => o && o.optionName == "Gunports Hull");
                if (portsOpt) break;
            }
            if (!portsOpt) return;

            var sync = portsOpt.gameObject.AddComponent<HarunHullDirtSync>();
            sync.mf = mf;
            sync.mc = mc;
            sync.cleanMesh = mf.sharedMesh;
            sync.portsMesh = refMf.sharedMesh;
            L("hull dirt sync wired to Gunports Hull option");
        }
    }

    internal class HarunHullDirtSync : MonoBehaviour
    {
        public MeshFilter mf;
        public MeshCollider mc;
        public Mesh cleanMesh;
        public Mesh portsMesh;

        void Apply(bool usePorts)
        {
            var target = usePorts ? portsMesh : cleanMesh;
            if (!target) return;
            if (mf && mf.sharedMesh != target) mf.sharedMesh = target;
            if (mc && mc.sharedMesh != target) mc.sharedMesh = target;
        }

        void OnEnable() { Apply(true); }
        void OnDisable() { Apply(false); }
        void Start() { Apply(isActiveAndEnabled); }
    }

    internal class HarunOutlineProxy : MonoBehaviour
    {
        static readonly FieldInfo OutlineField = typeof(GoPointerButton).GetField("outline", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        GoPointerButton btn;
        cakeslice.Outline src;
        readonly List<cakeslice.Outline> targets = new List<cakeslice.Outline>();
        Renderer trackRenderer;
        bool trackCenter;
        bool inited;

        public void Init(GameObject[] visualTargets, bool followCenter)
        {
            trackCenter = followCenter;
            if (visualTargets == null) return;
            foreach (var go in visualTargets)
            {
                if (!go) continue;
                var mr = go.GetComponent<MeshRenderer>();
                if (!mr) continue;
                if (trackRenderer == null) trackRenderer = mr;
                var ol = go.GetComponent<cakeslice.Outline>(); if (!ol) ol = go.AddComponent<cakeslice.Outline>();
                ol.enabled = false;
                targets.Add(ol);
            }
        }

        void OnDisable()
        {
            foreach (var o in targets) if (o) o.enabled = false;
        }

        void LateUpdate()
        {
            if (trackCenter && trackRenderer)
                transform.position = trackRenderer.bounds.center;
            if (!inited && targets.Count > 0)
            {
                btn = GetComponent<GoPointerButton>();
                if (btn != null && OutlineField != null)
                {
                    var dummy = OutlineField.GetValue(btn) as cakeslice.Outline;
                    if (dummy != null)
                    {
                        OutlineField.SetValue(btn, targets[0]);
                        dummy.enabled = false;
                        Destroy(dummy);
                        src = targets[0];
                        inited = true;
                    }
                }
            }
            if (src == null) return;
            bool on = src.enabled;
            int col = src.color;
            for (int i = 1; i < targets.Count; i++)
            {
                var o = targets[i];
                if (!o) continue;
                if (o.color != col) o.color = col;
                if (o.enabled != on) o.enabled = on;
            }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(SaveableBoatCustomization), "LoadData")]
    internal static class LoadGuard
    {
        private static void Prefix(SaveableBoatCustomization __instance, SaveBoatCustomizationData data)
        {
            if (ShipLoader.Boat == null || __instance.gameObject != ShipLoader.Boat) return;
            if (data != null && !HarunDefaultRig.Applying)
            {
                var rig = ShipLoader.Boat.GetComponent<HarunDefaultRig>();
                if (rig) rig.MarkLoaded();
            }
            if (data == null || data.partActiveOptions == null) return;
            if (data.partActiveOptions.Count > ShipLoader.PartCount)
            {
                Plugin.Log.LogWarning("Harun al-Rashid: saved part options (" + data.partActiveOptions.Count + ") exceed " + ShipLoader.PartCount + " - using defaults");
                data.partActiveOptions = null;
            }
        }
    }
	
	/// Installs the default 3-sail lateen rig on a brand-new game (does nothing when loading an existing save).
    internal class HarunDefaultRig : MonoBehaviour
    {
        public static bool Applying;
        bool loadedFromSave;
        bool done;
        float timer;

        struct SailPreset
        {
            public int prefabIndex, mastIndex, sailColor;
            public float installHeight, minAngle, maxAngle, health, scaleY, scaleZ;
        }

        static readonly SailPreset[] DefaultSails = {
            new SailPreset { prefabIndex = 60, mastIndex = 0, installHeight = 8.1f, minAngle = -89f, maxAngle = 89f, health = 100f, sailColor = 12, scaleY = 0.5f,  scaleZ = 0.5f  },
            new SailPreset { prefabIndex = 61, mastIndex = 3, installHeight = 9.1f, minAngle = -89f, maxAngle = 89f, health = 100f, sailColor = 12, scaleY = 0.85f, scaleZ = 0.85f },
            new SailPreset { prefabIndex = 63, mastIndex = 6, installHeight = 6.2f, minAngle = -89f, maxAngle = 89f, health = 100f, sailColor = 12, scaleY = 0.56666666f, scaleZ = 0.56666666f },
        };

        public void MarkLoaded() { loadedFromSave = true; }

        void Update()
        {
            if (done || !GameState.playing) return;
            if (loadedFromSave) { done = true; return; }
            timer += Time.deltaTime;
            if (timer < 0.6f) return;
            done = true;
            ApplyDefaultSails();
        }

        void ApplyDefaultSails()
        {
            try
            {
                // Не перезаписываем, если какие-то паруса уже стоят
                foreach (var m in GetComponentsInChildren<Mast>(true))
                    if (m && m.sails != null && m.sails.Count > 0) return;

                var cust = GetComponent<SaveableBoatCustomization>();
                if (!cust) { Plugin.Log.LogWarning("HarunDefaultRig: no SaveableBoatCustomization"); return; }

                const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                var getDataM = cust.GetType().GetMethod("GetData", F);
                var loadDataM = cust.GetType().GetMethod("LoadData", F);
                if (loadDataM == null) { Plugin.Log.LogWarning("HarunDefaultRig: LoadData method not found"); return; }

                var data = (getDataM != null ? getDataM.Invoke(cust, null) as SaveBoatCustomizationData : null) ?? new SaveBoatCustomizationData();
                var sailsField = data.GetType().GetField("sails", F);
                if (sailsField == null) { Plugin.Log.LogWarning("HarunDefaultRig: 'sails' field not found on " + data.GetType().Name); return; }

                var sailsType = sailsField.FieldType;
                Type elemType = sailsType.IsArray ? sailsType.GetElementType() : (sailsType.IsGenericType ? sailsType.GetGenericArguments()[0] : null);
                if (elemType == null) { Plugin.Log.LogWarning("HarunDefaultRig: unsupported sails type " + sailsType); return; }

                var list = (IList)(sailsType.IsArray
                    ? Array.CreateInstance(elemType, DefaultSails.Length)
                    : Activator.CreateInstance(typeof(List<>).MakeGenericType(elemType)));

                for (int i = 0; i < DefaultSails.Length; i++)
                {
                    var sp = DefaultSails[i];
                    var el = Activator.CreateInstance(elemType);
                    SetMember(el, "prefabIndex", sp.prefabIndex, F);
                    SetMember(el, "mastIndex", sp.mastIndex, F);
                    SetMember(el, "installHeight", sp.installHeight, F);
                    SetMember(el, "minAngle", sp.minAngle, F);
                    SetMember(el, "maxAngle", sp.maxAngle, F);
                    SetMember(el, "health", sp.health, F);
                    SetMember(el, "sailColor", sp.sailColor, F);
                    SetMember(el, "scaleY", sp.scaleY, F);
                    SetMember(el, "scaleZ", sp.scaleZ, F);
                    if (sailsType.IsArray) list[i] = el; else list.Add(el);
                }

                sailsField.SetValue(data, list);
				// На новой игре: без бушприта, без бушпритных форштагов (с правильным носовым форштагом) и ванты Port Only
                var partsField = data.GetType().GetField("partActiveOptions", F);
                var bcp = GetComponent<BoatCustomParts>();
                if (partsField != null && bcp != null && bcp.availableParts != null)
                {
                    var curOpts = partsField.GetValue(data) as List<int>;
                    if (curOpts == null || curOpts.Count != bcp.availableParts.Count)
                    {
                        curOpts = new List<int>(bcp.availableParts.Count);
                        foreach (var bp in bcp.availableParts)
                        {
                            var af = bp != null ? bp.GetType().GetField("activeOption", F) : null;
                            curOpts.Add(af != null ? Convert.ToInt32(af.GetValue(bp)) : 0);
                        }
                    }
                    for (int pi = 0; pi < bcp.availableParts.Count && pi < curOpts.Count; pi++)
                    {
                        var opts = bcp.availableParts[pi] != null ? bcp.availableParts[pi].partOptions : null;
                        if (opts == null) continue;
                        for (int oi = 0; oi < opts.Count; oi++)
                        {
                            if (!opts[oi]) continue;
                            string on = opts[oi].name;
                            if (on == "option (No Bowsprit)"
                                || on == "stay Xebec_Forestay_NoBowsprit_Lateen"
                                || on == "option (No Inner Forestay)"
                                || on.EndsWith("Shrouds: Port Only"))
                            {
                                curOpts[pi] = oi;
                                break;
                            }
                        }
                    }
                    partsField.SetValue(data, curOpts);
                }
                Applying = true;
                try { loadDataM.Invoke(cust, new object[] { data }); }
                finally { Applying = false; }
                Plugin.Log.LogInfo("Harun default sails applied (" + DefaultSails.Length + " sails)");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("HarunDefaultRig failed: " + e);
            }
        }

        static void SetMember(object obj, string name, object val, BindingFlags flags)
        {
            var t = obj.GetType();
            var fi = t.GetField(name, flags);
            if (fi != null) { fi.SetValue(obj, Convert.ChangeType(val, fi.FieldType)); return; }
            var pi = t.GetProperty(name, flags);
            if (pi != null && pi.CanWrite) pi.SetValue(obj, Convert.ChangeType(val, pi.PropertyType), null);
        }
    }

    /// Clicking either cabin double-door leaf opens/closes both leaves together.
    [HarmonyLib.HarmonyPatch(typeof(GPButtonHouseDoor), "OnActivate")]
    internal static class HarunPairedDoorsPatch
    {
        static bool _syncing;
        static void Postfix(GPButtonHouseDoor __instance)
        {
            if (_syncing || !__instance || !ShipLoader.Boat || !__instance.transform.IsChildOf(ShipLoader.Boat.transform)) return;
            string n = __instance.name;
            if (n != "Xebec_Cabin_Door_S" && n != "Xebec_Cabin_Door_P") return;
            string otherName = (n == "Xebec_Cabin_Door_S") ? "Xebec_Cabin_Door_P" : "Xebec_Cabin_Door_S";
            var par = __instance.transform.parent; if (!par) return;
            var otherT = par.Find(otherName); if (!otherT) return;
            var other = otherT.GetComponent<GPButtonHouseDoor>();
            if (!other || other.IsOpen() == __instance.IsOpen()) return;
            _syncing = true;
            try { other.OnActivate(); }
            finally { _syncing = false; }
        }
    }

    /// When 'Shrouds: Port Only' is active, hide all starboard shroud/block/iron MeshRenderers without fighting
    /// BoatCustomParts.RefreshParts toggling mast GameObjects on/off.
    internal class HarunShroudSideSync : MonoBehaviour
    {
        public MeshRenderer[] stbdRenderers;
        void OnEnable() { Apply(false); }
        void OnDisable() { Apply(true); }
        void Start() { Apply(!gameObject.activeInHierarchy); }
        void Apply(bool showStbd)
        {
            if (stbdRenderers == null) return;
            foreach (var r in stbdRenderers) if (r) r.enabled = showStbd;
        }
    }

    /// When a polacca topmast is installed, hide only the lower polacca mast's masthead flag
    /// (keep its reef/rope_holder blocks active for sails mounted on the lower mast).
    internal class HarunTopmastVisualSync : MonoBehaviour
    {
        public Transform lowerPolacca;
        void OnEnable() { Apply(false); }
        void OnDisable() { Apply(true); }
        void Start() { Apply(!gameObject.activeInHierarchy); }
        void Apply(bool showLowerHead)
        {
            if (!lowerPolacca) return;
            foreach (Transform ch in lowerPolacca)
            {
                if (!ch) continue;
                if (ch.name == "Harun flag point" || ch.name.StartsWith("flag"))
                    ch.gameObject.SetActive(showLowerHead);
            }
        }
    }

    internal class HarunRudderReset : MonoBehaviour
    {
        Quaternion straight; bool have;
        void Awake() { straight = transform.localRotation; have = true; }
        void OnDisable()
        {
            if (!have) return;
            transform.localRotation = straight;
            var h = GetComponent<HingeJoint>(); if (h) { var sp = h.spring; sp.targetPosition = 0f; h.spring = sp; }
            var rb = GetComponent<Rigidbody>(); if (rb) { rb.angularVelocity = Vector3.zero; rb.velocity = Vector3.zero; }
        }
    }

    /// Anchor stow on beakhead/bulwark (ported from San Juan's SJGrapnelStow).
    /// Also keeps the anchor hanging straight nose-down in water (Sailwind's Anchor script forces com=(0.20,0,-0.20) = 45° tilt)
    /// and drops the anchor onto the seabed on a brand-new game so the ship stays put in the harbor.
    [DefaultExecutionOrder(1000)]
    internal class HarunAnchorStow : MonoBehaviour
    {
        public Transform point;
        public RopeControllerAnchor cable;
        public string hint = "hang on the beakhead";
        public bool Stowed { get; private set; }
        const float SnapDistance = 0.7f;
        static readonly Vector3 VerticalCom = new Vector3(0f, 0f, -0.80f);
        static readonly Vector3 VanillaCom = new Vector3(0.20f, 0f, -0.20f);
        Anchor an; Rigidbody body; ConfigurableJoint joint; CapsuleCollider col; float r0; bool wasHeld;
        bool loadedFromSave;
        bool newGameDropDone;
        float readyTimer;
        float lastGroundTouch = -10f;

        void Awake()
        {
            an = GetComponent<Anchor>(); body = GetComponent<Rigidbody>(); joint = GetComponent<ConfigurableJoint>();
            col = GetComponent<CapsuleCollider>(); r0 = col ? col.radius : 0.22f;
            if (body) body.centerOfMass = VerticalCom;
        }

        public void MarkLoaded() { loadedFromSave = true; }

        public void Stow()
        {
            if (!point) return;
            Stowed = true;
            if (joint) joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Free;
            transform.SetPositionAndRotation(point.position, point.rotation);
            if (body) { body.isKinematic = true; body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        }

        void Unstow()
        {
            Stowed = false;
            if (cable && joint)
            {
                float d = Vector3.Distance(cable.transform.position, transform.position);
                cable.currentLength = Mathf.Max(cable.currentLength, Mathf.InverseLerp(0f, cable.maxLength, d) + 0.01f);
                var lim = joint.linearLimit; lim.limit = Mathf.Lerp(0f, cable.maxLength, cable.currentLength); joint.linearLimit = lim;
            }
            if (joint) joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Limited;
            if (col) { col.isTrigger = false; col.radius = r0; }
        }

        void OnCollisionStay(Collision c)
        {
            if (!c.collider) return;
            if (c.collider.gameObject.layer == 14 || c.collider.tag == "Terrain" || c.collider.tag == "OceanBottom")
                lastGroundTouch = Time.time;
        }

        void Update()
        {
            if (newGameDropDone || !GameState.playing) return;
            if (loadedFromSave) { newGameDropDone = true; return; }
            readyTimer += Time.deltaTime;
            if (readyTimer < 1.0f) return;
            newGameDropDone = true;
            DropAnchorOnNewGame();
        }

        void DropAnchorOnNewGame()
        {
            if (!an || !cable || !joint || !body || an.IsSet() || an.held || cable.currentLength > 0.05f || cable.maxLength <= 1f)
                return;

            Stowed = false;
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Limited;
            if (col) { col.isTrigger = false; col.radius = r0; }
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;

            Vector3 origin = cable.transform.position;
            float maxDist = Mathf.Max(cable.maxLength, 30f);
            var hits = Physics.RaycastAll(origin, Vector3.down, maxDist, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            bool found = false;
            RaycastHit seabed = default(RaycastHit);
            foreach (var h in hits)
            {
                if (!h.collider) continue;
                if (h.transform == transform || h.transform.IsChildOf(transform)) continue;
                if (ShipLoader.Boat && (h.transform == ShipLoader.Boat.transform || h.transform.IsChildOf(ShipLoader.Boat.transform))) continue;
                if (h.collider.gameObject.layer == 14 || h.collider.tag == "Terrain" || h.collider.tag == "OceanBottom")
                {
                    seabed = h;
                    found = true;
                    break;
                }
            }

            if (found)
            {
                float depth = seabed.distance;
                float limit = Mathf.Clamp(Mathf.Max(depth + 2.5f, 10.5f), 10f, cable.maxLength * 0.9f);
                cable.currentLength = Mathf.Clamp01(limit / cable.maxLength);
                var lim = joint.linearLimit; lim.limit = limit; joint.linearLimit = lim;

                Vector3 dropPos = seabed.point + Vector3.up * 1.0f;
                Quaternion dropRot = Quaternion.LookRotation(Vector3.right, Vector3.up);
                transform.SetPositionAndRotation(dropPos, dropRot);
                body.isKinematic = false;
                body.position = dropPos;
                body.rotation = dropRot;
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.centerOfMass = VanillaCom;
                Physics.SyncTransforms();
                body.WakeUp();
                Plugin.Log.LogInfo("Harun anchor dropped at new game: depth=" + depth.ToString("F1") + "m limit=" + limit.ToString("F1") + "m hit=" + seabed.collider.name);
            }
            else
            {
                float limit = Mathf.Clamp(11.0f, 10f, cable.maxLength * 0.9f);
                cable.currentLength = Mathf.Clamp01(limit / cable.maxLength);
                var lim = joint.linearLimit; lim.limit = limit; joint.linearLimit = lim;
                body.isKinematic = false;
                body.WakeUp();
            }
        }

        void FixedUpdate()
        {
            bool held = an && an.held;
            if (Stowed && held) Unstow();
            else if (!Stowed && wasHeld && !held && point && !an.IsSet() && Off() < SnapDistance) Stow();
            wasHeld = held;

            if (body && !Stowed && !held && !an.IsSet())
            {
                bool onGround = (Time.time - lastGroundTouch) < 0.35f || body.drag > 100f;
                body.centerOfMass = onGround ? VanillaCom : VerticalCom;
            }

            if (!Stowed) return;
            if (body) body.isKinematic = true;
            if (col) { col.isTrigger = true; col.radius = r0; }
            if (body) { body.MovePosition(point.position); body.MoveRotation(point.rotation); }
        }

        void LateUpdate() { if (Stowed && point) transform.SetPositionAndRotation(point.position, point.rotation); }

        public bool Near { get { return an && !Stowed && point && an.held && !an.IsSet() && Off() < SnapDistance; } }

        public void StowIfAtPoint() { if (point && an && !an.IsSet() && Off() < 0.15f) Stow(); }

        float Off()
        {
            Vector3 c = col ? col.center : Vector3.zero;
            return Vector3.Distance(transform.TransformPoint(c), point.position + point.rotation * Vector3.Scale(c, transform.lossyScale));
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(SaveableObject), "Load")]
    internal static class HarunAnchorLoadPatch
    {
        static void Postfix(SaveableObject __instance)
        {
            if (!__instance) return;
            var st = __instance.GetComponent<HarunAnchorStow>();
            if (st)
            {
                st.MarkLoaded();
                st.StowIfAtPoint();
            }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(LookUI), "ShowHoldText")]
    internal static class HarunHookHint
    {
        static readonly HarmonyLib.AccessTools.FieldRef<LookUI, TextMesh> controls = HarmonyLib.AccessTools.FieldRefAccess<LookUI, TextMesh>("controlsText");
        static readonly MethodInfo showL = HarmonyLib.AccessTools.Method(typeof(LookUI), "ShowLicon");
        static void Postfix(LookUI __instance, PickupableItem item)
        {
            if (!item || !Settings.controlsTextEnabled) return;
            var st = item.GetComponent<HarunAnchorStow>();
            if (!st || !st.Near) return;
            controls(__instance).text = st.hint + "\n";
            showL.Invoke(__instance, null);
        }
    }

    /// Shares leftAngleWinch / rightAngleWinch across each polacca mast, its topmast, and its topgallant
    /// so one pair of square-sail brace winches controls all square sails across all 3 tiers.
    [HarmonyLib.HarmonyPatch(typeof(Mast), "UpdateControllerAttachments")]
    internal static class HarunSharedSquareWinchPatch
    {
        static void Postfix(Mast __instance)
        {
            if (!__instance || !__instance.transform.parent) return;
            string n = __instance.name;
            string prefix = null;
            if (n.StartsWith("mast ") && n.EndsWith("_polacca"))
                prefix = n.Substring(0, n.Length - "_polacca".Length);
            else if (n.StartsWith("mast ") && n.EndsWith("_topmast"))
                prefix = n.Substring(0, n.Length - "_topmast".Length);
            else if (n.StartsWith("mast ") && n.EndsWith("_topgallant"))
                prefix = n.Substring(0, n.Length - "_topgallant".Length);
            if (prefix == null) return;

            var parent = __instance.transform.parent;
            var polT = parent.Find(prefix + "_polacca");
            var topT = parent.Find(prefix + "_topmast");
            var tgT  = parent.Find(prefix + "_topgallant");
            if (!polT) return;
            var pol = polT.GetComponent<Mast>();
            var top = topT ? topT.GetComponent<Mast>() : null;
            var tg  = tgT  ? tgT.GetComponent<Mast>()  : null;
            if (!pol || pol.leftAngleWinch == null || pol.leftAngleWinch.Length == 0
                || pol.rightAngleWinch == null || pol.rightAngleWinch.Length == 0) return;

            var winL = pol.leftAngleWinch[0];
            var winR = pol.rightAngleWinch[0];
            if (!winL || !winR) return;

            // Collect lowest square sail from each tier in bottom-to-top order
            var chain = new List<GameObject>(3);
            var polSq = LowestSquare(pol); if (polSq != null) chain.Add(polSq);
            var topSq = LowestSquare(top); if (topSq != null) chain.Add(topSq);
            var tgSq  = LowestSquare(tg);  if (tgSq  != null) chain.Add(tgSq);

            if (chain.Count > 0)
            {
                var lowest = chain[0];
                var mir0 = lowest.GetComponent<SquareTopsailAngleMirror>();
                if (mir0) UnityEngine.Object.Destroy(mir0);
                var sc = lowest.GetComponent<SailConnections>();
                if (sc && sc.angleControllerLeft && sc.angleControllerRight)
                {
                    winL.AttachToController(sc.angleControllerLeft);
                    winR.AttachToController(sc.angleControllerRight);
                }
                for (int i = 1; i < chain.Count; i++)
                {
                    var mir = chain[i].GetComponent<SquareTopsailAngleMirror>();
                    if (!mir) mir = chain[i].AddComponent<SquareTopsailAngleMirror>();
                    mir.sailBelow = chain[i - 1].GetComponent<HingeJoint>();
                }
            }
            else
            {
                winL.rope = null;
                winR.rope = null;
            }
            winL.ShowWinch(winL.rope != null);
            winR.ShowWinch(winR.rope != null);
        }

        static GameObject LowestSquare(Mast m)
        {
            if (m == null || m.sails == null) return null;
            foreach (var go in m.sails)
            {
                if (!go) continue;
                var s = go.GetComponent<Sail>();
                if (s && s.squareSail) return go;
            }
            return null;
        }
    }
}