using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace UcYurdu.EditorTools
{
    // Called by GameCI (buildMethod). Sets up URP, bakes the ground, makes materials, nature prefabs, characters and the scene, then builds.
    public static class BuildScript
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string Art = "Assets/UcYurdu/Art/";
        const string Tex = "Assets/UcYurdu/Art/Tex/";
        const string Gen = "Assets/UcYurdu/Generated/";
        const string Res = "Assets/UcYurdu/Resources/";

        static string Arg(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return fallback;
        }

        static void Dir(string p) { Directory.CreateDirectory(p); }

        // ---------------- URP ----------------
        static void SetupURP()
        {
            Dir("Assets/UcYurdu/Settings");
            var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
            var ppd = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (ppd != null) rd.postProcessData = ppd;
            AssetDatabase.CreateAsset(rd, "Assets/UcYurdu/Settings/Renderer.asset");
            var pa = UniversalRenderPipelineAsset.Create(rd);
            AssetDatabase.CreateAsset(pa, "Assets/UcYurdu/Settings/URP.asset");
            var so = new SerializedObject(pa);
            void SetB(string n, bool v) { var p = so.FindProperty(n); if (p != null) p.boolValue = v; }
            void SetI(string n, int v) { var p = so.FindProperty(n); if (p != null) p.intValue = v; }
            void SetF(string n, float v) { var p = so.FindProperty(n); if (p != null) p.floatValue = v; }
            SetB("m_SupportsHDR", true);
            SetI("m_MSAA", 4);
            SetF("m_ShadowDistance", 70f);
            SetI("m_ShadowCascadeCount", 2);
            SetB("m_MainLightShadowsSupported", true);
            SetI("m_MainLightShadowmapResolution", 2048);
            SetI("m_AdditionalLightsRenderingMode", 1);
            SetI("m_AdditionalLightsPerObjectLimit", 4);
            SetB("m_AdditionalLightShadowsSupported", false);
            SetB("m_SoftShadowsSupported", true);
            so.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.defaultRenderPipeline = pa;
            int cur = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pa;
            }
            QualitySettings.SetQualityLevel(cur, false);
            EditorUtility.SetDirty(pa);
        }

        static void SetupVolume()
        {
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(prof, Res + "Look.asset");
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            var ca = prof.Add<ColorAdjustments>(true); ca.saturation.Override(10f); ca.contrast.Override(14f); ca.postExposure.Override(0.35f);
            var bl = prof.Add<Bloom>(true); bl.intensity.Override(0.55f); bl.threshold.Override(1.0f); bl.scatter.Override(0.65f);
            var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.24f); vg.smoothness.Override(0.5f);
            var wb = prof.Add<WhiteBalance>(true); wb.temperature.Override(7f); wb.tint.Override(2f);
            var smh = prof.Add<ShadowsMidtonesHighlights>(true); smh.shadows.Override(new Vector4(0.95f, 0.98f, 1.08f, 0f)); smh.highlights.Override(new Vector4(1.06f, 1.02f, 0.94f, 0f));
            foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
            EditorUtility.SetDirty(prof);
        }

        // ---------------- textures ----------------
        static Texture2D LoadFile(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(path));
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Bilinear;
            return t;
        }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        static void BakeGround()
        {
            Dir(Gen);
            var grass = LoadFile(Tex + "aerial_grass_rock_diff.jpg");
            var grass2 = LoadFile(Tex + "sparse_grass_diff.jpg");
            var dirt = LoadFile(Tex + "grass_path_2_diff.jpg");
            var mud = LoadFile(Tex + "dirt_aerial_02_diff.jpg");
            const int M = 256; const int N = 2048; float H = Layout.BakeHalf;
            var df = new float[M * M];
            for (int j = 0; j < M; j++)
                for (int i = 0; i < M; i++)
                {
                    var p = new Vector3(-H + (i + 0.5f) / M * 2 * H, 0, -H + (j + 0.5f) / M * 2 * H);
                    df[j * M + i] = Layout.PathDist(p);
                }
            float Df(float wx, float wz)
            {
                float fx = (wx + H) / (2 * H) * M - 0.5f, fz = (wz + H) / (2 * H) * M - 0.5f;
                int x0 = Mathf.Clamp((int)Mathf.Floor(fx), 0, M - 1), z0 = Mathf.Clamp((int)Mathf.Floor(fz), 0, M - 1);
                int x1 = Mathf.Min(M - 1, x0 + 1), z1 = Mathf.Min(M - 1, z0 + 1);
                float tx = Mathf.Clamp01(fx - x0), tz = Mathf.Clamp01(fz - z0);
                float a = Mathf.Lerp(df[z0 * M + x0], df[z0 * M + x1], tx), b = Mathf.Lerp(df[z1 * M + x0], df[z1 * M + x1], tx);
                return Mathf.Lerp(a, b, tz);
            }
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float wx = -H + (x + 0.5f) / N * 2 * H, wz = -H + (y + 0.5f) / N * 2 * H;
                    Color g = grass.GetPixelBilinear(wx / 9f, wz / 9f);
                    Color g2 = grass2.GetPixelBilinear(wx / 3.2f, wz / 3.2f);
                    float lum = (g.r * 0.3f + g.g * 0.59f + g.b * 0.11f) / 0.36f;
                    float lum2 = (g2.r * 0.3f + g2.g * 0.59f + g2.b * 0.11f) / 0.24f;
                    float detail = Mathf.Clamp(lum * 0.55f + lum2 * 0.45f, 0.45f, 1.6f);
                    float n1 = Mathf.PerlinNoise(wx * 0.05f + 13.1f, wz * 0.05f + 7.7f);
                    float n2 = Mathf.PerlinNoise(wx * 0.35f + 3.3f, wz * 0.35f + 1.1f);
                    float n3 = Mathf.PerlinNoise(wx * 0.12f + 21f, wz * 0.12f + 5f);
                    Color lush = Color.Lerp(new Color(0.25f, 0.33f, 0.14f), new Color(0.37f, 0.45f, 0.2f), n1);
                    lush = Color.Lerp(lush, new Color(0.45f, 0.5f, 0.24f), Smooth(0.55f, 0.8f, n3) * 0.6f);
                    Color c = lush * (0.4f + 0.68f * detail);
                    // dry golden steppe patches
                    float dry = Smooth(0.64f, 0.82f, Mathf.PerlinNoise(wx * 0.03f + 41f, wz * 0.03f + 9f));
                    c = Color.Lerp(c, new Color(0.62f, 0.58f, 0.3f) * (0.7f + 0.35f * detail), dry * 0.5f);
                    // roads
                    float d = Df(wx, wz) + (n2 - 0.5f) * 0.8f;
                    float road = 1f - Smooth(1.15f, 1.95f, d);
                    float r = Mathf.Sqrt(wx * wx + wz * wz) + (n2 - 0.5f) * 1.2f + (n1 - 0.5f) * 1.6f;
                    float plaza = 1f - Smooth(Layout.PlazaR - 1.6f, Layout.PlazaR - 0.2f, r);
                    Color dc = dirt.GetPixelBilinear(wx / 3.0f, wz / 3.0f);
                    Color mc = mud.GetPixelBilinear(wx / 6f, wz / 6f);
                    float dl = (dc.r * 0.3f + dc.g * 0.59f + dc.b * 0.11f) / 0.5f;
                    Color dirtC = Color.Lerp(new Color(0.56f, 0.45f, 0.32f), new Color(0.66f, 0.55f, 0.4f), n2) * (0.5f + 0.62f * dl);
                    dirtC = Color.Lerp(dirtC, mc * 1.05f, 0.3f);
                    float edge = Smooth(1.5f, 1.95f, d) * (1f - Smooth(1.95f, 3.0f, d));
                    c *= 1f - edge * 0.2f;
                    float dirtMask = Mathf.Max(road, plaza);
                    c = Color.Lerp(c, dirtC, dirtMask);
                    // wheel ruts
                    float rut = Mathf.Abs(Mathf.Abs(d) - 0.55f);
                    c *= 1f - road * (1f - Smooth(0f, 0.18f, rut)) * 0.18f;
                    // damp shore
                    var pp = new Vector3(wx, 0, wz);
                    if (Layout.InPond(pp, 1.6f)) c = Color.Lerp(c, c * 0.55f, Layout.InPond(pp, 0.6f) ? 0.8f : 0.4f);
                    c.a = 1f;
                    px[y * N + x] = c;
                }
            var outT = new Texture2D(N, N, TextureFormat.RGB24, false);
            outT.SetPixels32(px); outT.Apply();
            File.WriteAllBytes(Gen + "ground.jpg", outT.EncodeToJPG(93));
            AssetDatabase.ImportAsset(Gen + "ground.jpg");
        }

        static void SavePng(string path, int n, Func<int, int, Color> f)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) t.SetPixel(x, y, f(x, y));
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
        }

        static void MakeGeneratedTextures()
        {
            Dir(Gen);
            // building plot marker: dark fill, white corner brackets, dashed inner frame
            SavePng(Gen + "pad.png", 256, (x, y) =>
            {
                float u = x / 255f, v = y / 255f;
                float edge = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
                Color c = new Color(0.05f, 0.08f, 0.03f, edge > 0.04f ? 0.5f : 0f);
                bool nearCorner = (u < 0.3f || u > 0.7f) && (v < 0.3f || v > 0.7f);
                if (nearCorner && edge > 0.025f && edge < 0.085f) c = new Color(1, 1, 1, 0.95f);
                bool dash = edge > 0.15f && edge < 0.175f && ((int)((u + v) * 16) % 2 == 0);
                if (dash) c = new Color(1, 1, 1, 0.45f);
                return c;
            });
            SavePng(Gen + "fx_soft.png", 128, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64, 64)) / 64f;
                float a = Mathf.Clamp01(1 - d); a = a * a;
                return new Color(1, 1, 1, a);
            });
            Dir(Res + "UI");
            SavePng(Res + "UI/ui_round.png", 64, (x, y) =>
            {
                float rx = Mathf.Max(0, Mathf.Max(22 - x, x - 41)), ry = Mathf.Max(0, Mathf.Max(22 - y, y - 41));
                float d = Mathf.Sqrt(rx * rx + ry * ry);
                return new Color(1, 1, 1, Mathf.Clamp01(22.5f - d));
            });
            SavePng(Res + "UI/ui_circle.png", 128, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64, 64));
                return new Color(1, 1, 1, Mathf.Clamp01(62f - d));
            });
            SavePng(Res + "UI/ui_coin.png", 128, (x, y) =>
            {
                var p = new Vector2(x + 0.5f, y + 0.5f) - new Vector2(64, 64); float d = p.magnitude;
                float a = Mathf.Clamp01(60f - d);
                Color rim = new Color(0.55f, 0.33f, 0.05f), face = new Color(0.98f, 0.76f, 0.24f), hi = new Color(1f, 0.95f, 0.7f);
                Color c = d > 48 ? rim : Color.Lerp(face, hi, Mathf.Clamp01(1f - Vector2.Distance(p, new Vector2(-16, 18)) / 34f));
                if (d < 30 && d > 25) c = rim * 1.2f;
                c.a = a; return c;
            });
        }

        // ---------------- materials ----------------
        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        static Material MakeMat(string name, string baseTex, string normalTex, Color tint, float smooth = 0.2f, float metal = 0f)
        {
            var m = new Material(Lit);
            if (baseTex != null)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(baseTex);
                if (t != null) m.SetTexture("_BaseMap", t); else Debug.LogWarning("UY missing texture " + baseTex);
            }
            if (normalTex != null)
            {
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normalTex);
                if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            }
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, Res + "Mats/" + name + ".mat");
            return m;
        }

        static void Transparent(Material m, bool additive = false)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000;
            m.SetFloat("_SrcBlend", (float)(additive ? BlendMode.One : BlendMode.SrcAlpha));
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }

        static void AlphaClip(Material m, float cut)
        {
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", cut); m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f); m.doubleSidedGI = true;
        }

        static void SetupMats()
        {
            Dir(Res + "Mats");
            string T(string n) => Tex + n;
            MakeMat("Ground", Gen + "ground.jpg", null, Color.white, 0.06f);
            MakeMat("Flat", null, null, Color.white, 0.3f);
            MakeMat("Stone", T("castle_brick_07_diff.jpg"), T("castle_brick_07_nor.jpg"), new Color(0.95f, 0.9f, 0.82f), 0.12f);
            MakeMat("Plaster", T("white_plaster_02_diff.jpg"), T("white_plaster_02_nor.jpg"), new Color(1f, 0.97f, 0.9f), 0.1f);
            MakeMat("Cloth", null, T("fabric_pattern_05_nor.jpg"), new Color(0.95f, 0.9f, 0.78f), 0.15f);
            MakeMat("ClothRed", null, T("fabric_pattern_05_nor.jpg"), new Color(0.62f, 0.08f, 0.09f), 0.22f);
            MakeMat("ClothTq", null, T("fabric_pattern_05_nor.jpg"), new Color(0.1f, 0.55f, 0.55f), 0.2f);
            MakeMat("RoofTq", T("roof_tiles_diff.jpg"), T("roof_tiles_nor.jpg"), new Color(0.35f, 0.85f, 0.82f), 0.35f);
            MakeMat("Thatch", T("thatch_roof_angled_diff.jpg"), T("thatch_roof_angled_nor.jpg"), new Color(1f, 0.92f, 0.8f), 0.05f);
            MakeMat("Wood", T("medieval_wood_diff.jpg"), T("medieval_wood_nor.jpg"), Color.white, 0.2f);
            MakeMat("Planks", T("weathered_planks_diff.jpg"), T("weathered_planks_nor.jpg"), new Color(1f, 0.9f, 0.78f), 0.15f);
            MakeMat("Tuff", T("sandstone_cracks_diff.jpg"), T("sandstone_cracks_nor.jpg"), new Color(1.05f, 0.95f, 0.82f), 0.08f);
            MakeMat("TuffCap", T("rock_boulder_dry_diff.jpg"), T("rock_boulder_dry_nor.jpg"), new Color(0.55f, 0.42f, 0.32f), 0.1f);
            MakeMat("Rock", T("rock_boulder_dry_diff.jpg"), T("rock_boulder_dry_nor.jpg"), new Color(0.85f, 0.82f, 0.78f), 0.12f);
            MakeMat("Bark", T("bark_diff.jpg"), null, new Color(0.7f, 0.6f, 0.5f), 0.1f);
            MakeMat("Needles", T("sparse_grass_diff.jpg"), T("sparse_grass_nor.jpg"), new Color(0.75f, 1.25f, 0.62f), 0.12f);
            MakeMat("NeedlesDark", T("sparse_grass_diff.jpg"), T("sparse_grass_nor.jpg"), new Color(0.55f, 0.95f, 0.5f), 0.12f);
            var gold = MakeMat("Gold", null, null, new Color(1f, 0.78f, 0.3f), 0.75f, 0.55f);
            gold.EnableKeyword("_EMISSION"); gold.SetColor("_EmissionColor", new Color(0.45f, 0.28f, 0.04f)); gold.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            MakeMat("Iron", null, null, new Color(0.55f, 0.56f, 0.6f), 0.7f, 0.9f);
            MakeMat("Hair", null, null, new Color(0.08f, 0.06f, 0.05f), 0.3f);
            var glow = MakeMat("Glow", null, null, new Color(1f, 0.55f, 0.2f), 0.5f);
            glow.EnableKeyword("_EMISSION"); glow.SetColor("_EmissionColor", new Color(1f, 0.45f, 0.12f) * 3f); glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            var water = MakeMat("Water", null, T("sparse_grass_nor.jpg"), new Color(0.12f, 0.42f, 0.5f, 0.82f), 0.96f);
            water.SetTextureScale("_BaseMap", new Vector2(5, 5)); Transparent(water);
            var pad = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            pad.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "pad.png")); pad.SetColor("_BaseColor", Color.white); Transparent(pad);
            AssetDatabase.CreateAsset(pad, Res + "Mats/Pad.mat");
            var padFill = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            padFill.SetColor("_BaseColor", new Color(1f, 0.78f, 0.25f, 0.55f)); Transparent(padFill);
            AssetDatabase.CreateAsset(padFill, Res + "Mats/PadFill.mat");
            var soft = AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "fx_soft.png");
            var ps = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var fx = new Material(ps); fx.SetTexture("_BaseMap", soft); fx.SetColor("_BaseColor", Color.white); Transparent(fx);
            AssetDatabase.CreateAsset(fx, Res + "Mats/FxAlpha.mat");
            var fxa = new Material(ps); fxa.SetTexture("_BaseMap", soft); fxa.SetColor("_BaseColor", Color.white); Transparent(fxa, true);
            AssetDatabase.CreateAsset(fxa, Res + "Mats/FxAdd.mat");
            var sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", 0.035f); sky.SetFloat("_AtmosphereThickness", 0.9f); sky.SetFloat("_Exposure", 1.15f);
            sky.SetColor("_SkyTint", new Color(0.55f, 0.65f, 0.8f)); sky.SetColor("_GroundColor", new Color(0.35f, 0.33f, 0.3f));
            AssetDatabase.CreateAsset(sky, Res + "Mats/Sky.mat");
        }

        // ---------------- nature prefabs (Poly Haven) ----------------
        static readonly Dictionary<string, Material> natMats = new Dictionary<string, Material>();

        static Material NatureMat(string model, string matName, string[] files)
        {
            var diffs = files.Where(f => f.Contains("_diffa_")).ToList();
            bool alpha = diffs.Count > 0;
            if (!alpha) diffs = files.Where(f => f.Contains("_diff_")).ToList();
            string KeyOf(string f) => Path.GetFileNameWithoutExtension(f).Replace(model + "_", "").Replace("_diffa_1k", "").Replace("_diff_1k", "");
            string pick = diffs.FirstOrDefault(f => { var k = KeyOf(f); return k.Length > 0 && k != model && matName.ToLowerInvariant().Contains(k.ToLowerInvariant()); }) ?? diffs.FirstOrDefault();
            if (pick == null) return AssetDatabase.LoadAssetAtPath<Material>(Res + "Mats/Rock.mat");
            string stem = Path.GetFileName(pick).Split(new[] { "_diff" }, StringSplitOptions.None)[0];
            string nor = files.FirstOrDefault(f => f.Contains("_nor_gl") && Path.GetFileName(f).StartsWith(stem));
            string key = model + "|" + stem;
            if (natMats.TryGetValue(key, out var m)) return m;
            m = MakeMat("N_" + stem, pick, nor, Color.white, 0.12f);
            if (alpha) AlphaClip(m, 0.42f);
            natMats[key] = m;
            return m;
        }

        static void BuildNature()
        {
            Dir(Res + "Nature");
            foreach (var dirFull in Directory.GetDirectories(Art + "Nature"))
            {
                string dir = dirFull.Replace('\\', '/');
                string name = Path.GetFileName(dir);
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "/" + name + ".fbx");
                if (fbx == null) { Debug.LogWarning("UY missing model " + name); continue; }
                var files = Directory.GetFiles(dir).Where(f => !f.EndsWith(".meta")).Select(f => f.Replace('\\', '/')).ToArray();
                var inst = (GameObject)UnityEngine.Object.Instantiate(fbx);
                inst.name = name;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterials = r.sharedMaterials.Select(x => NatureMat(name, x == null ? "" : x.name, files)).ToArray();
                    r.shadowCastingMode = ShadowCastingMode.On;
                }
                PrefabUtility.SaveAsPrefabAsset(inst, Res + "Nature/" + name + ".prefab");
                UnityEngine.Object.DestroyImmediate(inst);
            }
        }

        // ---------------- animator ----------------
        static readonly Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();

        static void LoadClips(string path)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                var c = o as AnimationClip;
                if (c == null || c.name.StartsWith("__preview")) continue;
                string n = c.name; int bar = n.LastIndexOf('|'); if (bar >= 0) n = n.Substring(bar + 1);
                if (!clips.ContainsKey(n)) clips[n] = c;
            }
        }

        static AnimationClip Clip(params string[] names)
        {
            foreach (var n in names) if (clips.TryGetValue(n, out var c)) return c;
            foreach (var n in names) foreach (var kv in clips) if (kv.Key.Contains(n)) return kv.Value;
            Debug.LogWarning("UY missing clip " + string.Join("/", names));
            return clips.Values.FirstOrDefault();
        }

        static AvatarMask UpperMask()
        {
            var m = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) m.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            AssetDatabase.CreateAsset(m, Res + "UpperBody.mask");
            return m;
        }

        static AnimatorController BuildAnimator()
        {
            LoadClips(Art + "Anim/UAL1_Standard.fbx");
            LoadClips(Art + "Anim/UAL2_Standard.fbx");
            Debug.Log("UY clips: " + string.Join(", ", clips.Keys.OrderBy(k => k)));
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(Res + "Unit.controller");
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
            var sm = ctrl.layers[0].stateMachine;
            var loco = ctrl.CreateBlendTreeInController("Loco", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Idle_Loop"), 0f);
            tree.AddChild(Clip("Walk_Loop"), 1.5f);
            tree.AddChild(Clip("Jog_Fwd_Loop"), 3.6f);
            tree.AddChild(Clip("Sprint_Loop"), 6.5f);
            sm.defaultState = loco;
            var atk = sm.AddState("Attack"); atk.motion = Clip("Sword_Regular_A", "Sword_Attack");
            var ta = loco.AddTransition(atk); ta.AddCondition(AnimatorConditionMode.If, 0, "Attack"); ta.duration = 0.08f; ta.hasExitTime = false;
            var tab = atk.AddTransition(loco); tab.hasExitTime = true; tab.exitTime = 0.85f; tab.duration = 0.15f;
            var death = sm.AddState("Death"); death.motion = Clip("Death01");
            var tx = sm.AddAnyStateTransition(death); tx.AddCondition(AnimatorConditionMode.If, 0, "Dead"); tx.duration = 0.1f; tx.canTransitionToSelf = false;

            ctrl.AddLayer("Upper");
            var layers = ctrl.layers;
            layers[1].avatarMask = UpperMask();
            layers[1].defaultWeight = 1f;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            ctrl.layers = layers;
            var usm = ctrl.layers[1].stateMachine;
            var empty = usm.AddState("Empty");
            usm.defaultState = empty;
            var shoot = usm.AddState("Shoot"); shoot.motion = Clip("Spell_Simple_Shoot", "OverhandThrow"); shoot.speed = 1.6f;
            var ts = empty.AddTransition(shoot); ts.AddCondition(AnimatorConditionMode.If, 0, "Shoot"); ts.duration = 0.05f; ts.hasExitTime = false;
            var ts2 = shoot.AddTransition(shoot); ts2.AddCondition(AnimatorConditionMode.If, 0, "Shoot"); ts2.duration = 0.05f; ts2.hasExitTime = false;
            var tb = shoot.AddTransition(empty); tb.hasExitTime = true; tb.exitTime = 0.8f; tb.duration = 0.2f;
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        // ---------------- characters (Quaternius CC0) ----------------
        static Material skinMat, eyeMat;
        static readonly Dictionary<string, Material> outfitMats = new Dictionary<string, Material>();

        static Material OutfitMat(string kind, Color tint)
        {
            string key = kind + ColorUtility.ToHtmlStringRGB(tint);
            if (outfitMats.TryGetValue(key, out var m)) return m;
            string tex = kind == "Ranger" ? "T_Ranger" : "T_Peasant";
            m = MakeMat("Outfit_" + key, Art + "Textures/" + tex + "_BaseColor.png", Art + "Textures/" + tex + "_Normal.png", tint, 0.28f);
            outfitMats[key] = m;
            return m;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r != null) return r; }
            return null;
        }

        static Mesh TrimBody(Mesh src, float keepFrac)
        {
            var b = src.bounds; float cut = b.min.y + b.size.y * keepFrac;
            var v = src.vertices;
            var m = UnityEngine.Object.Instantiate(src);
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tri = src.GetTriangles(s); var keep = new List<int>();
                for (int i = 0; i < tri.Length; i += 3)
                    if (v[tri[i]].y > cut || v[tri[i + 1]].y > cut || v[tri[i + 2]].y > cut) { keep.Add(tri[i]); keep.Add(tri[i + 1]); keep.Add(tri[i + 2]); }
                m.SetTriangles(keep, s);
            }
            m.name = src.name + "_head";
            return m;
        }

        static void AttachPart(GameObject root, string fbx, Func<string, Material> mat, string[] skipMeshes)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Characters/" + fbx + ".fbx");
            if (src == null) { Debug.LogWarning("UY missing part " + fbx); return; }
            var inst = UnityEngine.Object.Instantiate(src);
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skipMeshes != null && skipMeshes.Any(s => smr.name.Contains(s))) continue;
                var bones = new Transform[smr.bones.Length];
                bool ok = true;
                for (int i = 0; i < bones.Length; i++)
                {
                    bones[i] = smr.bones[i] == null ? null : FindDeep(root.transform, smr.bones[i].name);
                    if (smr.bones[i] != null && bones[i] == null) ok = false;
                }
                if (!ok) { Debug.LogWarning("UY bone mismatch in " + fbx + "/" + smr.name); continue; }
                var go = new GameObject(smr.name); go.transform.SetParent(root.transform, false);
                var n = go.AddComponent<SkinnedMeshRenderer>();
                n.sharedMesh = smr.sharedMesh; n.bones = bones;
                n.rootBone = smr.rootBone == null ? null : FindDeep(root.transform, smr.rootBone.name);
                n.sharedMaterials = smr.sharedMaterials.Select(x => mat(x == null ? "" : x.name)).ToArray();
                n.updateWhenOffscreen = true;
            }
            UnityEngine.Object.DestroyImmediate(inst);
        }

        static void BuildCharacter(string id, string outfit, Color outfitTint, string hair, Color hairTint, bool beard, string[] skip, AnimatorController ctrl)
        {
            var baseFbx = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Characters/Superhero_Male_FullBody.fbx");
            var root = (GameObject)UnityEngine.Object.Instantiate(baseFbx);
            root.name = id;
            var anim = root.GetComponent<Animator>();
            if (anim == null) anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var hairM = MakeMat("Hair_" + id, Art + "Textures/T_Hair_1_BaseColor.png", null, hairTint, 0.25f);
            Material Pick(string n)
            {
                if (n.Contains("Ranger")) return OutfitMat("Ranger", outfitTint);
                if (n.Contains("Peasant")) return OutfitMat("Peasant", outfitTint);
                if (n.Contains("Hair") || n.Contains("Brow")) return hairM;
                if (n.Contains("Eye")) return eyeMat;
                return skinMat;
            }
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var trimmed = TrimBody(smr.sharedMesh, 0.855f);
                AssetDatabase.CreateAsset(trimmed, Res + "Chars/" + id + "_" + smr.name + "_head.asset");
                smr.sharedMesh = trimmed;
                smr.sharedMaterials = smr.sharedMaterials.Select(x => Pick(x == null ? "" : x.name)).ToArray();
                smr.updateWhenOffscreen = true;
            }
            AttachPart(root, outfit, Pick, skip);
            if (hair != null) AttachPart(root, hair, Pick, null);
            if (beard) AttachPart(root, "Hair_Beard", Pick, null);
            AttachPart(root, "Eyebrows_Regular", Pick, null);
            PrefabUtility.SaveAsPrefabAsset(root, Res + "Chars/" + id + ".prefab");
            UnityEngine.Object.DestroyImmediate(root);
        }

        static void BuildCharacters(AnimatorController ctrl)
        {
            Dir(Res + "Chars");
            skinMat = MakeMat("Skin", null, null, new Color(0.86f, 0.64f, 0.5f), 0.32f);
            eyeMat = MakeMat("Eye", null, null, new Color(0.06f, 0.05f, 0.04f), 0.8f);
            BuildCharacter("bey", "Male_Ranger", new Color(0.78f, 0.22f, 0.2f), "Hair_Long", new Color(0.12f, 0.08f, 0.06f), true, new[] { "Acc_" }, ctrl);
            BuildCharacter("akinci", "Male_Ranger", new Color(0.25f, 0.55f, 0.75f), "Hair_Buzzed", new Color(0.15f, 0.1f, 0.07f), true, new[] { "Acc_", "Pauldron" }, ctrl);
            BuildCharacter("eskiya", "Male_Peasant", new Color(0.72f, 0.52f, 0.3f), "Hair_Buzzed", new Color(0.1f, 0.08f, 0.07f), true, null, ctrl);
            BuildCharacter("eskiya_agir", "Male_Ranger", new Color(0.55f, 0.58f, 0.66f), "Hair_SimpleParted", new Color(0.08f, 0.07f, 0.06f), true, null, ctrl);
        }

        // ---------------- scene + build ----------------
        public static void PrepareAll()
        {
            Dir("Assets/Scenes");
            Dir(Res); Dir(Res + "Mats"); Dir(Res + "UI"); Dir(Res + "Nature"); Dir(Res + "Chars"); Dir(Gen);
            AssetDatabase.Refresh();
            SetupURP();
            SetupVolume();
            MakeGeneratedTextures();
            BakeGround();
            AssetDatabase.Refresh();
            SetupMats();
            BuildNature();
            var ctrl = BuildAnimator();
            BuildCharacters(ctrl);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Game").AddComponent<UcYurdu.Game>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.companyName = "Mr. Anduv!";
            PlayerSettings.productName = "Uç Yurdu";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.anduv.ucyurdu");
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.anduv.ucyurdu");
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            AssetDatabase.SaveAssets();
        }

        public static void BuildWebGL()
        {
            PrepareAll();
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.ASTC;
            PlayerSettings.WebGL.dataCaching = false;
            PlayerSettings.WebGL.memorySize = 512;
            string path = Arg("-customBuildPath", "build/WebGL/UcYurdu");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
            Debug.Log("UY BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
    }
}
