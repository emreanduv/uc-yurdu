using UnityEngine;

namespace UcYurdu
{
    // Procedural frontier buildings in real materials (stone, plaster, felt, thatch, turquoise tile).
    public static class Buildings
    {
        public class Info { public float radius, hp, range, dmg, rate, shotHeight; public int incomeAmt; public float incomeEvery; }

        public static Info Stats(string type)
        {
            switch (type)
            {
                case "otag": return new Info { radius = 3.0f, hp = 60, incomeAmt = 1, incomeEvery = 6f, shotHeight = 0 };
                case "mill": return new Info { radius = 1.7f, hp = 22, incomeAmt = 1, incomeEvery = 4f };
                case "tower": return new Info { radius = 1.5f, hp = 28, range = 12f, dmg = 1, rate = 0.85f, shotHeight = 6.3f };
                case "burc": return new Info { radius = 2.0f, hp = 50, range = 14f, dmg = 2, rate = 0.7f, shotHeight = 7.6f };
                case "smith": return new Info { radius = 2.4f, hp = 22 };
                case "oba": return new Info { radius = 2.6f, hp = 28 };
                case "kerv": return new Info { radius = 4.2f, hp = 45, incomeAmt = 2, incomeEvery = 5f };
            }
            return new Info { radius = 2f, hp = 20 };
        }

        public static GameObject Make(string type, Transform parent, Vector3 pos, out Transform archerSpot)
        {
            archerSpot = null;
            var root = new GameObject(type); root.transform.SetParent(parent, false); root.transform.position = pos;
            var t = root.transform;
            switch (type)
            {
                case "otag": Otag(t, 1f); break;
                case "tower": archerSpot = Tower(t, false); break;
                case "burc": archerSpot = Tower(t, true); break;
                case "mill": Mill(t); break;
                case "smith": Smith(t); break;
                case "oba": Oba(t); break;
                case "kerv": Kerv(t); break;
            }
            return root;
        }

