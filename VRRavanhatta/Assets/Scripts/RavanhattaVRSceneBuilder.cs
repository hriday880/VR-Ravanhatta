using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR;

namespace VRRavanhatta
{
    public class RavanhattaVRSceneBuilder : MonoBehaviour
    {
        [Header("Scene References")]
        public RavanhattaInstrument instrument;
        public GajBowController bowController;
        public RavanhattaRemoteUpdater remoteUpdater;
        public RavanhattaLearnController learnController;

        private Text _hudSwaraText;
        private Text _hudDetailText;
        private Text _hudBowText;
        private Text _hudSoundText;
        private Text _hudSongText;
        private Text _hudControlsText;
        private Image _centsNeedle;

        private Canvas _hudCanvas;
        private Vector3 _hudYawForward = Vector3.forward;
        private Vector3 _lastHudAnchorEye;
        private Quaternion _lastHudAnchorYaw = Quaternion.identity;
        private bool _hasHudAnchor;

        private Text _coachHeaderText;
        private Text _coachStageText;
        private Text _coachSongText;
        private Text _coachPromptText;
        private Text _coachScoreText;
        private Image _coachProgressBar;

        private Material _matCoconut;
        private Material _matParchment;
        private Material _matLeather;
        private Material _matBamboo;
        private Material _matBambooNode;
        private Material _matRosewood;
        private Material _matBrass;
        private Material _matCloth;
        private Material _matRug;
        private Material _matHorsehair;
        private Material _matSteel;
        private Material _matSandstone;
        private Material _matFloor;
        private Material _matWall;

        private void Start()
        {
            BuildSceneNow();
        }

        [ContextMenu("Setup VR Scene")]
        public void BuildSceneNow()
        {
            EnsurePhotorealPBRMaterials();
            EnsureInstrumentAndBowPose();
            ApplyPhotorealMaterialsToScene();
            EnsureStagePedestal();
            EnsurePhotorealLightingAndPost();
            EnsureVRCamera();
            EnsureRemoteUpdater();
            EnsureLearnController();
            EnsureHUD();
        }

        private void EnsureLearnController()
        {
            learnController = GetComponent<RavanhattaLearnController>();
            if (learnController == null) learnController = gameObject.AddComponent<RavanhattaLearnController>();
            learnController.instrument = instrument;
            learnController.bowController = bowController;
            learnController.EnsureInitializedForRender();
        }

        private void EnsureRemoteUpdater()
        {
            remoteUpdater = GetComponent<RavanhattaRemoteUpdater>();
            if (remoteUpdater == null) remoteUpdater = gameObject.AddComponent<RavanhattaRemoteUpdater>();
            remoteUpdater.instrument = instrument;
        }

        private void EnsureInstrumentAndBowPose()
        {
            GameObject ravGo = GameObject.Find("Ravanhatta");
            if (ravGo != null)
            {
                Vector3 pedPos = new Vector3(0f, 0.96f, 0.42f);
                Quaternion pedRot = Quaternion.Euler(6f, 180f, -6f);
                ravGo.transform.position = pedPos;
                ravGo.transform.rotation = pedRot;
                instrument = ravGo.GetComponent<RavanhattaInstrument>();
                if (instrument == null) instrument = ravGo.AddComponent<RavanhattaInstrument>();
                instrument.SetPedestalPose(pedPos, pedRot);
                instrument.ResolveAnchors();
                if (Application.platform == RuntimePlatform.Android)
                {
                    instrument.shoulderRestMode = true;
                }
            }

            GameObject bowGo = GameObject.Find("Gaj_Bow");
            if (bowGo != null)
            {
                Vector3 bridgePos = (instrument != null && instrument.bridgePoint != null)
                    ? instrument.bridgePoint.position
                    : new Vector3(0f, 1.09f, 0.37f);

                bowGo.transform.rotation = Quaternion.Euler(0f, 180f, -86f);

                Renderer hairRend = null;
                foreach (Renderer r in bowGo.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.Contains("Gaj_Hair"))
                    {
                        hairRend = r;
                        break;
                    }
                }
                Vector3 targetHairPos = bridgePos + new Vector3(0.02f, 0.035f, -0.028f);
                if (hairRend != null)
                {
                    Vector3 delta = targetHairPos - hairRend.bounds.center;
                    bowGo.transform.position += delta;
                }
                else
                {
                    bowGo.transform.position = targetHairPos;
                }

                bowController = bowGo.GetComponent<GajBowController>();
                if (bowController == null) bowController = bowGo.AddComponent<GajBowController>();
                bowController.instrument = instrument;
                bowController.ResetBowPose();
            }
        }

        private void EnsurePhotorealPBRMaterials()
        {
            if (_matCoconut != null && _matParchment != null) return;

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");
            if (litShader == null) return;

            _matCoconut = BuildPBRMaterial(litShader, "PBR_DarkCoconut", 512,
                new Color(0.16f, 0.075f, 0.032f), new Color(0.07f, 0.03f, 0.012f),
                0.02f, 0.62f, 22f, 96f, 1.15f, MaterialPattern.WoodFibers);

            _matParchment = BuildPBRMaterial(litShader, "PBR_GoatSkinParchment", 512,
                new Color(0.87f, 0.77f, 0.58f), new Color(0.73f, 0.61f, 0.43f),
                0.0f, 0.28f, 34f, 34f, 0.75f, MaterialPattern.ParchmentWithRosin);

            _matLeather = BuildPBRMaterial(litShader, "PBR_LeatherLacing", 256,
                new Color(0.28f, 0.12f, 0.05f), new Color(0.16f, 0.06f, 0.02f),
                0.04f, 0.42f, 28f, 28f, 1.0f, MaterialPattern.LeatherGrain);

            _matBamboo = BuildPBRMaterial(litShader, "PBR_GoldenBamboo", 512,
                new Color(0.68f, 0.47f, 0.20f), new Color(0.50f, 0.31f, 0.11f),
                0.0f, 0.68f, 12f, 110f, 0.90f, MaterialPattern.BambooVessels);

            _matBambooNode = BuildPBRMaterial(litShader, "PBR_BambooNode", 256,
                new Color(0.46f, 0.27f, 0.10f), new Color(0.29f, 0.16f, 0.06f),
                0.0f, 0.48f, 18f, 80f, 1.05f, MaterialPattern.BambooVessels);

            _matRosewood = BuildPBRMaterial(litShader, "PBR_SheeshamRosewood", 512,
                new Color(0.22f, 0.085f, 0.042f), new Color(0.09f, 0.032f, 0.015f),
                0.03f, 0.76f, 18f, 90f, 0.95f, MaterialPattern.WoodFibers);

            _matBrass = BuildPBRMaterial(litShader, "PBR_HammeredBrass", 256,
                new Color(0.92f, 0.70f, 0.22f), new Color(0.72f, 0.50f, 0.12f),
                0.95f, 0.80f, 24f, 24f, 1.25f, MaterialPattern.HammeredMetal);

            _matCloth = BuildPBRMaterial(litShader, "PBR_CrimsonZariCloth", 256,
                new Color(0.62f, 0.08f, 0.08f), new Color(0.38f, 0.04f, 0.04f),
                0.05f, 0.22f, 52f, 52f, 1.25f, MaterialPattern.WovenFabric);

            _matRug = new Material(_matCloth);
            _matRug.name = "PBR_RajasthaniDurrie";
            SetMaterialTiling(_matRug, 4f, 3f);

            _matHorsehair = BuildPBRMaterial(litShader, "PBR_Horsehair", 256,
                new Color(0.95f, 0.92f, 0.84f), new Color(0.84f, 0.79f, 0.68f),
                0.0f, 0.36f, 8f, 120f, 0.6f, MaterialPattern.BambooVessels);

            _matSteel = BuildPBRMaterial(litShader, "PBR_SpunSteel", 256,
                new Color(0.88f, 0.90f, 0.94f), new Color(0.74f, 0.76f, 0.82f),
                0.94f, 0.85f, 6f, 90f, 0.45f, MaterialPattern.WoodFibers);

            _matSandstone = BuildPBRMaterial(litShader, "PBR_JodhpuriSandstone", 256,
                new Color(0.76f, 0.54f, 0.34f), new Color(0.58f, 0.39f, 0.23f),
                0.0f, 0.20f, 24f, 24f, 0.50f, MaterialPattern.StonePores);
            SetMaterialTiling(_matSandstone, 2f, 4f);

            _matFloor = BuildPBRMaterial(litShader, "PBR_CourtyardFloor", 256,
                new Color(0.46f, 0.34f, 0.24f), new Color(0.34f, 0.24f, 0.17f),
                0.02f, 0.28f, 18f, 18f, 0.40f, MaterialPattern.StonePores);
            SetMaterialTiling(_matFloor, 10f, 10f);

            _matWall = BuildPBRMaterial(litShader, "PBR_HaveliWall", 256,
                new Color(0.68f, 0.50f, 0.35f), new Color(0.54f, 0.38f, 0.25f),
                0.0f, 0.14f, 20f, 20f, 0.42f, MaterialPattern.StonePores);
            SetMaterialTiling(_matWall, 3f, 3f);
        }

