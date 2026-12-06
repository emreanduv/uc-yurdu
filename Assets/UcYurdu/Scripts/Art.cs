using System.Collections.Generic;
using UnityEngine;

namespace UcYurdu
{
    // Materials, shared meshes and the procedural buildings/props of the frontier village.
    public static class Art
    {
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Material> tints = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        public static Material M(string n)
        {
            if (mats.TryGetValue(n, out var m)) return m;
            m = Resources.Load<Material>("Mats/" + n);
            if (m == null) { Debug.LogWarning("UY missing mat " + n); m = Resources.Load<Material>("Mats/Flat"); }
            mats[n] = m; return m;
        }

        public static Material Tint(string n, Color c)
        {
            string k = n + ColorUtility.ToHtmlStringRGBA(c);
            if (tints.TryGetValue(k, out var m)) return m;
            m = new Material(M(n)); m.SetColor("_BaseColor", c);
            tints[k] = m; return m;
        }

        public static Mesh Cached(string key, System.Func<Mesh> make)
        {
            if (meshes.TryGetValue(key, out var m)) return m;
            m = make(); m.name = key; meshes[key] = m; return m;
        }

        public static GameObject Part(Transform parent, Mesh mesh, Material m, Vector3 pos, Vector3 euler = default, bool shadows = true)
        {
            var g = new GameObject(mesh.name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localEulerAngles = euler;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        public static GameObject Box(Transform p, Vector3 pos, Vector3 size, Material m, Vector3 euler = default, float tile = 1.5f)
            => Part(p, Cached("box" + size + tile, () => MeshGen.Box(size, tile)), m, pos, euler);

        public static GameObject Cyl(Transform p, Vector3 pos, float r0, float r1, float h, Material m, int seg = 20, float tile = 1.5f, Vector3 euler = default)
            => Part(p, Cached("cyl" + r0 + "_" + r1 + "_" + h + "_" + seg + "_" + tile, () => MeshGen.Cylinder(r0, r1, h, seg, tile)), m, pos, euler);

        public static GameObject Cone(Transform p, Vector3 pos, float r, float h, Material m, int seg = 24, float tile = 1.5f, float sag = 0f)
            => Part(p, Cached("cone" + r + "_" + h + "_" + seg + "_" + sag, () => MeshGen.Cone(r, h, seg, tile, sag)), m, pos);

        public static GameObject Ball(Transform p, Vector3 pos, float r, Material m)
        {
            var prof = new Vector2[9];
            for (int i = 0; i < 9; i++) { float a = -Mathf.PI / 2 + Mathf.PI * i / 8f; prof[i] = new Vector2(Mathf.Max(0.001f, Mathf.Cos(a) * r), Mathf.Sin(a) * r); }
            return Part(p, Cached("ball" + r, () => MeshGen.Lathe(prof, 14, 1f)), m, pos);
        }

        // Places a Poly Haven prop scaled to `size` metres across, resting on the ground.
        public static GameObject Nature(string name, Transform parent, Vector3 pos, float size, float yaw)
        {
            var pf = Resources.Load<GameObject>("Nature/" + name);
            if (pf == null) return null;
            var g = Object.Instantiate(pf, parent);
            g.transform.position = pos; g.transform.rotation = Quaternion.Euler(0, yaw, 0); g.transform.localScale = Vector3.one;
            var rs = g.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return g;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float k = size / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
            g.transform.localScale = Vector3.one * k;
            float bottom = (b.min.y - pos.y) * k;
            g.transform.position = pos - Vector3.up * bottom;
            g.isStatic = true;
            return g;
        }

        // ---------------- nature ----------------
        public static GameObject Conifer(Transform p, Vector3 pos, float h, int variant)
        {
            var root = new GameObject("tree"); root.transform.SetParent(p, false); root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0, variant * 47f, 0);
            Cyl(root.transform, Vector3.zero, 0.22f * h / 8f, 0.12f * h / 8f, h * 0.35f, M("Bark"), 8, 1f);
            var crown = Cached("conifer" + variant, () => MeshGen.Conifer(8f, 2.4f + (variant % 3) * 0.25f, 100 + variant));
            var c = Part(root.transform, crown, variant % 2 == 0 ? M("Needles") : M("NeedlesDark"), Vector3.zero);
            c.transform.localScale = Vector3.one * (h / 8f);
            root.isStatic = true;
            return root;
        }

        public static GameObject FairyChimney(Transform p, Vector3 pos, float s, int seed)
        {
            var root = new GameObject("peribacasi"); root.transform.SetParent(p, false); root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0, seed * 63f, 0);
            var body = new[] { new Vector2(0.001f, 0), new Vector2(1.05f, 0), new Vector2(0.95f, 0.5f), new Vector2(0.72f, 1.3f), new Vector2(0.52f, 2.2f), new Vector2(0.36f, 2.9f), new Vector2(0.3f, 3.15f), new Vector2(0.001f, 3.16f) };
            var bm = MeshGen.Lathe(body, 22, 1.2f, 0.22f, seed);
            var g = Part(root.transform, bm, M("Tuff"), Vector3.zero); g.transform.localScale = Vector3.one * s;
            var cap = new[] { new Vector2(0.001f, 0), new Vector2(0.38f, 0), new Vector2(0.55f, 0.12f), new Vector2(0.52f, 0.3f), new Vector2(0.35f, 0.45f), new Vector2(0.001f, 0.5f) };
            var cm = MeshGen.Lathe(cap, 18, 0.8f, 0.25f, seed + 7);
            var c = Part(root.transform, cm, M("TuffCap"), new Vector3(0, 3.1f * s, 0)); c.transform.localScale = Vector3.one * s;
            if (seed % 3 == 0)
            {
                var win = Box(root.transform, new Vector3(0, 1.4f * s, -0.72f * s), new Vector3(0.28f * s, 0.42f * s, 0.2f * s), Tint("Flat", new Color(0.12f, 0.08f, 0.05f)));
                win.transform.localRotation = Quaternion.identity;
            }
            root.isStatic = true;
            return root;
        }