        static void Otag(Transform t, float s)
        {
            float r = 2.6f * s, h = 2.2f * s;
            Art.Cyl(t, Vector3.zero, r, r, h, Art.M("Cloth"), 32, 1.2f);
            Art.Cyl(t, new Vector3(0, 1.45f * s, 0), r + 0.03f, r + 0.03f, 0.38f * s, Art.M("ClothRed"), 32, 1.2f);
            Art.Cyl(t, new Vector3(0, 0.25f * s, 0), r + 0.03f, r + 0.03f, 0.14f * s, Art.M("ClothTq"), 32, 1.2f);
            // gold ornaments along the red band
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                var d = Art.Box(t, new Vector3(Mathf.Cos(a) * (r + 0.07f), 1.64f * s, Mathf.Sin(a) * (r + 0.07f)), new Vector3(0.16f, 0.16f, 0.04f) * s, Art.M("Gold"));
                d.transform.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))) * Quaternion.Euler(0, 0, 45);
            }
            // roof
            Art.Cone(t, new Vector3(0, h, 0), r + 0.45f * s, 2.7f * s, Art.M("ClothRed"), 32, 1.2f, 0.35f * s);
            Art.Cyl(t, new Vector3(0, h - 0.04f, 0), r + 0.47f * s, r + 0.47f * s, 0.12f * s, Art.M("Gold"), 32);
            // roof ribs
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * 360f;
                var rib = Art.Box(t, Vector3.zero, new Vector3(0.07f, 0.05f, 3.3f) * s, Art.M("Cloth"));
                rib.transform.localRotation = Quaternion.Euler(0, a, 0) * Quaternion.Euler(-37f, 0, 0);
                rib.transform.localPosition = Quaternion.Euler(0, a, 0) * new Vector3(0, h + 1.25f * s, 1.5f * s);
            }
            // door facing the camera (south)
            Art.Box(t, new Vector3(0, 0.95f * s, -r + 0.05f), new Vector3(1.3f, 1.9f, 0.3f) * s, Art.Tint("Flat", new Color(0.09f, 0.05f, 0.03f)));
            Art.Box(t, new Vector3(-0.62f * s, 0.95f * s, -r - 0.08f), new Vector3(0.3f, 1.95f, 0.06f) * s, Art.M("ClothRed"));
            Art.Box(t, new Vector3(0.62f * s, 0.95f * s, -r - 0.08f), new Vector3(0.3f, 1.95f, 0.06f) * s, Art.M("ClothRed"));
            var warm = new GameObject("doorLight").AddComponent<Light>(); warm.transform.SetParent(t, false);
            warm.type = LightType.Point; warm.range = 3.2f * s; warm.intensity = 2.2f; warm.color = new Color(1f, 0.6f, 0.3f); warm.transform.localPosition = new Vector3(0, 0.9f * s, -r - 0.6f);
            Art.Ball(t, new Vector3(0, h + 2.65f * s, 0), 0.2f * s, Art.M("Gold"));
            Art.Tug(t, new Vector3(0, h + 2.75f * s, 0), 2.0f * s);
        }

        static Transform Tower(Transform t, bool big)
        {
            float r0 = big ? 1.8f : 1.35f, r1 = big ? 1.6f : 1.18f, h = big ? 6.4f : 5.2f;
            Art.Cyl(t, Vector3.zero, r0 + 0.2f, r0 + 0.1f, 0.6f, Art.M("Rock"), 20, 1.6f);
            Art.Cyl(t, Vector3.zero, r0, r1, h, Art.M("Stone"), 24, 2.4f);
            Art.Box(t, new Vector3(0, h * 0.55f, -r1 - 0.02f), new Vector3(0.28f, 0.6f, 0.14f), Art.Tint("Flat", new Color(0.08f, 0.06f, 0.05f)));
            Art.Box(t, new Vector3(0, 1.0f, -r0 - 0.02f), new Vector3(0.8f, 1.6f, 0.14f), Art.M("Planks"));
            Art.Cyl(t, new Vector3(0, h, 0), r1 + 0.35f, r1 + 0.35f, 0.25f, Art.M("Planks"), 24);
            int n = big ? 14 : 10;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                var c = Art.Box(t, new Vector3(Mathf.Cos(a) * (r1 + 0.22f), h + 0.5f, Mathf.Sin(a) * (r1 + 0.22f)), new Vector3(0.42f, 0.55f, 0.3f), Art.M("Stone"));
                c.transform.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)));
            }
            for (int i = 0; i < 4; i++)
            {
                float a = (i + 0.5f) / 4f * Mathf.PI * 2f;
                Art.Cyl(t, new Vector3(Mathf.Cos(a) * (r1 - 0.1f), h + 0.25f, Mathf.Sin(a) * (r1 - 0.1f)), 0.08f, 0.08f, 1.35f, Art.M("Wood"), 8);
            }
            float rh = big ? 2.7f : 2.2f;
            Art.Cone(t, new Vector3(0, h + 1.55f, 0), r1 + 0.75f, rh, Art.M("RoofTq"), 24, 1.2f, 0.15f);
            Art.Ball(t, new Vector3(0, h + 1.55f + rh + 0.05f, 0), big ? 0.18f : 0.13f, Art.M("Gold"));
            if (big) Art.Tug(t, new Vector3(0, h + 1.55f + rh + 0.1f, 0), 1.6f);
            var spot = new GameObject("archer").transform; spot.SetParent(t, false); spot.localPosition = new Vector3(0, h + 0.13f, -0.35f);
            return spot;
        }

        static void Mill(Transform t)
        {
            var body = new[] { new Vector2(0.001f, 0), new Vector2(1.6f, 0), new Vector2(1.58f, 0.3f), new Vector2(1.3f, 5f), new Vector2(0.001f, 5.001f) };
            Art.Part(t, Art.Cached("millbody", () => MeshGen.Lathe(body, 24, 2f)), Art.M("Plaster"), Vector3.zero);
            Art.Box(t, new Vector3(0, 0.85f, -1.55f), new Vector3(0.85f, 1.7f, 0.2f), Art.M("Planks"));
            Art.Box(t, new Vector3(0.6f, 3.1f, -1.38f), new Vector3(0.32f, 0.42f, 0.14f), Art.Tint("Flat", new Color(0.07f, 0.05f, 0.04f)));
            Art.Cone(t, new Vector3(0, 4.95f, 0), 1.62f, 1.7f, Art.M("Thatch"), 24, 1.2f, 0.12f);
            var hub = new GameObject("hub").transform; hub.SetParent(t, false); hub.localPosition = new Vector3(0, 4.75f, -1.55f);
            Art.Cyl(hub, Vector3.zero, 0.16f, 0.16f, 0.5f, Art.M("Wood"), 10, 1f, new Vector3(90, 0, 0)).transform.localPosition = new Vector3(0, 0, -0.35f);
            for (int i = 0; i < 6; i++)
            {
                var arm = new GameObject("arm").transform; arm.SetParent(hub, false); arm.localRotation = Quaternion.Euler(0, 0, i * 60f);
                Art.Box(arm, new Vector3(0, 2.0f, -0.3f), new Vector3(0.1f, 4.0f, 0.08f), Art.M("Wood"));
                Art.Box(arm, new Vector3(0.36f, 2.4f, -0.27f), new Vector3(0.62f, 2.8f, 0.02f), Art.M("Cloth"));
            }
            hub.gameObject.AddComponent<Spin>().speed = 55f;
        }

        static void Smith(Transform t)
        {
            Art.Box(t, new Vector3(0, 1.2f, 0), new Vector3(4.2f, 2.4f, 3.2f), Art.M("Planks"));
            // gable roof (ridge along X)
            var l = Art.Box(t, new Vector3(0, 3.05f, -0.85f), new Vector3(4.8f, 0.22f, 2.25f), Art.M("Thatch")); l.transform.localRotation = Quaternion.Euler(-34f, 0, 0);
            var r = Art.Box(t, new Vector3(0, 3.05f, 0.85f), new Vector3(4.8f, 0.22f, 2.25f), Art.M("Thatch")); r.transform.localRotation = Quaternion.Euler(34f, 0, 0);
            Art.Box(t, new Vector3(-2.05f, 2.85f, 0), new Vector3(0.1f, 1.0f, 2.6f), Art.M("Planks"));
            Art.Box(t, new Vector3(2.05f, 2.85f, 0), new Vector3(0.1f, 1.0f, 2.6f), Art.M("Planks"));
            Art.Box(t, new Vector3(1.4f, 2.6f, 0.9f), new Vector3(0.8f, 3.2f, 0.8f), Art.M("Stone"));
            // forge mouth glowing at the front
            Art.Box(t, new Vector3(-0.6f, 0.9f, -1.62f), new Vector3(1.4f, 1.3f, 0.1f), Art.Tint("Flat", new Color(0.06f, 0.03f, 0.02f)));
            Art.Box(t, new Vector3(-0.6f, 0.55f, -1.55f), new Vector3(1.0f, 0.35f, 0.12f), Art.M("Glow"));
            var fl = new GameObject("forge").AddComponent<Light>(); fl.transform.SetParent(t, false);
            fl.type = LightType.Point; fl.range = 4.5f; fl.intensity = 3f; fl.color = new Color(1f, 0.5f, 0.15f); fl.transform.localPosition = new Vector3(-0.6f, 0.9f, -2.3f);
            fl.gameObject.AddComponent<Flicker>();
            // anvil
            Art.Box(t, new Vector3(1.0f, 0.3f, -2.3f), new Vector3(0.35f, 0.6f, 0.35f), Art.M("Wood"));
            Art.Box(t, new Vector3(1.0f, 0.68f, -2.3f), new Vector3(0.7f, 0.18f, 0.3f), Art.M("Iron"));
            var smoke = Fx.Smoke(t, new Vector3(1.4f, 4.3f, 0.9f));
            smoke.transform.localPosition = new Vector3(1.4f, 4.3f, 0.9f);
        }

        static void Yurt(Transform t, Vector3 pos, float s, string band)
        {
            var g = new GameObject("yurt").transform; g.SetParent(t, false); g.localPosition = pos;
            Art.Cyl(g, Vector3.zero, 1.5f * s, 1.5f * s, 1.3f * s, Art.M("Cloth"), 24, 1.2f);
            var dome = new[] { new Vector2(1.55f, 0), new Vector2(1.45f, 0.35f), new Vector2(1.1f, 0.8f), new Vector2(0.45f, 1.05f), new Vector2(0.001f, 1.12f) };
            var d = Art.Part(g, Art.Cached("yurtdome", () => MeshGen.Lathe(dome, 24, 1.2f)), Art.M("Cloth"), new Vector3(0, 1.3f * s, 0)); d.transform.localScale = Vector3.one * s;
            Art.Cyl(g, new Vector3(0, 0.95f * s, 0), 1.52f * s, 1.52f * s, 0.22f * s, Art.M(band), 24);
            Art.Box(g, new Vector3(0, 0.6f * s, -1.48f * s), new Vector3(0.7f, 1.2f, 0.14f) * s, Art.M("ClothRed"));
        }

        static void Oba(Transform t)
        {
            Yurt(t, new Vector3(-1.4f, 0, 0.7f), 1f, "ClothTq");
            Yurt(t, new Vector3(1.6f, 0, -0.3f), 0.85f, "ClothRed");
            Art.Tug(t, new Vector3(2.9f, 0, -1.6f), 3.2f);
            Art.Nature("stone_fire_pit", t, t.position + new Vector3(-0.2f, 0, -2.2f), 1.1f, 20f);
            var fire = Fx.Fire(t, new Vector3(-0.2f, 0.2f, -2.2f)); fire.transform.localPosition = new Vector3(-0.2f, 0.2f, -2.2f);
            var fl = new GameObject("fire").AddComponent<Light>(); fl.transform.SetParent(t, false);
            fl.type = LightType.Point; fl.range = 4f; fl.intensity = 2.4f; fl.color = new Color(1f, 0.55f, 0.2f); fl.transform.localPosition = new Vector3(-0.2f, 0.8f, -2.2f);
            fl.gameObject.AddComponent<Flicker>();
            Art.Cyl(t, new Vector3(-2.8f, 0, -1.4f), 0.06f, 0.06f, 1.1f, Art.M("Wood"), 6);
            Art.Cyl(t, new Vector3(-1.6f, 0, -1.9f), 0.06f, 0.06f, 1.1f, Art.M("Wood"), 6);
            var rail = Art.Box(t, new Vector3(-2.2f, 1.05f, -1.65f), new Vector3(1.4f, 0.08f, 0.08f), Art.M("Wood")); rail.transform.localRotation = Quaternion.Euler(0, 22f, 0);
        }

        static void Kerv(Transform t)
        {
            Art.Box(t, new Vector3(0, 1.8f, 0.6f), new Vector3(8.6f, 3.6f, 5.2f), Art.M("Tuff"));
            Art.Box(t, new Vector3(0, 3.65f, 0.6f), new Vector3(8.8f, 0.2f, 5.4f), Art.M("Stone"));
            foreach (float x in new[] { -4.3f, 4.3f })
                foreach (float z in new[] { -1.9f, 3.1f })
                {
                    Art.Cyl(t, new Vector3(x, 0, z), 0.75f, 0.68f, 4.3f, Art.M("Stone"), 16, 2f);
                    Art.Cone(t, new Vector3(x, 4.3f, z), 0.85f, 0.9f, Art.M("RoofTq"), 16);
                }
            // Seljuk portal
            Art.Box(t, new Vector3(0, 2.6f, -2.05f), new Vector3(3.4f, 5.2f, 0.9f), Art.M("Tuff"));
            Art.Box(t, new Vector3(0, 5.25f, -2.05f), new Vector3(3.6f, 0.2f, 1.0f), Art.M("ClothTq"));
            Art.Box(t, new Vector3(0, 1.5f, -2.52f), new Vector3(1.7f, 3.0f, 0.1f), Art.Tint("Flat", new Color(0.07f, 0.05f, 0.04f)));
            for (int i = 0; i < 5; i++)
                Art.Box(t, new Vector3(0, 3.25f + i * 0.28f, -2.55f), new Vector3(1.9f - i * 0.32f, 0.16f, 0.12f), Art.M("Stone"));
            Art.Box(t, new Vector3(0, 0.75f, -2.6f), new Vector3(1.2f, 1.5f, 0.06f), Art.M("Glow"));
            var dome = new[] { new Vector2(1.9f, 0), new Vector2(1.8f, 0.6f), new Vector2(1.45f, 1.2f), new Vector2(0.8f, 1.65f), new Vector2(0.001f, 1.8f) };
            Art.Part(t, Art.Cached("kervdome", () => MeshGen.Lathe(dome, 28, 1.2f)), Art.M("RoofTq"), new Vector3(0, 3.75f, 1.2f));
            Art.Ball(t, new Vector3(0, 5.65f, 1.2f), 0.15f, Art.M("Gold"));
            Art.Nature("wooden_barrels_01", t, t.position + new Vector3(3.2f, 0, -2.6f), 1.4f, 30f);
            Art.Nature("wooden_crate_01", t, t.position + new Vector3(-3.0f, 0, -2.7f), 0.9f, 15f);
        }
    }

    public class Flicker : MonoBehaviour
    {
        Light l; float baseI;
        void Start() { l = GetComponent<Light>(); baseI = l.intensity; }
        void Update() { l.intensity = baseI * (0.8f + 0.2f * Mathf.PerlinNoise(Time.time * 6f, 0.3f) + 0.08f * Mathf.Sin(Time.time * 23f)); }
    }
}
