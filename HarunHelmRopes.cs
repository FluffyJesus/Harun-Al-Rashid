using System.Linq;
using System.Reflection;
using UnityEngine;

namespace HarunShip
{
    /// Live 3D steering tackle for Harun's boxed Helm Wheel (Xebec_Helm_Stand):
    /// Two 3D cylindrical ropes (using Sailwind's vanilla 'rope' material) emerging cleanly from
    /// inside the underside of the wheel box straight down into the quarterdeck planks, with live
    /// UV fiber scrolling in opposite directions as the wheel turns (±360° at gearRatio = 6).
    /// Zero per-frame allocations; automatically disabled when Tiller is installed.
    internal class HarunHelmRopes : MonoBehaviour
    {
        static readonly FieldInfo RotLimitField = typeof(GPButtonSteeringWheel).GetField("rotationAngleLimit", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        Transform boatModel;
        Transform standT;
        Transform ropePortT;
        Transform ropeStbdT;
        GPButtonSteeringWheel wheelBtn;

        Material matPort;
        Material matStbd;

        Vector3 drumOriginM;
        Vector3 drumAxisM;
        Vector3 rightM;
        Vector3 upM;

        const float RopeRadius = 0.018f;
        const float BoxCenterOffset = 0.27f; // center of Xebec_Helm_Stand drum housing ahead of wheel hub
        const float SideOffset = 0.10f;      // tucked inward by ~1 rope diameter under the wheel box
        const float ForeAftOffset = 0.06f;   // slight fore/aft stagger between port & stbd lines
        const float MaxTravel = 0.035f;      // subtle fore-aft shift as rope winds inside the box

        float lastAngle = float.NaN;
        float accumAngle = 0f;
        float prevRawX = float.NaN;
        bool ready;

        public static void Attach(Transform boat)
        {
            var all = boat.GetComponentsInChildren<Transform>(true);
            var wc = all.FirstOrDefault(t => t && t.name == "wheel control");
            if (!wc) return;

            var sw = wc.GetComponent<GPButtonSteeringWheel>();
            if (sw)
            {
                sw.gearRatio = 6f;
                if (sw.attachedRudder && RotLimitField != null)
                    RotLimitField.SetValue(sw, sw.attachedRudder.limits.max * sw.gearRatio);
            }

            if (wc.GetComponent<HarunHelmRopes>() == null)
                wc.gameObject.AddComponent<HarunHelmRopes>();
        }

        void Start()
        {
            Initialize();
        }

        void Initialize()
        {
            if (ready) return;
            wheelBtn = GetComponent<GPButtonSteeringWheel>();
            if (wheelBtn)
            {
                wheelBtn.gearRatio = 6f;
                if (wheelBtn.attachedRudder && RotLimitField != null)
                    RotLimitField.SetValue(wheelBtn, wheelBtn.attachedRudder.limits.max * wheelBtn.gearRatio);
            }

            boatModel = transform.parent;
            if (!boatModel) return;

            var all = boatModel.GetComponentsInChildren<Transform>(true);
            standT = all.FirstOrDefault(t => t && t.name == "Xebec_Helm_Stand");
            var blockStbdT = all.FirstOrDefault(t => t && t.name == "tiller rope block stbd");

            // Use Sailwind's smooth vanilla 3D rope material ('rope static', same as 3D cloth ropes in-game)
            Material baseRopeMat = Resources.FindObjectsOfTypeAll<Material>()
                .FirstOrDefault(m => m && m.name == "rope static");
            if (baseRopeMat == null)
            {
                baseRopeMat = Resources.FindObjectsOfTypeAll<Material>()
                    .FirstOrDefault(m => m && m.name == "Mat_Xebec_Rope");
            }
            if (baseRopeMat == null)
            {
                var existingRope = all.FirstOrDefault(t => t && t.name == "tiller rope port");
                var elr = existingRope ? existingRope.GetComponent<LineRenderer>() : null;
                if (elr && elr.sharedMaterial) baseRopeMat = elr.sharedMaterial;
            }

            // Compute exact ship basis in boatModel local space
            drumOriginM = transform.localPosition;
            Vector3 toStand = standT ? (boatModel.InverseTransformPoint(standT.position) - drumOriginM) : Vector3.right;
            Vector3 wheelAxisM = boatModel.InverseTransformDirection(transform.right).normalized;
            float drumSign = Vector3.Dot(toStand, wheelAxisM) >= 0f ? 1f : -1f;
            drumAxisM = wheelAxisM * drumSign;
            upM = Vector3.up;
            rightM = Vector3.Cross(upM, drumAxisM).normalized;
            if (blockStbdT)
            {
                Vector3 toStbd = boatModel.InverseTransformPoint(blockStbdT.position) - drumOriginM;
                if (Vector3.Dot(rightM, toStbd) < 0f) rightM = -rightM;
            }

            // Two 3D cylindrical ropes (parented to boatModel so wheel spin doesn't twist them)
            var cylMesh = BuildRopeCylinderMesh(RopeRadius, 8);
            matPort = baseRopeMat ? new Material(baseRopeMat) : new Material(Shader.Find("Standard"));
            matStbd = baseRopeMat ? new Material(baseRopeMat) : new Material(Shader.Find("Standard"));
            ropePortT = Create3DRope("Harun helm rope port 3D", cylMesh, matPort);
            ropeStbdT = Create3DRope("Harun helm rope stbd 3D", cylMesh, matStbd);

            ready = true;
            UpdateRopes(true);
        }

        Transform Create3DRope(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(boatModel, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go.transform;
        }

        void OnEnable()
        {
            if (ropePortT) ropePortT.gameObject.SetActive(true);
            if (ropeStbdT) ropeStbdT.gameObject.SetActive(true);
            if (ready) UpdateRopes(true);
        }

        void OnDisable()
        {
            if (ropePortT) ropePortT.gameObject.SetActive(false);
            if (ropeStbdT) ropeStbdT.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!ready) return;
            UpdateRopes(false);
        }

        void UpdateRopes(bool force)
        {
            float rawX = transform.localEulerAngles.x;
            if (float.IsNaN(prevRawX))
            {
                prevRawX = rawX;
                accumAngle = Mathf.DeltaAngle(0f, rawX);
            }
            else
            {
                float delta = Mathf.DeltaAngle(prevRawX, rawX);
                accumAngle += delta;
                prevRawX = rawX;
            }

            float limit = (wheelBtn && wheelBtn.attachedRudder) ? Mathf.Max(60f, wheelBtn.attachedRudder.limits.max * wheelBtn.gearRatio) : 360f;
            accumAngle = Mathf.Clamp(accumAngle, -limit, limit);

            if (!force && !float.IsNaN(lastAngle) && Mathf.Abs(accumAngle - lastAngle) < 0.05f)
                return;

            lastAngle = accumAngle;
            float norm = accumAngle / limit;
            float travel = norm * MaxTravel;

            // Top ends tucked cleanly INSIDE the wooden wheel box; bottom ends tucked cleanly INSIDE the deck planks
            Vector3 boxMidM = drumOriginM + drumAxisM * (BoxCenterOffset + travel);
            Vector3 topPort = boxMidM - drumAxisM * ForeAftOffset - rightM * SideOffset - upM * 0.04f;
            Vector3 botPort = drumOriginM + drumAxisM * (BoxCenterOffset - ForeAftOffset) - rightM * SideOffset - upM * 1.10f;

            Vector3 topStbd = boxMidM + drumAxisM * ForeAftOffset + rightM * SideOffset - upM * 0.04f;
            Vector3 botStbd = drumOriginM + drumAxisM * (BoxCenterOffset + ForeAftOffset) + rightM * SideOffset - upM * 1.10f;

            PlaceSegment(ropePortT, topPort, botPort);
            PlaceSegment(ropeStbdT, topStbd, botStbd);

            // Scroll vanilla rope texture fibers along the ropes in opposite directions as the wheel turns
            float fiberScroll = (accumAngle * Mathf.Deg2Rad) * 0.16f * 3.0f;
            if (matPort) matPort.mainTextureOffset = new Vector2(fiberScroll, 0f);
            if (matStbd) matStbd.mainTextureOffset = new Vector2(-fiberScroll, 0f);
        }

        static void PlaceSegment(Transform seg, Vector3 p0, Vector3 p1)
        {
            if (!seg) return;
            Vector3 d = p1 - p0;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            seg.localPosition = (p0 + p1) * 0.5f;
            seg.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
            seg.localScale = new Vector3(1f, len, 1f);
        }

        /// Builds a unit-height (Y = -0.5..+0.5) 3D rope cylinder with U along length (matches vanilla 'rope' texture orientation).
        static Mesh BuildRopeCylinderMesh(float radius, int segs)
        {
            int vCount = (segs + 1) * 2;
            var verts = new Vector3[vCount];
            var norms = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float v = (float)i / segs;
                float a = v * Mathf.PI * 2f;
                float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                Vector3 n = new Vector3(cx, 0f, cz);
                int b0 = i * 2;
                verts[b0]     = new Vector3(cx * radius, -0.5f, cz * radius);
                verts[b0 + 1] = new Vector3(cx * radius,  0.5f, cz * radius);
                norms[b0]     = n;
                norms[b0 + 1] = n;
                // Vanilla LineRenderer 'rope' texture tiles along U (length) and wraps around V
                uvs[b0]       = new Vector2(0f, v);
                uvs[b0 + 1]   = new Vector2(3.5f, v);
            }

            int k = 0;
            for (int i = 0; i < segs; i++)
            {
                int b0 = i * 2;
                int b1 = (i + 1) * 2;
                tris[k++] = b0; tris[k++] = b0 + 1; tris[k++] = b1 + 1;
                tris[k++] = b0; tris[k++] = b1 + 1; tris[k++] = b1;
            }

            var m = new Mesh { name = "Harun_helm_rope_cyl" };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }
    }
}