        // ---------------- props ----------------
        public static void Tug(Transform p, Vector3 pos, float h)
        {
            Cyl(p, pos, 0.05f, 0.04f, h, M("Wood"), 8);
            Ball(p, pos + Vector3.up * (h + 0.1f), 0.12f, M("Gold"));
            var hair = Cone(p, pos + Vector3.up * (h - 0.75f), 0.18f, 0.75f, M("Hair"), 10);
            hair.AddComponent<Sway>().amount = 6f;
            var flag = Box(p, pos + new Vector3(0.42f, h - 0.25f, 0), new Vector3(0.8f, 0.42f, 0.02f), M("ClothRed"));
            flag.AddComponent<Sway>().amount = 10f;
        }

        public static GameObject Coin(Transform p)
        {
            var g = new GameObject("coin"); g.transform.SetParent(p, false);
            var disc = Cyl(g.transform, new Vector3(0, -0.03f, 0), 0.34f, 0.34f, 0.07f, M("Gold"), 20, 1f, Vector3.zero);
            disc.transform.localRotation = Quaternion.Euler(90, 0, 0);
            disc.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var halo = Part(g.transform, Cached("haloq", () => Billboard.QuadMesh()), Tint("FxAdd", new Color(1f, 0.75f, 0.3f, 0.55f)), Vector3.zero, default, false);
            halo.transform.localScale = Vector3.one * 1.7f; halo.AddComponent<Billboard>();
            return g;
        }

        // Soft coloured glow on the ground under a unit, so friend and foe read at a glance.
        public static GameObject Glow(Transform p, Color c, float size)
        {
            var g = Part(p, Cached("glowq", () => MeshGen.Quad(1f, 1f)), Tint("FxAdd", c), new Vector3(0, 0.04f, 0), default, false);
            g.transform.localScale = new Vector3(size, 1, size);
            return g;
        }

