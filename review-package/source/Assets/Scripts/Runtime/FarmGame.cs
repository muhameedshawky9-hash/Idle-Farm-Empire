using System;
using System.Collections.Generic;
using IdleFarm.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IdleFarm.Runtime
{
    /// Portrait-only farm: farm centered, money+production top, Shop/Storage/Upgrade bottom,
    /// touch pan + pinch zoom. Building/animal visuals use approved prefabs when assigned in
    /// FarmVisuals (Resources); until asset approval they are clearly-marked prototype blocks.
    public class FarmGame : MonoBehaviour
    {
        FarmEngine engine;
        Camera cam;
        Text moneyText, productionText, infoText, toastText;
        GameObject panel; GameObject toastBg; Text panelTitle; Transform panelContent; GameObject canvasGo; string currentPanel = "";
        readonly List<GameObject> animalViews = new List<GameObject>();
        readonly List<GameObject> cropViews = new List<GameObject>();
        GameObject landGate;
        float saveTimer, tickTimer, toastTimer;
        int lastChickens = -1, lastCows = -1;
        string cropSignature = "";
        string selected = "";
        int selectedField = -1;
        Vector3 camTarget = new Vector3(0, 0, -6f);
        float camDistance = 168f;
        GameObject worldRoot;
        bool evidenceCamera;
        int selectedParcelId = -1;
        Vector3 camGoal; bool flying;
        public int SelectedParcelId { get { return selectedParcelId; } }

        static long Now { get { return DateTimeOffset.UtcNow.ToUnixTimeSeconds(); } }

        void Awake()
        {
            Screen.orientation = ScreenOrientation.Portrait;
            var cfg = new FarmConfig();
            var state = SaveSystem.Load();
            bool isNew = state == null;
            if (isNew) state = FarmState.NewGame(cfg, Now);
            engine = new FarmEngine(cfg, state);
            var report = engine.ApplyOffline(Now);
            Debug.Log("FARM_BOOT start version=" + Application.version + " api=" + SystemInfo.graphicsDeviceType + " marker=" + TrialStoreConfig.InternalBuildMarker);
            SetupCamera();
            try { BuildWorld(); Debug.Log("FARM_BOOT world-ok"); }
            catch (System.Exception ex) { Debug.LogError("FARM_BOOT world-failed: " + ex); }
            BuildUI();
            Debug.Log("FARM_BOOT ui-ok");
            RefreshAnimals(); RefreshCrops(); RefreshHUD();
            if (!isNew && report.ElapsedSeconds > 300)
                ShowToast(Loc.T(
                    string.Format("While you were away ({0:0.0}h{1}): +{2} eggs, +{3} milk, {4} crops ready. Tap Collect.",
                        report.ElapsedSeconds / 3600.0, report.Capped ? ", capped" : "", report.EggsProduced, report.MilkProduced, report.CropsReady),
                    string.Format("أثناء غيابك ({0:0.0} ساعة{1}): +{2} بيض، +{3} حليب، {4} محاصيل جاهزة. اضغط جمع.",
                        report.ElapsedSeconds / 3600.0, report.Capped ? "، بحد أقصى" : "", report.EggsProduced, report.MilkProduced, report.CropsReady)));
            Save();
        }

        // ---------- world ----------
        static Material Mat(Color c) { var m = new Material(Shader.Find("Standard")); m.color = c; return m; }
        static Texture2D grassTex, soilTex;
        static Texture2D GrassTexture()
        {
            if (grassTex != null) return grassTex;
            var t = new Texture2D(256, 256); var rnd = new System.Random(12345);
            for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
            {
                float n = (float)rnd.NextDouble() * 0.16f + Mathf.Sin(x * 0.35f) * 0.02f;
                t.SetPixel(x, y, new Color(0.24f + n * 0.6f, 0.46f + n, 0.20f + n * 0.4f));
            }
            t.wrapMode = TextureWrapMode.Repeat; t.Apply(); grassTex = t; return t;
        }
        static Texture2D SoilTexture()
        {
            if (soilTex != null) return soilTex;
            var t = new Texture2D(256, 256); var rnd = new System.Random(6789);
            for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
            {
                float blotch = Mathf.PerlinNoise(x * 0.045f, y * 0.045f) * 0.09f;
                float n = (float)rnd.NextDouble() * 0.07f;
                t.SetPixel(x, y, new Color(0.26f + blotch + n, 0.19f + blotch * 0.7f + n, 0.12f + n * 0.5f));
            }
            t.wrapMode = TextureWrapMode.Repeat; t.Apply(); soilTex = t; return t;
        }
        static Material TexturedMat(Texture2D tex, Vector2 tiling)
        {
            var m = new Material(Shader.Find("Standard"));
            m.mainTexture = tex; m.mainTextureScale = tiling; m.SetFloat("_Glossiness", 0.05f);
            return m;
        }
        GameObject Block(string name, Vector3 pos, Vector3 scale, Color color, string selectId)
        {
            var prefab = Resources.Load<GameObject>("FarmVisuals/" + name);
            GameObject go;
            if (prefab != null) { go = Instantiate(prefab); go.transform.position = pos;
                var rends = go.GetComponentsInChildren<Renderer>();
                if (rends.Length > 0) { var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
                    float k = Mathf.Sqrt((scale.x*scale.z)/Mathf.Max(0.01f,b.size.x*b.size.z));
                    go.transform.localScale *= k; go.transform.position = new Vector3(pos.x, pos.y - b.min.y * k, pos.z); } }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.position = pos; go.transform.localScale = scale;
                go.GetComponent<Renderer>().material = Mat(color);
                go.name = name + " (prototype - asset pending approval)";
            }
            if (!string.IsNullOrEmpty(selectId))
            {
                var col = go.GetComponent<Collider>() ?? go.AddComponent<BoxCollider>();
                go.AddComponent<Selectable>().Init(this, selectId);
            }
            return go;
        }

        void SetupCamera()
        {
            cam = Camera.main;
            if (cam == null) { var c = new GameObject("Main Camera"); c.tag = "MainCamera"; cam = c.AddComponent<Camera>(); }
            cam.fieldOfView = 55;
            cam.nearClipPlane = 0.3f; cam.farClipPlane = 4200f;
            cam.backgroundColor = new Color(0.62f, 0.78f, 0.92f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.cullingMask = ~0;
            ApplyCamera();
        }
        void BuildWorld()
        {
            if (cam == null) SetupCamera();
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.83f, 0.92f);
            RenderSettings.fogStartDistance = 260f; RenderSettings.fogEndDistance = 2400f;
            var light = new GameObject("Sun"); var l = light.AddComponent<Light>();
            l.type = LightType.Directional; l.intensity = 1.12f; l.color = new Color(1f, 0.96f, 0.88f); l.shadows = LightShadows.Soft; l.shadowStrength = 0.65f;
            QualitySettings.shadowDistance = 180f; QualitySettings.shadowResolution = ShadowResolution.High; light.transform.rotation = Quaternion.Euler(50, -30, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.58f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.48f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.30f, 0.22f);
            worldRoot = WorldBuilder.Build(transform, engine);
            ApplyCamera();

            Block("Farmhouse", new Vector3(-38, 0, 44), new Vector3(14, 9, 11), new Color(0.92f, 0.9f, 0.85f), "house");
            Block("ChickenCoop", new Vector3(-40, 0, 10), new Vector3(11, 6, 9), new Color(0.75f, 0.55f, 0.35f), "coop");
            Block("CowBarn", new Vector3(38, 0, 16), new Vector3(22, 11, 14), new Color(0.72f, 0.2f, 0.16f), "barn");
            Block("StorageSilo", new Vector3(50, 0, 46), new Vector3(8, 18, 8), new Color(0.7f, 0.72f, 0.75f), "storage");
            // fields: 4 starting + 2 on expansion land (south)
            Vector3[] fieldPos = { new Vector3(-54, 0.15f, -38), new Vector3(-18, 0.15f, -38), new Vector3(18, 0.15f, -38), new Vector3(54, 0.15f, -38),
                                   new Vector3(-24, 0.15f, -88), new Vector3(24, 0.15f, -88) };
            for (int i = 0; i < fieldPos.Length; i++)
            {
                var fb = new GameObject("Field" + i);
                fb.transform.position = fieldPos[i];
                fb.AddComponent<MeshFilter>().sharedMesh = FieldSoilMesh(i);
                var fr = fb.AddComponent<MeshRenderer>();
                fr.material = TexturedMat(SoilTexture(), new Vector2(6, 6));
                fb.AddComponent<BoxCollider>().size = new Vector3(30, 1, 38);
                fb.AddComponent<Selectable>().Init(this, "field" + i);
                // post-and-rail border (not solid timber bars)
                var postMat = Mat(new Color(0.40f, 0.29f, 0.17f));
                var railMat = Mat(new Color(0.47f, 0.35f, 0.21f));
                for (int side = 0; side < 4; side++)
                {
                    bool horiz = side < 2;
                    float fixedOff = side == 0 ? -19.3f : side == 1 ? 19.3f : side == 2 ? -15.3f : 15.3f;
                    int posts = horiz ? 7 : 8;
                    for (int p = 0; p < posts; p++)
                    {
                        float t = -1f + 2f * p / (posts - 1);
                        var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        post.name = "FieldFencePost";
                        post.transform.position = fieldPos[i] + (horiz
                            ? new Vector3(t * 15.3f, 0.65f, fixedOff)
                            : new Vector3(fixedOff, 0.65f, t * 19.3f));
                        post.transform.localScale = new Vector3(0.22f, 0.65f, 0.22f);
                        post.GetComponent<Renderer>().material = postMat;
                        Destroy(post.GetComponent<Collider>());
                    }
                    foreach (float ry in new[] { 0.55f, 1.05f })
                    {
                        var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        rail.name = "FieldFenceRail";
                        rail.transform.position = fieldPos[i] + (horiz
                            ? new Vector3(0, ry, fixedOff) : new Vector3(fixedOff, ry, 0));
                        rail.transform.localScale = horiz
                            ? new Vector3(30.8f, 0.14f, 0.14f) : new Vector3(0.14f, 0.14f, 38.8f);
                        rail.GetComponent<Renderer>().material = railMat;
                        Destroy(rail.GetComponent<Collider>());
                    }
                }
            }
            BuildFarmDressing();
            landGate = new GameObject("ExpansionLand");
            var patch = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            patch.name = "ExpansionPatch"; patch.transform.SetParent(landGate.transform, false);
            patch.transform.position = new Vector3(0, 0.12f, -88);
            patch.transform.localScale = new Vector3(92f, 0.12f, 46f);
            var patchMat = Resources.Load<Material>("World/Grass005Material"); if (patchMat == null) patchMat = TexturedMat(GrassTexture(), new Vector2(10, 5)); patch.GetComponent<Renderer>().material = patchMat; patch.GetComponent<Renderer>().enabled = false;
            patch.AddComponent<Selectable>().Init(this, "land");
            for (int i = 0; i < 18; i++)
            {
                float a = i * Mathf.PI * 2f / 18f;
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = "ExpansionFencePost"; post.transform.SetParent(landGate.transform, false);
                post.transform.position = new Vector3(Mathf.Cos(a) * 45f, 0.8f, -88f + Mathf.Sin(a) * 22f);
                post.transform.localScale = new Vector3(0.16f, 0.55f, 0.16f);
                post.GetComponent<Renderer>().material = Mat(new Color(0.42f, 0.30f, 0.18f));
                Destroy(post.GetComponent<Collider>());
            }
            landGate.SetActive(!engine.S.LandUnlocked);
        }

        // Undulating furrowed soil surface: geometry rows with jitter and vertex
        // colour variation, feathered edges. Replaces slab + ruler-straight bars.
        static Mesh FieldSoilMesh(int seed)
        {
            int nx = 30, nz = 38;
            var verts = new Vector3[(nx + 1) * (nz + 1)];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            var tris = new List<int>();
            var rnd = new System.Random(7000 + seed * 977);
            float phase = (float)rnd.NextDouble() * 6f;
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++)
            {
                float x = -15f + i, z = -19f + j;
                float edge = Mathf.Min(1f, Mathf.Min(i, nx - i) / 2.5f) * Mathf.Min(1f, Mathf.Min(j, nz - j) / 2.5f);
                float furrow = Mathf.Sin((z + Mathf.Sin(x * 0.16f + phase) * 0.9f) * Mathf.PI / 1.55f);
                float h = 0.10f + edge * (0.16f + furrow * 0.10f
                    + Mathf.PerlinNoise(x * 0.35f + seed * 9f, z * 0.35f) * 0.10f);
                int k = j * (nx + 1) + i;
                verts[k] = new Vector3(x, h, z);
                uvs[k] = new Vector2(x / 4.5f, z / 4.5f);
                float v = 0.78f + 0.30f * Mathf.PerlinNoise(x * 0.22f + 40f, z * 0.22f + seed)
                        + furrow * 0.10f;
                cols[k] = new Color(v, v * 0.96f, v * 0.9f);
            }
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
            }
            var mesh = new Mesh { name = "FieldSoil" + seed };
            mesh.vertices = verts; mesh.uv = uvs; mesh.colors = cols; mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        // Farmstead dressing so every central parcel (incl. 54) is a lived-in
        // farm, not empty grass: dirt yard, paddock fences, hay bales, crates,
        // troughs, orchard rows in parcel 54, windmill landmark.
        void BuildFarmDressing()
        {
            // No gravel yard oval (read as a grey slab); loop path + grass only.
            var wood = Mat(new Color(0.44f, 0.32f, 0.19f));
            var hay = Mat(new Color(0.82f, 0.68f, 0.34f));
            var crate = Mat(new Color(0.58f, 0.44f, 0.28f));
            // hay bales near barn + in parcel 54 pasture
            var balePos = new[] { new Vector3(24,1.1f,34), new Vector3(29,1.1f,38), new Vector3(-70,1.1f,95),
                new Vector3(-95,1.1f,120), new Vector3(-120,1.1f,80), new Vector3(85,1.1f,95), new Vector3(110,1.1f,130) };
            foreach (var p in balePos)
            {
                var bale = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bale.name = "HayBale"; bale.transform.position = p;
                bale.transform.rotation = Quaternion.Euler(90, p.x * 7f, 0);
                bale.transform.localScale = new Vector3(2.2f, 1.1f, 2.2f);
                bale.GetComponent<Renderer>().material = hay; Destroy(bale.GetComponent<Collider>());
            }
            // crates + barrels by silo/coop
            for (int i = 0; i < 8; i++)
            {
                var c = GameObject.CreatePrimitive(i % 2 == 0 ? PrimitiveType.Cube : PrimitiveType.Cylinder);
                c.name = "FarmCrate";
                c.transform.position = new Vector3(44 + (i % 4) * 2.2f, 0.7f, 34 + (i / 4) * 2.4f);
                c.transform.rotation = Quaternion.Euler(0, i * 23f, 0);
                c.transform.localScale = new Vector3(1.4f, 1.4f, 1.4f);
                c.GetComponent<Renderer>().material = crate; Destroy(c.GetComponent<Collider>());
            }
            // paddock fence rectangles (cow pasture parcel 55, chicken run 54)
            FenceRect(new Vector3(38, 0, -2), 46f, 30f, wood);
            FenceRect(new Vector3(-40, 0, -2), 34f, 24f, wood);
            FenceRect(new Vector3(-105, 0, 105), 110f, 80f, wood);   // parcel 54 pasture
            FenceRect(new Vector3(105, 0, 110), 110f, 85f, wood);    // parcel 55 pasture
            // orchard rows in parcel 54 (north-west of farmhouse)
            var leaf = Resources.Load<Material>("World/CanopyMaterial"); if (leaf == null) leaf = Mat(new Color(0.20f, 0.36f, 0.17f));
            for (int r = 0; r < 3; r++) for (int i = 0; i < 5; i++)
            {
                var basePos = new Vector3(-95 + i * 13f, 0, 165 + r * 16f);
                var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.name = "OrchardTrunk"; trunk.transform.position = basePos + new Vector3(0, 1.6f, 0);
                trunk.transform.localScale = new Vector3(0.5f, 1.6f, 0.5f);
                trunk.GetComponent<Renderer>().material = wood; Destroy(trunk.GetComponent<Collider>());
                for (int k = 0; k < 3; k++)
                {
                    var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    crown.name = "OrchardCrown";
                    crown.transform.position = basePos + new Vector3((k - 1) * 1.5f, 4.1f + (k == 1 ? 0.9f : 0f), (k % 2) * 1.4f - 0.7f);
                    crown.transform.localScale = new Vector3(4.0f + k * 0.5f, 3.0f + (k % 2) * 0.7f, 3.8f + (2 - k) * 0.4f);
                    crown.GetComponent<Renderer>().material = leaf; Destroy(crown.GetComponent<Collider>());
                }
            }
            // windmill landmark in parcel 54
            var tower = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tower.name = "WindmillTower"; tower.transform.position = new Vector3(-150, 7f, 210);
            tower.transform.localScale = new Vector3(2.0f, 7f, 2.0f);
            tower.GetComponent<Renderer>().material = Mat(new Color(0.48f, 0.38f, 0.27f));
            Destroy(tower.GetComponent<Collider>());
            for (int i = 0; i < 4; i++)
            {
                var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blade.name = "WindmillBlade";
                float a = i * Mathf.PI / 2f + 0.4f;
                blade.transform.position = new Vector3(-150 + Mathf.Cos(a) * 3.4f, 14.6f + Mathf.Sin(a) * 3.4f, 208.6f);
                blade.transform.rotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg);
                blade.transform.localScale = new Vector3(5.6f, 1.5f, 0.16f);
                blade.GetComponent<Renderer>().material = Mat(new Color(0.72f, 0.66f, 0.55f));
                Destroy(blade.GetComponent<Collider>());
            }
        }
        void FenceRect(Vector3 center, float w, float d, Material wood)
        {
            for (int side = 0; side < 4; side++)
            {
                bool horiz = side < 2;
                float len = horiz ? w : d;
                float fixedOff = side == 0 ? -d / 2 : side == 1 ? d / 2 : side == 2 ? -w / 2 : w / 2;
                int posts = Mathf.Max(3, (int)(len / 7f));
                for (int p = 0; p <= posts; p++)
                {
                    float t = -len / 2 + len * p / posts;
                    if (horiz && side == 1 && Mathf.Abs(t) < 4f) continue; // gate gap
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    post.name = "PaddockPost";
                    post.transform.position = center + (horiz ? new Vector3(t, 0.75f, fixedOff) : new Vector3(fixedOff, 0.75f, t));
                    post.transform.localScale = new Vector3(0.24f, 0.75f, 0.24f);
                    post.GetComponent<Renderer>().material = wood; Destroy(post.GetComponent<Collider>());
                }
                foreach (float ry in new[] { 0.65f, 1.25f })
                {
                    var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rail.name = "PaddockRail";
                    rail.transform.position = center + (horiz ? new Vector3(0, ry, fixedOff) : new Vector3(fixedOff, ry, 0));
                    rail.transform.localScale = horiz ? new Vector3(w, 0.15f, 0.15f) : new Vector3(0.15f, 0.15f, d);
                    rail.GetComponent<Renderer>().material = wood; Destroy(rail.GetComponent<Collider>());
                }
            }
        }

        void RefreshAnimals()
        {
            if (engine.S.Chickens == lastChickens && engine.S.Cows == lastCows && animalViews.Count > 0) return;
            lastChickens = engine.S.Chickens; lastCows = engine.S.Cows;
            foreach (var a in animalViews) Destroy(a);
            animalViews.Clear();
            for (int i = 0; i < engine.S.Chickens; i++)
                animalViews.Add(SpawnAnimal("Chicken", new Vector3(-40 + (i % 5) * 3.4f - 6.8f, 0f, -4f - (i / 5) * 3.4f), 1.2f, new Color(0.95f, 0.93f, 0.88f)));
            for (int i = 0; i < engine.S.Cows; i++)
                animalViews.Add(SpawnAnimal("Cow", new Vector3(38 + (i % 3) * 7.5f - 7.5f, 0f, -2f - (i / 3) * 7.5f), 1.6f, new Color(0.9f, 0.88f, 0.85f)));
        }
        GameObject SpawnAnimal(string kind, Vector3 pos, float size, Color color)
        {
            var prefab = Resources.Load<GameObject>("FarmVisuals/" + kind);
            GameObject go;
            if (prefab != null) { go = Instantiate(prefab); go.transform.position = pos; go.transform.localScale *= size; }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.transform.position = pos; go.transform.localScale = Vector3.one * size;
                go.GetComponent<Renderer>().material = Mat(color);
                go.name = kind + " (prototype - asset pending approval)";
            }
            go.AddComponent<AnimalWander>().Init(pos, kind == "Chicken" ? 7f : 10f);
            return go;
        }

        void RefreshCrops()
        {
            var sig = new System.Text.StringBuilder();
            foreach (var f in engine.S.Fields)
                sig.Append(f.CropId).Append(':').Append(f.CropId < 0 ? 0 : (int)(engine.CropProgress(f, Now) * 10)).Append(';');
            if (sig.ToString() == cropSignature) return; // avoid destroy/instantiate every second
            cropSignature = sig.ToString();
            foreach (var c in cropViews) Destroy(c);
            cropViews.Clear();
            Vector3[] fieldPos = { new Vector3(-54, 0, -38), new Vector3(-18, 0, -38), new Vector3(18, 0, -38), new Vector3(54, 0, -38),
                                   new Vector3(-24, 0, -88), new Vector3(24, 0, -88) };
            Color[] cropColors = { new Color(0.85f, 0.7f, 0.3f), new Color(0.3f, 0.65f, 0.25f), new Color(0.8f, 0.25f, 0.2f), new Color(0.55f, 0.45f, 0.3f) };
            for (int i = 0; i < engine.S.Fields.Count && i < fieldPos.Length; i++)
            {
                var f = engine.S.Fields[i];
                if (f.CropId < 0) continue;
                float p = (float)engine.CropProgress(f, Now);
                string[] cropNames = { "Wheat", "Corn", "Tomato", "Potato" };
                var cropPrefab = Resources.Load<GameObject>("FarmVisuals/" + cropNames[f.CropId]);
                for (int r = 0; r < 120; r++)
                {
                    GameObject go;
                    if (cropPrefab != null)
                    {
                        go = Instantiate(cropPrefab);
                        var jrnd = new System.Random(i * 100003 + r * 917);
                        go.transform.position = fieldPos[i] + new Vector3(
                            -13f + (r % 10) * 2.9f + (float)(jrnd.NextDouble() - 0.5) * 1.1f, 0.15f,
                            -16f + (r / 10) * 2.9f + (float)(jrnd.NextDouble() - 0.5) * 1.1f);
                        go.transform.rotation = Quaternion.Euler(0, (float)jrnd.NextDouble() * 360f, 0);
                        float grow = 0.35f + 0.65f * p; // scale with growth progress
                        go.transform.localScale = Vector3.one * grow * 1.55f * (0.82f + (float)jrnd.NextDouble() * 0.4f);
                    }
                    else
                    {
                        go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        go.transform.position = fieldPos[i] + new Vector3(-13f + (r % 10) * 2.9f, 0.3f + p * 0.7f, -16f + (r / 10) * 2.9f);
                        go.transform.localScale = new Vector3(0.5f, 0.3f + p * 0.7f, 0.5f);
                        go.GetComponent<Renderer>().material = Mat(cropColors[f.CropId]);
                        go.name = "Crop (prototype fallback)";
                    }
                    cropViews.Add(go);
                }
            }
        }

        // ---------- UI (portrait: top bar, bottom bar, center farm) ----------
        Text MakeText(Transform parent, string text, int size, TextAnchor anchor)
        {
            var go = new GameObject("Text"); go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>(); t.text = text; t.fontSize = size;
            t.alignment = Loc.Arabic ? FlipAnchor(anchor) : anchor;
            t.font = Loc.UiFont; t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
        Button MakeButton(Transform parent, string label, Action onClick)
        {
            var go = new GameObject("Btn_" + label); go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>(); img.color = new Color(0.15f, 0.40f, 0.19f, 0.96f);
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.55f, 0.78f, 0.45f, 0.85f); outline.effectDistance = new Vector2(2, -2);
            var btn = go.AddComponent<Button>(); btn.onClick.AddListener(() => onClick());
            var t = MakeText(go.transform, label, 34, TextAnchor.MiddleCenter);
            var rt = t.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return btn;
        }
        static TextAnchor FlipAnchor(TextAnchor a)
        {
            switch (a)
            {
                case TextAnchor.MiddleLeft: return TextAnchor.MiddleRight;
                case TextAnchor.MiddleRight: return TextAnchor.MiddleLeft;
                case TextAnchor.UpperLeft: return TextAnchor.UpperRight;
                case TextAnchor.UpperRight: return TextAnchor.UpperLeft;
                case TextAnchor.LowerLeft: return TextAnchor.LowerRight;
                case TextAnchor.LowerRight: return TextAnchor.LowerLeft;
                default: return a;
            }
        }
        static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        { rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = offMin; rt.offsetMax = offMax; }

        void BuildUI()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<StandaloneInputModule>();
            }
            canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920); // portrait reference
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var top = new GameObject("TopBar"); top.transform.SetParent(canvasGo.transform, false);
            top.AddComponent<Image>().color = new Color(0.1f, 0.25f, 0.12f, 0.92f);
            Anchor(top.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -96), Vector2.zero);
            moneyText = MakeText(top.transform, "", 38, TextAnchor.MiddleLeft);
            Anchor(moneyText.rectTransform, Loc.Arabic ? new Vector2(0.62f, 0.45f) : new Vector2(0, 0.45f),
                Loc.Arabic ? new Vector2(1, 1) : new Vector2(0.38f, 1),
                new Vector2(Loc.Arabic ? 0 : 24, 0), new Vector2(Loc.Arabic ? -24 : 0, 0));
            productionText = MakeText(top.transform, "", 22, TextAnchor.MiddleCenter); productionText.alignment = TextAnchor.MiddleCenter;
            Anchor(productionText.rectTransform, Loc.Arabic ? new Vector2(0, 0.45f) : new Vector2(0.38f, 0.45f),
                Loc.Arabic ? new Vector2(0.62f, 1) : new Vector2(1, 1),
                new Vector2(Loc.Arabic ? 24 : 0, 0), new Vector2(Loc.Arabic ? 0 : -24, 0));
            infoText = MakeText(top.transform, Loc.T("Tap a building or field", "اضغط مبنى أو حقلًا"), 27, TextAnchor.MiddleLeft);
            Anchor(infoText.rectTransform, new Vector2(0, 0), new Vector2(1, 0.45f), new Vector2(24, 0), new Vector2(-24, 0));

            toastBg = new GameObject("ToastBackground"); toastBg.transform.SetParent(canvasGo.transform, false);
            toastBg.AddComponent<Image>().color = new Color(0.05f, 0.14f, 0.07f, 0.88f);
            Anchor(toastBg.GetComponent<RectTransform>(), new Vector2(0.06f, 0.80f), new Vector2(0.94f, 0.885f), Vector2.zero, Vector2.zero);
            toastText = MakeText(toastBg.transform, "", 30, TextAnchor.MiddleCenter);
            Anchor(toastText.rectTransform, Vector2.zero, Vector2.one, new Vector2(18, 8), new Vector2(-18, -8));
            toastText.color = new Color(1f, 0.95f, 0.7f); toastBg.SetActive(false);

            var bottom = new GameObject("BottomBar"); bottom.transform.SetParent(canvasGo.transform, false);
            bottom.AddComponent<Image>().color = new Color(0.1f, 0.25f, 0.12f, 0.92f);
            Anchor(bottom.GetComponent<RectTransform>(), Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 112));
            var layout = bottom.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 16, 16); layout.spacing = 16; layout.childForceExpandWidth = true; layout.childForceExpandHeight = true;
            MakeButton(bottom.transform, Loc.T("Shop", "المتجر"), () => OpenPanel("Shop", BuildShop));
            MakeButton(bottom.transform, Loc.T("Collect", "جمع"), () => { int m = engine.Collect(); ShowToast(m > 0 ? Loc.T("Collected " + m + " products", "تم جمع " + m + " منتج") : Loc.T("Nothing to collect (or storage full)", "لا شيء لجمعه (أو المخزن ممتلئ)")); AfterChange(); });
            MakeButton(bottom.transform, Loc.T("Storage", "المخزن"), () => OpenPanel("Storage", BuildStorage));
            MakeButton(bottom.transform, Loc.T("Upgrade", "ترقية"), () => OpenPanel("Upgrade", BuildUpgrades));
            MakeButton(bottom.transform, Loc.T("Land", "الأرض"), () => OpenPanel("Land", BuildLand));
            MakeButton(bottom.transform, Loc.Arabic ? "EN" : "AR", ToggleLanguage);

            panel = new GameObject("Panel"); panel.transform.SetParent(canvasGo.transform, false);
            panel.AddComponent<Image>().color = new Color(0.08f, 0.16f, 0.09f, 0.97f);
            Anchor(panel.GetComponent<RectTransform>(), new Vector2(0.10f, 0.26f), new Vector2(0.90f, 0.78f), Vector2.zero, Vector2.zero);
            panelTitle = MakeText(panel.transform, "", 44, TextAnchor.MiddleCenter);
            Anchor(panelTitle.rectTransform, new Vector2(0, 0.9f), Vector2.one, Vector2.zero, Vector2.zero);
            var close = MakeButton(panel.transform, Loc.T("Close", "إغلاق"), () => panel.SetActive(false));
            Anchor(close.GetComponent<RectTransform>(), new Vector2(0.3f, 0.01f), new Vector2(0.7f, 0.09f), Vector2.zero, Vector2.zero);
            var scrollGo = new GameObject("Scroll", typeof(RectTransform)); scrollGo.transform.SetParent(panel.transform, false);
            Anchor(scrollGo.GetComponent<RectTransform>(), new Vector2(0.03f, 0.11f), new Vector2(0.97f, 0.89f), Vector2.zero, Vector2.zero);
            var scroll = scrollGo.AddComponent<ScrollRect>(); scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 30f;
            var viewport = new GameObject("Viewport", typeof(RectTransform)); viewport.transform.SetParent(scrollGo.transform, false);
            Anchor(viewport.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            viewport.AddComponent<RectMask2D>();
            var content = new GameObject("Content", typeof(RectTransform)); content.transform.SetParent(viewport.transform, false);
            var crt = content.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(0.5f, 1);
            crt.offsetMin = crt.offsetMax = Vector2.zero;
            var v = content.AddComponent<VerticalLayoutGroup>(); v.spacing = 14; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.content = crt;
            panelContent = content.transform;
            panel.SetActive(false);
        }

        void ToggleLanguage()
        {
            Loc.Arabic = !Loc.Arabic;
            Destroy(canvasGo);
            BuildUI(); RefreshHUD();
            // no floating language toast (audit 1.1.6)
        }
        static string PanelTitle(string key)
        {
            if (key == "Shop") return Loc.T("Shop", "المتجر");
            if (key == "Storage") return Loc.T("Storage", "المخزن");
            if (key == "Land") return Loc.T("Land parcels", "قطع الأرض");
            return Loc.T("Upgrade", "الترقية");
        }
        void OpenPanel(string title, Action build)
        {
            currentPanel = title;
            panelTitle.text = PanelTitle(title);
            foreach (Transform child in panelContent) Destroy(child.gameObject);
            build();
            panel.SetActive(true);
        }
        void Row(string label, string button, Action action)
        {
            var row = new GameObject("Row", typeof(RectTransform)); row.transform.SetParent(panelContent, false);
            row.AddComponent<LayoutElement>().preferredHeight = 80;
            var h = row.AddComponent<HorizontalLayoutGroup>(); h.spacing = 12; h.childForceExpandWidth = false; h.childForceExpandHeight = true; h.childControlWidth = true;
            h.reverseArrangement = Loc.Arabic;
            var t = MakeText(row.transform, label, 32, TextAnchor.MiddleLeft);
            var tle = t.gameObject.AddComponent<LayoutElement>(); tle.flexibleWidth = 1; tle.minWidth = 320; tle.preferredWidth = 560;
            var btn = MakeButton(row.transform, button, () => { action(); AfterChange(); OpenPanel(currentPanel,
                currentPanel == "Shop" ? (Action)BuildShop : currentPanel == "Storage" ? (Action)BuildStorage : currentPanel == "Land" ? (Action)BuildLand : (Action)BuildUpgrades); });
            var ble = btn.gameObject.AddComponent<LayoutElement>(); ble.preferredWidth = 220; ble.minWidth = 220; ble.flexibleWidth = 0;
        }
        static string CropName(Crop c)
        {
            switch (c)
            {
                case Crop.Wheat: return Loc.T("Wheat", "قمح");
                case Crop.Corn: return Loc.T("Corn", "ذرة");
                case Crop.Tomato: return Loc.T("Tomato", "طماطم");
                default: return Loc.T("Potato", "بطاطس");
            }
        }
        static string ProductName(Product p)
        {
            switch (p)
            {
                case Product.Egg: return Loc.T("Eggs", "بيض");
                case Product.Milk: return Loc.T("Milk", "حليب");
                case Product.Wheat: return Loc.T("Wheat", "قمح");
                case Product.Corn: return Loc.T("Corn", "ذرة");
                case Product.Tomato: return Loc.T("Tomato", "طماطم");
                default: return Loc.T("Potato", "بطاطس");
            }
        }
        static string NotEnough() { return Loc.T("Not enough coins", "عملات غير كافية"); }
        void BuildShop()
        {
            Row(Loc.T(string.Format("Chicken  ({0}/{1})", engine.S.Chickens, engine.TrialFreeStore ? "∞" : engine.CoopCapacity.ToString()),
                      string.Format("دجاج  ({0}/{1})", engine.S.Chickens, engine.TrialFreeStore ? "∞" : engine.CoopCapacity.ToString())),
                Loc.T("Buy " + engine.ChickenPrice, "شراء " + engine.ChickenPrice),
                () => ShowToast(engine.BuyChicken() ? Loc.T("Chicken bought", "تم شراء دجاجة") : Loc.T("Not enough coins or coop full", "عملات غير كافية أو الحظيرة ممتلئة")));
            Row(Loc.T(string.Format("Cow  ({0}/{1})", engine.S.Cows, engine.TrialFreeStore ? "∞" : engine.BarnCapacity.ToString()),
                      string.Format("أبقار  ({0}/{1})", engine.S.Cows, engine.TrialFreeStore ? "∞" : engine.BarnCapacity.ToString())),
                Loc.T("Buy " + engine.CowPrice, "شراء " + engine.CowPrice),
                () => ShowToast(engine.BuyCow() ? Loc.T("Cow bought", "تم شراء بقرة") : Loc.T("Not enough coins or barn full", "عملات غير كافية أو الحظيرة ممتلئة")));
            if (!engine.S.LandUnlocked)
                Row(Loc.T("Expansion land (+2 fields)", "أرض توسعة (+حقلان)"), Loc.T("Buy " + engine.LandPrice, "شراء " + engine.LandPrice),
                    () => { if (engine.UnlockLand()) { landGate.SetActive(false); ShowToast(Loc.T("Land unlocked", "تم فتح الأرض")); } else ShowToast(NotEnough()); });
            for (int id = 0; id < 100; id++)
            {
                if (engine.IsParcelUnlocked(id)) continue;
                if (!engine.TrialFreeStore && !engine.IsParcelAdjacentToOwned(id)) continue;
                int pid = id;
                Row(Loc.T(string.Format("Land parcel {0} (300x300m)", pid), string.Format("قطعة أرض {0} (300x300م)", pid)),
                    Loc.T("Buy " + engine.ParcelPrice(pid), "شراء " + engine.ParcelPrice(pid)),
                    () => { if (engine.UnlockParcel(pid)) { WorldBuilder.RefreshOverlays(engine); ShowToast(Loc.T("Parcel " + pid + " unlocked", "تم فتح القطعة " + pid)); } else ShowToast(NotEnough()); });
            }
            for (int i = 0; i < engine.S.Fields.Count; i++)
            {
                int idx = i; var f = engine.S.Fields[i];
                if (f.CropId == -1)
                    foreach (Crop crop in Enum.GetValues(typeof(Crop)))
                    {
                        var c = crop; var def = engine.Cfg.Crops[(int)c];
                        Row(Loc.T(string.Format("Field {0}: plant {1} ({2}s)", idx + 1, def.Name, def.GrowSeconds),
                                      string.Format("حقل {0}: ازرع {1} ({2}ث)", idx + 1, CropName(c), def.GrowSeconds)),
                            Loc.T("Plant " + engine.SeedCost(c), "ازرع " + engine.SeedCost(c)),
                            () => ShowToast(engine.Plant(idx, c, Now) ? Loc.T(def.Name + " planted", "تمت زراعة " + CropName(c)) : NotEnough()));
                    }
                else if (engine.IsCropReady(f, Now))
                    Row(Loc.T(string.Format("Field {0}: {1} ready", idx + 1, engine.Cfg.Crops[f.CropId].Name),
                                  string.Format("حقل {0}: {1} جاهز", idx + 1, CropName((Crop)f.CropId))),
                        Loc.T("Harvest", "حصاد"),
                        () => { int got = engine.Harvest(idx, Now); ShowToast(Loc.T("Harvested " + got, "تم حصاد " + got)); });
                else
                    Row(Loc.T(string.Format("Field {0}: {1} {2:0}%", idx + 1, engine.Cfg.Crops[f.CropId].Name, engine.CropProgress(f, Now) * 100),
                                  string.Format("حقل {0}: {1} {2:0}٪", idx + 1, CropName((Crop)f.CropId), engine.CropProgress(f, Now) * 100)), "...", () => { });
            }
        }

        static string RegionName(string r)
        {
            switch (r)
            {
                case "river": return Loc.T("Riverbank", "ضفة النهر");
                case "lake": return Loc.T("Lakeside", "شاطئ البحيرة");
                case "forest": return Loc.T("Forest", "غابة");
                case "highland": return Loc.T("Highland", "مرتفعات");
                case "pasture": return Loc.T("Pasture", "مرعى");
                case "farm": return Loc.T("Central farm", "المزرعة المركزية");
                default: return Loc.T("Plain", "سهل");
            }
        }
        public string ParcelName(int id)
        { return Loc.T("Parcel ", "قطعة ") + id + " - " + RegionName(WorldBuilder.ParcelRegion(id)); }
        public string ParcelStateText(int id)
        {
            if (engine.IsParcelUnlocked(id)) return Loc.T("Owned", "مملوكة");
            if (engine.IsParcelAdjacentToOwned(id)) return Loc.T("For sale: ", "للبيع: ") + engine.ParcelPrice(id);
            return Loc.T("Locked", "مقفلة");
        }
        public string ParcelInfo(int id)
        {
            string act = "";
            if (id == 44 || id == 45 || id == 54 || id == 55)
                act = Loc.T("Farmhouse, coop, barn, silo, 6 fields, " + engine.S.Chickens + " chickens, " + engine.S.Cows + " cows",
                            "بيت وحظائر وصومعة و6 حقول، " + engine.S.Chickens + " دجاجة، " + engine.S.Cows + " بقرة");
            else act = RegionName(WorldBuilder.ParcelRegion(id));
            return ParcelName(id) + " | 300x300m (9 ha) | " + ParcelStateText(id) + " | " + act;
        }
        public void SelectParcel(int id, bool fly)
        {
            selectedParcelId = id;
            WorldBuilder.SetSelectedParcel(id);
            infoText.text = ParcelName(id) + " | " + ParcelStateText(id);
            if (fly)
            {
                bool farmParcel = id == 44 || id == 45 || id == 54 || id == 55;
                var c = WorldBuilder.ParcelCenter(id);
                // Central parcels fly to the farm hub: parcel 54's geometric centre
                // is empty pasture (phone 1.1.6), the farm sits at the shared corner.
                camGoal = farmParcel ? new Vector3(0, 0, -6f) : new Vector3(c.x, 0, c.z);
                flying = true;
                camDistance = farmParcel ? 168f : Mathf.Min(camDistance, 340f);
            }
        }
        void StepParcel(int dir)
        {
            var owned = new List<int>(engine.S.UnlockedParcels); owned.Sort();
            if (owned.Count == 0) return;
            int idx = owned.IndexOf(selectedParcelId);
            idx = idx < 0 ? 0 : (idx + dir + owned.Count) % owned.Count;
            SelectParcel(owned[idx], true);
            if (currentPanel == "Land" && panel.activeSelf) OpenPanel("Land", BuildLand);
        }
        void BuildLand()
        {
            Row(Loc.T("Previous owned parcel", "القطعة المملوكة السابقة"), Loc.T("Prev", "السابق"), () => StepParcel(-1));
            Row(Loc.T("Next owned parcel", "القطعة المملوكة التالية"), Loc.T("Next", "التالي"), () => StepParcel(1));
            if (selectedParcelId >= 0)
            {
                int pid = selectedParcelId;
                Row(ParcelInfo(pid), Loc.T("Go", "انتقال"), () => SelectParcel(pid, true));
                if (!engine.IsParcelUnlocked(pid) && (engine.TrialFreeStore || engine.IsParcelAdjacentToOwned(pid)))
                    Row(Loc.T("Buy this parcel", "شراء هذه القطعة"), Loc.T("Buy " + engine.ParcelPrice(pid), "شراء " + engine.ParcelPrice(pid)),
                        () => { if (engine.UnlockParcel(pid)) { WorldBuilder.RefreshOverlays(engine); SelectParcel(pid, true); ShowToast(Loc.T("Parcel " + pid + " unlocked", "تم فتح القطعة " + pid)); } else ShowToast(NotEnough()); });
            }
            // minimap: 10x10 grid, north up; tap a cell to select + fly
            var mapRow = new GameObject("Minimap", typeof(RectTransform)); mapRow.transform.SetParent(panelContent, false);
            mapRow.AddComponent<LayoutElement>().preferredHeight = 430;
            var grid = mapRow.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(64, 40); grid.spacing = new Vector2(4, 4);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 10;
            grid.childAlignment = TextAnchor.MiddleCenter;
            for (int cz = 9; cz >= 0; cz--) for (int cx = 0; cx < 10; cx++)
            {
                int id = cz * 10 + cx;
                var cell = new GameObject("ParcelCell_" + id); cell.transform.SetParent(mapRow.transform, false);
                var img = cell.AddComponent<Image>();
                img.color = id == selectedParcelId ? new Color(0.95f, 0.75f, 0.2f)
                    : engine.IsParcelUnlocked(id) ? new Color(0.2f, 0.55f, 0.25f)
                    : engine.IsParcelAdjacentToOwned(id) ? new Color(0.65f, 0.55f, 0.25f)
                    : new Color(0.25f, 0.3f, 0.25f);
                var btn = cell.AddComponent<Button>();
                int pid = id;
                btn.onClick.AddListener(() => { SelectParcel(pid, true); OpenPanel("Land", BuildLand); });
                var t = MakeText(cell.transform, id.ToString(), 24, TextAnchor.MiddleCenter);
                var rt = t.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            Row(Loc.T("Green=owned  Gold=selected  Tan=for sale  Grey=locked", "أخضر=مملوكة  ذهبي=محددة  بيج=للبيع  رمادي=مقفلة"), Loc.T("Farm", "المزرعة"),
                () => { camGoal = new Vector3(0, 0, -6f); flying = true; camDistance = 168f; });
        }
        void BuildStorage()
        {
            Row(Loc.T(string.Format("Capacity {0}/{1}   Pending: {2} eggs, {3} milk", engine.StorageUsed, engine.StorageCapacity, engine.S.PendingEggs, engine.S.PendingMilk),
                      string.Format("السعة {0}/{1}   بانتظار الجمع: {2} بيض، {3} حليب", engine.StorageUsed, engine.StorageCapacity, engine.S.PendingEggs, engine.S.PendingMilk)),
                Loc.T("Collect", "جمع"), () => { int m = engine.Collect(); ShowToast(Loc.T("Collected " + m, "تم جمع " + m)); });
            foreach (Product p in Enum.GetValues(typeof(Product)))
            {
                var prod = p;
                Row(Loc.T(string.Format("{0}: {1}  (sell {2} each)", p, engine.S.Storage[(int)p], engine.Cfg.SellPrice(p)),
                              string.Format("{0}: {1}  (بيع {2} للواحد)", ProductName(p), engine.S.Storage[(int)p], engine.Cfg.SellPrice(p))),
                    Loc.T("Sell all", "بيع الكل"),
                    () => { int got = engine.Sell(prod); ShowToast(Loc.T("Sold for " + got + " coins", "تم البيع مقابل " + got + " عملة")); });
            }
            Row(Loc.T("Sell everything", "بيع كل شيء"), Loc.T("Sell", "بيع"),
                () => { int got = engine.SellAll(); ShowToast(Loc.T("Sold for " + got + " coins", "تم البيع مقابل " + got + " عملة")); });
        }
        void BuildUpgrades()
        {
            Row(Loc.T(string.Format("Chicken coop Lv{0} (capacity {1})", engine.S.CoopLevel, engine.CoopCapacity),
                      string.Format("حظيرة الدجاج مستوى {0} (سعة {1})", engine.S.CoopLevel, engine.CoopCapacity)),
                Loc.T("Up " + engine.CoopUpgradeCost, "ترقية " + engine.CoopUpgradeCost),
                () => ShowToast(engine.UpgradeCoop() ? Loc.T("Coop upgraded", "تمت ترقية الحظيرة") : NotEnough()));
            Row(Loc.T(string.Format("Cow barn Lv{0} (capacity {1})", engine.S.BarnLevel, engine.BarnCapacity),
                      string.Format("حظيرة الأبقار مستوى {0} (سعة {1})", engine.S.BarnLevel, engine.BarnCapacity)),
                Loc.T("Up " + engine.BarnUpgradeCost, "ترقية " + engine.BarnUpgradeCost),
                () => ShowToast(engine.UpgradeBarn() ? Loc.T("Barn upgraded", "تمت ترقية الحظيرة") : NotEnough()));
            Row(Loc.T(string.Format("Storage Lv{0} (capacity {1})", engine.S.StorageLevel, engine.StorageCapacity),
                      string.Format("المخزن مستوى {0} (سعة {1})", engine.S.StorageLevel, engine.StorageCapacity)),
                Loc.T("Up " + engine.StorageUpgradeCost, "ترقية " + engine.StorageUpgradeCost),
                () => ShowToast(engine.UpgradeStorage() ? Loc.T("Storage upgraded", "تمت ترقية المخزن") : NotEnough()));
            for (int i = 0; i < engine.S.Fields.Count; i++)
            {
                int idx = i;
                Row(Loc.T(string.Format("Field {0} Lv{1} (+yield)", idx + 1, engine.S.Fields[i].Level),
                              string.Format("حقل {0} مستوى {1} (+محصول)", idx + 1, engine.S.Fields[i].Level)),
                    Loc.T("Up " + engine.FieldUpgradeCost(idx), "ترقية " + engine.FieldUpgradeCost(idx)),
                    () => ShowToast(engine.UpgradeField(idx) ? Loc.T("Field upgraded", "تمت ترقية الحقل") : NotEnough()));
            }
        }

        public void OnSelect(string id)
        {
            selected = id;
            if (id.StartsWith("field"))
            {
                selectedField = int.Parse(id.Substring(5));
                if (selectedField < engine.S.Fields.Count)
                {
                    var f = engine.S.Fields[selectedField];
                    infoText.text = f.CropId == -1
                        ? Loc.T(string.Format("Field {0} Lv{1}: empty - open Shop to plant", selectedField + 1, f.Level),
                                string.Format("حقل {0} مستوى {1}: فارغ - افتح المتجر للزراعة", selectedField + 1, f.Level))
                        : Loc.T(string.Format("Field {0}: {1} {2:0}%{3}", selectedField + 1, engine.Cfg.Crops[f.CropId].Name,
                                    engine.CropProgress(f, Now) * 100, engine.IsCropReady(f, Now) ? " READY - open Shop" : ""),
                                string.Format("حقل {0}: {1} {2:0}٪{3}", selectedField + 1, CropName((Crop)f.CropId),
                                    engine.CropProgress(f, Now) * 100, engine.IsCropReady(f, Now) ? " جاهز - افتح المتجر" : ""));
                }
                else infoText.text = Loc.T("Locked land - buy expansion in Shop", "أرض مقفلة - اشترِ التوسعة من المتجر");
            }
            else if (id == "coop") infoText.text = Loc.T(
                string.Format("Coop Lv{0}: {1}/{2} chickens, {3} eggs pending", engine.S.CoopLevel, engine.S.Chickens, engine.CoopCapacity, engine.S.PendingEggs),
                string.Format("حظيرة دجاج مستوى {0}: {1}/{2} دجاجة، {3} بيض بانتظار الجمع", engine.S.CoopLevel, engine.S.Chickens, engine.CoopCapacity, engine.S.PendingEggs));
            else if (id == "barn") infoText.text = Loc.T(
                string.Format("Barn Lv{0}: {1}/{2} cows, {3} milk pending", engine.S.BarnLevel, engine.S.Cows, engine.BarnCapacity, engine.S.PendingMilk),
                string.Format("حظيرة أبقار مستوى {0}: {1}/{2} بقرة، {3} حليب بانتظار الجمع", engine.S.BarnLevel, engine.S.Cows, engine.BarnCapacity, engine.S.PendingMilk));
            else if (id == "storage") infoText.text = Loc.T(
                string.Format("Storage Lv{0}: {1}/{2} used", engine.S.StorageLevel, engine.StorageUsed, engine.StorageCapacity),
                string.Format("المخزن مستوى {0}: {1}/{2} مستخدم", engine.S.StorageLevel, engine.StorageUsed, engine.StorageCapacity));
            else if (id.StartsWith("parcel"))
            {
                int pid = int.Parse(id.Substring(6));
                SelectParcel(pid, false);
            }
            else if (id == "land") infoText.text = Loc.T("Expansion land: " + engine.LandPrice + " coins (Shop)", "أرض التوسعة: " + engine.LandPrice + " عملة (المتجر)");
            else infoText.text = Loc.T("Farmhouse - Idle Farm Empire", "بيت المزرعة - إمبراطورية المزرعة");
        }

        void ShowToast(string msg) { toastText.text = msg; toastTimer = 2.5f; if (toastBg != null) toastBg.SetActive(true); }
        void RefreshHUD()
        {
            moneyText.text = Loc.T("Coins: " + engine.S.Money, "العملات: " + engine.S.Money);
            productionText.text = Loc.T(
                string.Format("Eggs {0:0}/h · Milk {1:0}/h\nCoins ~{2:0}/h · Store {3}/{4}",
                    engine.EggsPerHour, engine.MilkPerHour, engine.CoinsPerHourPotential, engine.StorageUsed, engine.StorageCapacity),
                string.Format("بيض {0:0} · حليب {1:0} /ساعة\nعملات ~{2:0} · مخزن {3}/{4}",
                    engine.EggsPerHour, engine.MilkPerHour, engine.CoinsPerHourPotential, engine.StorageUsed, engine.StorageCapacity));
        }
        void AfterChange() { RefreshAnimals(); RefreshCrops(); RefreshHUD(); Save(); }
        void Save() { engine.S.LastSeenUnix = Math.Max(engine.S.LastSeenUnix, Now); SaveSystem.Save(engine.S); }
        void OnApplicationPause(bool paused) { if (paused) Save(); }
        void OnApplicationQuit() { Save(); }

        void Update()
        {
            tickTimer += Time.deltaTime; saveTimer += Time.deltaTime;
            if (toastTimer > 0) { toastTimer -= Time.deltaTime; if (toastTimer <= 0) { toastText.text = ""; if (toastBg != null) toastBg.SetActive(false); } }
            if (tickTimer >= 1f)
            {
                int e, m; engine.Tick(tickTimer, out e, out m); tickTimer = 0;
                RefreshHUD(); RefreshCrops();
            }
            if (saveTimer >= 15f) { saveTimer = 0; Save(); }
            if (flying)
            {
                camTarget = Vector3.Lerp(camTarget, camGoal, Mathf.Clamp01(Time.deltaTime * 2.6f));
                if (Vector3.Distance(camTarget, camGoal) < 1.5f) { camTarget = camGoal; flying = false; }
                ApplyCamera();
            }
            HandleCamera();
            if (Input.GetMouseButtonDown(0) && !EventSystem.current.IsPointerOverGameObject())
            {
                var ray = cam.ScreenPointToRay(Input.mousePosition);
                RaycastHit hit;
                if (Physics.Raycast(ray, out hit))
                {
                    var sel = hit.collider.GetComponent<Selectable>();
                    if (sel != null) OnSelect(sel.Id);
                }
            }
        }

        Vector2 lastTouch; float lastPinch;
        void ApplyCamera()
        {
            if (!evidenceCamera)
            {
                // navigation may visit any parcel (locked land is fully built);
                // clamp only to the world so the edge/sky is never revealed
                camTarget.x = Mathf.Clamp(camTarget.x, -1380f, 1380f);
                camTarget.z = Mathf.Clamp(camTarget.z, -1380f, 1380f);
            }
            camDistance = Mathf.Clamp(camDistance, 28f, 520f);
            float pitch = 52f * Mathf.Deg2Rad;
            var offset = new Vector3(0, Mathf.Sin(pitch), -Mathf.Cos(pitch)) * camDistance;
            cam.transform.position = camTarget + offset;
            cam.transform.rotation = Quaternion.Euler(52, 0, 0);
            // fog/shadow reach follows zoom so the world stays readable
            RenderSettings.fogStartDistance = Mathf.Max(180f, camDistance * 2.2f);
            RenderSettings.fogEndDistance = Mathf.Max(900f, camDistance * 9f);
            QualitySettings.shadowDistance = Mathf.Clamp(camDistance * 2.4f, 120f, 420f);
        }
        void HandleCamera()
        {
            if (Input.touchCount == 1)
            {
                var t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Moved && !EventSystem.current.IsPointerOverGameObject(t.fingerId))
                    Pan(t.deltaPosition);
            }
            else if (Input.touchCount == 2)
            {
                float d = Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position);
                if (lastPinch > 0) Zoom((d - lastPinch) * 0.12f);
                lastPinch = d;
            }
            else lastPinch = 0;
            if (Input.GetMouseButton(0) && Input.touchCount == 0 && !EventSystem.current.IsPointerOverGameObject())
            {
                Vector2 cur = Input.mousePosition;
                if (lastTouch != Vector2.zero) Pan(cur - lastTouch);
                lastTouch = cur;
            }
            else lastTouch = Vector2.zero;
            Zoom(Input.mouseScrollDelta.y * 6f);
        }
        void Pan(Vector2 delta)
        {
            float scale = camDistance * 0.0011f; // pan speed follows zoom
            flying = false;
            camTarget += new Vector3(-delta.x, 0, -delta.y) * scale;
            ApplyCamera();
        }
        void Zoom(float amount)
        {
            if (Mathf.Abs(amount) < 0.001f) return;
            camDistance *= Mathf.Exp(-amount * 0.02f); // real dolly zoom, smooth
            ApplyCamera();
        }
        // test hooks (PlayMode evidence): move the real camera through the world
        public void SetCameraForTest(Vector3 target, float distance)
        { evidenceCamera = true; camTarget = target; camDistance = distance; ApplyCamera(); }
        public int UnlockedParcelCount { get { return engine.S.UnlockedParcels.Count; } }
    }

    public class Selectable : MonoBehaviour
    {
        public string Id; FarmGame game;
        public void Init(FarmGame g, string id) { game = g; Id = id; }
    }

    /// Simple natural movement for static (unrigged) animal models: wander + bob + turn.
    public class AnimalWander : MonoBehaviour
    {
        Vector3 home; float radius; Vector3 target; float timer; float phase;
        public void Init(Vector3 homePos, float r) { home = homePos; radius = r; target = home; phase = UnityEngine.Random.value * 10f; }
        void Update()
        {
            timer -= Time.deltaTime;
            if (timer <= 0)
            {
                timer = UnityEngine.Random.Range(2f, 5f);
                target = home + new Vector3(UnityEngine.Random.Range(-radius, radius), 0, UnityEngine.Random.Range(-radius, radius));
            }
            var pos = transform.position;
            var flat = new Vector3(target.x, pos.y, target.z);
            if (Vector3.Distance(pos, flat) > 0.1f)
            {
                transform.position = Vector3.MoveTowards(pos, flat, Time.deltaTime * 0.8f);
                var dir = flat - pos; dir.y = 0;
                if (dir.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 3f);
            }
            var p = transform.position;
            p.y = home.y + Mathf.Abs(Mathf.Sin(Time.time * 3f + phase)) * 0.06f; // gentle bob
            transform.position = p;
        }
    }
}
