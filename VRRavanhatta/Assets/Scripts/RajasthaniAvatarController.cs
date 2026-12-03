using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRavanhatta
{
    /// <summary>
    /// Controls the full-body dressed Rajasthani musician avatar (Pagdi, curled Mooch, full beard,
    /// white cotton Angarkha, silver Taveez necklace, Rudraksha/Kada wristwear, Dhoti, brass anklets,
    /// and Rajasthani Mojari shoes) in both First-Person Player IK mode and Courtyard Bhopa Guru mode.
    /// </summary>
    public class RajasthaniAvatarController : MonoBehaviour
    {
        [Header("Mode & Scene References")]
        public bool isFirstPersonPlayer;
        public bool forceFloorCrossLeggedSit;
        public RavanhattaInstrument instrument;
        public GajBowController bowController;
        public Transform lookTarget;
        public Vector3 seatedBasePos = new Vector3(-1.02f, 0.21f, 1.48f);
        public Quaternion seatedBaseRot = Quaternion.identity;

        private Transform _hips;
        private Transform _spine;
        private Transform _chest;
        private Transform _neck;
        private Transform _head;
        private Transform _shoulderL;
        private Transform _upperArmL;
        private Transform _forearmL;
        private Transform _handL;
        private Transform _shoulderR;
        private Transform _upperArmR;
        private Transform _forearmR;
        private Transform _handR;
        private Transform _upperLegL;
        private Transform _lowerLegL;
        private Transform _footL;
        private Transform _upperLegR;
        private Transform _lowerLegR;
        private Transform _footR;

        private Transform _wristJewelL;
        private Transform _wristJewelR;

        private readonly Dictionary<Transform, Quaternion> _restLocalRots = new Dictionary<Transform, Quaternion>(24);
        private float _upperArmLenL = 0.27f;
        private float _forearmLenL = 0.25f;
        private float _upperArmLenR = 0.27f;
        private float _forearmLenR = 0.25f;
        private float _headAboveHips = 0.78f;
        private float _hipsAboveRoot = 0.86f;
        private float _headAboveRoot = 1.56f;
        private bool _initialized;
        private bool _firstPersonVisibilityApplied;
        private Vector3 _headRestLocalPos;
        private Vector3 _handLRestLocalPos;
        private Vector3 _handRRestLocalPos;
        private float _smoothedBodyYaw;
        private bool _hasBodyYaw;
        private float _standBlend01;
        private bool _hasPostureInit;
        public const int ThirdPersonOnlyLayer = 29;

        private readonly List<Renderer> _fingerRingRenderers = new List<Renderer>(4);
        private readonly List<Renderer> _headRenderers = new List<Renderer>(12);
        private bool _usingSplitHeadMesh;
        private Camera _lastMaskedMainCam;
        private Quaternion _cachedBodyRot = Quaternion.identity;

        public Vector3 TorsoWorldCenter => _chest != null
            ? _chest.position
            : (transform.position + Vector3.up * (1.22f * transform.localScale.y));
        public Quaternion TorsoWorldRotation => _cachedBodyRot;
        public Vector3 LeftForearmWorldPos => _forearmL != null ? _forearmL.position : Vector3.zero;
        public Vector3 RightForearmWorldPos => _forearmR != null ? _forearmR.position : Vector3.zero;
        public bool HasLeftForearm => _forearmL != null;
        public bool HasRightForearm => _forearmR != null;
        public string PostureLabel { get; private set; } = "Chair Sit";

        private static Texture2D _sharedCottonWeaveTex;

        private void Awake()
        {
            Initialize();
        }

        private void Start()
        {
            Initialize();
        }

        public void ConfigureFirstPerson(bool firstPerson)
        {
            isFirstPersonPlayer = firstPerson;
            _firstPersonVisibilityApplied = false;
            if (!_initialized)
            {
                Initialize();
            }
            else
            {
                ConfigureVisibilityAndShadows();
            }
        }

        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            ResolveBones();
            EnsureURPMaterials();
            CacheRestPose();
            ConfigureVisibilityAndShadows();
            ApplySeatedPoseImmediate();
        }

        private void ResolveBones()
        {
            _hips = FindDeepChild(transform, "Hips");
            _spine = FindDeepChild(transform, "Spine");
            _chest = FindDeepChild(transform, "Chest");
            _neck = FindDeepChild(transform, "Neck");
            _head = FindDeepChild(transform, "Head");

            _shoulderL = FindDeepChild(transform, "Shoulder_L");
            _upperArmL = FindDeepChild(transform, "UpperArm_L");
            _forearmL = FindDeepChild(transform, "Forearm_L");
            _handL = FindDeepChild(transform, "Hand_L");

            _shoulderR = FindDeepChild(transform, "Shoulder_R");
            _upperArmR = FindDeepChild(transform, "UpperArm_R");
            _forearmR = FindDeepChild(transform, "Forearm_R");
            _handR = FindDeepChild(transform, "Hand_R");

            _upperLegL = FindDeepChild(transform, "UpperLeg_L");
            _lowerLegL = FindDeepChild(transform, "LowerLeg_L");
            _footL = FindDeepChild(transform, "Foot_L");

            _upperLegR = FindDeepChild(transform, "UpperLeg_R");
            _lowerLegR = FindDeepChild(transform, "LowerLeg_R");
            _footR = FindDeepChild(transform, "Foot_R");

            _wristJewelL = FindDeepChild(transform, "Avatar_WristJewelry_L");
            _wristJewelR = FindDeepChild(transform, "Avatar_WristJewelry_R");
        }

        private void CacheRestPose()
        {
            Transform[] allBones =
            {
                _hips, _spine, _chest, _neck, _head,
                _shoulderL, _upperArmL, _forearmL, _handL,
                _shoulderR, _upperArmR, _forearmR, _handR,
                _upperLegL, _lowerLegL, _footL,
                _upperLegR, _lowerLegR, _footR
            };
            for (int i = 0; i < allBones.Length; i++)
            {
                Transform b = allBones[i];
                if (b != null) _restLocalRots[b] = b.localRotation;
            }

            if (_upperArmL != null && _forearmL != null)
                _upperArmLenL = Mathf.Max(0.18f, Vector3.Distance(_upperArmL.position, _forearmL.position));
            if (_forearmL != null && _handL != null)
                _forearmLenL = Mathf.Max(0.16f, Vector3.Distance(_forearmL.position, _handL.position));
            if (_upperArmR != null && _forearmR != null)
                _upperArmLenR = Mathf.Max(0.18f, Vector3.Distance(_upperArmR.position, _forearmR.position));
            if (_forearmR != null && _handR != null)
                _forearmLenR = Mathf.Max(0.16f, Vector3.Distance(_forearmR.position, _handR.position));
            if (_hips != null && _head != null)
                _headAboveHips = Mathf.Clamp(_head.position.y - _hips.position.y, 0.55f, 0.95f);
            if (_hips != null)
                _hipsAboveRoot = Mathf.Clamp(_hips.position.y - transform.position.y, 0.65f, 1.05f);
            if (_head != null)
            {
                _headAboveRoot = Mathf.Clamp(_head.position.y - transform.position.y, 1.30f, 1.75f);
                _headRestLocalPos = _head.localPosition;
            }
            if (_handL != null) _handLRestLocalPos = _handL.localPosition;
            if (_handR != null) _handRRestLocalPos = _handR.localPosition;
        }

        private void EnsureURPMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");
            if (urpLit == null) return;

            Texture2D bodyBase = Resources.Load<Texture2D>("Models/Textures/ramdev_base");
            Texture2D bodyNorm = Resources.Load<Texture2D>("Models/Textures/ramdev_normal");
            Texture2D eyeTex = Resources.Load<Texture2D>("Models/Textures/ramdev_eye");
            Texture2D angarkhaBase = Resources.Load<Texture2D>("Models/Textures/angarkha_base");
            Texture2D angarkhaNorm = Resources.Load<Texture2D>("Models/Textures/angarkha_normal");
            Texture2D pagdiBase = Resources.Load<Texture2D>("Models/Textures/pagdi_base");
            Texture2D pagdiNorm = Resources.Load<Texture2D>("Models/Textures/pagdi_normal");
            Texture2D taveezBase = Resources.Load<Texture2D>("Models/Textures/taveez_base");
            Texture2D taveezNorm = Resources.Load<Texture2D>("Models/Textures/taveez_normal");
            Texture2D mojariBase = Resources.Load<Texture2D>("Models/Textures/mojari_base");
            Texture2D mojariNorm = Resources.Load<Texture2D>("Models/Textures/mojari_normal");
            Texture2D weaveTex = GetOrCreateCottonWeaveTex();

            Renderer[] rends = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    string matName = src != null ? src.name.ToLowerInvariant() : r.name.ToLowerInvariant();
                    Color col = src != null && src.HasProperty("_BaseColor")
                        ? src.GetColor("_BaseColor")
                        : (src != null ? src.color : Color.white);

                    Material mat = new Material(urpLit);
                    mat.name = (src != null ? src.name : r.name) + "_URP";

                    if (matName.Contains("bodymat"))
                    {
                        col = bodyBase != null ? Color.white : new Color(0.56f, 0.36f, 0.25f);
                        SetMatColors(mat, col, 0f, 0.36f);
                        ApplyPBRTextures(mat, bodyBase, bodyNorm, 0.72f);
                    }
                    else if (matName.Contains("eyemat"))
                    {
                        SetMatColors(mat, Color.white, 0f, 0.92f);
                        ApplyPBRTextures(mat, eyeTex, null, 0f);
                    }
                    else if (matName.Contains("hair") || r.name.Contains("polySurface") || r.name.Contains("Mooch") || r.name.Contains("eyebrow"))
                    {
                        SetMatColors(mat, new Color(0.055f, 0.048f, 0.045f), 0f, 0.16f);
                    }
                    else if (matName.Contains("pagdi") || r.name.Contains("Pagdi"))
                    {
                        if (pagdiBase != null)
                        {
                            SetMatColors(mat, Color.white, 0f, 0.16f);
                            ApplyPBRTextures(mat, pagdiBase, pagdiNorm, 0.90f);
                        }
                        else
                        {
                            SetMatColors(mat, new Color(0.64f, 0.03f, 0.03f), 0f, 0.16f);
                            ApplyWeaveTexture(mat, weaveTex, 18f);
                        }
                    }
                    else if (matName.Contains("angarkha") || (r.name.Contains("Angarkha") && !r.name.Contains("Trim")))
                    {
                        if (angarkhaBase != null)
                        {
                            SetMatColors(mat, Color.white, 0f, 0.14f);
                            ApplyPBRTextures(mat, angarkhaBase, angarkhaNorm, 0.85f);
                        }
                        else
                        {
                            SetMatColors(mat, new Color(0.95f, 0.93f, 0.89f), 0f, 0.14f);
                            ApplyWeaveTexture(mat, weaveTex, 26f);
                        }
                    }
                    else if (matName.Contains("dhoti") || r.name.Contains("Dhoti"))
                    {
                        SetMatColors(mat, new Color(0.93f, 0.91f, 0.87f), 0f, 0.14f);
                        if (angarkhaNorm != null) ApplyPBRTextures(mat, null, angarkhaNorm, 0.45f);
                        else ApplyWeaveTexture(mat, weaveTex, 26f);
                    }
                    else if (matName.Contains("embroidery") || r.name.Contains("Trim"))
                    {
                        SetMatColors(mat, new Color(0.48f, 0.07f, 0.045f), 0.12f, 0.38f);
                    }
                    else if (matName.Contains("taveezplaque"))
                    {
                        SetMatColors(mat, taveezBase != null ? Color.white : new Color(0.78f, 0.78f, 0.79f), 0.88f, 0.65f);
                        ApplyPBRTextures(mat, taveezBase, taveezNorm, 1.35f);
                    }
                    else if (matName.Contains("silver") || matName.Contains("taveez"))
                    {
                        SetMatColors(mat, new Color(0.74f, 0.75f, 0.77f), 0.90f, 0.66f);
                    }
                    else if (matName.Contains("brass") || matName.Contains("gold") || r.name.Contains("Anklet"))
                    {
                        SetMatColors(mat, new Color(0.84f, 0.65f, 0.24f), 0.88f, 0.64f);
                    }
                    else if (matName.Contains("rudraksha"))
                    {
                        SetMatColors(mat, new Color(0.32f, 0.15f, 0.06f), 0f, 0.24f);
                    }
                    else if (matName.Contains("blackcord"))
                    {
                        SetMatColors(mat, new Color(0.04f, 0.035f, 0.035f), 0f, 0.15f);
                    }
                    else if (matName.Contains("mojari") || r.name.Contains("Mojari"))
                    {
                        SetMatColors(mat, mojariBase != null ? Color.white : new Color(0.56f, 0.34f, 0.12f), 0.10f, 0.50f);
                        ApplyPBRTextures(mat, mojariBase, mojariNorm, 0.95f);
                    }
                    else if (matName.Contains("pearl"))
                    {
                        SetMatColors(mat, new Color(0.95f, 0.93f, 0.89f), 0f, 0.72f);
                    }
                    else
                    {
                        SetMatColors(mat, col, 0.05f, 0.35f);
                    }

                    mats[m] = mat;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static void ApplyPBRTextures(Material mat, Texture2D albedo, Texture2D normal, float bumpScale)
        {
            if (albedo != null)
            {
                mat.mainTexture = albedo;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
            }
        }

        private static void SetMatColors(Material mat, Color albedo, float metallic, float smoothness)
        {
            mat.color = albedo;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", albedo);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        }

        private static void ApplyWeaveTexture(Material mat, Texture2D weaveTex, float tile)
        {
            if (weaveTex == null) return;
            mat.mainTexture = weaveTex;
            mat.mainTextureScale = new Vector2(tile, tile);
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", weaveTex);
                mat.SetTextureScale("_BaseMap", new Vector2(tile, tile));
            }
        }

        private static Texture2D GetOrCreateCottonWeaveTex()
        {
            if (_sharedCottonWeaveTex != null) return _sharedCottonWeaveTex;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            var cols = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float wx = Mathf.Sin((x / (float)n) * Mathf.PI * 16f);
                    float wy = Mathf.Sin((y / (float)n) * Mathf.PI * 16f);
                    float grain = 0.955f + 0.030f * (wx * 0.5f + wy * 0.5f);
                    cols[y * n + x] = new Color(grain, grain, grain, 1f);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            _sharedCottonWeaveTex = tex;
            return _sharedCottonWeaveTex;
        }

        private void ConfigureVisibilityAndShadows()
        {
            bool isVR = Application.platform == RuntimePlatform.Android;
            _fingerRingRenderers.Clear();
            _headRenderers.Clear();
            _usingSplitHeadMesh = false;

            if (isFirstPersonPlayer)
            {
                SkinnedMeshRenderer[] smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < smrs.Length; i++)
                {
                    SkinnedMeshRenderer smr = smrs[i];
                    if (smr == null || smr.gameObject.name.EndsWith("_HiddenHeadSplit")) continue;
                    if (ContainsHeadOrNeckBone(smr) && smr.sharedMesh != null && smr.sharedMesh.isReadable)
                    {
                        SplitHeadSkinnedMesh(smr);
                        _usingSplitHeadMesh = true;
                    }
                }
            }

            Renderer[] rends = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null) continue;
                if (isVR)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = true;
                }

                string lower = r.name.ToLowerInvariant();
                if (lower.Contains("fingerrings"))
                {
                    _fingerRingRenderers.Add(r);
                }

                if (r.gameObject.name.EndsWith("_BodySplit")) continue;
                bool isHiddenSplit = r.gameObject.name.EndsWith("_HiddenHeadSplit");
                bool isHeadPart = isHiddenSplit
                    || lower.Contains("pagdi")
                    || lower.Contains("mooch")
                    || lower.Contains("polysurface")
                    || lower.Contains("eyegeo")
                    || lower.Contains("eyebrow")
                    || lower.Contains("hair")
                    || lower.Contains("beard")
                    || lower.Contains("head");
                if (isHeadPart)
                {
                    _headRenderers.Add(r);
                    if (isFirstPersonPlayer)
                    {
                        if (_usingSplitHeadMesh)
                        {
                            r.gameObject.layer = ThirdPersonOnlyLayer;
                            r.gameObject.SetActive(true);
                            r.enabled = true;
                        }
                        else
                        {
                            r.enabled = false;
                            r.gameObject.SetActive(false);
                        }
                    }
                }
            }

            if (isFirstPersonPlayer)
            {
                if (_usingSplitHeadMesh)
                {
                    if (_head != null)
                    {
                        _head.localScale = Vector3.one;
                        _head.localPosition = _headRestLocalPos;
                    }
                    if (_neck != null) _neck.localScale = Vector3.one;
                }
                else
                {
                    if (_head != null)
                    {
                        _head.localScale = Vector3.zero;
                        _head.localPosition = _headRestLocalPos + new Vector3(0f, -0.08f, 0f);
                    }
                    if (_neck != null) _neck.localScale = new Vector3(0.45f, 0.20f, 0.45f);
                }
                ConfigureFirstPersonMainCameraMask();
                _firstPersonVisibilityApplied = true;
            }
        }

        private bool ContainsHeadOrNeckBone(SkinnedMeshRenderer smr)
        {
            Transform[] bones = smr.bones;
            if (bones == null) return false;
            for (int b = 0; b < bones.Length; b++)
            {
                Transform t = bones[b];
                if (t == null) continue;
                if (t == _head || t == _neck || (_head != null && t.IsChildOf(_head)))
                {
                    return true;
                }
            }
            return false;
        }

        private void SplitHeadSkinnedMesh(SkinnedMeshRenderer smr)
        {
            if (smr == null || smr.sharedMesh == null) return;
            string splitObjName = smr.gameObject.name + "_HiddenHeadSplit";
            if (smr.transform.parent != null && smr.transform.parent.Find(splitObjName) != null)
            {
                return;
            }

            Mesh srcMesh = smr.sharedMesh;
            Transform[] bones = smr.bones;
            bool[] isHeadBone = new bool[bones.Length];
            for (int b = 0; b < bones.Length; b++)
            {
                Transform t = bones[b];
                if (t != null && (t == _head || t == _neck || (_head != null && t.IsChildOf(_head))))
                {
                    isHeadBone[b] = true;
                }
            }

            BoneWeight[] weights = srcMesh.boneWeights;
            bool[] isHeadVert = new bool[srcMesh.vertexCount];
            for (int v = 0; v < weights.Length && v < isHeadVert.Length; v++)
            {
                BoneWeight w = weights[v];
                float hw = 0f;
                if (w.boneIndex0 >= 0 && w.boneIndex0 < isHeadBone.Length && isHeadBone[w.boneIndex0]) hw += w.weight0;
                if (w.boneIndex1 >= 0 && w.boneIndex1 < isHeadBone.Length && isHeadBone[w.boneIndex1]) hw += w.weight1;
                if (w.boneIndex2 >= 0 && w.boneIndex2 < isHeadBone.Length && isHeadBone[w.boneIndex2]) hw += w.weight2;
                if (w.boneIndex3 >= 0 && w.boneIndex3 < isHeadBone.Length && isHeadBone[w.boneIndex3]) hw += w.weight3;
                isHeadVert[v] = hw >= 0.05f;
            }

            Mesh bodyMesh = Instantiate(srcMesh);
            bodyMesh.name = srcMesh.name + "_BodySplit";
            Mesh headMesh = Instantiate(srcMesh);
            headMesh.name = srcMesh.name + "_HeadSplit";

            var bodyTris = new List<int>(2048);
            var headTris = new List<int>(1024);
            bool anyHeadTri = false;
            for (int s = 0; s < srcMesh.subMeshCount; s++)
            {
                int[] tris = srcMesh.GetTriangles(s);
                bodyTris.Clear();
                headTris.Clear();
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t];
                    int i1 = tris[t + 1];
                    int i2 = tris[t + 2];
                    if (isHeadVert[i0] || isHeadVert[i1] || isHeadVert[i2])
                    {
                        headTris.Add(i0);
                        headTris.Add(i1);
                        headTris.Add(i2);
                        anyHeadTri = true;
                    }
                    else
                    {
                        bodyTris.Add(i0);
                        bodyTris.Add(i1);
                        bodyTris.Add(i2);
                    }
                }
                bodyMesh.SetTriangles(bodyTris, s);
                headMesh.SetTriangles(headTris, s);
            }
            if (!anyHeadTri)
            {
                if (Application.isPlaying)
                {
                    Destroy(bodyMesh);
                    Destroy(headMesh);
                }
                else
                {
                    DestroyImmediate(bodyMesh);
                    DestroyImmediate(headMesh);
                }
                return;
            }
            bodyMesh.RecalculateBounds();
            headMesh.RecalculateBounds();

            smr.sharedMesh = bodyMesh;

            var headGo = new GameObject(splitObjName);
            headGo.layer = ThirdPersonOnlyLayer;
            headGo.transform.SetParent(smr.transform.parent, false);
            headGo.transform.localPosition = smr.transform.localPosition;
            headGo.transform.localRotation = smr.transform.localRotation;
            headGo.transform.localScale = smr.transform.localScale;
            var headSmr = headGo.AddComponent<SkinnedMeshRenderer>();
            headSmr.sharedMesh = headMesh;
            headSmr.bones = smr.bones;
            headSmr.rootBone = smr.rootBone;
            headSmr.sharedMaterials = smr.sharedMaterials;
            headSmr.shadowCastingMode = smr.shadowCastingMode;
            headSmr.receiveShadows = smr.receiveShadows;
            headSmr.updateWhenOffscreen = true;
        }

        private void ConfigureFirstPersonMainCameraMask()
        {
            Camera cam = Camera.main;
            if (cam != null && (cam != _lastMaskedMainCam || (cam.cullingMask & (1 << ThirdPersonOnlyLayer)) != 0))
            {
                cam.cullingMask &= ~(1 << ThirdPersonOnlyLayer);
                _lastMaskedMainCam = cam;
            }
        }

        /// <summary>
        /// Reveals the full head & Pagdi for 3rd-person capture; when _usingSplitHeadMesh is true,
        /// Layer 29 already isolates the head cleanly at zero per-frame toggle cost.
        /// </summary>
        public void SetThirdPersonCapturePose(bool visible, Quaternion playerHeadWorldRot)
        {
            if (!isFirstPersonPlayer) return;
            if (!_firstPersonVisibilityApplied) ConfigureVisibilityAndShadows();
            if (_usingSplitHeadMesh) return;

            for (int i = 0; i < _headRenderers.Count; i++)
            {
                Renderer r = _headRenderers[i];
                if (r == null) continue;
                if (visible)
                {
                    r.gameObject.SetActive(true);
                    r.enabled = true;
                }
                else
                {
                    r.enabled = false;
                    r.gameObject.SetActive(false);
                }
            }

            if (visible)
            {
                if (_neck != null) _neck.localScale = Vector3.one;
                if (_head != null)
                {
                    _head.localScale = Vector3.one;
                    _head.localPosition = _headRestLocalPos;
                    Quaternion localTarget = Quaternion.Inverse(transform.rotation) * playerHeadWorldRot;
                    Vector3 e = localTarget.eulerAngles;
                    float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -28f, 28f);
                    float yaw = Mathf.Clamp(Mathf.DeltaAngle(0f, e.y), -45f, 45f);
                    float roll = Mathf.Clamp(Mathf.DeltaAngle(0f, e.z), -18f, 18f);
                    if (_restLocalRots.TryGetValue(_head, out Quaternion restRot))
                    {
                        _head.localRotation = restRot * Quaternion.Euler(pitch, yaw, roll);
                    }
                    else
                    {
                        _head.localRotation = Quaternion.Euler(pitch, yaw, roll);
                    }
                }
            }
            else
            {
                if (_head != null)
                {
                    _head.localScale = Vector3.zero;
                    _head.localPosition = _headRestLocalPos + new Vector3(0f, -0.08f, 0f);
                }
                if (_neck != null) _neck.localScale = new Vector3(0.45f, 0.20f, 0.45f);
            }
        }

        private void LateUpdate()
        {
            EvaluatePoseAtTime(Time.time);
        }

        public void EvaluatePoseAtTime(float simTimeSec)
        {
            if (!_initialized) Initialize();

            ResetAllRestRotations();

            if (isFirstPersonPlayer)
            {
                UpdateFirstPersonAvatar(simTimeSec);
            }
            else
            {
                UpdateCompanionGuruAvatar(simTimeSec);
            }
        }

        private void ResetAllRestRotations()
        {
            foreach (var kv in _restLocalRots)
            {
                if (kv.Key != null) kv.Key.localRotation = kv.Value;
            }
            if (_handL != null) _handL.localPosition = _handLRestLocalPos;
            if (_handR != null) _handR.localPosition = _handRRestLocalPos;
        }

        private void ApplySeatedPoseImmediate()
        {
            ResetAllRestRotations();
            ApplySeatedLegs(isFirstPersonPlayer);
            ApplyRestingArms();
        }

        private void UpdateFirstPersonAvatar(float simTimeSec)
        {
            if (!_firstPersonVisibilityApplied) ConfigureVisibilityAndShadows();
            ConfigureFirstPersonMainCameraMask();
            if (!_usingSplitHeadMesh && _head != null)
            {
                _head.localScale = Vector3.zero;
                _head.localPosition = _headRestLocalPos + new Vector3(0f, -0.08f, 0f);
            }

            Camera cam = Camera.main;
            Vector3 liveEyePos = cam != null
                ? cam.transform.position
                : (instrument != null ? instrument.SeatedAnchorEye : RavanhattaVRSceneBuilder.DefaultStageSeatedEye);

            Vector3 camFwd = cam != null ? cam.transform.forward : Vector3.forward;
            Vector3 flatFwd = Vector3.ProjectOnPlane(camFwd, Vector3.up);
            if (flatFwd.sqrMagnitude < 0.04f && cam != null)
            {
                flatFwd = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
            }
            if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
            flatFwd.Normalize();

            float targetYaw = Mathf.Atan2(flatFwd.x, flatFwd.z) * Mathf.Rad2Deg;
            float dt = Application.isPlaying ? Mathf.Max(Time.deltaTime, 0.001f) : (1f / 24f);
            if (!_hasBodyYaw)
            {
                _smoothedBodyYaw = targetYaw;
                _hasBodyYaw = true;
            }
            else
            {
                float yawDiff = Mathf.Abs(Mathf.DeltaAngle(_smoothedBodyYaw, targetYaw));
                float rate = yawDiff > 20f ? 10.5f : 6.0f;
                _smoothedBodyYaw = Mathf.LerpAngle(_smoothedBodyYaw, targetYaw, Mathf.Clamp01(dt * rate));
            }
            Quaternion bodyRot = Quaternion.Euler(0f, _smoothedBodyYaw, 0f);
            _cachedBodyRot = bodyRot;

            // Real-time sit/stand blend from user's live eye height above the Takht stage floor (0.21m)
            float eyeAboveStage = Mathf.Clamp(liveEyePos.y - RavanhattaVRSceneBuilder.StageFloorY, 0.68f, 1.98f);
            float targetStand = forceFloorCrossLeggedSit
                ? 0f
                : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.22f, 1.38f, eyeAboveStage));
            _standBlend01 = (!_hasPostureInit || forceFloorCrossLeggedSit)
                ? targetStand
                : Mathf.MoveTowards(_standBlend01, targetStand, dt * 5.0f);
            _hasPostureInit = true;

            float chairVsFloor = forceFloorCrossLeggedSit
                ? 0f
                : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.84f, 1.05f, eyeAboveStage));
            PostureLabel = _standBlend01 >= 0.60f
                ? "Standing"
                : (chairVsFloor >= 0.50f ? "Chair Sit" : "Floor Sit");
            float standScale = Mathf.Clamp(eyeAboveStage / Mathf.Max(1.30f, _headAboveRoot), 0.85f, 1.16f);
            float activeScale = Mathf.Lerp(1.0f, standScale, _standBlend01);
            transform.localScale = Vector3.one * activeScale;

            float seatedRootY = liveEyePos.y - (_headAboveRoot + 0.04f);
            float minSeatedRootY = RavanhattaVRSceneBuilder.StageFloorY - (_hipsAboveRoot - 0.12f);
            seatedRootY = Mathf.Max(seatedRootY, minSeatedRootY);
            float rootY = Mathf.Lerp(seatedRootY, RavanhattaVRSceneBuilder.StageFloorY, _standBlend01);

            Vector3 backOffset = bodyRot * new Vector3(0f, 0f, -0.10f);
            transform.position = new Vector3(liveEyePos.x + backOffset.x, rootY, liveEyePos.z + backOffset.z);
            transform.rotation = bodyRot;

            if (_usingSplitHeadMesh && _head != null && cam != null)
            {
                _head.localScale = Vector3.one;
                _head.localPosition = _headRestLocalPos;
                Quaternion localTarget = Quaternion.Inverse(bodyRot) * cam.transform.rotation;
                Vector3 e = localTarget.eulerAngles;
                float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -28f, 28f);
                float yaw = Mathf.Clamp(Mathf.DeltaAngle(0f, e.y), -45f, 45f);
                float roll = Mathf.Clamp(Mathf.DeltaAngle(0f, e.z), -18f, 18f);
                if (_restLocalRots.TryGetValue(_head, out Quaternion restRot))
                {
                    _head.localRotation = restRot * Quaternion.Euler(pitch, yaw, roll);
                }
                else
                {
                    _head.localRotation = Quaternion.Euler(pitch, yaw, roll);
                }
            }

            ApplyPostureLegs(_standBlend01, chairVsFloor);

            // Subtle breathing on chest
            if (_chest != null)
            {
                _chest.localRotation *= Quaternion.Euler(Mathf.Sin(simTimeSec * 1.4f) * 1.1f, 0f, 0f);
            }

            bool hasLeft = bowController != null && bowController.HasTrackedLeftWrist;
            bool hasRight = bowController != null && bowController.HasTrackedRightWrist;

            float reachCap = forceFloorCrossLeggedSit ? 0.25f : 0.04f;
            if (hasLeft && _upperArmL != null)
            {
                Vector3 torsoCenter = _chest != null ? _chest.position : (transform.position + Vector3.up * (1.22f * activeScale));
                Vector3 poleL = _upperArmL.position
                    - transform.right * (0.24f * activeScale)
                    - Vector3.up * (0.36f * activeScale)
                    - transform.forward * (0.14f * activeScale);
                poleL = RavanhattaPhysicsSolver.ResolveElbowOutsideTorso(torsoCenter, 0.23f * activeScale, poleL);
                poleL = RavanhattaPhysicsSolver.ResolveArmPointAgainstInstrument(instrument, poleL, 0.045f);
                SolveTwoBoneIK(_upperArmL, _forearmL, _handL, _upperArmLenL * activeScale, _forearmLenL * activeScale, bowController.LeftWristWorldPos, poleL, reachCap);
                if (_forearmL != null && _handL != null)
                {
                    Vector3 armMid = (_forearmL.position + _handL.position) * 0.5f;
                    Vector3 clrMid = RavanhattaPhysicsSolver.ResolveArmPointAgainstInstrument(instrument, armMid, 0.036f);
                    if ((clrMid - armMid).sqrMagnitude > 1e-6f)
                    {
                        poleL += (clrMid - armMid) * 1.4f;
                        SolveTwoBoneIK(_upperArmL, _forearmL, _handL, _upperArmLenL * activeScale, _forearmLenL * activeScale, bowController.LeftWristWorldPos, poleL, reachCap);
                    }
                }
            }
            else
            {
                ApplyRestingLeftArm();
            }

            if (hasRight && _upperArmR != null)
            {
                Vector3 torsoCenter = _chest != null ? _chest.position : (transform.position + Vector3.up * (1.22f * activeScale));
                Vector3 poleR = _upperArmR.position
                    + transform.right * (0.24f * activeScale)
                    - Vector3.up * (0.36f * activeScale)
                    - transform.forward * (0.14f * activeScale);
                poleR = RavanhattaPhysicsSolver.ResolveElbowOutsideTorso(torsoCenter, 0.23f * activeScale, poleR);
                poleR = RavanhattaPhysicsSolver.ResolveArmPointAgainstInstrument(instrument, poleR, 0.045f);
                SolveTwoBoneIK(_upperArmR, _forearmR, _handR, _upperArmLenR * activeScale, _forearmLenR * activeScale, bowController.RightWristWorldPos, poleR, reachCap);
                if (_forearmR != null && _handR != null)
                {
                    Vector3 armMid = (_forearmR.position + _handR.position) * 0.5f;
                    Vector3 clrMid = RavanhattaPhysicsSolver.ResolveArmPointAgainstInstrument(instrument, armMid, 0.036f);
                    if ((clrMid - armMid).sqrMagnitude > 1e-6f)
                    {
                        poleR += (clrMid - armMid) * 1.4f;
                        SolveTwoBoneIK(_upperArmR, _forearmR, _handR, _upperArmLenR * activeScale, _forearmLenR * activeScale, bowController.RightWristWorldPos, poleR, reachCap);
                    }
                }
            }
            else
            {
                ApplyRestingRightArm();
            }

            bool hideAvatarHands = bowController != null
                && (bowController.IsHandMeshRendered || bowController.IsBareHandsActive || bowController.IsVRControllerActive);
            Vector3 handScale = hideAvatarHands ? Vector3.zero : Vector3.one;
            if (_handL != null) _handL.localScale = handScale;
            if (_handR != null) _handR.localScale = handScale;
            for (int i = 0; i < _fingerRingRenderers.Count; i++)
            {
                if (_fingerRingRenderers[i] != null)
                {
                    _fingerRingRenderers[i].enabled = !hideAvatarHands;
                }
            }

            if (bowController != null)
            {
                bowController.UpdateHandForearmAnchors(
                    _forearmL != null ? (Vector3?)_forearmL.position : null,
                    _forearmR != null ? (Vector3?)_forearmR.position : null,
                    _handL != null ? (Vector3?)_handL.position : null,
                    _handR != null ? (Vector3?)_handR.position : null);
            }
        }

        private void UpdateCompanionGuruAvatar(float simTimeSec)
        {
            transform.position = seatedBasePos - new Vector3(0f, _hipsAboveRoot - 0.11f, 0f);
            transform.rotation = seatedBaseRot;

            ApplySeatedLegs(false);
            ApplyRestingArms();

            float t = simTimeSec;
            float bowEnergy = instrument != null ? Mathf.Clamp01(instrument.CurrentBowSpeed * 1.25f) : 0f;
            bool ring = bowController != null && bowController.IsGhungrooRinging;

            // Gentle Rajasthani baithak sway & nodding in musical approval
            if (_spine != null)
            {
                float breath = Mathf.Sin(t * 1.35f) * 1.4f;
                float swayZ = Mathf.Sin(t * (1.2f + bowEnergy * 1.4f)) * (1.8f + bowEnergy * 2.5f);
                _spine.rotation = Quaternion.AngleAxis(breath, transform.right)
                                * Quaternion.AngleAxis(swayZ, transform.forward)
                                * _spine.rotation;
            }

            if (_head != null && _neck != null)
            {
                float nod = Mathf.Sin(t * 4.2f) * (ring ? 7.5f : bowEnergy * 3.8f);
                Vector3 aimFrom = _head.position;
                Vector3 target = lookTarget != null
                    ? lookTarget.position
                    : (Camera.main != null ? Camera.main.transform.position : aimFrom + transform.forward);
                Vector3 toTarget = target - aimFrom;
                toTarget.y += 0.04f;
                if (toTarget.sqrMagnitude > 0.01f)
                {
                    Vector3 flatFwd = transform.forward;
                    Vector3 flatDir = Vector3.ProjectOnPlane(toTarget, Vector3.up).normalized;
                    float yawDeg = Mathf.Clamp(Vector3.SignedAngle(flatFwd, flatDir, Vector3.up), -28f, 28f);
                    Quaternion gazeRot = Quaternion.AngleAxis(yawDeg, Vector3.up) * Quaternion.AngleAxis(nod, transform.right);
                    _head.rotation = gazeRot * _head.rotation;
                }
            }
        }

        private void ApplyPostureLegs(float standBlend, float chairVsFloor)
        {
            Vector3 floorThighL = new Vector3(-0.56f, 0.14f, 0.82f).normalized;
            Vector3 floorThighR = new Vector3(0.56f, 0.14f, 0.82f).normalized;
            Vector3 floorShinL = new Vector3(0.42f, -0.62f, 0.66f).normalized;
            Vector3 floorShinR = new Vector3(-0.42f, -0.62f, 0.66f).normalized;

            Vector3 chairThighL = new Vector3(-0.18f, -0.05f, 0.98f).normalized;
            Vector3 chairThighR = new Vector3(0.18f, -0.05f, 0.98f).normalized;
            Vector3 chairShinL = new Vector3(0.02f, -0.99f, 0.12f).normalized;
            Vector3 chairShinR = new Vector3(-0.02f, -0.99f, 0.12f).normalized;

            Vector3 standThighL = new Vector3(-0.04f, -0.99f, 0.04f).normalized;
            Vector3 standThighR = new Vector3(0.04f, -0.99f, 0.04f).normalized;
            Vector3 standShin = Vector3.down;

            Vector3 seatedThighL = Vector3.Slerp(floorThighL, chairThighL, chairVsFloor).normalized;
            Vector3 seatedThighR = Vector3.Slerp(floorThighR, chairThighR, chairVsFloor).normalized;
            Vector3 seatedShinL = Vector3.Slerp(floorShinL, chairShinL, chairVsFloor).normalized;
            Vector3 seatedShinR = Vector3.Slerp(floorShinR, chairShinR, chairVsFloor).normalized;

            Vector3 finalThighL = Vector3.Slerp(seatedThighL, standThighL, standBlend).normalized;
            Vector3 finalThighR = Vector3.Slerp(seatedThighR, standThighR, standBlend).normalized;
            Vector3 finalShinL = Vector3.Slerp(seatedShinL, standShin, standBlend).normalized;
            Vector3 finalShinR = Vector3.Slerp(seatedShinR, standShin, standBlend).normalized;

            AimBoneToward(_upperLegL, _lowerLegL, transform.TransformDirection(finalThighL));
            AimBoneToward(_upperLegR, _lowerLegR, transform.TransformDirection(finalThighR));
            AimBoneToward(_lowerLegL, _footL, transform.TransformDirection(finalShinL));
            AimBoneToward(_lowerLegR, _footR, transform.TransformDirection(finalShinR));
        }

        private void ApplySeatedLegs(bool widePlayerStance)
        {
            // Coordinate-axis-independent directional aiming for hips -> knees -> ankles -> feet
            float splay = widePlayerStance ? 0.56f : 0.44f;
            float thighRaise = widePlayerStance ? 0.14f : 0.08f;

            Vector3 thighDirL = transform.TransformDirection(new Vector3(-splay, thighRaise, 0.82f)).normalized;
            Vector3 thighDirR = transform.TransformDirection(new Vector3(splay, thighRaise, 0.82f)).normalized;
            AimBoneToward(_upperLegL, _lowerLegL, thighDirL);
            AimBoneToward(_upperLegR, _lowerLegR, thighDirR);

            // Cross-tuck lower legs nicely so ankles & brass Kada + Mojari sit on the rug/step
            Vector3 shinDirL = widePlayerStance
                ? transform.TransformDirection(new Vector3(0.42f, -0.62f, 0.66f)).normalized
                : transform.TransformDirection(new Vector3(0.26f, -0.82f, 0.51f)).normalized;
            Vector3 shinDirR = widePlayerStance
                ? transform.TransformDirection(new Vector3(-0.42f, -0.62f, 0.66f)).normalized
                : transform.TransformDirection(new Vector3(-0.26f, -0.82f, 0.51f)).normalized;
            AimBoneToward(_lowerLegL, _footL, shinDirL);
            AimBoneToward(_lowerLegR, _footR, shinDirR);
        }

        private void ApplyRestingLeftArm()
        {
            Vector3 uaDirL = transform.TransformDirection(new Vector3(-0.24f, -0.92f, 0.30f)).normalized;
            AimBoneToward(_upperArmL, _forearmL, uaDirL);
            Vector3 faDirL = transform.TransformDirection(new Vector3(0.16f, -0.70f, 0.69f)).normalized;
            AimBoneToward(_forearmL, _handL, faDirL);
        }

        private void ApplyRestingRightArm()
        {
            Vector3 uaDirR = transform.TransformDirection(new Vector3(0.24f, -0.92f, 0.30f)).normalized;
            AimBoneToward(_upperArmR, _forearmR, uaDirR);
            Vector3 faDirR = transform.TransformDirection(new Vector3(-0.16f, -0.70f, 0.69f)).normalized;
            AimBoneToward(_forearmR, _handR, faDirR);
        }

        private void ApplyRestingArms()
        {
            ApplyRestingLeftArm();
            ApplyRestingRightArm();
        }

        private static void AimBoneToward(Transform bone, Transform childBone, Vector3 desiredWorldDir)
        {
            if (bone == null || childBone == null || desiredWorldDir.sqrMagnitude < 1e-6f) return;
            Vector3 currentDir = (childBone.position - bone.position).normalized;
            if (currentDir.sqrMagnitude < 1e-6f) return;
            Quaternion delta = Quaternion.FromToRotation(currentDir, desiredWorldDir.normalized);
            bone.rotation = delta * bone.rotation;
        }

        private static void SolveTwoBoneIK(
            Transform upperBone,
            Transform lowerBone,
            Transform endBone,
            float lenUpper,
            float lenLower,
            Vector3 targetPos,
            Vector3 polePos,
            float maxStretch = 0.04f)
        {
            if (upperBone == null || lowerBone == null || endBone == null) return;

            Vector3 rootPos = upperBone.position;
            Vector3 toTarget = targetPos - rootPos;
            float dist = toTarget.magnitude;
            if (dist < 1e-4f) return;

            float maxReach = Mathf.Max(0.05f, (lenUpper + lenLower) * 0.985f);
            float minReach = Mathf.Max(0.04f, Mathf.Abs(lenUpper - lenLower) + 0.02f);
            float clampedDist = Mathf.Clamp(dist, minReach, maxReach);
            Vector3 dir = toTarget / dist;

            // Law of cosines for elbow bend angle at shoulder
            float cosShoulder = Mathf.Clamp(
                (lenUpper * lenUpper + clampedDist * clampedDist - lenLower * lenLower) / (2f * lenUpper * clampedDist),
                -0.995f, 0.995f);
            float sinShoulder = Mathf.Sqrt(Mathf.Max(0f, 1f - cosShoulder * cosShoulder));

            Vector3 poleVec = Vector3.ProjectOnPlane(polePos - rootPos, dir);
            if (poleVec.sqrMagnitude < 1e-5f) poleVec = Vector3.ProjectOnPlane(Vector3.down, dir);
            poleVec.Normalize();

            Vector3 desiredUpperDir = (dir * cosShoulder + poleVec * sinShoulder).normalized;
            AimBoneToward(upperBone, lowerBone, desiredUpperDir);

            Vector3 elbowPos = lowerBone.position;
            Vector3 desiredLowerDir = (targetPos - elbowPos).normalized;
            AimBoneToward(lowerBone, endBone, desiredLowerDir);

            Vector3 toWrist = targetPos - lowerBone.position;
            float curLowerDist = Vector3.Distance(lowerBone.position, endBone.position);
            float desiredLowerDist = toWrist.magnitude;
            if (desiredLowerDist > 1e-4f && curLowerDist > 1e-4f)
            {
                float minLower = Mathf.Max(0.08f, curLowerDist - 0.06f);
                float maxLower = curLowerDist + Mathf.Max(0.01f, maxStretch);
                float clampedDistFinal = Mathf.Clamp(desiredLowerDist, minLower, maxLower);
                endBone.position = lowerBone.position + (toWrist / desiredLowerDist) * clampedDistFinal;
            }
        }

        private static Transform FindDeepChild(Transform parent, string targetName)
        {
            if (parent == null) return null;
            if (parent.name == targetName) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindDeepChild(parent.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