        public static GameObject FlatCoin(Transform p, Vector3 pos, float r)
        {
            var g = new GameObject("flatcoin"); g.transform.SetParent(p, false); g.transform.localPosition = pos;
            Cyl(g.transform, Vector3.zero, r, r, 0.06f, M("Gold"), 22, 1f);
            Cyl(g.transform, new Vector3(0, 0.06f, 0), r * 0.62f, r * 0.62f, 0.02f, Tint("Gold", new Color(0.85f, 0.55f, 0.15f)), 22, 1f);
            var halo = Glow(g.transform, new Color(1f, 0.75f, 0.3f, 0.6f), r * 4f); halo.transform.localPosition = new Vector3(0, -0.02f, 0);
            return g;
        }

        public static GameObject Arrow(Transform p)
        {
            var g = new GameObject("arrow"); g.transform.SetParent(p, false);
            var shaft = Cyl(g.transform, new Vector3(0, 0, -0.45f), 0.018f, 0.018f, 0.9f, M("Wood"), 6, 1f, new Vector3(90, 0, 0));
            shaft.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var tip = Cone(g.transform, Vector3.zero, 0.04f, 0.14f, M("Iron"), 6);
            tip.transform.localPosition = new Vector3(0, 0, 0.45f); tip.transform.localRotation = Quaternion.Euler(90, 0, 0);
            Box(g.transform, new Vector3(0, 0.03f, -0.4f), new Vector3(0.005f, 0.06f, 0.14f), M("Cloth"));
            Box(g.transform, new Vector3(0.03f, 0, -0.4f), new Vector3(0.06f, 0.005f, 0.14f), M("Cloth"));
            var tr = g.AddComponent<TrailRenderer>();
            tr.time = 0.18f; tr.startWidth = 0.08f; tr.endWidth = 0f; tr.material = M("FxAdd");
            tr.startColor = new Color(1f, 0.92f, 0.7f, 0.6f); tr.endColor = new Color(1f, 0.9f, 0.6f, 0f);
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        public static GameObject Bow(Transform p)
        {
            var g = new GameObject("bow"); g.transform.SetParent(p, false);
            var wood = M("Wood");
            for (int i = -3; i <= 3; i++)
            {
                float a = i / 3f * 1.0f;
                var seg = Box(g.transform, new Vector3(0, Mathf.Sin(a) * 0.55f, -Mathf.Cos(a) * 0.22f + 0.22f), new Vector3(0.035f, 0.2f, 0.035f), wood, new Vector3(-a * Mathf.Rad2Deg, 0, 0));
                seg.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Box(g.transform, new Vector3(0, 0, -0.0f), new Vector3(0.006f, 1.02f, 0.006f), Tint("Flat", new Color(0.95f, 0.92f, 0.85f)));
            return g;
        }

        public static GameObject Sword(Transform p)
        {
            var g = new GameObject("sword"); g.transform.SetParent(p, false);
            Box(g.transform, new Vector3(0, 0, 0.45f), new Vector3(0.05f, 0.012f, 0.75f), M("Iron"));
            Box(g.transform, new Vector3(0, 0, 0.06f), new Vector3(0.2f, 0.03f, 0.03f), M("Gold"));
            Box(g.transform, new Vector3(0, 0, -0.04f), new Vector3(0.035f, 0.035f, 0.16f), M("Wood"));
            return g;
        }

        public static GameObject Sign(Transform p, Vector3 pos, Font font)
        {
            var g = new GameObject("sign"); g.transform.SetParent(p, false); g.transform.position = pos;
            Cyl(g.transform, new Vector3(-1.1f, 0, 0), 0.07f, 0.06f, 1.6f, M("Wood"), 8);
            Cyl(g.transform, new Vector3(1.1f, 0, 0), 0.07f, 0.06f, 1.6f, M("Wood"), 8);
            Box(g.transform, new Vector3(0, 1.45f, 0), new Vector3(2.8f, 0.85f, 0.1f), M("Planks"));
            WorldText(g.transform, "Mr. Anduv!", new Vector3(0, 1.45f, -0.07f), Quaternion.Euler(0, 0, 0), 0.9f, new Color(1f, 0.9f, 0.6f), font);
            return g;
        }

        public static UnityEngine.UI.Text WorldText(Transform p, string s, Vector3 localPos, Quaternion localRot, float height, Color c, Font font)
        {
            var go = new GameObject("wtext", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(p, false);
            var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(600, 160);
            rt.localPosition = localPos; rt.localRotation = localRot; rt.localScale = Vector3.one * (height / 160f);
            var tgo = new GameObject("t", typeof(RectTransform)); tgo.transform.SetParent(go.transform, false);
            var t = tgo.AddComponent<UnityEngine.UI.Text>(); t.font = font; t.text = s; t.fontSize = 110; t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter; t.color = c; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var trt = (RectTransform)tgo.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            var sh = tgo.AddComponent<UnityEngine.UI.Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.7f); sh.effectDistance = new Vector2(4, -4);
            return t;
        }

        public static GameObject Balloon(Transform p, Vector3 pos, string mat, Font font, string label)
        {
            var g = new GameObject("balloon"); g.transform.SetParent(p, false); g.transform.position = pos;
            var prof = new[] { new Vector2(0.001f, 0), new Vector2(0.45f, 0.05f), new Vector2(1.2f, 1.1f), new Vector2(2.05f, 2.6f), new Vector2(2.3f, 3.6f), new Vector2(2.1f, 4.6f), new Vector2(1.4f, 5.4f), new Vector2(0.001f, 5.7f) };
            Part(g.transform, Cached("balloon", () => MeshGen.Lathe(prof, 24, 1.5f)), M(mat), new Vector3(0, 1.4f, 0));
            Box(g.transform, new Vector3(0, 0, 0), new Vector3(0.9f, 0.6f, 0.9f), M("Planks"));
            for (int i = 0; i < 4; i++)
            {
                var a = i * 90f + 45f; var d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                var rope = Box(g.transform, d * 0.4f + Vector3.up * 0.75f, new Vector3(0.02f, 1.0f, 0.02f), M("Wood"));
                rope.transform.localRotation = Quaternion.LookRotation(d) * Quaternion.Euler(-12, 0, 0);
            }
            if (label != null)
            {
                for (int i = 0; i < 2; i++)
                    WorldText(g.transform, label, new Vector3(0, 4.2f, i == 0 ? -2.32f : 2.32f), Quaternion.Euler(0, i == 0 ? 0 : 180, 0), 0.9f, new Color(1f, 0.96f, 0.85f), font);
            }
            return g;
        }
    }

    // Faces the camera (halos, health bars).
    public class Billboard : MonoBehaviour
    {
        public static Mesh QuadMesh()
        {
            var m = new Mesh();
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        void LateUpdate() { var c = Camera.main; if (c != null) transform.rotation = c.transform.rotation; }
    }

    // Gentle wind motion for flags, horse-tail standards and pennants.
    public class Sway : MonoBehaviour
    {
        public float amount = 8f, speed = 2.2f; Quaternion baseRot; float ph;
        void Start() { baseRot = transform.localRotation; ph = Random.value * 10f; }
        void Update() { transform.localRotation = baseRot * Quaternion.Euler(0, Mathf.Sin(Time.time * speed + ph) * amount, Mathf.Sin(Time.time * speed * 1.3f + ph) * amount * 0.4f); }
    }

    // Constant rotation around a local axis (windmill sails).
    public class Spin : MonoBehaviour
    {
        public Vector3 axis = Vector3.forward; public float speed = 40f;
        void Update() { transform.Rotate(axis, speed * Time.deltaTime, Space.Self); }
    }
}
