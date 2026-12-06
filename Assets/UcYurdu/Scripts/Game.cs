using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace UcYurdu
{
    public class Placed
    {
        public string type; public GameObject go; public Vector3 pos; public Buildings.Info info;
        public float hp, max, cd, inc, spawnT, born; public Pad pad; public Unit archer; public Renderer[] rends; public bool hidden;
    }

    public class Pad
    {
        public Layout.Plot def; public int idx; public GameObject go; public Transform fill; public Text cost; public Text label;
        public int paid; public bool vis, built, shown, on; public float ap, payT;
    }

    // Whole game: language -> menu -> free ride (endless waves) or campaign chapter 1 (5 waves).
    public class Game : MonoBehaviour
    {
        public static string Lang = "tr";
        static string L(string tr, string en) => Lang == "tr" ? tr : en;

        class Coin { public GameObject go; public Vector3 pos, vel; public float z, ph; public bool mag; }
        class Fly { public GameObject go; public Vector3 a, b; public float t; }
        class Arrow { public GameObject go; public Vector3 pos; public Unit target; public Vector3 tpos; public float dmg, h0, d0; }
        struct Obstacle { public Vector3 p; public float r; }

        // ---------- scene ----------
        Camera cam; Font font; Transform world, dyn;
        readonly List<Obstacle> statics = new List<Obstacle>();
        readonly List<Transform> balloons = new List<Transform>();

        // ---------- session ----------
        string state = "lang", mode = "menu"; bool paused;
        Unit hero; float heroDeadT, heroDmg, heroRate, heroCd;
        readonly List<Placed> buildings = new List<Placed>();
        readonly List<Pad> pads = new List<Pad>();
        readonly List<Unit> enemies = new List<Unit>(), allies = new List<Unit>(), corpses = new List<Unit>();
        readonly List<Coin> coins = new List<Coin>();
        readonly List<Fly> flies = new List<Fly>();
        readonly List<Arrow> arrows = new List<Arrow>();
        int akce, wave, kills; float waveTimer, spawnT, time; bool waveActive, over;
        readonly List<string> queue = new List<string>(); int[] wavePaths;
        int eid;

        // ---------- input ----------
        bool joyOn; int joyId = -99; Vector2 joyO, joyD;

        const float HeroSpeed = 6.2f, HeroRange = 10.5f;

        void Start()
        {
            Application.targetFrameRate = 60;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildCamera();
            gameObject.AddComponent<Sfx>();
            Fx.Init();
            BuildWorld();
            BuildUI();
            NewSession("menu");
            ShowLang();
        }

        // ================= world =================
        void BuildCamera()
        {
            var go = new GameObject("Main Camera"); go.tag = "MainCamera";
            cam = go.AddComponent<Camera>(); cam.fieldOfView = 42f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 260f;
            cam.clearFlags = CameraClearFlags.Skybox;
            var ucd = cam.GetUniversalAdditionalCameraData(); ucd.renderPostProcessing = true; ucd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            go.AddComponent<AudioListener>();
            cam.transform.position = new Vector3(0, 30, -25); cam.transform.rotation = Quaternion.Euler(52, 0, 0);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.92f, 0.8f); sun.intensity = 1.75f;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.82f; sun.shadowBias = 0.04f; sun.shadowNormalBias = 0.3f;
            sun.transform.rotation = Quaternion.Euler(48f, 32f, 0f);
            RenderSettings.sun = sun;
            var sky = Resources.Load<Material>("Mats/Sky"); if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.78f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.62f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.27f, 0.22f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 55f; RenderSettings.fogEndDistance = 150f;
            RenderSettings.fogColor = new Color(0.78f, 0.8f, 0.82f);
            var vgo = new GameObject("Volume"); var volume = vgo.AddComponent<Volume>(); volume.isGlobal = true;
            var prof = Resources.Load<VolumeProfile>("Look"); if (prof != null) volume.profile = prof;
        }

        void AddStatic(Vector3 p, float r) { statics.Add(new Obstacle { p = p, r = r }); }

        bool Free(Vector3 p, float m)
        {
            if (Mathf.Abs(p.x) > Layout.BakeHalf - 1 || Mathf.Abs(p.z) > Layout.BakeHalf - 1) return false;
            if (Layout.PathDist(p) < 3.2f + m) return false;
            if (p.magnitude < 17f + m) return false;
            foreach (var pl in Layout.Plots) if ((pl.pos - p).magnitude < 5.5f + m) return false;
            if (Layout.InPond(p, 2f + m)) return false;
            foreach (var o in statics) if ((o.p - p).magnitude < o.r + m + 0.6f) return false;
            return true;
        }

        void BuildWorld()
        {
            world = new GameObject("World").transform;
            float S = Layout.BakeHalf * 2f;
            var ground = Art.Part(world, MeshGen.Quad(S, S), Art.M("Ground"), Vector3.zero, default, false);
            ground.GetComponent<MeshRenderer>().receiveShadows = true;
            // outer ground beyond the bake, so the horizon never shows a void
            var outer = Art.Part(world, MeshGen.Quad(400, 400, 0), Art.Tint("Flat", new Color(0.26f, 0.33f, 0.18f)), new Vector3(0, -0.05f, 0), default, false);
            outer.name = "outer";
            // pond
            var pond = new GameObject("pond").transform; pond.SetParent(world, false); pond.position = Layout.Pond + Vector3.up * 0.06f;
            var disc = Art.Part(pond, Art.Cached("disc", () => Disc(1f, 40)), Art.M("Water"), Vector3.zero, default, false);
            disc.transform.localScale = new Vector3(Layout.PondRX, 1, Layout.PondRZ);
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f + 0.3f;
                var p = Layout.Pond + new Vector3(Mathf.Cos(a) * (Layout.PondRX + 0.4f), 0, Mathf.Sin(a) * (Layout.PondRZ + 0.4f));
                if (i % 2 == 0) Art.Nature("shrub_02", world, p, Random.Range(0.8f, 1.3f), Random.Range(0, 360f));
                else Art.Nature("rock_moss_set_01", world, p, Random.Range(0.6f, 1.1f), Random.Range(0, 360f));
            }
            AddStatic(Layout.Pond, Layout.PondRX);

            Random.InitState(1923);
            // Cappadocia: fairy chimneys in clusters
            Vector3[] clusters = { new Vector3(-26, 0, 25), new Vector3(27, 0, 26), new Vector3(-28, 0, -24) };
            int peri = 0;
            foreach (var c in clusters)
            {
                int n = 0, tries = 0;
                while (n < 6 && tries < 200)
                {
                    tries++;
                    var p = c + new Vector3(Random.Range(-9f, 9f), 0, Random.Range(-9f, 9f));
                    float s = Random.Range(2.2f, 3.8f);
                    if (!Free(p, s * 0.9f)) continue;
                    Art.FairyChimney(world, p, s, peri++); AddStatic(p, s * 0.85f); n++;
                }
            }
            // forest of conifers, denser toward the edges
            int trees = 0, tt = 0;
            while (trees < 95 && tt < 4000)
            {
                tt++;
                var p = new Vector3(Random.Range(-Layout.BakeHalf, Layout.BakeHalf), 0, Random.Range(-Layout.BakeHalf, Layout.BakeHalf));
                float edge = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) / Layout.BakeHalf;
                if (Random.value > edge * edge + 0.12f) continue;
                if (!Free(p, 1.2f)) continue;
                Art.Conifer(world, p, Random.Range(6.5f, 10.5f), trees % 6); AddStatic(p, 1.0f); trees++;
            }
            for (int i = 0, k = 0; i < 26 && k < 800; k++)
            {
                var p = new Vector3(Random.Range(-Layout.Half, Layout.Half), 0, Random.Range(-Layout.Half, Layout.Half));
                if (!Free(p, 0.8f)) continue;
                string[] rocks = { "namaqualand_boulder_02", "rock_moss_set_01", "namaqualand_boulder_02" };
                float s = Random.Range(1.2f, 2.6f);
                Art.Nature(rocks[i % 3], world, p, s, Random.Range(0, 360f)); AddStatic(p, s * 0.45f); i++;
            }
            for (int i = 0, k = 0; i < 40 && k < 800; k++)
            {
                var p = new Vector3(Random.Range(-Layout.Half, Layout.Half), 0, Random.Range(-Layout.Half, Layout.Half));
                if (!Free(p, 0.2f)) continue;
                Art.Nature(i % 2 == 0 ? "shrub_01" : "shrub_02", world, p, Random.Range(0.9f, 1.8f), Random.Range(0, 360f)); i++;
            }
            for (int i = 0, k = 0; i < 5 && k < 300; k++)
            {
                var p = new Vector3(Random.Range(-Layout.Half, Layout.Half), 0, Random.Range(-Layout.Half, Layout.Half));
                if (!Free(p, 0.5f)) continue;
                Art.Nature("tree_stump_01", world, p, Random.Range(0.7f, 1.0f), Random.Range(0, 360f)); i++;
            }
            // cliffs closing the valley
            for (int i = 0; i < 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float r = Layout.BakeHalf + 4f;
                var p = dir * r;
                bool road = false; foreach (var d in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left }) if (Vector3.Angle(dir, d) < 6f) road = true;
                if (road) continue;
                Art.Nature("namaqualand_cliff_01", world, p, Random.Range(12f, 16f), -a * Mathf.Rad2Deg + 90f);
            }
            // the village sign and balloons over the valley
            Art.Sign(world, new Vector3(4.4f, 0, -6.2f), font).transform.rotation = Quaternion.Euler(0, -14f, 0);
            AddStatic(new Vector3(4.4f, 0, -6.2f), 0.6f);
            balloons.Add(Art.Balloon(world, new Vector3(-14, 17, 8), "ClothRed", font, "Mr. Anduv!").transform);
            balloons.Add(Art.Balloon(world, new Vector3(12, 21, 20), "ClothTq", font, "1923").transform);
            balloons.Add(Art.Balloon(world, new Vector3(4, 19, -26), "Cloth", font, null).transform);
            Art.Nature("wooden_barrels_01", world, new Vector3(-4.6f, 0, -5.6f), 1.5f, 40f);
            Art.Nature("wooden_crate_01", world, new Vector3(-5.6f, 0, -4.6f), 0.9f, 20f);
            AddStatic(new Vector3(-5f, 0, -5f), 1.1f);
        }

        static Mesh Disc(float r, int seg)
        {
            var m = new Mesh(); var v = new Vector3[seg + 1]; var uv = new Vector2[seg + 1]; var t = new int[seg * 3];
            v[0] = Vector3.zero; uv[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < seg; i++) { float a = i / (float)seg * Mathf.PI * 2f; v[i + 1] = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); uv[i + 1] = new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f); }
            for (int i = 0; i < seg; i++) { t[i * 3] = 0; t[i * 3 + 1] = 1 + (i + 1) % seg; t[i * 3 + 2] = 1 + i; }
            m.vertices = v; m.uv = uv; m.triangles = t; m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        // ================= session =================
        void NewSession(string m)
        {
            mode = m;
            if (dyn != null) Destroy(dyn.gameObject);
            dyn = new GameObject("Dynamic").transform;
            buildings.Clear(); pads.Clear(); enemies.Clear(); allies.Clear(); corpses.Clear(); coins.Clear(); flies.Clear(); arrows.Clear(); queue.Clear();
            akce = 0; wave = 0; kills = 0; time = 0; over = false; waveActive = false; waveTimer = mode == "menu" ? 1e9f : 26f;
            heroDmg = 1; heroRate = 0.6f; heroCd = 0; heroDeadT = 0;
            Place("otag", Vector3.zero, null, true);
            var plots = Layout.Plots;
            for (int i = 0; i < plots.Length; i++) pads.Add(MakePad(plots[i], i, i < 3));
            if (mode == "menu")
            {
                foreach (int i in new[] { 0, 1, 3, 4, 8 }) { pads[i].built = true; pads[i].vis = false; pads[i].go.SetActive(false); Place(plots[i].type, plots[i].pos, pads[i], true); }
            }
            else
            {
                for (int i = 0; i < 16; i++) { float a = Random.value * Mathf.PI * 2f, r = Random.Range(4.5f, 11f); var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); if (Free2(p)) DropCoin(p, false); }
            }
            hero = SpawnUnit("bey", new Vector3(0, 0, -4.6f), 1.15f, true, false);
            hero.maxHp = hero.hp = 22; hero.kind = "hero"; hero.yaw = 180f;
            hero.AddBar(2.35f); Art.Glow(hero.transform, new Color(1f, 0.8f, 0.35f, 0.55f), 2.2f);
        }

        bool Free2(Vector3 p) { foreach (var b in buildings) if ((b.pos - p).magnitude < b.info.radius + 0.6f) return false; return true; }

        Unit SpawnUnit(string look, Vector3 pos, float scale, bool bow, bool sword)
        {
            var go = new GameObject(look); go.transform.SetParent(dyn, false); go.transform.position = pos;
            var u = go.AddComponent<Unit>(); u.Setup(look, scale, bow, sword); return u;
        }

        Placed Place(string type, Vector3 pos, Pad pad, bool instant)
        {
            var go = Buildings.Make(type, dyn, pos, out Transform spot);
            var info = Buildings.Stats(type);
            var b = new Placed { type = type, go = go, pos = pos, info = info, hp = info.hp, max = info.hp, pad = pad, born = instant ? -9f : time, inc = info.incomeEvery, spawnT = 3f };
            if (spot != null)
            {
                var a = SpawnUnit("akinci", spot.position, 0.85f, true, false);
                a.transform.SetParent(spot, true); a.yaw = 180f; a.kind = "archer"; b.archer = a;
            }
            if (type == "smith") { heroDmg += 1; heroRate *= 0.78f; }
            if (!instant) go.transform.localScale = Vector3.one * 0.05f;
            buildings.Add(b);
            return b;
        }

        Pad MakePad(Layout.Plot def, int idx, bool vis)
        {
            var p = new Pad { def = def, idx = idx, vis = vis, shown = vis, ap = vis ? 1 : 0 };
            p.go = new GameObject("pad" + idx); p.go.transform.SetParent(dyn, false); p.go.transform.position = def.pos + Vector3.up * 0.05f;
            p.go.transform.rotation = Quaternion.Euler(0, 6f, 0);
            Art.Part(p.go.transform, Art.Cached("padq", () => MeshGen.Quad(4.2f, 4.2f)), Art.M("Pad"), Vector3.zero, default, false);
            p.fill = new GameObject("fill").transform; p.fill.SetParent(p.go.transform, false); p.fill.localPosition = new Vector3(0, 0.01f, -1.95f);
            Art.Part(p.fill, Art.Cached("padf", () => { var m = MeshGen.Quad(3.9f, 3.9f); var v = m.vertices; for (int i = 0; i < v.Length; i++) v[i].z += 1.95f; m.vertices = v; m.RecalculateBounds(); return m; }), Art.M("PadFill"), Vector3.zero, default, false);
            p.fill.localScale = new Vector3(1, 1, 0.001f);
            p.cost = Art.WorldText(p.go.transform, def.cost.ToString(), new Vector3(0, 0.03f, 0.35f), Quaternion.Euler(90, 0, 0), 1.9f, Color.white, font);
            Art.FlatCoin(p.go.transform, new Vector3(0, 0.03f, -0.85f), 0.42f);
            p.label = Art.WorldText(p.go.transform, Name(def.type), new Vector3(0, 0.03f, -2.65f), Quaternion.Euler(90, 0, 0), 0.85f, new Color(1f, 0.97f, 0.88f), font);
            p.go.SetActive(vis);
            if (vis) p.go.transform.localScale = Vector3.one;
            return p;
        }

        static string Name(string type)
        {
            switch (type)
            {
                case "mill": return L("Yel Değirmeni", "Windmill");
                case "tower": return L("Okçu Kulesi", "Archer Tower");
                case "smith": return L("Demirci", "Blacksmith");
                case "oba": return L("Akıncı Obası", "Raider Camp");
                case "kerv": return L("Kervansaray", "Caravanserai");
                case "burc": return L("Taş Burç", "Stone Bastion");
            }
            return type;
        }

        void DropCoin(Vector3 p, bool pop)
        {
            var c = new Coin { pos = p, ph = Random.value * 6f };
            if (pop) { c.vel = new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(4f, 6f), Random.Range(-1.6f, 1.6f)); c.z = 0.1f; }
            c.go = Art.Coin(dyn);
            c.go.transform.position = p + Vector3.up * 0.35f;
            coins.Add(c);
        }

        // ================= waves =================
        List<string> WaveList(int n)
        {
            var l = new List<string>();
            int foot = 3 + Mathf.FloorToInt(n * 1.7f);
            for (int i = 0; i < foot; i++) l.Add("foot");
            if (n >= 3) for (int i = 0; i < (n - 1) / 2; i++) l.Add("fast");
            if (n >= 5) for (int i = 0; i < (n - 3) / 2; i++) l.Add("heavy");
            for (int i = l.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); var t = l[i]; l[i] = l[j]; l[j] = t; }
            return l;
        }

        void StartWave()
        {
            wave++; waveActive = true;
            int np = wave < 3 ? 1 : wave < 6 ? 2 : wave < 10 ? 3 : 4;
            var order = new List<int> { 0, 1, 2, 3 };
            for (int i = 3; i > 0; i--) { int j = Random.Range(0, i + 1); int t = order[i]; order[i] = order[j]; order[j] = t; }
            wavePaths = order.GetRange(0, np).ToArray();
            queue.Clear(); queue.AddRange(WaveList(wave)); spawnT = 0;
            string[] dirs = Lang == "tr" ? new[] { "Kuzey", "Doğu", "Güney", "Batı" } : new[] { "north", "east", "south", "west" };
            var names = new List<string>(); foreach (int i in wavePaths) names.Add(dirs[i]);
            string dn = string.Join(Lang == "tr" ? " ve " : " and ", names);
            Banner(L("Dalga ", "Wave ") + wave, Lang == "tr" ? dn + " yönünden geliyorlar!" : "Coming from the " + dn + "!", 2.6f);
            Sfx.I.Play("horn", 0.9f);
        }

        void SpawnEnemy(string kind)
        {
            int pi = wavePaths[Random.Range(0, wavePaths.Length)];
            var start = Layout.Paths[pi][0] + new Vector3(Random.Range(-0.8f, 0.8f), 0, Random.Range(-0.8f, 0.8f));
            int n = wave;
            var e = SpawnUnit(kind == "heavy" ? "eskiya_agir" : "eskiya", start, kind == "heavy" ? 1.15f : 1f, false, true);
            e.kind = kind; e.pathIdx = pi; e.wp = 1; e.id = eid++;
            if (kind == "foot") { e.maxHp = 3f + n * 0.55f; e.speed = 2.4f; e.dmg = 1; e.coins = 2; }
            else if (kind == "fast") { e.maxHp = 4.5f + n * 0.7f; e.speed = 4.0f; e.dmg = 1; e.coins = 3; }
            else { e.maxHp = 11f + n * 1.1f; e.speed = 1.8f; e.dmg = 2; e.coins = 4; e.radius = 0.6f; }
            e.hp = e.maxHp;
            e.AddBar(kind == "heavy" ? 2.7f : 2.3f);
            Art.Glow(e.transform, new Color(1f, 0.22f, 0.12f, 0.6f), kind == "heavy" ? 2.2f : 1.7f);
            enemies.Add(e);
        }

        Unit NearestEnemy(Vector3 p, float range)
        {
            Unit best = null; float bd = range;
            foreach (var e in enemies) { if (e.dead) continue; float d = Flat(e.transform.position - p).magnitude; if (d < bd) { bd = d; best = e; } }
            return best;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        void Shoot(Vector3 from, float h, Unit target, float dmg)
        {
            var a = new Arrow { pos = from + Vector3.up * h, target = target, tpos = target.transform.position, dmg = dmg, h0 = h };
            a.d0 = Mathf.Max(1f, Flat(a.tpos - from).magnitude);
            a.go = Art.Arrow(dyn); a.go.transform.position = a.pos;
            arrows.Add(a);
            if (mode != "menu") Sfx.I.Play("bow", 0.35f, Random.Range(0.9f, 1.1f));
        }

        void DamageEnemy(Unit e, float d)
        {
            if (e.dead) return;
            e.hp -= d; e.flashT = 0.12f;
            Fx.Sparks(e.transform.position + Vector3.up * 1.3f, new Color(1f, 0.9f, 0.6f), 5, 3f);
            if (mode != "menu") Sfx.I.Play("hit", 0.35f, Random.Range(0.9f, 1.15f));
            if (e.hp <= 0)
            {
                kills++;
                for (int i = 0; i < e.coins; i++) DropCoin(e.transform.position, true);
                e.Die(); corpses.Add(e);
                Fx.Dust(e.transform.position, 6, 0.6f);
                if (mode != "menu") Sfx.I.Play("die", 0.4f);
            }
        }

        // ================= update =================
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (state == "play" && paused) { UpdateCamera(0f); return; }
            if (state == "end") dt *= 0.25f;
            time += dt;
            ReadInput();
            UpdateHero(dt);
            UpdateCoins(dt);
            UpdatePads(dt);
            UpdateBuildings(dt);
            UpdateAllies(dt);
            UpdateEnemies(dt);
            UpdateArrows(dt);
            UpdateWaves(dt);
            foreach (var b in balloons) { b.position += new Vector3(0.6f, 0, 0.25f) * dt; if (b.position.x > 60) b.position -= new Vector3(120, 0, 50); }
            for (int i = corpses.Count - 1; i >= 0; i--)
            {
                var c = corpses[i]; c.deadT += dt;
                if (c.deadT > 2.2f) c.transform.position -= Vector3.up * dt * 0.8f;
                if (c.deadT > 4f) { Destroy(c.gameObject); corpses.RemoveAt(i); }
            }
            UpdateCamera(dt);
            UpdateOccluders();
            UpdateHud();
        }

        // Buildings standing between the camera and the bey turn into shadow-only, so he is never hidden.
        void UpdateOccluders()
        {
            if (hero == null) return;
            var h = hero.transform.position;
            foreach (var b in buildings)
            {
                if (b.rends == null) b.rends = b.go.GetComponentsInChildren<Renderer>(true);
                // only real occluders: tall enough, and the bey is right behind them (north, as the camera looks north)
                float tall = b.type == "tower" ? 9f : b.type == "burc" ? 11f : b.type == "mill" ? 7f : b.type == "kerv" ? 6f : b.type == "smith" ? 4.5f : 0f;
                float dz = h.z - b.pos.z;
                bool hide = mode != "menu" && b.type != "otag" && tall > 0f && dz > b.info.radius * 0.3f && dz < b.info.radius + tall * 0.6f && Mathf.Abs(h.x - b.pos.x) < b.info.radius + 0.8f;
                if (hide == b.hidden) continue;
                b.hidden = hide;
                foreach (var r in b.rends)
                {
                    if (r == null || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                    r.shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                }
            }
        }

        void ReadInput()
        {
            if (state != "play" || paused) { joyOn = false; joyD = Vector2.zero; return; }
            bool any = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began && !joyOn && !OverUI(t.position)) { joyOn = true; joyId = t.fingerId; joyO = t.position; joyD = Vector2.zero; }
                if (joyOn && t.fingerId == joyId)
                {
                    any = true;
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) { joyOn = false; joyD = Vector2.zero; }
                    else joyD = t.position - joyO;
                }
            }
            if (Input.touchCount == 0)
            {
                if (Input.GetMouseButtonDown(0) && !OverUI(Input.mousePosition)) { joyOn = true; joyId = -1; joyO = Input.mousePosition; }
                if (joyOn && joyId == -1) { any = true; if (Input.GetMouseButton(0)) joyD = (Vector2)Input.mousePosition - joyO; else { joyOn = false; joyD = Vector2.zero; } }
            }
            if (!any && joyOn && joyId >= 0) { joyOn = false; joyD = Vector2.zero; }
            float maxR = Screen.height * 0.07f;
            if (joyD.magnitude > maxR) { joyO += joyD.normalized * (joyD.magnitude - maxR); joyD = joyD.normalized * maxR; }
        }

        static bool OverUI(Vector2 pos)
        {
            if (EventSystem.current == null) return false;
            var data = new PointerEventData(EventSystem.current) { position = pos };
            var res = new List<RaycastResult>(); EventSystem.current.RaycastAll(data, res);
            return res.Count > 0;
        }

        void PushOut(Unit u, float rad)
        {
            var p = u.transform.position;
            foreach (var b in buildings) { var d = Flat(p - b.pos); float m = b.info.radius + rad; if (d.magnitude < m && d.magnitude > 0.001f) p = b.pos + d.normalized * m; }
            foreach (var o in statics) { var d = Flat(p - o.p); float m = o.r + rad; if (d.magnitude < m && d.magnitude > 0.001f) p = o.p + d.normalized * m; }
            p.x = Mathf.Clamp(p.x, -Layout.Half, Layout.Half); p.z = Mathf.Clamp(p.z, -Layout.Half, Layout.Half); p.y = 0;
            u.transform.position = p;
        }

        void UpdateHero(float dt)
        {
            var h = hero; if (h == null) return;
            if (mode == "menu")
            {
                float a = time * 0.28f; var target = new Vector3(Mathf.Cos(a) * 6.2f, 0, Mathf.Sin(a) * 6.2f);
                h.FaceTo(target); h.transform.position = target; h.Animate(3.4f, dt);
                heroCd -= dt; var tg0 = NearestEnemy(h.transform.position, HeroRange);
                return;
            }
            if (h.dead)
            {
                heroDeadT -= dt;
                if (heroDeadT <= 0)
                {
                    Destroy(h.gameObject);
                    hero = SpawnUnit("bey", new Vector3(0, 0, -4.6f), 1.05f, true, false);
                    hero.maxHp = hero.hp = 22; hero.kind = "hero"; hero.yaw = 180f; hero.AddBar(2.35f); Art.Glow(hero.transform, new Color(1f, 0.8f, 0.35f, 0.55f), 2.2f);
                    Fx.Dust(hero.transform.position, 10, 1f);
                }
                return;
            }
            Vector2 mv = joyD / (Screen.height * 0.055f);
            float kx = (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? -1 : 0) + (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0);
            float kz = (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? -1 : 0) + (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0);
            if (kx != 0 || kz != 0) mv = new Vector2(kx, kz);
            if (mv.magnitude > 1) mv.Normalize();
            if (state != "play") mv = Vector2.zero;
            bool moving = mv.magnitude > 0.12f;
            if (moving)
            {
                var v = new Vector3(mv.x, 0, mv.y) * HeroSpeed;
                h.transform.position += v * dt;
                h.yaw = Mathf.LerpAngle(h.yaw, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, dt * 14f);
                if (Random.value < dt * 8f) Fx.Dust(h.transform.position, 1, 0.2f, 0.6f);
            }
            PushOut(h, 0.5f);
            h.Animate(moving ? HeroSpeed * mv.magnitude : 0f, dt);
            heroCd -= dt;
            var tg = NearestEnemy(h.transform.position, HeroRange);
            if (tg != null && heroCd <= 0)
            {
                heroCd = heroRate; Shoot(h.transform.position, 1.45f, tg, heroDmg); h.Trigger("Shoot");
                if (!moving) h.FaceTo(tg.transform.position);
            }
            foreach (var b in buildings)
            {
                float d = Flat(h.transform.position - b.pos).magnitude;
                if ((b.type == "otag" && d < 6f) || (b.type == "kerv" && d < 8f)) h.hp = Mathf.Min(h.maxHp, h.hp + (b.type == "kerv" ? 3f : 2f) * dt);
            }
        }

        void UpdateCoins(float dt)
        {
            for (int i = coins.Count - 1; i >= 0; i--)
            {
                var c = coins[i];
                if (c.z > 0 || c.vel.y > 0)
                {
                    c.vel.y -= 16f * dt; c.z += c.vel.y * dt; c.pos += new Vector3(c.vel.x, 0, c.vel.z) * dt;
                    if (c.z <= 0) { c.z = 0; c.vel = Mathf.Abs(c.vel.y) > 2f ? new Vector3(c.vel.x * 0.5f, -c.vel.y * 0.35f, c.vel.z * 0.5f) : Vector3.zero; }
                }
                if (mode != "menu" && hero != null && !hero.dead)
                {
                    var d = Flat(hero.transform.position - c.pos); float dist = d.magnitude;
                    if (dist < 3.6f || c.mag)
                    {
                        c.mag = true; float sp = 11f + (3.6f - Mathf.Min(dist, 3.6f)) * 5f;
                        if (dist > 0.01f) c.pos += d.normalized * Mathf.Min(dist, sp * dt);
                        if (dist < 0.7f)
                        {
                            akce++; Destroy(c.go); coins.RemoveAt(i);
                            Sfx.I.Play("coin", 0.4f, Random.Range(0.95f, 1.12f));
                            Fx.Sparks(hero.transform.position + Vector3.up * 1.4f, new Color(1f, 0.82f, 0.3f), 3, 1.5f, 0.15f);
                            coinPulse = 1f;
                            continue;
                        }
                    }
                }
                c.go.transform.position = c.pos + Vector3.up * (0.4f + c.z + Mathf.Sin(time * 3f + c.ph) * 0.08f);
                c.go.transform.rotation = Quaternion.Euler(0, time * 180f + c.ph * 50f, 0);
            }
            for (int i = flies.Count - 1; i >= 0; i--)
            {
                var f = flies[i]; f.t += dt / 0.35f;
                if (f.t >= 1f) { Destroy(f.go); flies.RemoveAt(i); continue; }
                f.go.transform.position = Vector3.Lerp(f.a, f.b, f.t) + Vector3.up * Mathf.Sin(f.t * Mathf.PI) * 2.2f;
            }
        }

        void UpdatePads(float dt)
        {
            foreach (var p in pads)
            {
                if (!p.vis) continue;
                p.ap = Mathf.Min(1f, p.ap + dt * 2.5f);
                bool on = mode != "menu" && hero != null && !hero.dead && Mathf.Abs(hero.transform.position.x - p.def.pos.x) < 2.1f && Mathf.Abs(hero.transform.position.z - p.def.pos.z) < 2.1f;
                p.on = on;
                float s = EaseBack(p.ap) * (on ? 1.05f + Mathf.Sin(time * 10f) * 0.02f : 1f);
                p.go.transform.localScale = new Vector3(s, 1, s);
                if (on && akce > 0)
                {
                    p.payT -= dt;
                    if (p.payT <= 0)
                    {
                        p.payT = 0.055f; akce--; p.paid++;
                        var fly = new Fly { a = hero.transform.position + Vector3.up * 1.4f, b = p.def.pos + Vector3.up * 0.3f };
                        fly.go = Art.Coin(dyn); fly.go.transform.position = fly.a; flies.Add(fly);
                        if (p.paid % 2 == 0) Sfx.I.Play("pay", 0.35f, 0.9f + p.paid / (float)p.def.cost * 0.5f);
                        p.cost.text = (p.def.cost - p.paid).ToString();
                        p.fill.localScale = new Vector3(1, 1, Mathf.Max(0.001f, p.paid / (float)p.def.cost));
                        if (p.paid >= p.def.cost)
                        {
                            p.vis = false; p.built = true; p.go.SetActive(false);
                            Place(p.def.type, p.def.pos, p, false);
                            Fx.Dust(p.def.pos, 26, 2.2f, 2.2f);
                            Fx.Sparks(p.def.pos + Vector3.up * 2f, new Color(1f, 0.85f, 0.4f), 26, 6f, 0.22f);
                            Sfx.I.Play("build", 0.9f);
                            Banner(Name(p.def.type), L("inşa edildi", "built"), 1.4f);
                            foreach (var q in pads) if (!q.vis && !q.built && !q.shown && q.idx >= 3) { q.vis = true; q.shown = true; q.ap = 0; q.go.SetActive(true); break; }
                        }
                    }
                }
            }
        }

        static float EaseBack(float k) { const float c = 1.7f; k = Mathf.Clamp01(k); return 1 + (c + 1) * Mathf.Pow(k - 1, 3) + c * Mathf.Pow(k - 1, 2); }

        void UpdateBuildings(float dt)
        {
            for (int i = buildings.Count - 1; i >= 0; i--)
            {
                var b = buildings[i];
                float age = time - b.born;
                if (age < 0.7f && age >= 0) b.go.transform.localScale = Vector3.one * Mathf.Max(0.05f, EaseBack(age / 0.7f));
                else if (b.go.transform.localScale.x != 1f) b.go.transform.localScale = Vector3.one;
                if (mode != "menu" && b.info.incomeEvery > 0)
                {
                    b.inc -= dt;
                    if (b.inc <= 0) { b.inc = b.info.incomeEvery; for (int k = 0; k < b.info.incomeAmt; k++) DropCoin(b.pos + new Vector3(Random.Range(-0.8f, 0.8f), 0, -b.info.radius - 0.8f), true); }
                }
                if (b.info.range > 0)
                {
                    b.cd -= dt;
                    var tg = NearestEnemy(b.pos, b.info.range);
                    if (b.archer != null) { if (tg != null) b.archer.FaceTo(tg.transform.position); b.archer.Animate(0, dt); }
                    if (tg != null && b.cd <= 0)
                    {
                        b.cd = b.info.rate; Shoot(b.pos, b.info.shotHeight, tg, b.info.dmg);
                        if (b.archer != null) b.archer.Trigger("Shoot");
                        if (b.type == "burc") { foreach (var e in enemies) if (e != tg && !e.dead && Flat(e.transform.position - b.pos).magnitude < b.info.range) { Shoot(b.pos, b.info.shotHeight, e, b.info.dmg); break; } }
                    }
                }
                if (b.type == "oba" && mode != "menu")
                {
                    b.spawnT -= dt; int mine = 0; foreach (var a in allies) if (a.homeB == b) mine++;
                    if (b.spawnT <= 0 && mine < 3)
                    {
                        b.spawnT = 9f;
                        var a = SpawnUnit("akinci", b.pos + new Vector3(0, 0, -3.4f), 0.95f, false, true);
                        a.kind = "ally"; a.maxHp = a.hp = 9; a.homeB = b; a.speed = 4.6f; a.AddBar(2.2f); allies.Add(a);
                        Art.Glow(a.transform, new Color(0.25f, 0.6f, 1f, 0.55f), 1.7f);
                        Fx.Dust(a.transform.position, 6, 0.6f);
                    }
                }
                if (b.hp <= 0)
                {
                    Fx.Dust(b.pos, 40, b.info.radius, 3f);
                    Fx.Sparks(b.pos + Vector3.up * 2f, new Color(1f, 0.6f, 0.25f), 30, 6f);
                    Sfx.I.Play("build", 1f, 0.7f);
                    if (b.type == "otag") { EndGame(false); return; }
                    if (b.type == "smith") { heroDmg -= 1; heroRate /= 0.78f; }
                    Destroy(b.go); buildings.RemoveAt(i);
                    for (int k = allies.Count - 1; k >= 0; k--) if (allies[k].homeB == b) { allies[k].Die(); corpses.Add(allies[k]); allies.RemoveAt(k); }
                    if (b.pad != null) { var p = b.pad; p.built = false; p.vis = true; p.paid = 0; p.ap = 0; p.cost.text = p.def.cost.ToString(); p.fill.localScale = new Vector3(1, 1, 0.001f); p.go.SetActive(true); }
                }
            }
        }

        void UpdateAllies(float dt)
        {
            for (int i = allies.Count - 1; i >= 0; i--)
            {
                var a = allies[i];
                if (a.hp <= 0) { a.Die(); corpses.Add(a); allies.RemoveAt(i); continue; }
                var home = a.homeB.pos;
                var tg = NearestEnemy(home, 18f);
                Vector3 target; bool fight = false;
                if (tg != null) { var near = NearestEnemy(a.transform.position, 999f) ?? tg; target = near.transform.position; tg = near; fight = true; }
                else { float ang = time * 0.4f + i * 2f; target = home + new Vector3(Mathf.Cos(ang) * 3.5f, 0, -4f + Mathf.Sin(ang) * 1.5f); }
                var d = Flat(target - a.transform.position);
                a.cd -= dt;
                float spd = 0;
                if (fight && d.magnitude < 1.3f)
                {
                    a.FaceTo(target);
                    if (a.cd <= 0) { a.cd = 0.7f; a.Trigger("Attack"); DamageEnemy(tg, 1f); }
                }
                else if (d.magnitude > 0.4f)
                {
                    a.transform.position += d.normalized * Mathf.Min(d.magnitude, a.speed * dt); a.FaceTo(target); spd = a.speed;
                    PushOut(a, 0.4f);
                }
                a.Animate(spd, dt);
            }
        }

        void UpdateEnemies(float dt)
        {
            var otag = buildings.Count > 0 ? buildings[0] : null;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                var e = enemies[i];
                if (e.dead) { enemies.RemoveAt(i); continue; }
                e.flashT = Mathf.Max(0, e.flashT - dt); e.cd -= dt;
                var ep = e.transform.position;
                Unit tu = null; Placed tb = null; float td = 1e9f;
                if (hero != null && !hero.dead) { float d = Flat(hero.transform.position - ep).magnitude; if (d < 5.5f) { tu = hero; td = d; } }
                foreach (var a in allies) { float d = Flat(a.transform.position - ep).magnitude; if (d < 4f && d < td) { tu = a; td = d; } }
                foreach (var b in buildings) { float d = Flat(b.pos - ep).magnitude - b.info.radius; if (d < 2.6f && d < td) { tb = b; tu = null; td = d; } }
                float spd = 0;
                if (tu != null || tb != null)
                {
                    Vector3 tp = tu != null ? tu.transform.position : tb.pos;
                    float reach = tu != null ? 1.2f : tb.info.radius + 0.9f;
                    float d = Flat(tp - ep).magnitude;
                    e.FaceTo(tp);
                    if (d < reach)
                    {
                        if (e.cd <= 0)
                        {
                            e.cd = 1.0f; e.Trigger("Attack");
                            if (tu != null)
                            {
                                tu.hp -= e.dmg;
                                if (tu == hero)
                                {
                                    Sfx.I.Play("hit", 0.5f, 0.8f); hurtT = 0.4f;
                                    if (hero.hp <= 0 && !hero.dead) { hero.Die(); heroDeadT = 3f; akce = Mathf.FloorToInt(akce * 0.7f); Banner("", L("Yaralandın! Otağda toparlanıyorsun…", "Wounded! Recovering at the tent…"), 2f); }
                                }
                            }
                            else { tb.hp -= e.dmg; Fx.Dust(Vector3.Lerp(ep, tb.pos, 0.5f) + Vector3.up * 0.4f, 3, 0.4f, 0.8f); }
                        }
                    }
                    else { e.transform.position += Flat(tp - ep).normalized * e.speed * dt; spd = e.speed; }
                }
                else
                {
                    var P = Layout.Paths[e.pathIdx];
                    Vector3 w = e.wp < P.Length ? P[e.wp] : (otag != null ? otag.pos : Vector3.zero);
                    var d = Flat(w - ep);
                    if (d.magnitude < 0.9f && e.wp < P.Length) e.wp++;
                    e.transform.position += d.normalized * e.speed * dt; e.FaceTo(w); spd = e.speed;
                }
                foreach (var o in enemies)
                {
                    if (o == e || o.dead) continue;
                    var d = Flat(e.transform.position - o.transform.position); float m = e.radius + o.radius;
                    if (d.magnitude < m && d.magnitude > 0.001f) e.transform.position += d.normalized * (m - d.magnitude) * 0.5f;
                }
                e.Animate(spd, dt);
            }
        }

        void UpdateArrows(float dt)
        {
            for (int i = arrows.Count - 1; i >= 0; i--)
            {
                var a = arrows[i];
                if (a.target != null && !a.target.dead) a.tpos = a.target.transform.position;
                var flat = Flat(a.tpos - a.pos); float dist = flat.magnitude; float step = 26f * dt;
                if (dist <= step + 0.3f)
                {
                    if (a.target != null && !a.target.dead) DamageEnemy(a.target, a.dmg);
                    Destroy(a.go); arrows.RemoveAt(i); continue;
                }
                var np = a.pos + flat.normalized * step;
                float k = 1f - Mathf.Min(1f, (dist - step) / a.d0);
                float y = Mathf.Lerp(a.h0, 1.2f, k) + Mathf.Sin(k * Mathf.PI) * Mathf.Min(3f, a.d0 * 0.18f);
                np.y = y;
                var dir = np - a.go.transform.position;
                a.pos = new Vector3(np.x, 0, np.z);
                a.go.transform.position = np;
                if (dir.sqrMagnitude > 0.0001f) a.go.transform.rotation = Quaternion.LookRotation(dir);
            }
        }

        void UpdateWaves(float dt)
        {
            if (mode == "menu" || over || state != "play") return;
            if (!waveActive) { waveTimer -= dt; if (waveTimer <= 0) StartWave(); return; }
            spawnT -= dt;
            if (queue.Count > 0 && spawnT <= 0) { spawnT = 0.8f; SpawnEnemy(queue[0]); queue.RemoveAt(0); }
            if (queue.Count == 0 && enemies.Count == 0)
            {
                waveActive = false; waveTimer = 16f;
                Banner(L("Dalga püskürtüldü!", "Wave repelled!"), "", 1.6f);
                Sfx.I.Play("win", 0.5f);
                if (mode == "free" && wave > PlayerPrefs.GetInt("uy_best", 0)) { PlayerPrefs.SetInt("uy_best", wave); PlayerPrefs.Save(); }
                if (mode == "camp" && wave >= 5) EndGame(true);
            }
        }

        // ================= camera =================
        Vector3 camPos; bool camInit;
        void UpdateCamera(float dt)
        {
            float aspect = Mathf.Max(0.3f, cam.aspect);
            float halfW = 7.6f;
            float dist = Mathf.Clamp(halfW / (Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * aspect), 15f, 34f);
            Vector3 target; float pitch = 57f, yaw = 0f;
            if (mode == "menu") { target = new Vector3(0, 0, 1f); yaw = time * 5f; pitch = 46f; dist *= 1.05f; }
            else
            {
                target = hero != null ? hero.transform.position : Vector3.zero;
                float lim = Layout.Half - 9f;
                target.x = Mathf.Clamp(target.x, -lim, lim); target.z = Mathf.Clamp(target.z, -lim - 4f, lim - 6f);
            }
            var rot = Quaternion.Euler(pitch, yaw, 0);
            var want = target + rot * Vector3.back * dist;
            if (!camInit || dt <= 0f && !paused) { camPos = want; camInit = true; }
            else camPos = Vector3.Lerp(camPos, want, 1f - Mathf.Exp(-dt * 4.5f));
            cam.transform.position = camPos;
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, rot, mode == "menu" ? 1f : 1f - Mathf.Exp(-dt * 6f));
        }

        // ================= UI =================
        Canvas canvas; Sprite round, circle, coinSpr;
        GameObject langPanel, menuPanel, hudPanel, pausePanel, endPanel, freePanel, campPanel;
        Text coinText, waveText, bannerA, bannerB, tipText, recText, endTitle, endBody;
        Image hpFill, hurtImg, tabFree, tabCamp; RectTransform joyBase, joyKnob, coinIcon;
        Text tabFreeT, tabCampT;
        float bannerT, tipT, hurtT, coinPulse;
        readonly List<Image> marks = new List<Image>();
        static readonly Color Gold = new Color(1f, 0.82f, 0.38f), Deep = new Color(0.06f, 0.05f, 0.03f, 0.82f), Tq = new Color(0.12f, 0.58f, 0.57f);

        RectTransform RT(GameObject g) => (RectTransform)g.transform;

        GameObject Node(Transform p, string n)
        {
            var g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(p, false); return g;
        }

        void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        Text Label(Transform p, string s, int size, Vector2 anchor, Vector2 pos, Color c, float w = 900, TextAnchor al = TextAnchor.MiddleCenter, FontStyle st = FontStyle.Normal)
        {
            var go = Node(p, "t");
            var t = go.AddComponent<Text>(); t.font = font; t.text = s; t.fontSize = size; t.color = c; t.alignment = al; t.fontStyle = st;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var rt = RT(go); rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(w, size * 1.5f);
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.75f); sh.effectDistance = new Vector2(2, -3);
            return t;
        }

        Image Box(Transform p, Vector2 anchor, Vector2 pos, Vector2 size, Color c, Sprite sp = null)
        {
            var go = Node(p, "box"); var img = go.AddComponent<Image>(); img.color = c; img.raycastTarget = false;
            if (sp != null) { img.sprite = sp; img.type = sp == round ? Image.Type.Sliced : Image.Type.Simple; }
            var rt = RT(go); rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            return img;
        }

        Button Btn(Transform p, string s, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, Color fg, UnityEngine.Events.UnityAction a, int fs = 44)
        {
            var img = Box(p, anchor, pos, size, bg, round); img.raycastTarget = true;
            var shadow = img.gameObject.AddComponent<Shadow>(); shadow.effectColor = new Color(0, 0, 0, 0.45f); shadow.effectDistance = new Vector2(0, -8);
            var b = img.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(() => { Sfx.I.Play("pay", 0.5f, 1.3f); a(); });
            var t = Label(img.transform, s, fs, new Vector2(0.5f, 0.5f), Vector2.zero, fg, size.x, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.GetComponent<Shadow>().enabled = fg != Color.white ? false : true;
            return b;
        }

        void SetText(Button b, string s) { b.GetComponentInChildren<Text>().text = s; }

        GameObject Panel(string n, Color c)
        {
            var g = Node(canvas.transform, n); Stretch(RT(g));
            if (c.a > 0) { var img = g.AddComponent<Image>(); img.color = c; }
            return g;
        }

        Button btnFree, btnCamp, btnLangChip, btnResume, btnMenu1, btnAgain, btnMenu2;
        Text title1, title2, tag, freeDesc, campDesc, credit, sub1, pauseT;
        readonly List<Text> chapNames = new List<Text>();

        void BuildUI()
        {
            round = Resources.Load<Sprite>("UI/ui_round"); circle = Resources.Load<Sprite>("UI/ui_circle"); coinSpr = Resources.Load<Sprite>("UI/ui_coin");
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = canvas.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1080, 1920); sc.matchWidthOrHeight = 0.6f;

            // ----- HUD -----
            hudPanel = Panel("HUD", Color.clear);
            hurtImg = Box(hudPanel.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000, 4000), new Color(0.7f, 0.05f, 0.02f, 0));
            var pill = Box(hudPanel.transform, new Vector2(0, 1), new Vector2(190, -110), new Vector2(300, 96), Deep, round);
            var ci = Box(pill.transform, new Vector2(0, 0.5f), new Vector2(52, 0), new Vector2(76, 76), Color.white, coinSpr); coinIcon = ci.rectTransform;
            coinText = Label(pill.transform, "0", 52, new Vector2(0, 0.5f), new Vector2(170, 0), Gold, 180, TextAnchor.MiddleLeft, FontStyle.Bold);
            var wp = Box(hudPanel.transform, new Vector2(0.5f, 1), new Vector2(40, -110), new Vector2(360, 82), Deep, round);
            waveText = Label(wp.transform, "", 36, new Vector2(0.5f, 0.5f), Vector2.zero, Color.white, 340, TextAnchor.MiddleCenter, FontStyle.Bold);
            var hpBg = Box(hudPanel.transform, new Vector2(0, 1), new Vector2(190, -186), new Vector2(300, 22), new Color(0, 0, 0, 0.6f), round);
            hpFill = Box(hpBg.transform, new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(292, 14), new Color(0.9f, 0.3f, 0.22f), round);
            hpFill.rectTransform.pivot = new Vector2(0, 0.5f);
            var pz = Btn(hudPanel.transform, "II", new Vector2(1, 1), new Vector2(-90, -110), new Vector2(96, 96), Deep, Color.white, () => Pause(true), 40);
            bannerA = Label(hudPanel.transform, "", 78, new Vector2(0.5f, 0.68f), Vector2.zero, Gold, 1000, TextAnchor.MiddleCenter, FontStyle.Bold);
            bannerB = Label(hudPanel.transform, "", 42, new Vector2(0.5f, 0.68f), new Vector2(0, -80), Color.white, 1000);
            tipText = Label(hudPanel.transform, "", 36, new Vector2(0.5f, 0), new Vector2(0, 150), Color.white, 1000);
            joyBase = Box(hudPanel.transform, Vector2.zero, Vector2.zero, new Vector2(240, 240), new Color(1, 1, 1, 0.16f), circle).rectTransform;
            joyKnob = Box(hudPanel.transform, Vector2.zero, Vector2.zero, new Vector2(110, 110), new Color(1f, 0.88f, 0.55f, 0.55f), circle).rectTransform;
            for (int i = 0; i < 12; i++) { var m = Box(hudPanel.transform, Vector2.zero, Vector2.zero, new Vector2(34, 34), new Color(0.95f, 0.25f, 0.15f, 0.9f), circle); m.gameObject.SetActive(false); marks.Add(m); }

            // ----- language -----
            langPanel = Panel("Lang", new Color(0.03f, 0.04f, 0.02f, 0.55f));
            title1 = Label(langPanel.transform, "UÇ YURDU", 130, new Vector2(0.5f, 0.66f), Vector2.zero, Gold, 1000, TextAnchor.MiddleCenter, FontStyle.Bold);
            sub1 = Label(langPanel.transform, "Dil seç · Choose language", 42, new Vector2(0.5f, 0.58f), Vector2.zero, Color.white);
            Btn(langPanel.transform, "Türkçe", new Vector2(0.5f, 0.47f), Vector2.zero, new Vector2(560, 130), Gold, new Color(0.23f, 0.13f, 0.02f), () => ChooseLang("tr"), 52);
            Btn(langPanel.transform, "English", new Vector2(0.5f, 0.38f), Vector2.zero, new Vector2(560, 130), Tq, Color.white, () => ChooseLang("en"), 52);
            Label(langPanel.transform, "Bir Mr. Anduv! yapımıdır.", 34, new Vector2(0.5f, 0), new Vector2(0, 90), new Color(1, 1, 1, 0.9f));

            // ----- menu -----
            menuPanel = Panel("Menu", Color.clear);
            var topShade = Box(menuPanel.transform, new Vector2(0.5f, 1), new Vector2(0, -230), new Vector2(3000, 460), new Color(0, 0, 0, 0.35f));
            btnLangChip = Btn(menuPanel.transform, "TR / EN", new Vector2(1, 1), new Vector2(-130, -90), new Vector2(200, 80), Deep, Color.white, () => ShowLang(), 32);
            title2 = Label(menuPanel.transform, "UÇ YURDU", 120, new Vector2(0.5f, 1), new Vector2(0, -230), Gold, 1000, TextAnchor.MiddleCenter, FontStyle.Bold);
            tag = Label(menuPanel.transform, "", 40, new Vector2(0.5f, 1), new Vector2(0, -330), Color.white);
            var sheet = Box(menuPanel.transform, new Vector2(0.5f, 0), new Vector2(0, 380), new Vector2(1000, 700), Deep, round);
            var tabs = Box(sheet.transform, new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(920, 110), new Color(0, 0, 0, 0.4f), round);
            btnFree = Btn(tabs.transform, "", new Vector2(0.25f, 0.5f), Vector2.zero, new Vector2(445, 92), Gold, new Color(0.23f, 0.13f, 0.02f), () => Tab("free"), 44);
            btnCamp = Btn(tabs.transform, "", new Vector2(0.75f, 0.5f), Vector2.zero, new Vector2(445, 92), new Color(1, 1, 1, 0.06f), Color.white, () => Tab("camp"), 44);
            tabFree = btnFree.GetComponent<Image>(); tabCamp = btnCamp.GetComponent<Image>(); tabFreeT = btnFree.GetComponentInChildren<Text>(); tabCampT = btnCamp.GetComponentInChildren<Text>();
            freePanel = Node(sheet.transform, "free"); Stretch(RT(freePanel));
            freeDesc = Label(freePanel.transform, "", 38, new Vector2(0.5f, 0.6f), Vector2.zero, Color.white, 860);
            recText = Label(freePanel.transform, "", 34, new Vector2(0.5f, 0.38f), Vector2.zero, Gold, 860);
            Btn(freePanel.transform, "", new Vector2(0.5f, 0.17f), Vector2.zero, new Vector2(480, 120), Gold, new Color(0.23f, 0.13f, 0.02f), () => Play("free"), 50).name = "go";
            campPanel = Node(sheet.transform, "camp"); Stretch(RT(campPanel));
            campDesc = Label(campPanel.transform, "", 34, new Vector2(0.5f, 0.66f), Vector2.zero, Color.white, 860);
            BuildChapters(campPanel.transform);
            Btn(campPanel.transform, "", new Vector2(0.5f, 0.13f), Vector2.zero, new Vector2(520, 110), Tq, Color.white, () => Play("camp"), 46).name = "go";
            credit = Label(menuPanel.transform, "Bir Mr. Anduv! yapımıdır.", 34, new Vector2(0.5f, 0), new Vector2(0, 60), new Color(1, 1, 1, 0.92f));

            // ----- pause / end -----
            pausePanel = Panel("Pause", new Color(0.03f, 0.04f, 0.02f, 0.72f));
            pauseT = Label(pausePanel.transform, "", 96, new Vector2(0.5f, 0.62f), Vector2.zero, Gold, 1000, TextAnchor.MiddleCenter, FontStyle.Bold);
            btnResume = Btn(pausePanel.transform, "", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 120), Gold, new Color(0.23f, 0.13f, 0.02f), () => Pause(false), 48);
            btnMenu1 = Btn(pausePanel.transform, "", new Vector2(0.5f, 0.41f), Vector2.zero, new Vector2(520, 120), Tq, Color.white, ToMenu, 48);
            endPanel = Panel("End", new Color(0.03f, 0.04f, 0.02f, 0.72f));
            endTitle = Label(endPanel.transform, "", 84, new Vector2(0.5f, 0.64f), Vector2.zero, Gold, 1000, TextAnchor.MiddleCenter, FontStyle.Bold);
            endBody = Label(endPanel.transform, "", 40, new Vector2(0.5f, 0.56f), Vector2.zero, Color.white, 900);
            btnAgain = Btn(endPanel.transform, "", new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(520, 120), Gold, new Color(0.23f, 0.13f, 0.02f), () => Play(mode == "menu" ? "free" : mode), 48);
            btnMenu2 = Btn(endPanel.transform, "", new Vector2(0.5f, 0.36f), Vector2.zero, new Vector2(520, 120), Tq, Color.white, ToMenu, 48);
            Show(langPanel);
        }

        static readonly string[] ChapTr = { "Kapadokya", "Ahlat", "Söğüt", "Erciyes", "Van Gölü", "Nemrut", "Pamukkale", "Uzungöl", "Ani", "Hasankeyf", "Bozcaada", "Ağrı Eteği", "Munzur", "Salda", "Ötüken", "Isık Göl", "Altay", "Semerkant", "Buhara", "Hazar Kıyısı" };
        static readonly string[] ChapEn = { "Cappadocia", "Ahlat", "Söğüt", "Erciyes", "Lake Van", "Nemrut", "Pamukkale", "Uzungöl", "Ani", "Hasankeyf", "Bozcaada", "Ararat Foothills", "Munzur", "Salda", "Ötüken", "Issyk-Kul", "Altai", "Samarkand", "Bukhara", "Caspian Shore" };

        void BuildChapters(Transform p)
        {
            var view = Node(p, "chapters"); var vr = RT(view); vr.anchorMin = vr.anchorMax = new Vector2(0.5f, 0.42f); vr.sizeDelta = new Vector2(900, 190);
            view.AddComponent<RectMask2D>();
            var img = view.AddComponent<Image>(); img.color = new Color(0, 0, 0, 0.01f);
            var sr = view.AddComponent<ScrollRect>(); sr.horizontal = true; sr.vertical = false; sr.movementType = ScrollRect.MovementType.Elastic;
            var content = Node(view.transform, "content"); var cr = RT(content);
            cr.anchorMin = new Vector2(0, 0); cr.anchorMax = new Vector2(0, 1); cr.pivot = new Vector2(0, 0.5f);
            int n = ChapTr.Length + 1; cr.sizeDelta = new Vector2(n * 180 + 20, 0); cr.anchoredPosition = Vector2.zero;
            sr.content = cr; sr.viewport = vr;
            bool done = PlayerPrefs.GetInt("uy_c1", 0) == 1;
            for (int i = 0; i < n; i++)
            {
                bool last = i == n - 1;
                Color c = i == 0 ? (done ? new Color(0.48f, 0.36f, 0.09f) : Tq) : new Color(0.15f, 0.14f, 0.12f, 0.9f);
                var nd = Box(content.transform, new Vector2(0, 0.5f), new Vector2(100 + i * 180, 0), new Vector2(164, 170), c, round);
                nd.raycastTarget = true;
                Label(nd.transform, last ? "…" : (i + 1).ToString(), 52, new Vector2(0.5f, 0.66f), Vector2.zero, i == 0 ? Color.white : Gold, 160, TextAnchor.MiddleCenter, FontStyle.Bold);
                var nm = Label(nd.transform, last ? "1923" : ChapTr[i], 26, new Vector2(0.5f, 0.28f), Vector2.zero, new Color(1, 1, 1, i == 0 ? 1f : 0.6f), 160);
                if (!last) chapNames.Add(nm);
            }
        }

        void Show(GameObject p)
        {
            foreach (var g in new[] { langPanel, menuPanel, hudPanel, pausePanel, endPanel }) g.SetActive(g == p || (g == hudPanel && (p == pausePanel)));
        }

        void ApplyLang()
        {
            tag.text = L("Akçe topla, yurdunu kur, obanı koru.", "Gather coins, build your homeland, guard your camp.");
            tabFreeT.text = L("Serbest", "Free Ride"); tabCampT.text = L("Sefer", "Campaign");
            freeDesc.text = L("Sonsuz dalgalar. Akçeleri topla, işaretli karelerde durup yurdunu inşa et. Ne kadar dayanabilirsin?", "Endless waves. Collect coins, stand on marked plots to build your homeland. How long can you hold?");
            campDesc.text = L("1923 bölümlük sefer. Önce Anadolu'nun güzellikleri, sonra bozkırın derinlikleri.", "A 1923-chapter campaign: Anatolia's wonders first, then deep into the steppe.");
            int best = PlayerPrefs.GetInt("uy_best", 0);
            recText.text = best > 0 ? L("En iyi: Dalga ", "Best: Wave ") + best : L("Henüz rekor yok", "No record yet");
            SetText(freePanel.transform.Find("go").GetComponent<Button>(), L("Başla", "Start"));
            SetText(campPanel.transform.Find("go").GetComponent<Button>(), L("Bölüm 1'i Oyna", "Play Chapter 1"));
            for (int i = 0; i < chapNames.Count; i++) chapNames[i].text = Lang == "tr" ? ChapTr[i] : ChapEn[i];
            pauseT.text = L("Mola", "Paused"); SetText(btnResume, L("Devam", "Resume")); SetText(btnMenu1, L("Ana Menü", "Main Menu"));
            SetText(btnAgain, L("Tekrar", "Again")); SetText(btnMenu2, L("Ana Menü", "Main Menu"));
        }

        string curTab = "free";
        void Tab(string t)
        {
            curTab = t;
            bool f = t == "free";
            freePanel.SetActive(f); campPanel.SetActive(!f);
            tabFree.color = f ? Gold : new Color(1, 1, 1, 0.06f); tabCamp.color = f ? new Color(1, 1, 1, 0.06f) : Gold;
            tabFreeT.color = f ? new Color(0.23f, 0.13f, 0.02f) : Color.white; tabCampT.color = f ? Color.white : new Color(0.23f, 0.13f, 0.02f);
        }

        void ShowLang() { state = "lang"; Show(langPanel); }

        void ChooseLang(string l)
        {
            Lang = l; ApplyLang(); Tab(curTab);
            foreach (var p in pads) p.label.text = Name(p.def.type);
            Sfx.I.StartAmbience();
            state = "menu"; Show(menuPanel);
        }

        void Play(string m)
        {
            NewSession(m);
            state = "play"; paused = false; Show(hudPanel); camInit = false;
            tipText.text = L("Sürükle: atını sür · İşaretli karede dur: inşa et", "Drag: move · Stand on a marked plot: build"); tipT = 6f;
            Banner(m == "camp" ? L("Bölüm 1 · Kapadokya", "Chapter 1 · Cappadocia") : L("Serbest", "Free Ride"), "", 2.6f);
            Sfx.I.Play("horn", 0.6f, 1.3f);
        }

        void Pause(bool on)
        {
            if (state != "play") return;
            paused = on; Show(on ? pausePanel : hudPanel);
        }

        void ToMenu() { NewSession("menu"); state = "menu"; paused = false; camInit = false; ApplyLang(); Show(menuPanel); }

        void EndGame(bool won)
        {
            if (over) return; over = true;
            if (won) { PlayerPrefs.SetInt("uy_c1", 1); PlayerPrefs.Save(); Sfx.I.Play("win", 0.9f); }
            state = "end";
            endTitle.text = won ? L("Bölüm Tamamlandı!", "Chapter Complete!") : L("Otağ Düştü", "The Tent Has Fallen");
            endBody.text = won ? L("Kapadokya'da ilk oba kuruldu. Bölüm 2: Ahlat yakında.", "The first camp stands in Cappadocia. Chapter 2: Ahlat coming soon.")
                               : (Lang == "tr" ? "Dalga " + wave + " sonunda yurt düştü. " + kills + " eşkıya püskürtüldü." : "The camp fell at wave " + wave + ". " + kills + " raiders driven back.");
            Show(endPanel);
        }

        void Banner(string a, string b, float secs) { bannerA.text = a; bannerB.text = b; bannerT = secs; }

        void OnApplicationPause(bool p) { if (p && state == "play") Pause(true); }

        string lastHud;
        void UpdateHud()
        {
            if (state != "play") return;
            string w = waveActive ? L("Dalga ", "Wave ") + wave + (mode == "camp" ? "/5" : "")
                                  : L("Dalga ", "Wave ") + (wave + 1) + (mode == "camp" ? "/5" : "") + " · " + Mathf.CeilToInt(waveTimer) + "s";
            string s = akce + "|" + w;
            if (s != lastHud) { lastHud = s; coinText.text = akce.ToString(); waveText.text = w; }
            coinPulse = Mathf.Max(0, coinPulse - Time.deltaTime * 4f);
            coinIcon.localScale = Vector3.one * (1f + coinPulse * 0.25f);
            hpFill.rectTransform.sizeDelta = new Vector2(292f * (hero == null || hero.dead ? 0 : Mathf.Clamp01(hero.hp / hero.maxHp)), 14);
            bannerT -= Time.deltaTime; float ba = Mathf.Clamp01(bannerT * 2f);
            bannerA.color = new Color(Gold.r, Gold.g, Gold.b, ba); bannerB.color = new Color(1, 1, 1, ba);
            tipT -= Time.deltaTime; tipText.color = new Color(1, 1, 1, Mathf.Clamp01(tipT));
            hurtT = Mathf.Max(0, hurtT - Time.deltaTime); hurtImg.color = new Color(0.7f, 0.05f, 0.02f, hurtT * 0.35f + (hero != null && hero.dead ? 0.18f : 0));
            float scale = canvas.scaleFactor;
            joyBase.gameObject.SetActive(joyOn); joyKnob.gameObject.SetActive(joyOn);
            if (joyOn) { joyBase.anchoredPosition = joyO / scale; joyKnob.anchoredPosition = (joyO + joyD) / scale; }
            int k = 0;
            foreach (var e in enemies)
            {
                if (k >= marks.Count) break;
                if (e.dead) continue;
                var sp = cam.WorldToScreenPoint(e.transform.position + Vector3.up);
                if (sp.z > 0 && sp.x > 0 && sp.x < Screen.width && sp.y > 0 && sp.y < Screen.height) continue;
                var c = new Vector2(Screen.width / 2f, Screen.height / 2f); var d = new Vector2(sp.x, sp.y) - c; if (sp.z < 0) d = -d;
                float m = 30f * scale; float kx = (Screen.width / 2f - m) / Mathf.Max(0.001f, Mathf.Abs(d.x)), ky = (Screen.height / 2f - m) / Mathf.Max(0.001f, Mathf.Abs(d.y));
                var p = c + d * Mathf.Min(kx, ky);
                marks[k].gameObject.SetActive(true); marks[k].rectTransform.anchoredPosition = p / scale; k++;
            }
            for (; k < marks.Count; k++) marks[k].gameObject.SetActive(false);
        }
    }
}
