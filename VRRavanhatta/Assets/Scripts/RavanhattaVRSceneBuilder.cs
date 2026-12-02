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
        private Light _mainKeyLight;
        private Light _stageSpotlight;
        private Light _warmRimLight;
        private Light _haveliBackGlow;
        private Light _coolFillLight;
        private Material _diyaLanternMat;
        private GameObject _spotlightBeamGo;
        private RajasthaniAvatarController _playerAvatar;
        private RajasthaniAvatarController _bhopaGuruAvatar;
        public AvatarCameraRecorder cameraRecorder;
        public RavanhattaPhysicsSolver physicsSolver;

        public const float StageFloorY = 0.21f;
        public static readonly Vector3 DefaultStageSeatedEye = new Vector3(0f, 1.32f, -0.02f);
        public static readonly Quaternion DefaultStageYaw = Quaternion.identity;

        public bool IsKeyLightOn => _mainKeyLight != null && _mainKeyLight.enabled;
        public bool IsSpotlightOn => _stageSpotlight != null && _stageSpotlight.enabled;
        public bool IsWarmRimOn => _warmRimLight != null && _warmRimLight.enabled;
        public bool IsDiyaGlowOn => _haveliBackGlow != null && _haveliBackGlow.enabled;
        public bool IsCoolFillOn => _coolFillLight != null && _coolFillLight.enabled;
        public Canvas HudCanvas => _hudCanvas;
        public RajasthaniAvatarController PlayerAvatar => _playerAvatar;
        public RajasthaniAvatarController BhopaGuruAvatar => _bhopaGuruAvatar;

        public void ToggleKeyLight()
        {
            if (_mainKeyLight == null)
            {
                foreach (Light l in FindObjectsByType<Light>())
                {
                    if (l != null && l.type == LightType.Directional) { _mainKeyLight = l; break; }
                }
            }
            if (_mainKeyLight != null)
            {
                _mainKeyLight.enabled = !_mainKeyLight.enabled;
                RefreshAmbientFromLights();
            }
        }

        public void ToggleStageSpotlight()
        {
            if (_stageSpotlight == null)
            {
                GameObject go = GameObject.Find("StageSpotlight");
                if (go != null) _stageSpotlight = go.GetComponent<Light>();
            }
            if (_stageSpotlight != null)
            {
                _stageSpotlight.enabled = !_stageSpotlight.enabled;
                if (_spotlightBeamGo != null) _spotlightBeamGo.SetActive(_stageSpotlight.enabled);
                RefreshAmbientFromLights();
            }
        }

        public void ToggleWarmRimLight()
        {
            if (_warmRimLight == null)
            {
                GameObject go = GameObject.Find("WarmRimLight");
                if (go != null) _warmRimLight = go.GetComponent<Light>();
            }
            if (_warmRimLight != null)
            {
                _warmRimLight.enabled = !_warmRimLight.enabled;
                RefreshAmbientFromLights();
            }
        }

        public void ToggleDiyaGlow()
        {
            if (_haveliBackGlow == null)
            {
                GameObject go = GameObject.Find("HaveliBackGlow");
                if (go != null) _haveliBackGlow = go.GetComponent<Light>();
            }
            if (_haveliBackGlow != null)
            {
                _haveliBackGlow.enabled = !_haveliBackGlow.enabled;
                UpdateDiyaLampFlicker(Time.time);
                RefreshAmbientFromLights();
            }
        }

        public void ToggleCoolFillLight()
        {
            if (_coolFillLight == null)
            {
                GameObject go = GameObject.Find("CoolFillLight");
                if (go != null) _coolFillLight = go.GetComponent<Light>();
            }
            if (_coolFillLight != null)
            {
                _coolFillLight.enabled = !_coolFillLight.enabled;
                RefreshAmbientFromLights();
            }
        }

        private void RefreshAmbientFromLights()
        {
            int activeCount = (IsKeyLightOn ? 1 : 0) + (IsSpotlightOn ? 1 : 0)
                + (IsWarmRimOn ? 1 : 0) + (IsDiyaGlowOn ? 1 : 0) + (IsCoolFillOn ? 1 : 0);
            float t = activeCount / 5f;
            RenderSettings.ambientLight = Color.Lerp(new Color(0.06f, 0.045f, 0.04f), new Color(0.22f, 0.16f, 0.13f), t);
        }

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
            if (instrument != null)
            {
                instrument.RecenterSeatedAnchor(DefaultStageSeatedEye, DefaultStageYaw);
                if (instrument.shoulderRestMode)
                {
                    instrument.ApplyPoseForHoldMode(true, DefaultStageSeatedEye, DefaultStageYaw, 0f);
                }
                if (bowController != null) bowController.SyncBowBaseToInstrument();
            }
            EnsureRemoteUpdater();
            EnsurePhysicsSolver();
            EnsureRajasthaniAvatars();
            EnsureAvatarCameraRecorder();
            EnsureLearnController();
            EnsureHUD();
        }

        private void EnsurePhysicsSolver()
        {
            physicsSolver = GetComponent<RavanhattaPhysicsSolver>();
            if (physicsSolver == null) physicsSolver = gameObject.AddComponent<RavanhattaPhysicsSolver>();
            physicsSolver.ConfigureStageAndInstrumentPhysics(instrument, bowController);
        }

        private void EnsureAvatarCameraRecorder()
        {
            cameraRecorder = GetComponent<AvatarCameraRecorder>();
            if (cameraRecorder == null) cameraRecorder = gameObject.AddComponent<AvatarCameraRecorder>();
            cameraRecorder.instrument = instrument;
            cameraRecorder.bowController = bowController;
            cameraRecorder.playerAvatar = _playerAvatar;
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
                if (existing.transform.Find("HaveliCourtyardEnclosure") != null
                    && existing.transform.Find("ElevatedTakhtStage") != null
                    && existing.transform.Find("HaveliCourtyardEnclosure/WallArtFrame_0") != null)
                {
                    foreach (Renderer r in existing.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.name == "CourtyardFloor") r.sharedMaterial = _matFloor;
                        else if (r.name == "SandstoneStand" || r.name == "ElevatedTakhtStage" || r.name.StartsWith("HaveliPillar") || r.name.StartsWith("HaveliArchLintel"))
                            r.sharedMaterial = _matSandstone;
                        else if (r.name == "VelvetCushion" || r.name == "VelvetSeatPad" || r.name.StartsWith("TakhtBolster"))
                            r.sharedMaterial = _matCloth;
                        else if (r.name == "RajasthaniRug") r.sharedMaterial = _matRug;
                        else if (r.name.StartsWith("RugTrim") || r.name.StartsWith("TakhtTrim") || r.name.StartsWith("WallArtFrame"))
                            r.sharedMaterial = _matBrass;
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

            // Elevated Rajasthani Takht / Chabutra stage platform to sit on
            var takht = CreateStagePrimitive(PrimitiveType.Cube, "ElevatedTakhtStage", stageRoot.transform,
                new Vector3(0f, 0.09f, 0.20f), new Vector3(2.65f, 0.18f, 2.35f), _matSandstone, true);
            SafeDestroy(takht.GetComponent<Collider>());
            SafeDestroy(CreateStagePrimitive(PrimitiveType.Cube, "TakhtTrimRim", stageRoot.transform,
                new Vector3(0f, 0.185f, 0.20f), new Vector3(2.70f, 0.024f, 2.40f), _matBrass, true).GetComponent<Collider>());

            var rug = CreateStagePrimitive(PrimitiveType.Cube, "RajasthaniRug", stageRoot.transform,
                new Vector3(0f, 0.203f, 0.20f), new Vector3(2.42f, 0.008f, 2.12f), _matRug, true);
            SafeDestroy(rug.GetComponent<Collider>());
            SafeDestroy(CreateStagePrimitive(PrimitiveType.Cube, "RugTrimFront", stageRoot.transform,
                new Vector3(0f, 0.204f, 1.27f), new Vector3(2.48f, 0.010f, 0.04f), _matBrass, true).GetComponent<Collider>());
            SafeDestroy(CreateStagePrimitive(PrimitiveType.Cube, "RugTrimBack", stageRoot.transform,
                new Vector3(0f, 0.204f, -0.87f), new Vector3(2.48f, 0.010f, 0.04f), _matBrass, true).GetComponent<Collider>());

            // Seated velvet gaddi pad & bolster cushions on the elevated Takht
            var seatPad = CreateStagePrimitive(PrimitiveType.Cylinder, "VelvetSeatPad", stageRoot.transform,
                new Vector3(0f, 0.222f, -0.02f), new Vector3(0.86f, 0.028f, 0.86f), _matCloth, true);
            SafeDestroy(seatPad.GetComponent<Collider>());
            var backBolster = CreateStagePrimitive(PrimitiveType.Cylinder, "TakhtBolsterBack", stageRoot.transform,
                new Vector3(0f, 0.30f, -0.44f), new Vector3(0.16f, 0.36f, 0.16f), _matCloth, true);
            backBolster.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            SafeDestroy(backBolster.GetComponent<Collider>());

            var pedestal = CreateStagePrimitive(PrimitiveType.Cylinder, "SandstoneStand", stageRoot.transform,
                new Vector3(0f, 0.56f, 0.43f), new Vector3(0.24f, 0.36f, 0.24f), _matSandstone, false);
            SafeDestroy(pedestal.GetComponent<Collider>());

            var cushion = CreateStagePrimitive(PrimitiveType.Cylinder, "VelvetCushion", stageRoot.transform,
                new Vector3(0f, 0.93f, 0.43f), new Vector3(0.28f, 0.025f, 0.28f), _matCloth, false);
            SafeDestroy(cushion.GetComponent<Collider>());

            // 360-degree lightweight Rajasthani Haveli courtyard with framed heritage artworks on all walls
            var enclosure = new GameObject("HaveliCourtyardEnclosure");
            enclosure.transform.SetParent(stageRoot.transform, false);

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");
            Material lanternMat = null;
            if (litShader != null)
            {
                lanternMat = new Material(litShader);
                lanternMat.color = new Color(1.0f, 0.78f, 0.36f);
                if (lanternMat.HasProperty("_EmissionColor"))
                {
                    lanternMat.EnableKeyword("_EMISSION");
                    lanternMat.SetColor("_EmissionColor", new Color(1.0f, 0.64f, 0.20f) * 2.2f);
                }
                _diyaLanternMat = lanternMat;
            }

            Texture2D[] wallTextures = new Texture2D[8];
            for (int a = 0; a < 7; a++)
            {
                wallTextures[a] = Resources.Load<Texture2D>($"StageArt/art_{a + 1}");
            }
            wallTextures[7] = Resources.Load<Texture2D>("StageArt/art_8_anatomy");

            Material[] artMaterials = new Material[8];
            for (int a = 0; a < 8; a++)
            {
                Texture2D tex = wallTextures[a] != null ? wallTextures[a] : wallTextures[a % 3];
                if (tex != null && litShader != null)
                {
                    var artMat = new Material(litShader);
                    artMat.mainTexture = tex;
                    if (artMat.HasProperty("_BaseMap")) artMat.SetTexture("_BaseMap", tex);
                    if (artMat.HasProperty("_Smoothness")) artMat.SetFloat("_Smoothness", 0.15f);
                    if (artMat.HasProperty("_EmissionColor"))
                    {
                        artMat.EnableKeyword("_EMISSION");
                        artMat.SetTexture("_EmissionMap", tex);
                        artMat.SetColor("_EmissionColor", Color.white * 0.28f);
                    }
                    artMaterials[a] = artMat;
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

                var artFrame = CreateStagePrimitive(PrimitiveType.Cube, $"WallArtFrame_{i}", enclosure.transform,
                    fwd * (radius - 0.11f) + new Vector3(0f, 1.48f, 0f), new Vector3(1.18f, 1.52f, 0.04f), _matBrass, true);
                artFrame.transform.rotation = rot;
                SafeDestroy(artFrame.GetComponent<Collider>());

                Material artMat = artMaterials[i] != null ? artMaterials[i] : _matSandstone;
                var artCanvas = CreateStagePrimitive(PrimitiveType.Quad, $"WallArtCanvas_{i}", enclosure.transform,
                    fwd * (radius - 0.145f) + new Vector3(0f, 1.48f, 0f), new Vector3(1.04f, 1.38f, 1f), artMat, true);
                artCanvas.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                SafeDestroy(artCanvas.GetComponent<Collider>());

                if (i == 7 && wallTextures[7] == null)
                {
                    BuildAnatomyWallPlaque(enclosure.transform, fwd * (radius - 0.155f) + new Vector3(0f, 1.48f, 0f), Quaternion.LookRotation(fwd, Vector3.up));
                }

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

        private static void BuildAnatomyWallPlaque(Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("AnatomyOfRavanhattaPlaque");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = Vector3.one * 0.0022f;
            var cv = go.AddComponent<Canvas>();
            cv.renderMode = RenderMode.WorldSpace;
            cv.worldCamera = Camera.main;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 4f;
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(460f, 610f);
            go.AddComponent<Image>().color = new Color(0.05f, 0.04f, 0.05f, 0.96f);

            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null) f = Font.CreateDynamicFontFromOSFont("Helvetica", 20);
            CreateLabel(go.transform, "AnatomyTitle", f, 26, FontStyle.Bold,
                new Color(1.0f, 0.84f, 0.32f), new Vector2(24f, -24f), new Vector2(412f, 44f),
                "ANATOMY OF THE RAVANHATTA");
            CreateLabel(go.transform, "AnatomyBody", f, 18, FontStyle.Normal,
                new Color(0.95f, 0.94f, 0.90f), new Vector2(24f, -84f), new Vector2(412f, 500f),
                "1. DANDI (Neck)\n    Seasoned bamboo shaft\n\n" +
                "2. KATORI & TABLA (Resonator)\n    Coconut shell + goat-skin drumhead\n\n" +
                "3. KHUNTI (Tuning Pegs)\n    2 main pegs + 9-13 Tarab pegs\n\n" +
                "4. BAAJ & JODA STRINGS\n    Melody steel wire + twisted drone\n\n" +
                "5. TARAB (Sympathetic Strings)\n    Resonate freely with each Swara\n\n" +
                "6. GHUDACH (Bridge) & MERU (Nut)\n\n" +
                "7. GAJ (Bow) & GHUNGROO\n    Curved bamboo, horsehair & brass bells");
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
            RenderSettings.ambientLight = new Color(0.22f, 0.16f, 0.13f);

            _mainKeyLight = null;
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l != null && l.type == LightType.Directional)
                {
                    _mainKeyLight = l;
                    break;
                }
            }
            if (_mainKeyLight != null)
            {
                _mainKeyLight.color = new Color(0.95f, 0.78f, 0.58f);
                _mainKeyLight.intensity = 0.42f;
                _mainKeyLight.shadows = isVR ? LightShadows.None : LightShadows.Soft;
                _mainKeyLight.shadowStrength = 0.72f;
                _mainKeyLight.transform.rotation = Quaternion.Euler(36f, -26f, 0f);
            }

            _warmRimLight = EnsurePointLight("WarmRimLight", new Vector3(-0.72f, 2.15f, 0.05f), new Color(1.0f, 0.68f, 0.34f), 1.35f, 9.0f);
            _haveliBackGlow = EnsurePointLight("HaveliBackGlow", new Vector3(0f, 2.10f, 1.85f), new Color(1.0f, 0.62f, 0.26f), 1.25f, 9.0f);
            EnsureStageSpotlight();
            _coolFillLight = EnsurePointLight("CoolFillLight", new Vector3(0.85f, 1.55f, -0.25f), new Color(0.70f, 0.82f, 1.0f), 0.55f, 7.5f);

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
                cam.backgroundColor = new Color(0.10f, 0.06f, 0.05f);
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

        private void EnsureStageSpotlight()
        {
            GameObject go = GameObject.Find("StageSpotlight");
            if (go == null)
            {
                go = new GameObject("StageSpotlight");
                go.AddComponent<Light>();
            }
            var l = go.GetComponent<Light>();
            if (l != null)
            {
                l.type = LightType.Spot;
                l.color = new Color(1.0f, 0.86f, 0.62f);
                l.intensity = 9.5f;
                l.range = 7.5f;
                l.spotAngle = 48f;
                l.innerSpotAngle = 24f;
                _stageSpotlight = l;
            }
            go.transform.position = new Vector3(0.15f, 2.55f, 0.15f);
            go.transform.LookAt(new Vector3(0f, 0.95f, 0.35f));

            Transform existingBeam = go.transform.Find("StageSpotlightBeam");
            if (existingBeam == null)
            {
                _spotlightBeamGo = BuildVolumetricSpotBeam(go.transform);
            }
            else
            {
                _spotlightBeamGo = existingBeam.gameObject;
            }
            if (_spotlightBeamGo != null && _stageSpotlight != null)
            {
                _spotlightBeamGo.SetActive(_stageSpotlight.enabled);
            }
        }

        private static GameObject BuildVolumetricSpotBeam(Transform spotParent)
        {
            var beamGo = new GameObject("StageSpotlightBeam");
            beamGo.transform.SetParent(spotParent, false);
            var mf = beamGo.AddComponent<MeshFilter>();
            var mr = beamGo.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            const int sides = 24;
            const float len = 2.05f;
            const float rTop = 0.055f;
            const float rBot = 0.78f;
            var verts = new Vector3[(sides + 1) * 2];
            var cols = new Color[verts.Length];
            var tris = new int[sides * 6];
            for (int i = 0; i <= sides; i++)
            {
                float a = (2f * Mathf.PI * i) / sides;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i] = new Vector3(c * rTop, s * rTop, 0.06f);
                cols[i] = new Color(1.0f, 0.86f, 0.56f, 0.065f);
                verts[sides + 1 + i] = new Vector3(c * rBot, s * rBot, len);
                cols[sides + 1 + i] = new Color(1.0f, 0.80f, 0.45f, 0.0f);
            }
            for (int i = 0; i < sides; i++)
            {
                int a0 = i;
                int a1 = i + 1;
                int b0 = sides + 1 + i;
                int b1 = sides + 1 + i + 1;
                int idx = i * 6;
                tris[idx] = a0; tris[idx + 1] = b0; tris[idx + 2] = a1;
                tris[idx + 3] = a1; tris[idx + 4] = b0; tris[idx + 5] = b1;
            }
            var mesh = new Mesh { name = "SpotBeamConeMesh" };
            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mf.sharedMesh = mesh;

            Shader beamShader = Shader.Find("Sprites/Default");
            if (beamShader == null) beamShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (beamShader != null)
            {
                var mat = new Material(beamShader);
                mat.color = new Color(1.0f, 0.86f, 0.58f, 0.045f);
                mr.sharedMaterial = mat;
            }
            return beamGo;
        }

        private static Light EnsurePointLight(string name, Vector3 pos, Color color, float intensity, float range)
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
            return l;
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

                rig.transform.position = DefaultStageSeatedEye;
                rig.transform.rotation = DefaultStageYaw;
                cam.transform.localPosition = Vector3.zero;
                cam.transform.localRotation = Quaternion.identity;

                QuestXRHeadSync sync = cam.GetComponent<QuestXRHeadSync>();
                if (sync == null) sync = cam.gameObject.AddComponent<QuestXRHeadSync>();
                sync.instrument = instrument;
                sync.bowController = bowController;
                sync.RequestAutoCenterOnStage();
            }
            else
            {
                rig.transform.position = DefaultStageSeatedEye;
                rig.transform.rotation = DefaultStageYaw;
                cam.transform.localPosition = Vector3.zero;
                cam.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
                cam.fieldOfView = 62f;

                Type tpdType = Type.GetType("UnityEngine.InputSystem.XR.TrackedPoseDriver, Unity.InputSystem");
                if (tpdType != null && cam.GetComponent(tpdType) == null)
                {
                    cam.gameObject.AddComponent(tpdType);
                }

                if (cam.GetComponent<DesktopCameraLook>() == null)
                {
                    cam.gameObject.AddComponent<DesktopCameraLook>();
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
                    "[1/2] Happy Birthday — Traditional");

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
                    "Song: Ready (Press R for Happy Birthday)");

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
                    "[1/2] Happy Birthday — Traditional");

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
            "VR (Bare Hands / Taped): Poke Console Pads (Quit Learn / Cam / Rec / 5 Light Switches / Stage / Songs / Joysticks) | Bare Hands: Left Pinky=Snap | Right Pinch=Pressure\n" +
            "Desktop: T=Learn On/Off | G=Hands/Ctrl Mode | F1-F4/Z=Stages | N/P=Next/Prev (2 Songs) | M=Wait/Tempo/Demo | S=Speed | C=Calib | R=Play | H=Hold | Drag=Bow | Tab=Snap";

        private void EnsureRajasthaniAvatars()
        {
            // Remove any extra NPC companion or seat pad from the stage
            GameObject existingGuru = GameObject.Find("BhopaGuruAvatar");
            if (existingGuru != null) SafeDestroy(existingGuru);
            GameObject existingGuruPad = GameObject.Find("BhopaGuruSeatPad");
            if (existingGuruPad != null) SafeDestroy(existingGuruPad);
            _bhopaGuruAvatar = null;

            GameObject avatarPrefab = Resources.Load<GameObject>("Models/RajasthaniAvatar");
            if (avatarPrefab == null)
            {
                Debug.LogWarning("RajasthaniAvatar.fbx not found in Resources/Models/RajasthaniAvatar");
                return;
            }

            if (_playerAvatar == null)
            {
                GameObject existingPlayer = GameObject.Find("PlayerRajasthaniAvatar");
                if (existingPlayer != null) SafeDestroy(existingPlayer);
                GameObject playerGo = Instantiate(avatarPrefab);
                playerGo.name = "PlayerRajasthaniAvatar";
                _playerAvatar = playerGo.AddComponent<RajasthaniAvatarController>();
                _playerAvatar.instrument = instrument;
                _playerAvatar.bowController = bowController;
                _playerAvatar.ConfigureFirstPerson(true);
            }
            else
            {
                _playerAvatar.instrument = instrument;
                _playerAvatar.bowController = bowController;
                _playerAvatar.ConfigureFirstPerson(true);
            }
        }

        private void Update()
        {
            EvaluateAtmosphereAtTime(Time.time);
        }

        public void EvaluateAtmosphereAtTime(float simTimeSec)
        {
            UpdateDiyaLampFlicker(simTimeSec);
            RefreshHUDImmediate();
        }

        private void UpdateDiyaLampFlicker(float simTimeSec)
        {
            float t = simTimeSec;
            float n1 = Mathf.PerlinNoise(t * 2.8f, 0.37f);
            float n2 = Mathf.PerlinNoise(t * 3.4f, 4.19f);
            if (_warmRimLight != null && _warmRimLight.enabled)
            {
                _warmRimLight.intensity = Mathf.Lerp(1.22f, 1.52f, n1);
            }
            if (_haveliBackGlow != null && _haveliBackGlow.enabled)
            {
                _haveliBackGlow.intensity = Mathf.Lerp(1.10f, 1.38f, n2);
            }
            if (_diyaLanternMat != null && _diyaLanternMat.HasProperty("_EmissionColor"))
            {
                if (IsDiyaGlowOn)
                {
                    _diyaLanternMat.SetColor("_EmissionColor", new Color(1.0f, 0.64f, 0.20f) * Mathf.Lerp(1.85f, 2.45f, 0.5f * (n1 + n2)));
                }
                else
                {
                    _diyaLanternMat.SetColor("_EmissionColor", Color.black);
                }
            }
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
                        : "Happy Birthday";
                    string moveSuffix = instrument.FreeMoveModeUnlocked ? " | FREE MOVE ON" : "";
                    _hudSongText.text = vrHudActive
                        ? $"Song: {TruncateText(selectedTitle, 24)}{moveSuffix}  |  Use Right Console"
                        : $"Song Ready: {selectedTitle}{moveSuffix} (R=Play, N/P=Switch 2 Songs)";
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

    public class DesktopCameraLook : MonoBehaviour
    {
        private float _yaw;
        private float _pitch = 10f;
        private bool _init;

        private void Update()
        {
            if (Application.platform == RuntimePlatform.Android || UnityEngine.XR.XRSettings.isDeviceActive) return;
            if (!_init)
            {
                Vector3 e = transform.localEulerAngles;
                _yaw = e.y;
                _pitch = e.x > 180f ? e.x - 360f : e.x;
                _init = true;
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 d = mouse.delta.ReadValue();
                _yaw += d.x * 0.22f;
                _pitch = Mathf.Clamp(_pitch - d.y * 0.22f, -65f, 75f);
            }

            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.isPressed) _yaw -= 75f * Time.deltaTime;
                if (kb.rightArrowKey.isPressed) _yaw += 75f * Time.deltaTime;
                if (kb.qKey.isPressed || kb.cKey.wasPressedThisFrame) { _yaw = 0f; _pitch = 10f; }
            }

            transform.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }
    }

    /// <summary>
    /// Auto-centers the XR player onto the Rajasthani Takht stage seat on launch, Guardian recenter,
    /// focus regain, or if the player drifts off-stage, while preserving 1:1 6DoF head & hand tracking.
    /// </summary>
    public class QuestXRHeadSync : MonoBehaviour
    {
        public RavanhattaInstrument instrument;
        public GajBowController bowController;

        private bool _floorRequested;
        private bool _hasCenteredOnce;
        private bool _centeredWithFloorHeight;
        private bool _pendingRecenter = true;
        private int _trackedFramesSinceStart;
        private float _offStageTimer;
        private Vector3 _lastRawHmdPos;
        private Quaternion _lastRawHmdRot = Quaternion.identity;
        private bool _hasRawHmdPose;
        private Vector3 _rigPosOffset = RavanhattaVRSceneBuilder.DefaultStageSeatedEye;
        private Quaternion _rigYawOffset = RavanhattaVRSceneBuilder.DefaultStageYaw;
        private readonly List<XRInputSubsystem> _inputSubsystems = new List<XRInputSubsystem>(4);
        private readonly List<XRInputSubsystem> _subscribedSubsystems = new List<XRInputSubsystem>(4);

        private void OnEnable()
        {
            Application.onBeforeRender += SyncHeadPose;
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= SyncHeadPose;
            for (int i = 0; i < _subscribedSubsystems.Count; i++)
            {
                if (_subscribedSubsystems[i] != null)
                {
                    _subscribedSubsystems[i].trackingOriginUpdated -= OnTrackingOriginUpdated;
                }
            }
            _subscribedSubsystems.Clear();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                RequestAutoCenterOnStage();
            }
        }

        private void OnTrackingOriginUpdated(XRInputSubsystem subsystem)
        {
            RequestAutoCenterOnStage();
        }

        public void RequestAutoCenterOnStage()
        {
            _pendingRecenter = true;
            _trackedFramesSinceStart = 0;
            _offStageTimer = 0f;
        }

        public void RecenterToStageNow()
        {
            if (_hasRawHmdPose)
            {
                ApplyStageRecenter(_lastRawHmdPos, _lastRawHmdRot);
            }
            else
            {
                RequestAutoCenterOnStage();
            }
        }

        public static void RecenterActivePlayerToStage()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            QuestXRHeadSync sync = cam.GetComponent<QuestXRHeadSync>();
            if (sync != null)
            {
                sync.RecenterToStageNow();
            }
        }

        private void Update()
        {
            SyncHeadPose();

            if (_hasCenteredOnce && _hasRawHmdPose)
            {
                Vector3 stageEye = RavanhattaVRSceneBuilder.DefaultStageSeatedEye;
                Vector3 worldDelta = transform.position - stageEye;
                float horizDist = new Vector2(worldDelta.x, worldDelta.z).magnitude;
                if (horizDist > 0.90f)
                {
                    _offStageTimer += Time.deltaTime;
                    if (_offStageTimer >= 0.85f)
                    {
                        ApplyStageRecenter(_lastRawHmdPos, _lastRawHmdRot);
                        _offStageTimer = 0f;
                    }
                }
                else
                {
                    _offStageTimer = 0f;
                }
            }
        }

        private void ApplyStageRecenter(Vector3 rawHmdPos, Quaternion rawHmdRot)
        {
            _rigYawOffset = Quaternion.Euler(0f, -rawHmdRot.eulerAngles.y, 0f);
            Vector3 rotatedHmd = _rigYawOffset * rawHmdPos;
            bool hasFloorHeight = rawHmdPos.y >= 0.45f;
            float targetRigY = hasFloorHeight
                ? RavanhattaVRSceneBuilder.StageFloorY
                : (RavanhattaVRSceneBuilder.DefaultStageSeatedEye.y - rotatedHmd.y);

            _rigPosOffset = new Vector3(
                RavanhattaVRSceneBuilder.DefaultStageSeatedEye.x - rotatedHmd.x,
                targetRigY,
                RavanhattaVRSceneBuilder.DefaultStageSeatedEye.z - rotatedHmd.z
            );
            _hasCenteredOnce = true;
            _centeredWithFloorHeight = hasFloorHeight;
            _pendingRecenter = false;
            _offStageTimer = 0f;

            if (transform.parent != null)
            {
                transform.parent.rotation = _rigYawOffset;
                transform.parent.position = _rigPosOffset;
            }
            transform.localPosition = rawHmdPos;
            transform.localRotation = rawHmdRot;

            Vector3 worldEyeNow = _rigPosOffset + rotatedHmd;
            if (instrument == null) instrument = UnityEngine.Object.FindAnyObjectByType<RavanhattaInstrument>();
            if (bowController == null) bowController = UnityEngine.Object.FindAnyObjectByType<GajBowController>();

            if (instrument != null)
            {
                instrument.RecenterSeatedAnchor(worldEyeNow, RavanhattaVRSceneBuilder.DefaultStageYaw);
                if (instrument.shoulderRestMode)
                {
                    instrument.ApplyPoseForHoldMode(true, worldEyeNow, RavanhattaVRSceneBuilder.DefaultStageYaw, Time.time);
                }
            }
            if (bowController != null)
            {
                bowController.SyncBowBaseToInstrument();
            }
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
                    XRInputSubsystem sub = _inputSubsystems[i];
                    if (sub != null && sub.running)
                    {
                        sub.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                        if (!_subscribedSubsystems.Contains(sub))
                        {
                            sub.trackingOriginUpdated += OnTrackingOriginUpdated;
                            _subscribedSubsystems.Add(sub);
                        }
                    }
                }
            }

            InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (!device.isValid) device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!device.isValid)
            {
                if (transform.parent != null)
                {
                    transform.parent.position = RavanhattaVRSceneBuilder.DefaultStageSeatedEye;
                    transform.parent.rotation = RavanhattaVRSceneBuilder.DefaultStageYaw;
                }
                return;
            }

            bool hasPos = device.TryGetFeatureValue(CommonUsages.centerEyePosition, out Vector3 hmdPos)
                       || device.TryGetFeatureValue(CommonUsages.devicePosition, out hmdPos);
            bool hasRot = device.TryGetFeatureValue(CommonUsages.centerEyeRotation, out Quaternion hmdRot)
                       || device.TryGetFeatureValue(CommonUsages.deviceRotation, out hmdRot);

            if (!hasPos)
            {
                if (transform.parent != null)
                {
                    transform.parent.position = RavanhattaVRSceneBuilder.DefaultStageSeatedEye;
                    transform.parent.rotation = RavanhattaVRSceneBuilder.DefaultStageYaw;
                }
                if (hasRot) transform.localRotation = hmdRot;
                return;
            }

            if (!hasRot) hmdRot = transform.localRotation;

            _lastRawHmdPos = hmdPos;
            _lastRawHmdRot = hmdRot;
            _hasRawHmdPose = true;
            _trackedFramesSinceStart++;

            if ((_pendingRecenter || !_hasCenteredOnce) && (hmdPos.sqrMagnitude > 0.00001f || _trackedFramesSinceStart >= 5))
            {
                ApplyStageRecenter(hmdPos, hmdRot);
                return;
            }
            if (_trackedFramesSinceStart == 8 || (!_centeredWithFloorHeight && hmdPos.y >= 0.45f))
            {
                // Re-anchor once Quest Floor tracking origin height finishes settling
                ApplyStageRecenter(hmdPos, hmdRot);
                return;
            }

            if (transform.parent != null)
            {
                transform.parent.rotation = _rigYawOffset;
                transform.parent.position = _rigPosOffset;
            }
            transform.localPosition = hmdPos;
            transform.localRotation = hmdRot;
        }
    }
}