        private static void SetMaterialTiling(Material mat, float tx, float ty)
        {
            if (mat == null) return;
            Vector2 scale = new Vector2(tx, ty);
            if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", scale);
            if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", scale);
            if (mat.HasProperty("_BumpMap")) mat.SetTextureScale("_BumpMap", scale);
        }

        private enum MaterialPattern
        {
            WoodFibers,
            BambooVessels,
            ParchmentWithRosin,
            LeatherGrain,
            HammeredMetal,
            WovenFabric,
            StonePores
        }

        private static Material BuildPBRMaterial(
            Shader shader,
            string matName,
            int size,
            Color primary,
            Color secondary,
            float metallic,
            float smoothness,
            float freqU,
            float freqV,
            float bumpStrength,
            MaterialPattern pattern)
        {
            var albedo = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
            albedo.name = matName + "_Albedo";
            albedo.wrapMode = TextureWrapMode.Repeat;
            albedo.filterMode = FilterMode.Trilinear;
            albedo.anisoLevel = 8;

            var normal = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            normal.name = matName + "_Normal";
            normal.wrapMode = TextureWrapMode.Repeat;
            normal.filterMode = FilterMode.Trilinear;
            normal.anisoLevel = 8;

            float[] heights = new float[size * size];
            Color[] colors = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float n = PatternValue(u, v, freqU, freqV, pattern);
                    heights[y * size + x] = n;

                    Color c = Color.Lerp(secondary, primary, n);
                    if (pattern == MaterialPattern.ParchmentWithRosin)
                    {
                        // White-gold rosin dust wear concentrated around center bridge patch
                        float dx = u - 0.5f;
                        float dy = v - 0.5f;
                        float r2 = dx * dx + dy * dy;
                        float rosinMask = Mathf.Exp(-r2 * 18f) * 0.42f;
                        float rimDarken = Mathf.SmoothStep(0.32f, 0.52f, Mathf.Sqrt(r2)) * 0.25f;
                        c = Color.Lerp(c, new Color(0.97f, 0.94f, 0.86f), rosinMask);
                        c *= (1f - rimDarken);
                    }
                    else if (pattern == MaterialPattern.WovenFabric)
                    {
                        // Subtle Rajasthani gold Zari thread shimmer
                        float zari = Mathf.Pow(Mathf.Max(0f, Mathf.Sin((u + v) * Mathf.PI * 16f)), 10f);
                        c = Color.Lerp(c, new Color(0.95f, 0.76f, 0.24f), zari * 0.28f);
                    }
                    colors[y * size + x] = c;
                }
            }

            albedo.SetPixels(colors);
            albedo.Apply(true, false);

            Color[] normCols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int ym = (y - 1 + size) % size;
                int yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;

                    float hL = heights[y * size + xm];
                    float hR = heights[y * size + xp];
                    float hD = heights[ym * size + x];
                    float hU = heights[yp * size + x];

                    float dX = (hL - hR) * bumpStrength * 2.2f;
                    float dY = (hD - hU) * bumpStrength * 2.2f;
                    Vector3 nv = new Vector3(dX, dY, 1f).normalized;
                    float nx = nv.x * 0.5f + 0.5f;
                    float ny = nv.y * 0.5f + 0.5f;
                    float nz = nv.z * 0.5f + 0.5f;
                    // Store nx in BOTH R and A so DXT5nm and RGB normal unpacking both match accurately across Metal/Android
                    normCols[y * size + x] = new Color(nx, ny, nz, nx);
                }
            }

            normal.SetPixels(normCols);
            normal.Apply(true, false);

            var mat = new Material(shader);
            mat.name = matName;
            mat.color = Color.white;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            if (mat.HasProperty("_BumpMap"))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
            }
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpStrength);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }

        private static float PatternValue(float u, float v, float fu, float fv, MaterialPattern pattern)
        {
            float baseNoise = Mathf.PerlinNoise(u * fu + 3.1f, v * fv + 7.7f);
            float fineNoise = Mathf.PerlinNoise(u * fu * 2.4f + 13.7f, v * fv * 2.4f + 5.3f);

            switch (pattern)
            {
                case MaterialPattern.WoodFibers:
                {
                    float rings = 0.5f + 0.5f * Mathf.Sin((u * 14f + baseNoise * 3.2f) * Mathf.PI);
                    return Mathf.Clamp01(0.48f * rings + 0.34f * baseNoise + 0.18f * fineNoise);
                }
                case MaterialPattern.BambooVessels:
                {
                    float vessels = Mathf.PerlinNoise(u * 42f + 1.2f, v * 4.5f + 2.4f);
                    return Mathf.Clamp01(0.62f * vessels + 0.25f * baseNoise + 0.13f * fineNoise);
                }
                case MaterialPattern.ParchmentWithRosin:
                    return Mathf.Clamp01(0.55f * baseNoise + 0.45f * fineNoise);
                case MaterialPattern.HammeredMetal:
                {
                    float dimple = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 10f) * Mathf.Sin(v * Mathf.PI * 10f));
                    return Mathf.Clamp01(0.45f * dimple + 0.35f * baseNoise + 0.20f * fineNoise);
                }
                case MaterialPattern.WovenFabric:
                {
                    float warp = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 48f);
                    float weft = 0.5f + 0.5f * Mathf.Sin(v * Mathf.PI * 48f);
                    return Mathf.Clamp01(0.45f * warp + 0.45f * weft + 0.10f * baseNoise);
                }
                default:
                    return Mathf.Clamp01(0.55f * baseNoise + 0.45f * fineNoise);
            }
        }

        private void ApplyPhotorealMaterialsToScene()
        {
            GameObject ravGo = GameObject.Find("Ravanhatta");
            if (ravGo != null)
            {
                foreach (Renderer r in ravGo.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.name;
                    if (n.Contains("Katori")) r.sharedMaterial = _matCoconut;
                    else if (n.Contains("Tabla_Soundboard")) r.sharedMaterial = _matParchment;
                    else if (n.Contains("Tabla_Rim_Lacing")) r.sharedMaterial = _matLeather;
                    else if (n.Contains("Dandi_Cloth_Collar")) r.sharedMaterial = _matCloth;
                    else if (n.Contains("Dandi_Node")) r.sharedMaterial = _matBambooNode;
                    else if (n.Contains("Dandi_Neck")) r.sharedMaterial = _matBamboo;
                    else if (n.Contains("Dandi_Finial") || n.Contains("Bridge") || n.Contains("Nut") || n.Contains("Khunti"))
                        r.sharedMaterial = _matRosewood;
                    else if (n.Contains("String_")) r.sharedMaterial = _matSteel;
                }
            }

            GameObject bowGo = GameObject.Find("Gaj_Bow");
            if (bowGo != null)
            {
                foreach (Renderer r in bowGo.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.name;
                    if (n.Contains("Gaj_Stick")) r.sharedMaterial = _matBamboo;
                    else if (n.Contains("Gaj_Handle_Wrap")) r.sharedMaterial = _matCloth;
                    else if (n.Contains("Gaj_Frog")) r.sharedMaterial = _matRosewood;
                    else if (n.Contains("Gaj_Hair")) r.sharedMaterial = _matHorsehair;
                    else if (n.Contains("Ghungroo")) r.sharedMaterial = _matBrass;
                }
            }
        }

        private void EnsureStagePedestal()
        {
            GameObject existing = GameObject.Find("RajasthaniStage");
            if (existing != null)
            {
                if (existing.transform.Find("HaveliCourtyardEnclosure") != null && existing.transform.Find("RugTrimFront") != null)
                {
                    foreach (Renderer r in existing.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.name == "CourtyardFloor") r.sharedMaterial = _matFloor;
                        else if (r.name == "SandstoneStand" || r.name.StartsWith("HaveliPillar") || r.name.StartsWith("HaveliArchLintel"))
                            r.sharedMaterial = _matSandstone;
                        else if (r.name == "VelvetCushion") r.sharedMaterial = _matCloth;
                        else if (r.name == "RajasthaniRug") r.sharedMaterial = _matRug;
                        else if (r.name.StartsWith("RugTrim")) r.sharedMaterial = _matBrass;
                        else if (r.name.StartsWith("HaveliWall")) r.sharedMaterial = _matWall;
                    }
                    return;
                }
                SafeDestroy(existing);
            }

            var stageRoot = new GameObject("RajasthaniStage");

            var floor = CreateStagePrimitive(PrimitiveType.Cylinder, "CourtyardFloor", stageRoot.transform,
                new Vector3(0f, -0.05f, 0f), new Vector3(9.0f, 0.05f, 9.0f), _matFloor, true);
            SafeDestroy(floor.GetComponent<Collider>());

            var rug = CreateStagePrimitive(PrimitiveType.Cube, "RajasthaniRug", stageRoot.transform,
                new Vector3(0f, 0.004f, 0.25f), new Vector3(2.8f, 0.008f, 2.4f), _matRug, true);
            SafeDestroy(rug.GetComponent<Collider>());
            SafeDestroy(CreateStagePrimitive(PrimitiveType.Cube, "RugTrimFront", stageRoot.transform,
                new Vector3(0f, 0.005f, 1.46f), new Vector3(2.86f, 0.010f, 0.04f), _matBrass, true).GetComponent<Collider>());
            SafeDestroy(CreateStagePrimitive(PrimitiveType.Cube, "RugTrimBack", stageRoot.transform,
                new Vector3(0f, 0.005f, -0.96f), new Vector3(2.86f, 0.010f, 0.04f), _matBrass, true).GetComponent<Collider>());

            var pedestal = CreateStagePrimitive(PrimitiveType.Cylinder, "SandstoneStand", stageRoot.transform,
                new Vector3(0f, 0.46f, 0.43f), new Vector3(0.24f, 0.46f, 0.24f), _matSandstone, false);
            SafeDestroy(pedestal.GetComponent<Collider>());

            var cushion = CreateStagePrimitive(PrimitiveType.Cylinder, "VelvetCushion", stageRoot.transform,
                new Vector3(0f, 0.93f, 0.43f), new Vector3(0.28f, 0.025f, 0.28f), _matCloth, false);
            SafeDestroy(cushion.GetComponent<Collider>());

            // 360-degree lightweight Rajasthani Haveli courtyard so Quest 3S never shows a pitch-black void
            var enclosure = new GameObject("HaveliCourtyardEnclosure");
            enclosure.transform.SetParent(stageRoot.transform, false);

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");
            Material lanternMat = null;
            if (litShader != null)
            {
                lanternMat = new Material(litShader);
                lanternMat.color = new Color(1.0f, 0.80f, 0.38f);
                if (lanternMat.HasProperty("_EmissionColor"))
                {
                    lanternMat.EnableKeyword("_EMISSION");
                    lanternMat.SetColor("_EmissionColor", new Color(1.0f, 0.68f, 0.22f) * 2.4f);
                }
            }

            const int wallCount = 8;
            const float radius = 3.8f;
            for (int i = 0; i < wallCount; i++)
            {
                float angleDeg = i * (360f / wallCount);
                Quaternion rot = Quaternion.Euler(0f, angleDeg, 0f);
                Vector3 fwd = rot * Vector3.forward;

                var wall = CreateStagePrimitive(PrimitiveType.Cube, $"HaveliWall_{i}", enclosure.transform,
                    fwd * radius + new Vector3(0f, 1.6f, 0f), new Vector3(3.25f, 3.2f, 0.16f), _matWall, true);
                wall.transform.rotation = rot;
                SafeDestroy(wall.GetComponent<Collider>());

                var lintel = CreateStagePrimitive(PrimitiveType.Cube, $"HaveliArchLintel_{i}", enclosure.transform,
                    fwd * (radius - 0.18f) + new Vector3(0f, 2.85f, 0f), new Vector3(3.25f, 0.26f, 0.28f), _matSandstone, true);
                lintel.transform.rotation = rot;
                SafeDestroy(lintel.GetComponent<Collider>());

                float pillarAngleDeg = angleDeg + (180f / wallCount);
                Vector3 pDir = Quaternion.Euler(0f, pillarAngleDeg, 0f) * Vector3.forward;
                var pillar = CreateStagePrimitive(PrimitiveType.Cylinder, $"HaveliPillar_{i}", enclosure.transform,
                    pDir * (radius - 0.15f) + new Vector3(0f, 1.55f, 0f), new Vector3(0.26f, 1.55f, 0.26f), _matSandstone, true);
                SafeDestroy(pillar.GetComponent<Collider>());

                var sconce = CreateStagePrimitive(PrimitiveType.Cylinder, $"DiyaSconce_{i}", enclosure.transform,
                    pDir * (radius - 0.36f) + new Vector3(0f, 1.98f, 0f), new Vector3(0.12f, 0.035f, 0.12f), _matBrass, true);
                SafeDestroy(sconce.GetComponent<Collider>());

                var diya = CreateStagePrimitive(PrimitiveType.Sphere, $"DiyaLantern_{i}", enclosure.transform,
                    pDir * (radius - 0.36f) + new Vector3(0f, 2.06f, 0f), Vector3.one * 0.085f, lanternMat, true);
                SafeDestroy(diya.GetComponent<Collider>());

                var cap = CreateStagePrimitive(PrimitiveType.Cylinder, $"DiyaCap_{i}", enclosure.transform,
                    pDir * (radius - 0.36f) + new Vector3(0f, 2.15f, 0f), new Vector3(0.11f, 0.020f, 0.11f), _matBrass, true);
                SafeDestroy(cap.GetComponent<Collider>());
            }
        }

        private static GameObject CreateStagePrimitive(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool noShadows = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                if (mat != null) r.sharedMaterial = mat;
                if (noShadows)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
            return go;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void EnsurePhotorealLightingAndPost()
        {
            Camera cam = Camera.main;
            bool isVR = Application.platform == RuntimePlatform.Android || UnityEngine.XR.XRSettings.isDeviceActive;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.54f, 0.44f, 0.36f);

            Light mainLight = FindAnyObjectByType<Light>();
            if (mainLight != null)
            {
                mainLight.color = new Color(1.0f, 0.93f, 0.82f);
                mainLight.intensity = 1.85f;
                mainLight.shadows = isVR ? LightShadows.None : LightShadows.Soft;
                mainLight.shadowStrength = 0.72f;
                mainLight.transform.rotation = Quaternion.Euler(36f, -26f, 0f);
            }

            EnsurePointLight("WarmRimLight", new Vector3(-0.72f, 2.15f, 0.05f), new Color(1.0f, 0.72f, 0.38f), 3.2f, 9.0f);
            EnsurePointLight("HaveliBackGlow", new Vector3(0f, 2.10f, 1.85f), new Color(1.0f, 0.66f, 0.30f), 2.8f, 9.0f);
            if (!isVR)
            {
                EnsurePointLight("CoolFillLight", new Vector3(0.85f, 1.55f, -0.25f), new Color(0.70f, 0.82f, 1.0f), 1.05f, 7.5f);
            }

            if (!isVR && GameObject.Find("PhotorealReflectionProbe") == null)
            {
                var rpGo = new GameObject("PhotorealReflectionProbe");
                rpGo.transform.position = new Vector3(0f, 1.28f, 0.36f);
                var probe = rpGo.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.size = new Vector3(4.5f, 3.5f, 4.5f);
                probe.intensity = 1.1f;
                probe.resolution = 256;
            }

            if (cam != null)
            {
                cam.backgroundColor = new Color(0.28f, 0.18f, 0.14f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.allowHDR = !isVR;
                cam.allowMSAA = true;

                // Enable URP MSAA cleanly while skipping heavy full-screen post-processing on Quest 3S
                Type uacdType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
                if (uacdType != null)
                {
                    Component uacd = cam.GetComponent(uacdType);
                    if (uacd == null) uacd = cam.gameObject.AddComponent(uacdType);
                    PropertyInfo ppProp = uacdType.GetProperty("renderPostProcessing");
                    if (ppProp != null) ppProp.SetValue(uacd, !isVR);
                }
            }

            if (!isVR)
            {
                EnsurePhotorealPostVolume();
            }
        }

        private static void EnsurePointLight(string name, Vector3 pos, Color color, float intensity, float range)
        {
            GameObject go = GameObject.Find(name);
            if (go == null)
            {
                go = new GameObject(name);
                go.AddComponent<Light>();
            }
            var l = go.GetComponent<Light>();
            if (l != null)
            {
                l.type = LightType.Point;
                l.color = color;
                l.intensity = intensity;
                l.range = range;
            }
            go.transform.position = pos;
        }

        private static void EnsurePhotorealPostVolume()
        {
            if (GameObject.Find("PhotorealPostVolume") != null) return;
            try
            {
                Type volType = Type.GetType("UnityEngine.Rendering.Volume, Unity.RenderPipelines.Core.Runtime");
                Type profileType = Type.GetType("UnityEngine.Rendering.VolumeProfile, Unity.RenderPipelines.Core.Runtime");
                if (volType == null || profileType == null) return;

                var go = new GameObject("PhotorealPostVolume");
                Component vol = go.AddComponent(volType);
                PropertyInfo isGlobalProp = volType.GetProperty("isGlobal");
                if (isGlobalProp != null) isGlobalProp.SetValue(vol, true);

                ScriptableObject profile = ScriptableObject.CreateInstance(profileType);
                MethodInfo addMethod = profileType.GetMethod("Add", new Type[] { typeof(Type), typeof(bool) });
                if (addMethod != null)
                {
                    Type tmType = Type.GetType("UnityEngine.Rendering.Universal.Tonemapping, Unity.RenderPipelines.Universal.Runtime");
                    if (tmType != null)
                    {
                        object tm = addMethod.Invoke(profile, new object[] { tmType, true });
                        FieldInfo modeField = tmType.GetField("mode");
                        PropertyInfo valProp = modeField != null ? modeField.FieldType.GetProperty("value") : null;
                        if (valProp != null)
                        {
                            SetVolumeParam(tm, "mode", Enum.ToObject(valProp.PropertyType, 2)); // ACES
                        }
                    }

                    Type bloomType = Type.GetType("UnityEngine.Rendering.Universal.Bloom, Unity.RenderPipelines.Universal.Runtime");
                    if (bloomType != null)
                    {
                        object bl = addMethod.Invoke(profile, new object[] { bloomType, true });
                        SetVolumeParam(bl, "threshold", 0.92f);
                        SetVolumeParam(bl, "intensity", 0.38f);
                        SetVolumeParam(bl, "scatter", 0.62f);
                    }

                    Type vigType = Type.GetType("UnityEngine.Rendering.Universal.Vignette, Unity.RenderPipelines.Universal.Runtime");
                    if (vigType != null)
                    {
                        object vg = addMethod.Invoke(profile, new object[] { vigType, true });
                        SetVolumeParam(vg, "intensity", 0.22f);
                        SetVolumeParam(vg, "smoothness", 0.45f);
                    }
                }

                PropertyInfo sharedProp = volType.GetProperty("sharedProfile");
                if (sharedProp != null) sharedProp.SetValue(vol, profile);
            }
            catch
            {
                // Post volume optional if URP types differ
            }
        }

        private static void SetVolumeParam(object component, string fieldName, object val)
        {
            if (component == null) return;
            FieldInfo fi = component.GetType().GetField(fieldName);
            if (fi == null) return;
            object param = fi.GetValue(component);
            if (param == null) return;
            PropertyInfo ovProp = param.GetType().GetProperty("overrideState");
            PropertyInfo valProp = param.GetType().GetProperty("value");
            if (ovProp != null) ovProp.SetValue(param, true);
            if (valProp != null) valProp.SetValue(param, val);
        }

        private void EnsureVRCamera()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            GameObject rig = GameObject.Find("XROriginRig");
            if (rig == null)
            {
                rig = new GameObject("XROriginRig");
                if (cam.transform.parent == null)
                {
                    cam.transform.SetParent(rig.transform, false);
                }
            }

            cam.nearClipPlane = 0.05f;
            bool vrActive = Application.platform == RuntimePlatform.Android || UnityEngine.XR.XRSettings.isDeviceActive;
            if (vrActive)
            {
                // Disable broken empty-binding TrackedPoseDriver and sync live CenterEye pose via QuestXRHeadSync
                Type tpdType = Type.GetType("UnityEngine.InputSystem.XR.TrackedPoseDriver, Unity.InputSystem");
                if (tpdType != null)
                {
                    var tpd = cam.GetComponent(tpdType) as Behaviour;
                    if (tpd != null) tpd.enabled = false;
                }

                rig.transform.position = new Vector3(0f, 1.32f, 0f);
                cam.transform.localPosition = Vector3.zero;
                cam.transform.localRotation = Quaternion.identity;

                if (cam.GetComponent<QuestXRHeadSync>() == null)
                {
                    cam.gameObject.AddComponent<QuestXRHeadSync>();
                }
            }
            else
            {
                rig.transform.position = new Vector3(0f, 0f, -0.78f);
                cam.transform.localPosition = new Vector3(0f, 1.40f, 0f);
                cam.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
                cam.fieldOfView = 55f;

                Type tpdType = Type.GetType("UnityEngine.InputSystem.XR.TrackedPoseDriver, Unity.InputSystem");
                if (tpdType != null && cam.GetComponent(tpdType) == null)
                {
                    cam.gameObject.AddComponent(tpdType);
                }
            }
        }

        private void EnsureHUD()
        {
            if (_hudSwaraText != null) return;

            GameObject canvasGo = GameObject.Find("RavanhattaHUD");
            if (canvasGo != null) SafeDestroy(canvasGo);

            canvasGo = new GameObject("RavanhattaHUD");
            _hudCanvas = canvasGo.AddComponent<Canvas>();
            bool vrActive = Application.platform == RuntimePlatform.Android || UnityEngine.XR.XRSettings.isDeviceActive;

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null) uiFont = Font.CreateDynamicFontFromOSFont("Helvetica", 22);

            if (vrActive && Camera.main != null)
            {
                _hudCanvas.renderMode = RenderMode.WorldSpace;
                _hudCanvas.worldCamera = Camera.main;
                var vrScaler = canvasGo.AddComponent<CanvasScaler>();
                vrScaler.dynamicPixelsPerUnit = 4f;
                var rt = canvasGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(1040f, 245f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                canvasGo.transform.localScale = Vector3.one * 0.00080f;
                canvasGo.AddComponent<GraphicRaycaster>();

                GameObject panel = CreatePanel(canvasGo.transform, "TelemetryPanel",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(500f, 230f),
                    new Color(0.05f, 0.04f, 0.05f, 0.95f));

                CreateLabel(panel.transform, "Title", uiFont, 16, FontStyle.Bold,
                    new Color(0.98f, 0.78f, 0.32f), new Vector2(16f, -10f), new Vector2(468f, 22f),
                    "VR RAVANHATTA  |  QUEST 3S  |  SA = 294 Hz");

                _hudSwaraText = CreateLabel(panel.transform, "SwaraLine", uiFont, 29, FontStyle.Bold,
                    Color.white, new Vector2(16f, -34f), new Vector2(468f, 36f),
                    "Ga1  (Raktika)");

                _hudDetailText = CreateLabel(panel.transform, "DetailLine", uiFont, 16, FontStyle.Normal,
                    new Color(0.92f, 0.94f, 0.98f), new Vector2(16f, -72f), new Vector2(468f, 24f),
                    "183.90 Hz  |  +0.0c  |  Shringara (Love)");

                _hudBowText = CreateLabel(panel.transform, "BowLine", uiFont, 15, FontStyle.Normal,
                    new Color(0.42f, 0.98f, 0.88f), new Vector2(16f, -98f), new Vector2(468f, 24f),
                    "Mode: Free Meend  |  Bow: 0.00 m/s  |  Tarab: 0%");

                _hudSoundText = CreateLabel(panel.transform, "SoundLine", uiFont, 14, FontStyle.Normal,
                    new Color(0.98f, 0.88f, 0.62f), new Vector2(16f, -124f), new Vector2(468f, 46f),
                    "Violin Strings  |  Bow: HELD\nTrack: Meta Quest Bare Hands | OVR en=1");

                _hudSongText = CreateLabel(panel.transform, "SongLine", uiFont, 15, FontStyle.Bold,
                    new Color(1.0f, 0.88f, 0.36f), new Vector2(16f, -172f), new Vector2(468f, 24f),
                    "Song: Ode to Joy  |  Use Right Console");

                GameObject barBg = CreatePanel(panel.transform, "TuningBarBg",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -204f), new Vector2(468f, 12f),
                    new Color(0.22f, 0.18f, 0.16f, 0.95f));
                CreatePanel(barBg.transform, "CenterTick",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 18f),
                    new Color(0.95f, 0.75f, 0.25f, 0.9f));
                var needleGo = CreatePanel(barBg.transform, "CentsNeedle",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 16f),
                    new Color(0.25f, 0.95f, 0.85f, 1f));
                _centsNeedle = needleGo.GetComponent<Image>();

                GameObject coachPanel = CreatePanel(canvasGo.transform, "LearnCoachPanel",
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(516f, 230f),
                    new Color(0.04f, 0.08f, 0.13f, 0.95f));

                _coachHeaderText = CreateLabel(coachPanel.transform, "CoachHeaderLine", uiFont, 15, FontStyle.Bold,
                    new Color(0.28f, 0.98f, 0.88f), new Vector2(16f, -10f), new Vector2(484f, 24f),
                    "LEARN MODE  |  POKE RIGHT CONSOLE");

                _coachStageText = CreateLabel(coachPanel.transform, "CoachStageLine", uiFont, 19, FontStyle.Bold,
                    Color.white, new Vector2(16f, -36f), new Vector2(484f, 28f),
                    "Stage 1/4: Posture & Bow Stroke");

                _coachSongText = CreateLabel(coachPanel.transform, "CoachSongLine", uiFont, 15, FontStyle.Bold,
                    new Color(1.0f, 0.88f, 0.36f), new Vector2(16f, -66f), new Vector2(484f, 24f),
                    "[1/12] Ode to Joy — Beethoven");

                _coachPromptText = CreateLabel(coachPanel.transform, "CoachPromptLine", uiFont, 16, FontStyle.Normal,
                    new Color(0.96f, 0.98f, 1.0f), new Vector2(16f, -94f), new Vector2(484f, 46f),
                    "Hold level wrist cradle (-18..18 deg)");

                _coachScoreText = CreateLabel(coachPanel.transform, "CoachScoreLine", uiFont, 14, FontStyle.Normal,
                    new Color(0.74f, 0.98f, 0.78f), new Vector2(16f, -144f), new Vector2(484f, 42f),
                    "Step 1/4 | Acc: 100% | Streak: 0\nCoach: Draw Bow across bridge");

                GameObject coachBarBg = CreatePanel(coachPanel.transform, "CoachProgressBarBg",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -198f), new Vector2(484f, 14f),
                    new Color(0.16f, 0.20f, 0.24f, 0.95f));
                GameObject coachBarFillGo = CreatePanel(coachBarBg.transform, "CoachProgressBarFill",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(24f, 14f),
                    new Color(0.25f, 0.95f, 0.72f, 1f));
                _coachProgressBar = coachBarFillGo.GetComponent<Image>();

                UpdateWorldSpaceHudPose(true);
            }
            else
            {
                _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280, 720);
                canvasGo.AddComponent<GraphicRaycaster>();

                // Top-left Swara & Shruti panel
                GameObject panel = CreatePanel(canvasGo.transform, "TelemetryPanel",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -20f), new Vector2(580f, 256f),
                    new Color(0.08f, 0.05f, 0.04f, 0.78f));

                CreateLabel(panel.transform, "Title", uiFont, 15, FontStyle.Bold,
                    new Color(0.95f, 0.72f, 0.28f), new Vector2(16f, -12f), new Vector2(548f, 24f),
                    "VR RAVANHATTA  |  META QUEST HAND TRACKING  |  SA = 294.24 Hz");

                _hudSwaraText = CreateLabel(panel.transform, "SwaraLine", uiFont, 26, FontStyle.Bold,
                    Color.white, new Vector2(16f, -38f), new Vector2(548f, 34f),
                    "Ga1  (Raktika)");

                _hudDetailText = CreateLabel(panel.transform, "DetailLine", uiFont, 15, FontStyle.Normal,
                    new Color(0.86f, 0.88f, 0.90f), new Vector2(16f, -76f), new Vector2(548f, 24f),
                    "183.90 Hz  |  +0.0 cents  |  Shringara (Love)");

                _hudBowText = CreateLabel(panel.transform, "BowLine", uiFont, 14, FontStyle.Normal,
                    new Color(0.45f, 0.95f, 0.85f), new Vector2(16f, -102f), new Vector2(548f, 24f),
                    "Mode: Free Meend  |  Bow: 0.00 m/s  |  Tarab: 0%");

                _hudSoundText = CreateLabel(panel.transform, "SoundLine", uiFont, 13, FontStyle.Normal,
                    new Color(0.98f, 0.84f, 0.56f), new Vector2(16f, -130f), new Vector2(548f, 44f),
                    "Sound: Violin Strings [Violin_Fsharp3_Ga_184Hz]  |  Hold: Pedestal Stand\n" +
                    "Tracking: Desktop  |  Finger: Index  |  Hair Tension: 72%  |  OTA Ready");

                _hudSongText = CreateLabel(panel.transform, "SongLine", uiFont, 15, FontStyle.Bold,
                    new Color(1.0f, 0.86f, 0.35f), new Vector2(16f, -186f), new Vector2(548f, 24f),
                    "Song: Ready (Press R for Red River Valley)");

                // Tuning accuracy bar
                GameObject barBg = CreatePanel(panel.transform, "TuningBarBg",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -222f), new Vector2(548f, 12f),
                    new Color(0.22f, 0.18f, 0.16f, 0.95f));
                CreatePanel(barBg.transform, "CenterTick",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 18f),
                    new Color(0.95f, 0.75f, 0.25f, 0.9f));
                var needleGo = CreatePanel(barBg.transform, "CentsNeedle",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 16f),
                    new Color(0.25f, 0.95f, 0.85f, 1f));
                _centsNeedle = needleGo.GetComponent<Image>();

                // Top-right Learn Mode Coach panel
                GameObject coachPanel = CreatePanel(canvasGo.transform, "LearnCoachPanel",
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(520f, 210f),
                    new Color(0.05f, 0.08f, 0.11f, 0.82f));

                _coachHeaderText = CreateLabel(coachPanel.transform, "CoachHeaderLine", uiFont, 14, FontStyle.Bold,
                    new Color(0.25f, 0.95f, 0.85f), new Vector2(16f, -12f), new Vector2(488f, 22f),
                    "RAVANHATTA LEARN MODE  |  3D BOW-TIP PADS ACTIVE");

                _coachStageText = CreateLabel(coachPanel.transform, "CoachStageLine", uiFont, 17, FontStyle.Bold,
                    Color.white, new Vector2(16f, -38f), new Vector2(488f, 26f),
                    "Stage 1/4: Posture & Bow Stroke");

                _coachSongText = CreateLabel(coachPanel.transform, "CoachSongLine", uiFont, 14, FontStyle.Bold,
                    new Color(1.0f, 0.86f, 0.35f), new Vector2(16f, -68f), new Vector2(496f, 24f),
                    "[1/12] Ode to Joy — Beethoven");

                _coachPromptText = CreateLabel(coachPanel.transform, "CoachPromptLine", uiFont, 15, FontStyle.Normal,
                    new Color(0.92f, 0.95f, 0.98f), new Vector2(16f, -96f), new Vector2(488f, 40f),
                    "Hold level wrist cradle (-18..18 deg)");

                _coachScoreText = CreateLabel(coachPanel.transform, "CoachScoreLine", uiFont, 13, FontStyle.Normal,
                    new Color(0.68f, 0.96f, 0.72f), new Vector2(16f, -140f), new Vector2(488f, 36f),
                    "Step 1/4 | Acc: 100% | Streak: 0\nCoach: Draw Bow across bridge");

                GameObject coachBarBg = CreatePanel(coachPanel.transform, "CoachProgressBarBg",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -184f), new Vector2(488f, 12f),
                    new Color(0.16f, 0.20f, 0.24f, 0.95f));
                GameObject coachBarFillGo = CreatePanel(coachBarBg.transform, "CoachProgressBarFill",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(24f, 12f),
                    new Color(0.25f, 0.95f, 0.72f, 1f));
                _coachProgressBar = coachBarFillGo.GetComponent<Image>();

                // Bottom-left Controls Legend
                GameObject ctrlPanel = CreatePanel(canvasGo.transform, "ControlsPanel",
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 20f), new Vector2(1240f, 68f),
                    new Color(0.08f, 0.05f, 0.04f, 0.72f));
                _hudControlsText = CreateLabel(ctrlPanel.transform, "ControlsText", uiFont, 12, FontStyle.Normal,
                    new Color(0.90f, 0.86f, 0.80f), new Vector2(14f, -10f), new Vector2(1212f, 50f),
                    DefaultControlsLegend);
            }
        }

        private const string DefaultControlsLegend =
            "VR (Bare Hands / Taped): Poke 8 Peghead Pads w/ Bare Index or Bow Tip (Stage/Songs/Mode/Speed/Hold/Calib/Input) | Bare Hands: Left Pinky Pinch=Snap | Right Pinch=Pressure\n" +
            "Desktop: T=Learn On/Off | G=Hands/Ctrl Mode | F1-F4/Z=Stages | N/P=Next/Prev (12 Songs) | M=Wait/Tempo/Demo | S=Speed | C=Calib | R=Play | H=Hold | Drag=Bow | Tab=Snap";

        private void Update()
        {
            RefreshHUDImmediate();
        }

        public void RefreshHUDImmediate()
        {
            if (instrument == null) instrument = FindAnyObjectByType<RavanhattaInstrument>();
            if (bowController == null) bowController = FindAnyObjectByType<GajBowController>();
            if (remoteUpdater == null) remoteUpdater = FindAnyObjectByType<RavanhattaRemoteUpdater>();
            if (learnController == null) learnController = FindAnyObjectByType<RavanhattaLearnController>();
            if (instrument == null) return;
            if (_hudSwaraText == null)
            {
                GameObject canvasGo = GameObject.Find("RavanhattaHUD");
                if (canvasGo != null)
                {
                    _hudSwaraText = FindHudText(canvasGo.transform, "SwaraLine");
                    _hudDetailText = FindHudText(canvasGo.transform, "DetailLine");
                    _hudBowText = FindHudText(canvasGo.transform, "BowLine");
                    _hudSoundText = FindHudText(canvasGo.transform, "SoundLine");
                    _hudSongText = FindHudText(canvasGo.transform, "SongLine");
                    _hudControlsText = FindHudText(canvasGo.transform, "ControlsText");
                    if (_hudControlsText != null) _hudControlsText.text = DefaultControlsLegend;
                    Transform needleTr = canvasGo.transform.Find("TelemetryPanel/TuningBarBg/CentsNeedle");
                    if (needleTr != null) _centsNeedle = needleTr.GetComponent<Image>();

                    _coachHeaderText = FindHudText(canvasGo.transform, "CoachHeaderLine");
                    _coachStageText = FindHudText(canvasGo.transform, "CoachStageLine");
                    _coachSongText = FindHudText(canvasGo.transform, "CoachSongLine");
                    _coachPromptText = FindHudText(canvasGo.transform, "CoachPromptLine");
                    _coachScoreText = FindHudText(canvasGo.transform, "CoachScoreLine");
                    Transform coachBarTr = canvasGo.transform.Find("LearnCoachPanel/CoachProgressBarBg/CoachProgressBarFill");
                    if (coachBarTr != null) _coachProgressBar = coachBarTr.GetComponent<Image>();
                }
            }
            if (Application.platform == RuntimePlatform.Android || UnityEngine.XR.XRSettings.isDeviceActive)
            {
                UpdateWorldSpaceHudPose(false);
            }
            if (_hudSwaraText == null) return;

            string modeStr = instrument.quantizeToSwara ? "Swara Snap" : "Free Meend";
            _hudSwaraText.text = $"{instrument.CurrentSwaraName}  ({instrument.CurrentShrutiName})";
            _hudDetailText.text = $"{instrument.CurrentFrequencyHz:F2} Hz  |  {instrument.CurrentCentsDeviation:+0.0;-0.0;0.0}c  |  {instrument.CurrentNavarasa}";

            string ghungrooTag = (bowController != null && bowController.IsGhungrooRinging) ? "  |  GHUNGROO!" : "";
            _hudBowText.text = $"Mode: {modeStr}  |  Bow: {instrument.CurrentBowSpeed:F2} m/s  |  Tarab: {instrument.SympatheticResonance * 100f:F0}%{ghungrooTag}";

            if (_hudSoundText != null)
            {
                string trackStr = bowController != null ? bowController.TrackingModeLabel : "Desktop";
                string inputTag = bowController != null ? bowController.InputModeShortLabel : "AUTO";
                float pinchPct = bowController != null ? bowController.RightPinchStrength01 * 100f : 72f;
                string calibStr = bowController != null ? bowController.CalibrationStatusLabel : "Hold 2s/Pad";
                bool isVR = Application.platform == RuntimePlatform.Android || UnityEngine.XR.XRSettings.isDeviceActive;
                if (isVR)
                {
                    string ovrDiag = bowController != null ? bowController.HandTrackingDiagnostic : "";
                    string bowHoldTag = (bowController != null && bowController.IsBareHandsActive)
                        ? (bowController.IsBareBowGrabbed ? "Bow: HELD" : "Bow: OPEN (Pinch/Close)")
                        : instrument.HoldModeLabel;
                    _hudSoundText.text = $"{instrument.SoundBankModeLabel} | {bowHoldTag} | {inputTag}\n" +
                                         $"Finger: {instrument.ActiveLeftFingerName} ({pinchPct:F0}%) | {ovrDiag}";
                }
                else
                {
                    string otaStr = remoteUpdater != null ? remoteUpdater.OtaStatusLabel : "OTA Ready (Port 8090)";
                    _hudSoundText.text = $"Sound: {instrument.SoundBankModeLabel} [{instrument.ActiveSampleClipName}]  |  Hold: {instrument.HoldModeLabel}  |  Input: {inputTag}\n" +
                                         $"Track: {trackStr} | {calibStr} | Finger: {instrument.ActiveLeftFingerName} | Tension: {pinchPct:F0}% | {otaStr}";
                }
            }

            bool vrHudActive = _hudCanvas != null && _hudCanvas.renderMode == RenderMode.WorldSpace;
            if (_hudSongText != null)
            {
                if (instrument.IsBeingMoved)
                {
                    _hudSongText.text = "MOVING RAVANHATTA — Drag to comfy spot & open hand to lock!";
                }
                else if (bowController != null && bowController.IsPlayingSong)
                {
                    _hudSongText.text = $"Performing: {TruncateText(bowController.CurrentSongTitle, 26)}  —  \"{bowController.CurrentSongLyric}\"";
                }
                else
                {
                    string selectedTitle = (bowController != null && bowController.CurrentMelody != null)
                        ? bowController.CurrentMelody.title
                        : "Ode to Joy";
                    string moveSuffix = instrument.FreeMoveModeUnlocked ? " | FREE MOVE ON" : "";
                    _hudSongText.text = vrHudActive
                        ? $"Song: {TruncateText(selectedTitle, 24)}{moveSuffix}  |  Use Right Console"
                        : $"Song Ready: {selectedTitle}{moveSuffix} (R=Play, N/P=Switch 12 Songs)";
                }
            }

            if (learnController != null && _coachStageText != null)
            {
                bool handsOnly = bowController != null && bowController.vrInputMode == VRInputMode.BareHandsOnly;
                _coachHeaderText.text = learnController.LearnModeEnabled
                    ? (vrHudActive
                        ? (handsOnly ? "LEARN MODE  |  BARE HANDS ONLY" : "LEARN MODE  |  POKE RIGHT CONSOLE")
                        : (handsOnly
                            ? "RAVANHATTA LEARN MODE  |  BARE HANDS ONLY (POKE 8 PADS)"
                            : "RAVANHATTA LEARN MODE  |  8 BARE-HAND / BOW PADS ACTIVE"))
                    : (vrHudActive ? "FREE PLAY  |  USE CONSOLE" : "RAVANHATTA FREE PLAY  |  PRESS T OR PAD TO RESUME COACH");
                _coachStageText.text = vrHudActive ? TruncateText(learnController.StageTitleLabel, 38) : learnController.StageTitleLabel;
                if (bowController != null && bowController.CurrentMelody != null)
                {
                    var mel = bowController.CurrentMelody;
                    string songStr = $"[{bowController.CurrentMelodyIndex + 1}/{RavanhattaSongLibrary.Count}] {mel.title} — {mel.composerOrOrigin}";
                    _coachSongText.text = vrHudActive ? TruncateText(songStr, 38) : songStr;
                }
                _coachPromptText.text = learnController.PromptHeadline;
                _coachScoreText.text = $"Step {learnController.CurrentStepIndex + 1}/{Mathf.Max(1, learnController.TotalStepsInStage)}  |  Acc: {learnController.SessionAccuracyPercent:F0}%  |  Streak: {learnController.CurrentStreak}\nCoach: {learnController.CoachFeedbackLabel}";

                if (_coachProgressBar != null)
                {
                    float maxW = vrHudActive ? 484f : 488f;
                    float barH = vrHudActive ? 14f : 12f;
                    float w = Mathf.Lerp(6f, maxW, Mathf.Clamp01(learnController.CurrentStepHold01));
                    _coachProgressBar.rectTransform.sizeDelta = new Vector2(w, barH);
                }
            }

            if (_centsNeedle != null)
            {
                float halfW = vrHudActive ? 222f : 262f;
                float x = Mathf.Clamp(instrument.CurrentCentsDeviation / 50f, -1f, 1f) * halfW;
                _centsNeedle.rectTransform.anchoredPosition = new Vector2(x, 0f);
                _centsNeedle.color = Mathf.Abs(instrument.CurrentCentsDeviation) <= 8f
                    ? new Color(0.25f, 0.95f, 0.72f)
                    : new Color(0.98f, 0.58f, 0.24f);
            }
        }

        private static string TruncateText(string s, int maxLen)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= maxLen) return s ?? "";
            return s.Substring(0, Mathf.Max(1, maxLen - 1)) + "…";
        }

        private void UpdateWorldSpaceHudPose(bool force)
        {
            if (_hudCanvas == null || _hudCanvas.renderMode != RenderMode.WorldSpace) return;
            Vector3 anchorEye = instrument != null
                ? instrument.SeatedAnchorEye
                : (Camera.main != null ? Camera.main.transform.position : new Vector3(0f, 1.32f, 0f));
            Quaternion anchorYaw = instrument != null
                ? instrument.SeatedAnchorYaw
                : Quaternion.identity;

            bool anchorChanged = !_hasHudAnchor
                || (anchorEye - _lastHudAnchorEye).sqrMagnitude > 0.0004f
                || Quaternion.Angle(anchorYaw, _lastHudAnchorYaw) > 1.5f;

            if (force || anchorChanged)
            {
                _hudYawForward = (anchorYaw * Vector3.forward).normalized;
                _lastHudAnchorEye = anchorEye;
                _lastHudAnchorYaw = anchorYaw;
                _hasHudAnchor = true;
            }

            Quaternion displayYaw = _hudYawForward.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(_hudYawForward, Vector3.up)
                : Quaternion.identity;
            Vector3 hudPos = anchorEye + displayYaw * new Vector3(-0.04f, 0.35f, 1.08f);
            _hudCanvas.transform.position = hudPos;
            Vector3 toHud = hudPos - anchorEye;
            if (toHud.sqrMagnitude > 0.001f)
            {
                _hudCanvas.transform.rotation = Quaternion.LookRotation(toHud.normalized, Vector3.up);
            }
        }

        private static Text FindHudText(Transform root, string childName)
        {
            foreach (Text t in root.GetComponentsInChildren<Text>(true))
            {
                if (t.name == childName) return t;
            }
            return null;
        }

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color bg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = bg;
            return go;
        }

        private static Text CreateLabel(Transform parent, string name, Font font, int size, FontStyle style, Color color, Vector2 pos, Vector2 boxSize, string text)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = boxSize;
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.text = text;
            t.alignment = TextAnchor.UpperLeft;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.88f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            return t;
        }
    }

    /// <summary>
    /// Reads live XR HMD CenterEye/Head pose directly onto Camera.main and keeps XROriginRig aligned
    /// cleanly with floor tracking origin (or seated 1.32m fallback) without TrackedPoseDriver drift.
    /// </summary>
    public class QuestXRHeadSync : MonoBehaviour
    {
        private bool _floorRequested;
        private readonly List<XRInputSubsystem> _inputSubsystems = new List<XRInputSubsystem>(4);

        private void OnEnable()
        {
            Application.onBeforeRender += SyncHeadPose;
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= SyncHeadPose;
        }

        private void Update()
        {
            SyncHeadPose();
        }

        private void SyncHeadPose()
        {
            if (Application.platform != RuntimePlatform.Android && !UnityEngine.XR.XRSettings.isDeviceActive)
            {
                return;
            }

            if (!_floorRequested)
            {
                _floorRequested = true;
                _inputSubsystems.Clear();
                SubsystemManager.GetSubsystems(_inputSubsystems);
                for (int i = 0; i < _inputSubsystems.Count; i++)
                {
                    if (_inputSubsystems[i] != null && _inputSubsystems[i].running)
                    {
                        _inputSubsystems[i].TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                    }
                }
            }

            InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (!device.isValid) device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!device.isValid) return;

            bool hasPos = device.TryGetFeatureValue(CommonUsages.centerEyePosition, out Vector3 hmdPos)
                       || device.TryGetFeatureValue(CommonUsages.devicePosition, out hmdPos);
            bool hasRot = device.TryGetFeatureValue(CommonUsages.centerEyeRotation, out Quaternion hmdRot)
                       || device.TryGetFeatureValue(CommonUsages.deviceRotation, out hmdRot);

            if (hasPos)
            {
                transform.localPosition = hmdPos;
                if (transform.parent != null)
                {
                    transform.parent.position = hmdPos.y >= 0.45f ? Vector3.zero : new Vector3(0f, 1.32f, 0f);
                }
            }
            if (hasRot)
            {
                transform.localRotation = hmdRot;
            }
        }
    }
}
