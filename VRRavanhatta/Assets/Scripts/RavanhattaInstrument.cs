using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace VRRavanhatta
{
    public class RavanhattaInstrument : MonoBehaviour
    {
        [Serializable]
        public struct SwaraEntry
        {
            public string swara;
            public string shruti;
            public string navarasa;
            public float frequencyHz;
            public float normalizedPos;
        }

        [Header("Tuning (Sa = 294.24 Hz D4)")]
        public float madhyaSaHz = 294.24f;
        public float mandraSaHz = 147.12f;
        public bool quantizeToSwara = false;

        [Header("Geometry Anchors")]
        public Transform bridgePoint;
        public Transform nutPoint;
        public Transform baajStringTransform;
        public Transform jodaStringTransform;
        public Transform fingerIndicator;

        [Header("Audio Calibration")]
        public bool useViolinSound = true;
        [Range(0f, 1f)] public float masterVolume = 0.9f;
        [Range(0f, 1f)] public float droneLevel = 0.24f;
        [Range(0f, 1f)] public float tarabLevel = 0.28f;

        public static readonly Vector3 DefaultShoulderLocalOffset = new Vector3(-0.08f, -0.35f, 0.38f);

        [Header("Shoulder Hold & Gyroscope (UDP Port 5005)")]
        public bool shoulderRestMode = false;
        public Vector3 shoulderLocalOffset = new Vector3(-0.08f, -0.35f, 0.38f);
        public Vector3 shoulderBaseEuler = new Vector3(-12f, 166f, 10f);
        public bool useExternalGyroscope = true;
        public int gyroUdpPort = 5005;

        private bool _hasSeatedAnchor;
        private Vector3 _seatedAnchorEye = new Vector3(0f, 1.32f, -0.02f);
        private Quaternion _seatedAnchorYaw = Quaternion.identity;
        private int _seatedAnchorWaitFrames;

        public Vector3 SeatedAnchorEye => _hasSeatedAnchor
            ? _seatedAnchorEye
            : (Camera.main != null ? Camera.main.transform.position : _seatedAnchorEye);

        public Quaternion SeatedAnchorYaw => _hasSeatedAnchor
            ? _seatedAnchorYaw
            : (Camera.main != null ? Quaternion.Euler(0f, Camera.main.transform.eulerAngles.y, 0f) : Quaternion.identity);

        private struct SampleBankEntry
        {
            public string displayName;
            public string resourceName;
            public float baseHz;
            public AudioClip loopClip;
        }

        private struct TarabRibbonData
        {
            public LineRenderer line;
            public Vector3 startLocal;
            public Vector3 endLocal;
            public Vector3[] points;
        }

        public float CurrentFinger01 { get; private set; } = 0.32f; // Starts near Ga1 (Raktika)
        public float CurrentFrequencyHz { get; private set; } = 183.90f;
        public string CurrentSwaraName { get; private set; } = "Ga1";
        public string CurrentShrutiName { get; private set; } = "Raktika";
        public string CurrentNavarasa { get; private set; } = "Shringara (Love)";
        public float CurrentCentsDeviation { get; private set; }
        public float FingerAndolanCents { get; private set; }
        public string ActiveLeftFingerName { get; private set; } = "Index";
        public string ActiveSampleClipName { get; private set; } = "Bhopa_Fs3_Ga_184Hz";
        public string SoundBankModeLabel => useViolinSound ? "Bhopa Ravanhatta" : "Ravanahatha Raw";
        public float ActiveSampleBaseHz => _baajClipBaseHz;
        public int LoadedSampleCount => _sampleBank.Count;
        public float CurrentBowSpeed { get; private set; }
        public float CurrentBowPressure { get; private set; }
        public float SympatheticResonance { get; private set; }
        public bool IsTestStrokeActive => _testStrokeTimer > 0f;
        public Vector3 GyroscopeEulerOffset { get; private set; }
        public Vector3 WristGyroEulerOffset { get; private set; }
        public bool IsWristGyroCalibrated => _hasLeftWristZero;
        public const float MaxFingerboardSpan01 = 1.60f;

        public float FingerProximity01 { get; private set; } = 1f;
        public string HoldModeLabel => shoulderRestMode ? "Shoulder Hold + Gyro" : "Pedestal Stand";
        public bool IsGyroUdpReceiving => Time.time - _lastGyroPacketTime < 2.0f && _lastGyroPacketTime > 0f;
        public bool FreeMoveModeUnlocked { get; set; }
        public bool JoystickControlsRotation { get; set; }
        public Vector3 CustomRotationEulerOffset { get; private set; }
        public int ActiveJoystickAxis { get; private set; } = -1;
        public bool IsBeingMoved { get; private set; }
        public bool IsMoveHandleHovered { get; private set; }
        public Vector3 MoveHandleWorldPos => _moveHandleOrb != null
            ? _moveHandleOrb.position
            : (transform.position + transform.up * 0.155f + transform.right * 0.120f + transform.forward * 0.038f);

        private readonly List<SwaraEntry> _scale = new List<SwaraEntry>();
        private readonly List<SampleBankEntry> _sampleBank = new List<SampleBankEntry>();
        private readonly List<Renderer> _swaraMarkerRenderers = new List<Renderer>();
        private readonly List<TarabRibbonData> _tarabRibbons = new List<TarabRibbonData>();

        private AudioSource _baajSource;
        private AudioLowPassFilter _baajFilter;
        private AudioSource _droneSource;
        private AudioSource _tarabSource;
        private AudioSource _tapSource;
        private AudioSource _rosinSource;
        private AudioClip _woodTapClip;
        private AudioClip _pluckNoteClip;
        private Quaternion _leftWristZeroInv = Quaternion.identity;
        private bool _hasLeftWristZero;

        private LineRenderer _baajCoreLine;
        private LineRenderer _baajBlurLineA;
        private LineRenderer _baajBlurLineB;
        private LineRenderer _jodaWaveLine;
        private readonly Vector3[] _baajCorePts = new Vector3[28];
        private readonly Vector3[] _baajBlurPtsA = new Vector3[28];
        private readonly Vector3[] _baajBlurPtsB = new Vector3[28];
        private readonly Vector3[] _jodaWavePts = new Vector3[24];
        private Vector3 _baajNutLocal = new Vector3(-0.008f, 0.62f, 0.022f);
        private Vector3 _baajBridgeLocal = new Vector3(-0.008f, 0.145f, 0.041f);
        private Vector3 _jodaNutLocal = new Vector3(0.008f, 0.62f, 0.022f);
        private Vector3 _jodaBridgeLocal = new Vector3(0.008f, 0.145f, 0.041f);
        private bool _ribbonsReady;

        private Transform _fingerContactRing;
        private Renderer _fingerContactRingRend;
        private Transform _shoulderRestPad;
        private Transform _rosinSparkleGlow;
        private Transform _moveHandleRoot;
        private Transform _moveHandleOrb;
        private Transform _moveHandleRing;
        private Transform _moveHandleCanvas;
        private Renderer _moveHandleOrbRend;
        private Renderer _moveHandleRingRend;
        private Renderer _axisRodXRend;
        private Renderer _axisRodYRend;
        private Renderer _axisRodZRend;
        private Image _moveHandleBg;
        private Text _moveHandleText;

        private float _touchPluckEnvelope;
        private float _contactPulseTimer;
        private bool _wasFingerTouchingString;
        private float _lastPluckTime = -10f;

        private Vector3 _pedestalWorldPos = new Vector3(0f, 0.96f, 0.42f);
        private Quaternion _pedestalWorldRot = Quaternion.Euler(6f, 180f, -6f);
        private bool _hasPedestalPose;

        private UdpClient _gyroUdp;
        private float _lastGyroPacketTime = -10f;
        private float _lastTapTriggerTime = -10f;

        private int _activeSampleIndex = -1;
        private float _baajClipBaseHz = 183.90f;
        private Vector3 _baajRestLocalPos;
        private Vector3 _jodaRestLocalPos;
        private bool _hasRestPositions;

        private float _bowEnvelope;
        private float _lastBowFrameTime = -10f;
        private float _testStrokeTimer;
        private int _testSwaraIndex = 4;
        private int _nearestSwaraIndex = 4;

        public IReadOnlyList<SwaraEntry> Scale => _scale;

        private void Awake()
        {
            CapturePedestalPoseIfUnset();
            BuildSwaraScale();
            ResolveAnchors();
            EnsureSwaraMarkers();
            EnsureVibratingStringRenderers();
            EnsureTouchAndShoulderVisuals();
            SetupAudioLayers();
            StartGyroReceiver();
            UpdatePitchFromFinger(CurrentFinger01);
        }

        private void OnDisable()
        {
            CloseGyroReceiver();
        }

        private void OnDestroy()
        {
            CloseGyroReceiver();
        }

        public void EnsureInitializedForRender()
        {
            CapturePedestalPoseIfUnset();
            BuildSwaraScale();
            ResolveAnchors();
            EnsureSwaraMarkers();
            EnsureVibratingStringRenderers();
            EnsureTouchAndShoulderVisuals();
            if (_sampleBank.Count == 0) BuildMultiSampleBank();
            UpdatePitchFromFinger(CurrentFinger01);
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void BuildSwaraScale()
        {
            _scale.Clear();
            // 13-step Hindustani / Rajasthani Ravanhatta saptak anchored at Mandra Sa = 147.12 Hz -> Madhya Sa = 294.24 Hz
            AddSwara("Sa",  "Kshobhini",  "Shanta (Peace)",          147.12f, 0f / 12f);
            AddSwara("re2", "Kumudvati",  "Karuna (Compassion)",     156.93f, 1f / 12f);
            AddSwara("Re2", "Chandovati", "Vira (Courage)",          165.51f, 2f / 12f);
            AddSwara("ga2", "Ranjani",    "Karuna (Melancholy)",     176.54f, 3f / 12f);
            AddSwara("Ga1", "Raktika",    "Shringara (Love)",        183.90f, 4f / 12f);
            AddSwara("ma1", "Krodha",     "Hasya / Bhakti",          196.16f, 5f / 12f);
            AddSwara("Ma1", "Vajrika",    "Adbhuta (Wonder)",        207.00f, 6f / 12f);
            AddSwara("Pa",  "Marjani",    "Shringara / Serenity",    220.68f, 7f / 12f);
            AddSwara("dha1","Kshiti",     "Karuna (Longing)",        235.29f, 8f / 12f);
            AddSwara("Dha2","Rakta",      "Vira (Heroism)",          248.27f, 9f / 12f);
            AddSwara("ni2", "Rohini",     "Karuna (Deep Pathos)",    264.82f, 10f / 12f);
            AddSwara("Ni1", "Ramya",      "Adbhuta (Transcendence)", 275.85f, 11f / 12f);
            AddSwara("Sa'", "Kshobhini*", "Shanta (Fulfillment)",    294.24f, 12f / 12f);
        }

        private void AddSwara(string swara, string shruti, string rasa, float hz, float norm)
        {
            _scale.Add(new SwaraEntry
            {
                swara = swara,
                shruti = shruti,
                navarasa = rasa,
                frequencyHz = hz,
                normalizedPos = norm
            });
        }

        public void ResolveAnchors()
        {
            if (baajStringTransform == null) baajStringTransform = FindChildRecursive(transform, "String_Baaj");
            if (jodaStringTransform == null) jodaStringTransform = FindChildRecursive(transform, "String_Joda");

            if (bridgePoint == null)
            {
                Transform found = FindChildRecursive(transform, "Ghudach_Bridge");
                if (found != null)
                {
                    var anchor = new GameObject("BridgeAnchor");
                    anchor.transform.SetParent(transform, false);
                    anchor.transform.position = GetObjectWorldCenter(found);
                    bridgePoint = anchor.transform;
                }
                else
                {
                    var anchor = new GameObject("BridgeAnchor");
                    anchor.transform.SetParent(transform, false);
                    anchor.transform.localPosition = new Vector3(0f, 0.145f, 0.036f);
                    bridgePoint = anchor.transform;
                }
            }

            if (nutPoint == null)
            {
                Transform found = FindChildRecursive(transform, "Meru_Nut");
                if (found != null)
                {
                    var anchor = new GameObject("NutAnchor");
                    anchor.transform.SetParent(transform, false);
                    anchor.transform.position = GetObjectWorldCenter(found);
                    nutPoint = anchor.transform;
                }
                else
                {
                    var anchor = new GameObject("NutAnchor");
                    anchor.transform.SetParent(transform, false);
                    anchor.transform.localPosition = new Vector3(0f, 0.62f, 0.020f);
                    nutPoint = anchor.transform;
                }
            }

            if (baajStringTransform != null && !_hasRestPositions)
            {
                _baajRestLocalPos = baajStringTransform.localPosition;
                if (jodaStringTransform != null) _jodaRestLocalPos = jodaStringTransform.localPosition;
                _hasRestPositions = true;
            }
        }

        private void EnsureSwaraMarkers()
        {
            if (_swaraMarkerRenderers.Count > 0 || bridgePoint == null || nutPoint == null) return;

            Transform markerContainer = transform.Find("SwaraMarkers");
            if (markerContainer == null)
            {
                var go = new GameObject("SwaraMarkers");
                go.transform.SetParent(transform, false);
                markerContainer = go.transform;
            }
            else
            {
                for (int i = markerContainer.childCount - 1; i >= 0; i--)
                {
                    DestroyImmediate(markerContainer.GetChild(i).gameObject);
                }
            }

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");
            Font labelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (labelFont == null) labelFont = Font.CreateDynamicFontFromOSFont("Helvetica", 22);

            for (int i = 0; i < _scale.Count; i++)
            {
                Vector3 worldPos = GetFingerboardWorldPos(_scale[i].normalizedPos);
                var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                marker.name = $"SwaraMarker_{_scale[i].swara}";
                marker.transform.SetParent(markerContainer, true);
                marker.transform.position = worldPos;
                marker.transform.rotation = transform.rotation;
                marker.transform.localScale = new Vector3(0.036f, 0.0022f, 0.036f);
                var col = marker.GetComponent<Collider>();
                SafeDestroy(col);

                var rend = marker.GetComponent<Renderer>();
                bool isPrimary = (i == 0 || i == 2 || i == 4 || i == 5 || i == 7 || i == 9 || i == 11 || i == 12);
                if (rend != null && litShader != null)
                {
                    var mat = new Material(litShader);
                    Color baseCol = isPrimary ? new Color(0.95f, 0.68f, 0.20f) : new Color(0.45f, 0.36f, 0.25f);
                    mat.color = baseCol;
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", baseCol * (isPrimary ? 0.55f : 0.15f));
                    }
                    rend.sharedMaterial = mat;
                    _swaraMarkerRenderers.Add(rend);
                }

                if (isPrimary && labelFont != null)
                {
                    Vector3 s = transform.localScale;
                    Vector3 invScale = new Vector3(
                        Mathf.Abs(s.x) > 1e-4f ? 1f / s.x : 1f,
                        Mathf.Abs(s.y) > 1e-4f ? 1f / s.y : 1f,
                        Mathf.Abs(s.z) > 1e-4f ? 1f / s.z : 1f
                    );
                    var lblCanvasGo = new GameObject($"SwaraLabel_{_scale[i].swara}");
                    lblCanvasGo.transform.SetParent(markerContainer, false);
                    lblCanvasGo.transform.position = worldPos + transform.right * 0.038f + transform.forward * 0.008f;
                    lblCanvasGo.transform.rotation = transform.rotation * Quaternion.Euler(0f, 180f, 0f);
                    lblCanvasGo.transform.localScale = invScale * 0.00062f;
                    var cv = lblCanvasGo.AddComponent<Canvas>();
                    cv.renderMode = RenderMode.WorldSpace;
                    cv.worldCamera = Camera.main;
                    var lblScaler = lblCanvasGo.AddComponent<CanvasScaler>();
                    lblScaler.dynamicPixelsPerUnit = 4f;
                    var cvRt = lblCanvasGo.GetComponent<RectTransform>();
                    cvRt.sizeDelta = new Vector2(76f, 36f);
                    var bg = lblCanvasGo.AddComponent<Image>();
                    bg.color = new Color(0.04f, 0.04f, 0.05f, 0.94f);

                    var txtGo = new GameObject("Text");
                    txtGo.transform.SetParent(lblCanvasGo.transform, false);
                    var txtRt = txtGo.AddComponent<RectTransform>();
                    txtRt.anchorMin = Vector2.zero;
                    txtRt.anchorMax = Vector2.one;
                    txtRt.offsetMin = Vector2.zero;
                    txtRt.offsetMax = Vector2.zero;
                    var t = txtGo.AddComponent<Text>();
                    t.font = labelFont;
                    t.fontSize = 23;
                    t.fontStyle = FontStyle.Bold;
                    t.alignment = TextAnchor.MiddleCenter;
                    t.color = (i == 0 || i == 7 || i == 12)
                        ? new Color(1.0f, 0.88f, 0.36f)
                        : new Color(0.95f, 0.98f, 1.0f);
                    t.text = _scale[i].swara;
                    var outline = txtGo.AddComponent<Outline>();
                    outline.effectColor = new Color(0f, 0f, 0f, 0.90f);
                    outline.effectDistance = new Vector2(1.1f, -1.1f);
                }
            }

            if (fingerIndicator == null)
            {
                Transform existing = transform.Find("LeftHandFingerGuide");
                if (existing != null)
                {
                    fingerIndicator = existing;
                }
                else
                {
                    var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sphere.name = "LeftHandFingerGuide";
                    sphere.transform.localScale = Vector3.one * 0.011f;
                    sphere.transform.SetParent(transform, true);
                    var col = sphere.GetComponent<Collider>();
                    SafeDestroy(col);
                    var rend = sphere.GetComponent<Renderer>();
                    if (rend != null && litShader != null)
                    {
                        var mat = new Material(litShader);
                        mat.color = new Color(0.25f, 0.92f, 0.85f);
                        if (mat.HasProperty("_EmissionColor"))
                        {
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", new Color(0.25f, 0.95f, 0.85f) * 1.4f);
                        }
                        rend.sharedMaterial = mat;
                    }
                    fingerIndicator = sphere.transform;
                }
            }
        }

        public Vector3 GetFingerboardWorldPos(float finger01)
        {
            if (_ribbonsReady)
            {
                Vector3 localPos = Vector3.Lerp(_baajNutLocal, _baajBridgeLocal, Mathf.Clamp(finger01, 0f, MaxFingerboardSpan01) * 0.55f);
                return transform.TransformPoint(localPos + new Vector3(0f, 0f, 0.004f));
            }
            if (nutPoint == null || bridgePoint == null) return transform.position;
            // Upper 55% of string length maps Mandra Sa..Madhya Sa, extending up to 88% down onto the coconut body
            Vector3 p = Vector3.Lerp(nutPoint.position, bridgePoint.position, Mathf.Clamp(finger01, 0f, MaxFingerboardSpan01) * 0.55f);
            return p + transform.forward * -0.012f;
        }

        private void CapturePedestalPoseIfUnset()
        {
            if (_hasPedestalPose) return;
            if (!shoulderRestMode && transform.position.sqrMagnitude > 0.001f)
            {
                _pedestalWorldPos = transform.position;
                _pedestalWorldRot = transform.rotation;
                _hasPedestalPose = true;
            }
        }

        public void SetPedestalPose(Vector3 worldPos, Quaternion worldRot)
        {
            _pedestalWorldPos = worldPos;
            _pedestalWorldRot = worldRot;
            _hasPedestalPose = true;
        }

        public void ToggleShoulderRestMode()
        {
            SetShoulderRestMode(!shoulderRestMode);
        }

        public void RecenterSeatedAnchor(Vector3 eyePos, Quaternion yawRot)
        {
            _seatedAnchorEye = eyePos;
            _seatedAnchorYaw = Quaternion.Euler(0f, yawRot.eulerAngles.y, 0f);
            _hasSeatedAnchor = true;
        }

        public void SetShoulderRestMode(bool enabled)
        {
            shoulderRestMode = enabled;
            if (shoulderRestMode)
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    RecenterSeatedAnchor(cam.transform.position, Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f));
                }
                ApplyPoseForHoldMode(true, SeatedAnchorEye, SeatedAnchorYaw, Time.time);
            }
            else
            {
                ApplyPoseForHoldMode(false, Vector3.zero, Quaternion.identity, Time.time);
            }
        }

        public void ApplyGrabMoveWorldPosition(Vector3 targetWorldPos)
        {
            if (shoulderRestMode)
            {
                Vector3 localOff = Quaternion.Inverse(SeatedAnchorYaw) * (targetWorldPos - SeatedAnchorEye);
                localOff.x = Mathf.Clamp(localOff.x, -0.45f, 0.38f);
                localOff.y = Mathf.Clamp(localOff.y, -0.68f, -0.08f);
                localOff.z = Mathf.Clamp(localOff.z, 0.20f, 0.75f);
                float blend = Application.isPlaying && Time.deltaTime > 0f ? Mathf.Clamp01(Time.deltaTime * 22f) : 1f;
                shoulderLocalOffset = Vector3.Lerp(shoulderLocalOffset, localOff, blend);
                ApplyPoseForHoldMode(true, SeatedAnchorEye, SeatedAnchorYaw, Time.time);
            }
            else
            {
                Vector3 clamped = new Vector3(
                    Mathf.Clamp(targetWorldPos.x, -0.65f, 0.65f),
                    Mathf.Clamp(targetWorldPos.y, 0.55f, 1.45f),
                    Mathf.Clamp(targetWorldPos.z, 0.18f, 0.88f)
                );
                _pedestalWorldPos = clamped;
                _hasPedestalPose = true;
                ApplyPoseForHoldMode(false, Vector3.zero, Quaternion.identity, Time.time);
            }
            UpdateMoveHandleTransform();
        }

        public void ResetDefaultChestOffset()
        {
            shoulderLocalOffset = DefaultShoulderLocalOffset;
            FreeMoveModeUnlocked = false;
            JoystickControlsRotation = false;
            CustomRotationEulerOffset = Vector3.zero;
            ActiveJoystickAxis = -1;
            GyroscopeEulerOffset = Vector3.zero;
            WristGyroEulerOffset = Vector3.zero;
            if (shoulderRestMode)
            {
                ApplyPoseForHoldMode(true, SeatedAnchorEye, SeatedAnchorYaw, Time.time);
            }
            else
            {
                ApplyPoseForHoldMode(false, Vector3.zero, Quaternion.identity, Time.time);
            }
            UpdateMoveHandleFeedback(false, false);
        }

        public void ApplyAxisJoystickDelta(int axis, float signedRate, float dt)
        {
            if (axis < 0 || axis > 2 || Mathf.Abs(signedRate) < 0.01f)
            {
                ActiveJoystickAxis = -1;
                UpdateGizmoAxisHighlights();
                return;
            }

            ActiveJoystickAxis = axis;
            if (JoystickControlsRotation)
            {
                Vector3 rot = CustomRotationEulerOffset;
                rot[axis] = Mathf.Clamp(rot[axis] + signedRate * 48f * dt, -42f, 42f);
                CustomRotationEulerOffset = rot;
            }
            else if (shoulderRestMode)
            {
                Vector3 off = shoulderLocalOffset;
                if (axis == 0) off.x = Mathf.Clamp(off.x + signedRate * 0.30f * dt, -0.48f, 0.42f);
                else if (axis == 1) off.y = Mathf.Clamp(off.y + signedRate * 0.30f * dt, -0.72f, -0.04f);
                else off.z = Mathf.Clamp(off.z + signedRate * 0.30f * dt, 0.18f, 0.80f);
                shoulderLocalOffset = off;
            }
            else
            {
                Vector3 p = _pedestalWorldPos;
                if (axis == 0) p.x = Mathf.Clamp(p.x + signedRate * 0.30f * dt, -0.65f, 0.65f);
                else if (axis == 1) p.y = Mathf.Clamp(p.y + signedRate * 0.30f * dt, 0.55f, 1.45f);
                else p.z = Mathf.Clamp(p.z + signedRate * 0.30f * dt, 0.18f, 0.88f);
                _pedestalWorldPos = p;
                _hasPedestalPose = true;
            }

            ApplyPoseForHoldMode(shoulderRestMode, SeatedAnchorEye, SeatedAnchorYaw, Time.time);
            UpdateMoveHandleTransform();
            UpdateGizmoAxisHighlights();
        }

        private void UpdateGizmoAxisHighlights()
        {
            SetGizmoRodHighlight(_axisRodXRend, new Color(1.0f, 0.30f, 0.30f), ActiveJoystickAxis == 0);
            SetGizmoRodHighlight(_axisRodYRend, new Color(0.22f, 0.95f, 0.48f), ActiveJoystickAxis == 1);
            SetGizmoRodHighlight(_axisRodZRend, new Color(0.22f, 0.85f, 1.0f), ActiveJoystickAxis == 2);
        }

        private static void SetGizmoRodHighlight(Renderer rend, Color baseCol, bool active)
        {
            if (rend == null || rend.sharedMaterial == null) return;
            rend.sharedMaterial.color = active ? Color.white : baseCol;
            if (rend.sharedMaterial.HasProperty("_EmissionColor"))
            {
                rend.sharedMaterial.SetColor("_EmissionColor", baseCol * (active ? 2.2f : 0.75f));
            }
        }

        public void UpdateMoveHandleFeedback(bool hovered, bool grabbed)
        {
            IsMoveHandleHovered = hovered;
            IsBeingMoved = grabbed;

            Color idleGold = new Color(0.96f, 0.72f, 0.22f);
            Color hoverCyan = new Color(0.28f, 0.94f, 0.98f);
            Color moveGreen = new Color(0.22f, 1.0f, 0.56f);
            Color c = grabbed ? moveGreen : (hovered ? hoverCyan : (FreeMoveModeUnlocked ? new Color(0.35f, 0.88f, 1.0f) : idleGold));

            if (_moveHandleOrb != null)
            {
                float s = grabbed ? 0.050f : (hovered ? 0.046f : 0.040f);
                _moveHandleOrb.localScale = Vector3.one * s;
            }
            if (_moveHandleOrbRend != null && _moveHandleOrbRend.sharedMaterial != null)
            {
                _moveHandleOrbRend.sharedMaterial.color = c;
                if (_moveHandleOrbRend.sharedMaterial.HasProperty("_EmissionColor"))
                {
                    _moveHandleOrbRend.sharedMaterial.SetColor("_EmissionColor", c * (grabbed ? 1.8f : (hovered ? 1.4f : 0.75f)));
                }
            }
            if (_moveHandleRingRend != null && _moveHandleRingRend.sharedMaterial != null)
            {
                _moveHandleRingRend.sharedMaterial.color = c;
                if (_moveHandleRingRend.sharedMaterial.HasProperty("_EmissionColor"))
                {
                    _moveHandleRingRend.sharedMaterial.SetColor("_EmissionColor", c * (grabbed ? 1.6f : 0.9f));
                }
            }
            if (_moveHandleBg != null)
            {
                _moveHandleBg.color = grabbed
                    ? new Color(0.06f, 0.28f, 0.16f, 0.94f)
                    : (hovered ? new Color(0.06f, 0.20f, 0.28f, 0.94f) : new Color(0.06f, 0.05f, 0.05f, 0.90f));
            }
            if (_moveHandleText != null)
            {
                _moveHandleText.text = grabbed
                    ? "MOVING RAVANHATTA\nRelease Pinch to Lock"
                    : (hovered
                        ? "READY TO MOVE\nPinch Thumb+Index & Drag"
                        : (JoystickControlsRotation
                            ? "3D TILT GIZMO\nUse X/Y/Z Joysticks"
                            : "3D MOVE GIZMO\nUse X/Y/Z Joysticks or Pinch"));
                _moveHandleText.color = grabbed ? new Color(0.60f, 1.0f, 0.74f) : new Color(1.0f, 0.92f, 0.65f);
            }
        }

        public void TriggerStringTouchPluck(float strength = 0.44f)
        {
            if (!Application.isPlaying) return;
            if (Time.time - _lastPluckTime < 0.11f) return;
            _lastPluckTime = Time.time;
            _touchPluckEnvelope = Mathf.Max(_touchPluckEnvelope, Mathf.Clamp(strength * 0.8f, 0.12f, 0.40f));
            _contactPulseTimer = 0.22f;
            if (_tapSource != null && _pluckNoteClip != null)
            {
                _tapSource.pitch = Mathf.Clamp(CurrentFrequencyHz / 220f, 0.45f, 2.2f);
                _tapSource.PlayOneShot(_pluckNoteClip, Mathf.Clamp01(strength * 0.72f));
            }
            else
            {
                TriggerFingerTapTick(0.22f);
            }
        }

        public void AdjustSimulatedGyroTilt(Vector3 deltaEuler)
        {
            Vector3 next = GyroscopeEulerOffset + deltaEuler;
            next.x = Mathf.Clamp(next.x, -30f, 30f);
            next.y = Mathf.Clamp(next.y, -45f, 45f);
            next.z = Mathf.Clamp(next.z, -30f, 30f);
            GyroscopeEulerOffset = next;
        }

        public void CalibrateLeftWristZero(Quaternion currentLeftControllerRot)
        {
            _leftWristZeroInv = Quaternion.Inverse(currentLeftControllerRot);
            _hasLeftWristZero = true;
            WristGyroEulerOffset = Vector3.zero;
        }

        public void CalibrateChestOffset(Vector3 viewerEyePos, Quaternion viewerYawRot, Vector3 worldLeftPalm, Vector3 worldRightPalm)
        {
            RecenterSeatedAnchor(viewerEyePos, viewerYawRot);
            Vector3 midHand = (worldLeftPalm + worldRightPalm) * 0.5f;
            Vector3 invRight = Quaternion.Inverse(viewerYawRot) * (worldRightPalm - viewerEyePos);
            Vector3 invMid = Quaternion.Inverse(viewerYawRot) * (midHand - viewerEyePos);
            shoulderLocalOffset = new Vector3(
                Mathf.Clamp((invRight.x - 0.14f + invMid.x) * 0.5f, -0.18f, 0.08f),
                Mathf.Clamp(invRight.y - 0.06f, -0.48f, -0.24f),
                Mathf.Clamp(invRight.z + 0.02f, 0.28f, 0.48f)
            );
        }

        public void ClearWristGyroTilt()
        {
            WristGyroEulerOffset = Vector3.zero;
        }

        public void SetWristGyroTilt(Quaternion leftControllerRot)
        {
            Quaternion relativeRot = _hasLeftWristZero ? (_leftWristZeroInv * leftControllerRot) : leftControllerRot;
            Vector3 euler = relativeRot.eulerAngles;
            float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, euler.x) * 0.45f, -18f, 18f);
            float roll = Mathf.Clamp(Mathf.DeltaAngle(0f, euler.z) * 0.45f, -20f, 20f);
            float blend = Application.isPlaying && Time.deltaTime > 0f ? Mathf.Clamp01(Time.deltaTime * 12f) : 1f;
            WristGyroEulerOffset = Vector3.Lerp(WristGyroEulerOffset, new Vector3(pitch, 0f, roll), blend);
        }

        public void ApplyPoseForHoldMode(bool shoulderMode, Vector3 viewerEyePos, Quaternion viewerYawRot, float simTimeSec)
        {
            shoulderRestMode = shoulderMode;
            if (shoulderMode)
            {
                // Brace Katori coconut cavity close at natural chest reach with Dandi comfortably upright-diagonal
                Vector3 shoulderAnchor = viewerEyePos + viewerYawRot * shoulderLocalOffset;
                Vector3 neckDir = (viewerYawRot * new Vector3(-0.50f, 0.84f, 0.20f)).normalized;
                Vector3 desiredLook = (viewerYawRot * new Vector3(0.28f, 0.24f, -0.93f)).normalized;
                Vector3 faceDir = Vector3.ProjectOnPlane(desiredLook, neckDir).normalized;
                Quaternion baseHoldRot = Quaternion.LookRotation(faceDir, neckDir);
                transform.position = shoulderAnchor;
                transform.rotation = baseHoldRot * Quaternion.Euler(CustomRotationEulerOffset + GyroscopeEulerOffset + WristGyroEulerOffset);
            }
            else
            {
                transform.position = _pedestalWorldPos;
                transform.rotation = _pedestalWorldRot * Quaternion.Euler(CustomRotationEulerOffset + GyroscopeEulerOffset + WristGyroEulerOffset);
            }

            if (_shoulderRestPad != null)
            {
                _shoulderRestPad.gameObject.SetActive(shoulderMode);
            }

            ToggleStandObjectsVisibility(!shoulderMode);
        }

        private static void ToggleStandObjectsVisibility(bool visible)
        {
            GameObject stand = GameObject.Find("SandstoneStand");
            if (stand != null)
            {
                foreach (Renderer r in stand.GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
            }
            GameObject cushion = GameObject.Find("VelvetCushion");
            if (cushion != null)
            {
                foreach (Renderer r in cushion.GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
            }
        }

        private void EnsureTouchAndShoulderVisuals()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");

            if (_fingerContactRing == null && fingerIndicator != null)
            {
                Transform existingRing = transform.Find("FingerContactRing");
                if (existingRing != null)
                {
                    _fingerContactRing = existingRing;
                }
                else
                {
                    var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    ring.name = "FingerContactRing";
                    ring.transform.SetParent(transform, false);
                    ring.transform.position = fingerIndicator.position;
                    ring.transform.rotation = transform.rotation * Quaternion.Euler(90f, 0f, 0f);
                    ring.transform.localScale = new Vector3(0.036f, 0.0014f, 0.036f);
                    SafeDestroy(ring.GetComponent<Collider>());
                    _fingerContactRing = ring.transform;
                }
                _fingerContactRingRend = _fingerContactRing.GetComponent<Renderer>();
                if (_fingerContactRingRend != null && litShader != null)
                {
                    var mat = new Material(litShader);
                    Color col = new Color(0.25f, 0.95f, 0.85f);
                    mat.color = col;
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", col * 1.3f);
                    }
                    _fingerContactRingRend.sharedMaterial = mat;
                }
            }

            if (_shoulderRestPad == null)
            {
                Transform existingPad = transform.Find("ShoulderRestPad");
                if (existingPad != null)
                {
                    _shoulderRestPad = existingPad;
                }
                else
                {
                    var pad = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    pad.name = "ShoulderRestPad";
                    pad.transform.SetParent(transform, false);
                    pad.transform.localPosition = new Vector3(0f, 0.10f, -0.06f);
                    pad.transform.localScale = new Vector3(0.11f, 0.08f, 0.035f);
                    SafeDestroy(pad.GetComponent<Collider>());
                    var r = pad.GetComponent<Renderer>();
                    if (r != null && litShader != null)
                    {
                        var mat = new Material(litShader);
                        Color padCol = new Color(0.75f, 0.22f, 0.14f);
                        mat.color = padCol;
                        if (mat.HasProperty("_EmissionColor"))
                        {
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", padCol * 0.35f);
                        }
                        r.sharedMaterial = mat;
                    }
                    _shoulderRestPad = pad.transform;
                }
            }
            _shoulderRestPad.gameObject.SetActive(shoulderRestMode);

            if (_rosinSparkleGlow == null)
            {
                Transform existingGlow = transform.Find("RosinContactGlow");
                if (existingGlow != null)
                {
                    _rosinSparkleGlow = existingGlow;
                }
                else
                {
                    var sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sp.name = "RosinContactGlow";
                    sp.transform.SetParent(transform, false);
                    sp.transform.localPosition = _baajBridgeLocal;
                    sp.transform.localScale = Vector3.one * 0.008f;
                    SafeDestroy(sp.GetComponent<Collider>());
                    var r = sp.GetComponent<Renderer>();
                    if (r != null && litShader != null)
                    {
                        var mat = new Material(litShader);
                        Color c = new Color(1.0f, 0.92f, 0.65f);
                        mat.color = c;
                        if (mat.HasProperty("_EmissionColor"))
                        {
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", c * 1.8f);
                        }
                        r.sharedMaterial = mat;
                    }
                    _rosinSparkleGlow = sp.transform;
                }
            }

            EnsureMoveHandleVisual(litShader);
        }

        private void EnsureMoveHandleVisual(Shader litShader)
        {
            if (_moveHandleRoot == null)
            {
                Transform existing = transform.Find("MoveHandleRoot");
                if (existing != null) SafeDestroy(existing.gameObject);

                Vector3 s = transform.localScale;
                Vector3 invScale = new Vector3(
                    Mathf.Abs(s.x) > 1e-4f ? 1f / s.x : 1f,
                    Mathf.Abs(s.y) > 1e-4f ? 1f / s.y : 1f,
                    Mathf.Abs(s.z) > 1e-4f ? 1f / s.z : 1f
                );

                var rootGo = new GameObject("MoveHandleRoot");
                rootGo.transform.SetParent(transform, false);
                rootGo.transform.localScale = invScale;
                _moveHandleRoot = rootGo.transform;

                var orbGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orbGo.name = "MoveOrb";
                orbGo.transform.SetParent(_moveHandleRoot, false);
                orbGo.transform.localScale = Vector3.one * 0.032f;
                SafeDestroy(orbGo.GetComponent<Collider>());
                _moveHandleOrb = orbGo.transform;
                _moveHandleOrbRend = orbGo.GetComponent<Renderer>();

                var ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ringGo.name = "MoveRing";
                ringGo.transform.SetParent(_moveHandleRoot, false);
                ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ringGo.transform.localScale = new Vector3(0.050f, 0.0016f, 0.050f);
                SafeDestroy(ringGo.GetComponent<Collider>());
                _moveHandleRing = ringGo.transform;
                _moveHandleRingRend = ringGo.GetComponent<Renderer>();

                _axisRodXRend = BuildGizmoAxisArm(_moveHandleRoot, "GizmoX", Vector3.right, new Color(1.0f, 0.30f, 0.30f), litShader);
                _axisRodYRend = BuildGizmoAxisArm(_moveHandleRoot, "GizmoY", Vector3.up, new Color(0.22f, 0.95f, 0.48f), litShader);
                _axisRodZRend = BuildGizmoAxisArm(_moveHandleRoot, "GizmoZ", Vector3.forward, new Color(0.22f, 0.85f, 1.0f), litShader);

                Color gold = new Color(0.96f, 0.72f, 0.22f);
                if (litShader != null)
                {
                    if (_moveHandleOrbRend != null)
                    {
                        var mat = new Material(litShader) { color = gold };
                        if (mat.HasProperty("_EmissionColor"))
                        {
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", gold * 0.75f);
                        }
                        _moveHandleOrbRend.sharedMaterial = mat;
                    }
                    if (_moveHandleRingRend != null)
                    {
                        var matR = new Material(litShader) { color = new Color(1.0f, 0.84f, 0.35f) };
                        if (matR.HasProperty("_EmissionColor"))
                        {
                            matR.EnableKeyword("_EMISSION");
                            matR.SetColor("_EmissionColor", gold * 0.9f);
                        }
                        _moveHandleRingRend.sharedMaterial = matR;
                    }
                }

                var canvasGo = new GameObject("MoveHandleLabelCanvas");
                canvasGo.transform.SetParent(_moveHandleRoot, false);
                canvasGo.transform.localPosition = new Vector3(0f, -0.050f, 0f);
                canvasGo.transform.localScale = Vector3.one * 0.00056f;
                var cv = canvasGo.AddComponent<Canvas>();
                cv.renderMode = RenderMode.WorldSpace;
                cv.worldCamera = Camera.main;
                var moveScaler = canvasGo.AddComponent<CanvasScaler>();
                moveScaler.dynamicPixelsPerUnit = 4f;
                var rt = canvasGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(228f, 52f);
                _moveHandleBg = canvasGo.AddComponent<Image>();
                _moveHandleBg.color = new Color(0.04f, 0.04f, 0.05f, 0.95f);
                _moveHandleCanvas = canvasGo.transform;

                Font labelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (labelFont == null) labelFont = Font.CreateDynamicFontFromOSFont("Helvetica", 20);
                var txtGo = new GameObject("Label");
                txtGo.transform.SetParent(canvasGo.transform, false);
                var txtRt = txtGo.AddComponent<RectTransform>();
                txtRt.anchorMin = Vector2.zero;
                txtRt.anchorMax = Vector2.one;
                txtRt.offsetMin = new Vector2(6f, 4f);
                txtRt.offsetMax = new Vector2(-6f, -4f);
                _moveHandleText = txtGo.AddComponent<Text>();
                _moveHandleText.font = labelFont;
                _moveHandleText.fontSize = 16;
                _moveHandleText.fontStyle = FontStyle.Bold;
                _moveHandleText.alignment = TextAnchor.MiddleCenter;
                _moveHandleText.color = new Color(1.0f, 0.92f, 0.65f);
                _moveHandleText.text = "3D MOVE GIZMO\nUse X/Y/Z Joysticks or Pinch";
                var txtOutline = txtGo.AddComponent<Outline>();
                txtOutline.effectColor = new Color(0f, 0f, 0f, 0.90f);
                txtOutline.effectDistance = new Vector2(1.1f, -1.1f);
            }

            UpdateMoveHandleTransform();
        }

        private static Renderer BuildGizmoAxisArm(Transform parent, string name, Vector3 axisDir, Color col, Shader litShader)
        {
            var armGo = new GameObject(name);
            armGo.transform.SetParent(parent, false);

            Material mat = null;
            if (litShader != null)
            {
                mat = new Material(litShader) { color = col };
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", col * 0.75f);
                }
            }

            var rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rod.name = $"{name}_Stem";
            rod.transform.SetParent(armGo.transform, false);
            rod.transform.localPosition = axisDir * 0.036f;
            rod.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axisDir);
            rod.transform.localScale = new Vector3(0.0045f, 0.018f, 0.0045f);
            SafeDestroy(rod.GetComponent<Collider>());
            var rodRend = rod.GetComponent<Renderer>();
            if (rodRend != null && mat != null) rodRend.sharedMaterial = mat;

            var tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tip.name = $"{name}_Tip";
            tip.transform.SetParent(armGo.transform, false);
            tip.transform.localPosition = axisDir * 0.058f;
            tip.transform.localScale = Vector3.one * 0.011f;
            SafeDestroy(tip.GetComponent<Collider>());
            var tipRend = tip.GetComponent<Renderer>();
            if (tipRend != null && mat != null) tipRend.sharedMaterial = mat;

            return tipRend;
        }

        private void UpdateMoveHandleTransform()
        {
            if (_moveHandleRoot == null) return;
            _moveHandleRoot.position = transform.position + transform.up * 0.155f + transform.right * 0.120f + transform.forward * 0.038f;
            _moveHandleRoot.rotation = SeatedAnchorYaw;
            Camera cam = Camera.main;
            if (cam != null)
            {
                if (_moveHandleCanvas != null)
                {
                    Vector3 toLabel = _moveHandleCanvas.position - cam.transform.position;
                    if (toLabel.sqrMagnitude > 0.0001f)
                    {
                        _moveHandleCanvas.rotation = Quaternion.LookRotation(toLabel.normalized, Vector3.up);
                    }
                }
                if (_moveHandleRing != null)
                {
                    Vector3 toRing = _moveHandleRing.position - cam.transform.position;
                    if (toRing.sqrMagnitude > 0.0001f)
                    {
                        _moveHandleRing.rotation = Quaternion.LookRotation(toRing.normalized, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
                    }
                }
            }
        }

        public void SetFingerTouchProximity(float proximity01)
        {
            FingerProximity01 = Mathf.Clamp01(proximity01);
            if (!_wasFingerTouchingString && FingerProximity01 >= 0.72f)
            {
                _wasFingerTouchingString = true;
                TriggerStringTouchPluck(0.45f);
            }
            else if (FingerProximity01 <= 0.52f)
            {
                _wasFingerTouchingString = false;
            }

            if (_fingerContactRing != null)
            {
                float pulse01 = Mathf.Clamp01(_contactPulseTimer / 0.22f);
                float ringDiameter = Mathf.Lerp(0.034f, 0.018f, FingerProximity01) + 0.010f * pulse01;
                _fingerContactRing.localScale = new Vector3(ringDiameter, 0.0014f, ringDiameter);
            }
            if (_fingerContactRingRend != null && _fingerContactRingRend.sharedMaterial != null)
            {
                Color hoverAmber = new Color(0.96f, 0.65f, 0.20f);
                Color contactCyan = new Color(0.25f, 0.96f, 0.88f);
                Color c = Color.Lerp(hoverAmber, contactCyan, FingerProximity01);
                _fingerContactRingRend.sharedMaterial.color = c;
                if (_fingerContactRingRend.sharedMaterial.HasProperty("_EmissionColor"))
                {
                    _fingerContactRingRend.sharedMaterial.SetColor("_EmissionColor", c * Mathf.Lerp(0.6f, 1.8f, FingerProximity01));
                }
            }
        }

        public void TriggerFingerTapTick(float volume = 0.22f)
        {
            if (!Application.isPlaying || _tapSource == null || _woodTapClip == null) return;
            if (Time.time - _lastTapTriggerTime < 0.06f) return;
            _lastTapTriggerTime = Time.time;
            _tapSource.pitch = UnityEngine.Random.Range(0.92f, 1.12f);
            _tapSource.PlayOneShot(_woodTapClip, Mathf.Clamp01(volume));
        }

        private void EnsureVibratingStringRenderers()
        {
            Transform existingRoot = transform.Find("VibratingStringRibbons");
            if (existingRoot != null)
            {
                SafeDestroy(existingRoot.gameObject);
            }
            _tarabRibbons.Clear();

            var root = new GameObject("VibratingStringRibbons");
            root.transform.SetParent(transform, false);

            if (baajStringTransform != null)
            {
                ComputeStringEndpointsLocal(baajStringTransform, out _baajNutLocal, out _baajBridgeLocal);
                var mr = baajStringTransform.GetComponent<Renderer>();
                if (mr != null) mr.enabled = false;
            }
            else if (nutPoint != null && bridgePoint != null)
            {
                _baajNutLocal = transform.InverseTransformPoint(nutPoint.position);
                _baajBridgeLocal = transform.InverseTransformPoint(bridgePoint.position);
            }

            if (jodaStringTransform != null)
            {
                ComputeStringEndpointsLocal(jodaStringTransform, out _jodaNutLocal, out _jodaBridgeLocal);
                var mr = jodaStringTransform.GetComponent<Renderer>();
                if (mr != null) mr.enabled = false;
            }
            else
            {
                _jodaNutLocal = _baajNutLocal + new Vector3(-0.016f, 0f, 0f);
                _jodaBridgeLocal = _baajBridgeLocal + new Vector3(-0.016f, 0f, 0f);
            }

            Color coreSteel = new Color(0.94f, 0.95f, 0.98f, 1.0f);
            Color blurSteel = new Color(0.85f, 0.90f, 0.96f, 0.38f);
            Color droneSteel = new Color(0.88f, 0.85f, 0.78f, 0.95f);
            Color tarabSteel = new Color(0.82f, 0.86f, 0.92f, 0.85f);

            _baajCoreLine = CreateWaveLineRenderer(root.transform, "BaajCoreStrand", 0.0024f, 28, coreSteel);
            _baajBlurLineA = CreateWaveLineRenderer(root.transform, "BaajBlurStrandA", 0.0018f, 28, blurSteel);
            _baajBlurLineB = CreateWaveLineRenderer(root.transform, "BaajBlurStrandB", 0.0018f, 28, blurSteel);
            _jodaWaveLine = CreateWaveLineRenderer(root.transform, "JodaWaveStrand", 0.0022f, 24, droneSteel);

            for (int i = 1; i <= 9; i++)
            {
                Transform tTr = FindChildRecursive(transform, $"String_Tarab_{i}");
                if (tTr == null) continue;
                ComputeStringEndpointsLocal(tTr, out Vector3 upperLocal, out Vector3 lowerLocal);
                var mr = tTr.GetComponent<Renderer>();
                if (mr != null) mr.enabled = false;
                var lr = CreateWaveLineRenderer(root.transform, $"TarabWaveStrand_{i}", 0.0012f, 16, tarabSteel);
                _tarabRibbons.Add(new TarabRibbonData
                {
                    line = lr,
                    startLocal = upperLocal,
                    endLocal = lowerLocal,
                    points = new Vector3[16]
                });
            }

            _ribbonsReady = _baajCoreLine != null;
            AnimateStrings(0f);
        }

        private void ComputeStringEndpointsLocal(Transform strTransform, out Vector3 upperLocal, out Vector3 lowerLocal)
        {
            var mf = strTransform.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable)
            {
                Vector3[] verts = mf.sharedMesh.vertices;
                if (verts != null && verts.Length >= 4)
                {
                    float minY = float.MaxValue;
                    float maxY = float.MinValue;
                    Vector3[] localVerts = new Vector3[verts.Length];
                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 lv = transform.InverseTransformPoint(strTransform.TransformPoint(verts[i]));
                        localVerts[i] = lv;
                        if (lv.y < minY) minY = lv.y;
                        if (lv.y > maxY) maxY = lv.y;
                    }

                    Vector3 sumTop = Vector3.zero;
                    int cntTop = 0;
                    Vector3 sumBot = Vector3.zero;
                    int cntBot = 0;
                    for (int i = 0; i < localVerts.Length; i++)
                    {
                        if (localVerts[i].y >= maxY - 0.012f)
                        {
                            sumTop += localVerts[i];
                            cntTop++;
                        }
                        if (localVerts[i].y <= minY + 0.012f)
                        {
                            sumBot += localVerts[i];
                            cntBot++;
                        }
                    }

                    upperLocal = cntTop > 0 ? sumTop / cntTop : localVerts[0];
                    lowerLocal = cntBot > 0 ? sumBot / cntBot : localVerts[localVerts.Length - 1];
                    return;
                }
            }

            var rend = strTransform.GetComponent<Renderer>();
            if (rend != null)
            {
                Bounds b = rend.bounds;
                Vector3 topWorld = b.center + transform.up * b.extents.y;
                Vector3 botWorld = b.center - transform.up * b.extents.y;
                upperLocal = transform.InverseTransformPoint(topWorld);
                lowerLocal = transform.InverseTransformPoint(botWorld);
                return;
            }

            upperLocal = new Vector3(0f, 0.62f, 0.022f);
            lowerLocal = new Vector3(0f, 0.145f, 0.041f);
        }

        private static LineRenderer CreateWaveLineRenderer(Transform parent, string name, float width, int count, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = count;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.numCapVertices = 2;
            lr.startColor = color;
            lr.endColor = color;
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh != null)
            {
                var mat = new Material(sh);
                mat.color = color;
                lr.sharedMaterial = mat;
            }
            return lr;
        }

        private void StartGyroReceiver()
        {
            if (!Application.isPlaying || !useExternalGyroscope || _gyroUdp != null) return;
            try
            {
                _gyroUdp = new UdpClient(gyroUdpPort);
                _gyroUdp.Client.Blocking = false;
            }
            catch
            {
                _gyroUdp = null;
            }
        }

        private void PollGyroReceiver()
        {
            if (!useExternalGyroscope || _gyroUdp == null) return;
            try
            {
                while (_gyroUdp.Available > 0)
                {
                    IPEndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                    byte[] bytes = _gyroUdp.Receive(ref ep);
                    string msg = Encoding.UTF8.GetString(bytes).Trim();
                    string[] parts = msg.Split(',');
                    if (parts.Length >= 3 &&
                        float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float p) &&
                        float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) &&
                        float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float r))
                    {
                        GyroscopeEulerOffset = new Vector3(
                            Mathf.Clamp(p, -35f, 35f),
                            Mathf.Clamp(y, -45f, 45f),
                            Mathf.Clamp(r, -35f, 35f)
                        );
                        _lastGyroPacketTime = Time.time;
                    }
                }
            }
            catch
            {
                // Ignore transient socket polling errors
            }
        }

        private void CloseGyroReceiver()
        {
            if (_gyroUdp != null)
            {
                try { _gyroUdp.Close(); } catch { }
                _gyroUdp = null;
            }
        }

        private void SetupAudioLayers()
        {
            _baajSource = CreateChildAudioSource("Baaj_MelodyAudio", true, 0.85f);
            _baajFilter = _baajSource.gameObject.GetComponent<AudioLowPassFilter>();
            if (_baajFilter == null) _baajFilter = _baajSource.gameObject.AddComponent<AudioLowPassFilter>();
            _baajFilter.cutoffFrequency = 3200f;
            _baajFilter.lowpassResonanceQ = 1.05f;

            _droneSource = CreateChildAudioSource("Joda_DroneAudio", true, 0.4f);
            _tarabSource = CreateChildAudioSource("Tarab_SympatheticAudio", true, 0.35f);
            _tapSource = CreateChildAudioSource("FingerTapAudio", false, 0.75f);
            _rosinSource = CreateChildAudioSource("Rosin_FrictionAudio", true, 0f);
            _rosinSource.clip = BuildRosinFrictionClip();
            _rosinSource.Play();
            _woodTapClip = BuildWoodTapClip();
            _pluckNoteClip = BuildPluckNoteClip();

            LoadActiveSoundBank();
        }

        private static AudioClip BuildRosinFrictionClip()
        {
            const int sampleRate = 22050;
            int samples = sampleRate * 2;
            float[] data = new float[samples];
            var rng = new System.Random(1337);
            float lp = 0f;
            float prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Soft organic rosined horsehair micro-grain matched to Option 1 Bhopa timbre
                lp = Mathf.Lerp(lp, white, 0.17f);
                float bp = lp - prev * 0.84f;
                prev = lp;
                float t = (float)i / samples;
                float fade = Mathf.Min(1f, t * 25f) * Mathf.Min(1f, (1f - t) * 25f);
                data[i] = bp * fade * 0.20f;
            }
            var clip = AudioClip.Create("RosinBowFriction", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildWoodTapClip()
        {
            const int sampleRate = 44100;
            int samples = (int)(sampleRate * 0.038f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 95f) * Mathf.Clamp01(t * 420f);
                float body = 0.65f * Mathf.Sin(2f * Mathf.PI * 420f * t)
                           + 0.35f * Mathf.Sin(2f * Mathf.PI * 880f * t)
                           + 0.18f * Mathf.Sin(2f * Mathf.PI * 1540f * t);
                data[i] = body * env * 0.35f;
            }
            var clip = AudioClip.Create("WoodFingerTap", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildPluckNoteClip()
        {
            const int sampleRate = 44100;
            int samples = (int)(sampleRate * 0.165f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float atk = Mathf.Clamp01(t * 260f);
                float env = Mathf.Exp(-t * 24f) * atk;
                float s = 0.68f * Mathf.Sin(2f * Mathf.PI * 220f * t)
                        + 0.34f * Mathf.Sin(2f * Mathf.PI * 440f * t) * Mathf.Exp(-t * 14f)
                        + 0.16f * Mathf.Sin(2f * Mathf.PI * 660f * t) * Mathf.Exp(-t * 22f)
                        + 0.08f * Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-t * 32f);
                data[i] = s * env * 0.42f;
            }
            var clip = AudioClip.Create("StringTouchPluck", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void ToggleSoundBank()
        {
            useViolinSound = !useViolinSound;
            LoadActiveSoundBank();
            UpdatePitchFromFinger(CurrentFinger01);
        }

        private void LoadActiveSoundBank()
        {
            if (_baajSource == null || _droneSource == null || _tarabSource == null) return;

            BuildMultiSampleBank();

            string mandraPath = useViolinSound ? "BhopaRavanhattaAudio/Bhopa_Drone_SaPa_147Hz" : "RavanhattaAudio/Sa_Mandra_147Hz";
            string madhyaPath = useViolinSound ? "BhopaRavanhattaAudio/Bhopa_Tarab_Shimmer_294Hz" : "RavanhattaAudio/Sa_Madhya_294Hz";

            AudioClip mandraSaRaw = Resources.Load<AudioClip>(mandraPath);
            if (useViolinSound && mandraSaRaw == null) mandraSaRaw = Resources.Load<AudioClip>("BhopaRavanhattaAudio/Bhopa_D3_Sa_147Hz");
            AudioClip madhyaSaRaw = Resources.Load<AudioClip>(madhyaPath);
            if (useViolinSound && madhyaSaRaw == null) madhyaSaRaw = Resources.Load<AudioClip>("BhopaRavanhattaAudio/Bhopa_D4_Sa_294Hz");

            _activeSampleIndex = -1;
            _baajSource.clip = null;
            SelectClosestBaajSample(CurrentFrequencyHz);
            _baajSource.volume = 0f;
            if (_baajSource.clip != null && !_baajSource.isPlaying)
            {
                _baajSource.Play();
            }

            AudioClip droneLoop = BuildSeamlessLoopClip(mandraSaRaw, 147.12f, useViolinSound ? "BhopaDrone_147Hz" : "DroneLoop_147Hz");
            _droneSource.clip = droneLoop;
            _droneSource.volume = 0f;
            _droneSource.Play();

            AudioClip tarabSourceRaw = madhyaSaRaw;
            if (tarabSourceRaw == null) tarabSourceRaw = mandraSaRaw;
            AudioClip tarabLoop = BuildSeamlessLoopClip(tarabSourceRaw, 294.24f, useViolinSound ? "BhopaTarab_294Hz" : "TarabLoop_294Hz");
            _tarabSource.clip = tarabLoop;
            _tarabSource.volume = 0f;
            _tarabSource.Play();
        }

        private void BuildMultiSampleBank()
        {
            _sampleBank.Clear();
            if (useViolinSound)
            {
                AddSampleEntry("Bhopa_G2_98Hz",       "BhopaRavanhattaAudio/Bhopa_G2_98Hz",       97.92f);
                AddSampleEntry("Bhopa_A2_110Hz",      "BhopaRavanhattaAudio/Bhopa_A2_110Hz",     110.14f);
                AddSampleEntry("Bhopa_C3_131Hz",      "BhopaRavanhattaAudio/Bhopa_C3_131Hz",     131.08f);
                AddSampleEntry("Bhopa_D3_Sa_147Hz",   "BhopaRavanhattaAudio/Bhopa_D3_Sa_147Hz",  147.12f);
                AddSampleEntry("Bhopa_E3_Re_165Hz",   "BhopaRavanhattaAudio/Bhopa_E3_Re_165Hz",  165.34f);
                AddSampleEntry("Bhopa_F3_ga_177Hz",   "BhopaRavanhattaAudio/Bhopa_F3_ga_177Hz",  176.54f);
                AddSampleEntry("Bhopa_Fs3_Ga_184Hz",  "BhopaRavanhattaAudio/Bhopa_Fs3_Ga_184Hz", 183.90f);
                AddSampleEntry("Bhopa_G3_Ma_196Hz",   "BhopaRavanhattaAudio/Bhopa_G3_Ma_196Hz",  196.16f);
                AddSampleEntry("Bhopa_A3_Pa_220Hz",   "BhopaRavanhattaAudio/Bhopa_A3_Pa_220Hz",  220.68f);
                AddSampleEntry("Bhopa_Bb3_DhaK_234Hz","BhopaRavanhattaAudio/Bhopa_Bb3_DhaK_234Hz",233.80f);
                AddSampleEntry("Bhopa_Cs4_Ni_277Hz",  "BhopaRavanhattaAudio/Bhopa_Cs4_Ni_277Hz", 277.18f);
                AddSampleEntry("Bhopa_D4_Sa_294Hz",   "BhopaRavanhattaAudio/Bhopa_D4_Sa_294Hz",  294.24f);
                AddSampleEntry("Bhopa_F4_GaK_349Hz",  "BhopaRavanhattaAudio/Bhopa_F4_GaK_349Hz", 349.23f);
            }
            else
            {
                AddSampleEntry("Sa_AtiMandra_73Hz",  "RavanhattaAudio/Sa_AtiMandra_73Hz",   73.50f);
                AddSampleEntry("ma1_AtiMandra_98Hz", "RavanhattaAudio/ma1_AtiMandra_98Hz",  97.92f);
                AddSampleEntry("Pa_AtiMandra_110Hz", "RavanhattaAudio/Pa_AtiMandra_110Hz", 110.14f);
                AddSampleEntry("ni2_AtiMandra_132Hz","RavanhattaAudio/ni2_AtiMandra_132Hz",131.08f);
                AddSampleEntry("Sa_Mandra_147Hz",    "RavanhattaAudio/Sa_Mandra_147Hz",    147.12f);
                AddSampleEntry("Pa_Mandra_165Hz",    "RavanhattaAudio/Pa_Mandra_165Hz",    165.34f);
                AddSampleEntry("ga2_Mandra_177Hz",   "RavanhattaAudio/ga2_Mandra_177Hz",   176.54f);
                AddSampleEntry("Ga1_Mandra_184Hz",   "RavanhattaAudio/Ga1_Mandra_184Hz",   183.90f);
                AddSampleEntry("Sa_Madhya_294Hz",    "RavanhattaAudio/Sa_Madhya_294Hz",    294.24f);
            }
        }

        private void AddSampleEntry(string displayName, string resourceName, float baseHz)
        {
            AudioClip raw = Resources.Load<AudioClip>(resourceName);
            AudioClip loop = BuildSeamlessLoopClip(raw, baseHz, $"BaajLoop_{displayName}");
            _sampleBank.Add(new SampleBankEntry
            {
                displayName = displayName,
                resourceName = resourceName,
                baseHz = baseHz,
                loopClip = loop
            });
        }

        private void SelectClosestBaajSample(float targetHz)
        {
            if (_sampleBank.Count == 0) return;

            float safeHz = Mathf.Max(40f, targetHz);
            int bestIdx = 0;
            float bestCents = float.MaxValue;
            for (int i = 0; i < _sampleBank.Count; i++)
            {
                float cents = Mathf.Abs(1200f * Mathf.Log(safeHz / _sampleBank[i].baseHz, 2f));
                if (cents < bestCents)
                {
                    bestCents = cents;
                    bestIdx = i;
                }
            }

            if (_activeSampleIndex >= 0 && _activeSampleIndex < _sampleBank.Count && bestIdx != _activeSampleIndex)
            {
                float currentCents = Mathf.Abs(1200f * Mathf.Log(safeHz / _sampleBank[_activeSampleIndex].baseHz, 2f));
                // 45-cent hysteresis window prevents sample-switching clicks during Andolan vibrato
                if (currentCents <= bestCents + 45f)
                {
                    return;
                }
            }

            if (bestIdx == _activeSampleIndex && (_baajSource == null || _baajSource.clip != null)) return;

            SampleBankEntry chosen = _sampleBank[bestIdx];
            _activeSampleIndex = bestIdx;
            _baajClipBaseHz = chosen.baseHz;
            ActiveSampleClipName = chosen.displayName;

            if (_baajSource != null && chosen.loopClip != null && _baajSource.clip != chosen.loopClip)
            {
                float normPhase = 0f;
                if (_baajSource.clip != null && _baajSource.clip.samples > 0)
                {
                    int prevSamples = _baajSource.timeSamples;
                    normPhase = (float)(prevSamples % _baajSource.clip.samples) / _baajSource.clip.samples;
                }
                int newSampleTime = Mathf.Clamp(Mathf.RoundToInt(normPhase * chosen.loopClip.samples), 0, Mathf.Max(0, chosen.loopClip.samples - 1));
                _baajSource.clip = chosen.loopClip;
                _baajSource.timeSamples = newSampleTime;
                if (!_baajSource.isPlaying)
                {
                    _baajSource.Play();
                }
            }
        }

        private AudioSource CreateChildAudioSource(string childName, bool loop, float spatialBlend)
        {
            Transform existing = transform.Find(childName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(childName);
            if (existing == null) go.transform.SetParent(transform, false);
            go.transform.position = bridgePoint != null ? bridgePoint.position : transform.position;

            var src = go.GetComponent<AudioSource>();
            if (src == null) src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = spatialBlend;
            src.minDistance = 0.35f;
            src.maxDistance = 8.0f;
            return src;
        }

        private static AudioClip BuildSeamlessLoopClip(AudioClip source, float fallbackHz, string clipName)
        {
            const int sampleRate = 44100;
            if (source != null)
            {
                if (source.loadState != AudioDataLoadState.Loaded)
                {
                    source.LoadAudioData();
                }
                if (source.samples > sampleRate / 4)
                {
                try
                {
                    int ch = source.channels;
                    float[] raw = new float[source.samples * ch];
                    if (source.GetData(raw, 0))
                    {
                        // Extract mono middle 60% where bowing is steadiest and crossfade edges
                        int monoLen = source.samples;
                        float[] mono = new float[monoLen];
                        for (int i = 0; i < monoLen; i++)
                        {
                            mono[i] = raw[i * ch];
                        }

                        if (!string.IsNullOrEmpty(clipName) && (clipName.StartsWith("BaajLoop_Bhopa_") || clipName.StartsWith("Bhopa")))
                        {
                            float bhPeak = 0.001f;
                            for (int i = 0; i < monoLen; i++)
                            {
                                float a = Mathf.Abs(mono[i]);
                                if (a > bhPeak) bhPeak = a;
                            }
                            float bhNorm = 0.76f / bhPeak;
                            for (int i = 0; i < monoLen; i++) mono[i] *= bhNorm;
                            var bhopaClip = AudioClip.Create(clipName, monoLen, 1, source.frequency, false);
                            bhopaClip.SetData(mono, 0);
                            return bhopaClip;
                        }

                        int start = Mathf.Clamp((int)(monoLen * 0.20f), 0, monoLen - 1);
                        int end = Mathf.Clamp((int)(monoLen * 0.85f), start + 2048, monoLen);
                        int len = end - start;
                        if (len >= 4096)
                        {
                            int xfade = Mathf.Min(1800, len / 6);
                            int loopLen = len - xfade;
                            float[] looped = new float[loopLen];
                            float peak = 0.001f;
                            for (int i = 0; i < loopLen; i++)
                            {
                                float s = mono[start + i];
                                if (i < xfade)
                                {
                                    float t = (float)i / xfade;
                                    float tail = mono[start + loopLen + i];
                                    s = s * t + tail * (1f - t);
                                }
                                looped[i] = s;
                                float a = Mathf.Abs(s);
                                if (a > peak) peak = a;
                            }
                            float normGain = 0.72f / peak;
                            for (int i = 0; i < loopLen; i++) looped[i] *= normGain;

                            var clip = AudioClip.Create(clipName, loopLen, 1, source.frequency, false);
                            clip.SetData(looped, 0);
                            return clip;
                        }
                    }
                }
                catch
                {
                    // Fall through to synthesized bowed-string fallback
                }
                }
            }

            // Bowed-violin Helmholtz + body formant fallback (2 seconds seamless integer-cycle loop)
            int totalSamples = sampleRate * 2;
            float[] synth = new float[totalSamples];
            double lockedHz = Math.Round(2.0 * fallbackHz) / 2.0;
            double phaseStep = (Math.PI * 2.0 * lockedHz) / sampleRate;
            double[] harmAmp = new double[12];
            for (int k = 1; k <= 12; k++)
            {
                double f = lockedHz * k;
                double a0 = 0.85 / (1.0 + Math.Pow((f - 280.0) / 30.0, 2.0));
                double b1 = 0.90 / (1.0 + Math.Pow((f - 520.0) / 65.0, 2.0));
                double hill = 0.65 / (1.0 + Math.Pow((f - 2400.0) / 360.0, 2.0));
                double bodyGain = 0.30 + a0 + b1 + hill;
                harmAmp[k - 1] = (1.0 / Math.Pow(k, 1.15)) * bodyGain;
            }
            float peakSynth = 0.001f;
            for (int i = 0; i < totalSamples; i++)
            {
                double phase = phaseStep * i;
                double s = 0.0;
                for (int k = 1; k <= 12; k++)
                {
                    s += harmAmp[k - 1] * Math.Sin(phase * k);
                }
                float fSample = (float)s;
                synth[i] = fSample;
                float absSample = Mathf.Abs(fSample);
                if (absSample > peakSynth) peakSynth = absSample;
            }
            float synthNorm = 0.72f / peakSynth;
            for (int i = 0; i < totalSamples; i++) synth[i] *= synthNorm;

            var fallbackClip = AudioClip.Create(clipName, totalSamples, 1, sampleRate, false);
            fallbackClip.SetData(synth, 0);
            return fallbackClip;
        }

        public void SetFingerPosition01(float finger01)
        {
            SetFingerPosition01(finger01, "Index", 0f);
        }

        public void SetFingerPosition01(float finger01, string activeFingerName, float andolanOffset01 = 0f)
        {
            CurrentFinger01 = Mathf.Clamp(finger01, 0f, MaxFingerboardSpan01);
            ActiveLeftFingerName = string.IsNullOrEmpty(activeFingerName) ? "Index" : activeFingerName;
            FingerAndolanCents = Mathf.Clamp(andolanOffset01, -1f, 1f) * 35f;
            UpdatePitchFromFinger(CurrentFinger01);
        }

        public void ApplySimulatedStateForRender(
            float finger01,
            string activeFingerName,
            float andolanOffset01,
            float bowSpeed,
            float bowPressure,
            float phaseTimeSec)
        {
            SetFingerTouchProximity(1f);
            SetFingerPosition01(finger01, activeFingerName, andolanOffset01);
            CurrentBowSpeed = Mathf.Max(0f, bowSpeed);
            CurrentBowPressure = Mathf.Clamp01(bowPressure);
            float drive = Mathf.Clamp01(CurrentBowSpeed * 1.45f) * Mathf.Lerp(0.35f, 1.0f, CurrentBowPressure);
            _bowEnvelope = drive;
            float tuningMatch = Mathf.Clamp01(1f - Mathf.Abs(CurrentCentsDeviation) / 22f);
            SympatheticResonance = _bowEnvelope * tuningMatch;
            AnimateStrings(phaseTimeSec);
        }

        public void ToggleQuantizeMode()
        {
            quantizeToSwara = !quantizeToSwara;
            UpdatePitchFromFinger(CurrentFinger01);
        }

        public void ApplyBowFrame(float bowSpeed, float bowPressure, float bowHairNormalized)
        {
            CurrentBowSpeed = Mathf.Max(0f, bowSpeed);
            CurrentBowPressure = Mathf.Clamp01(bowPressure);
            _lastBowFrameTime = Time.time;

            float drive = Mathf.Clamp01(CurrentBowSpeed * 1.45f) * Mathf.Lerp(0.35f, 1.0f, CurrentBowPressure);
            _bowEnvelope = Mathf.MoveTowards(_bowEnvelope, drive, Time.deltaTime * 14f);
        }

        public void TriggerTestBowStroke(int swaraIndex, float duration = 5.0f)
        {
            _testSwaraIndex = Mathf.Clamp(swaraIndex, 0, _scale.Count - 1);
            _testStrokeTimer = Mathf.Max(0.1f, duration);
            SetFingerPosition01(_scale[_testSwaraIndex].normalizedPos, "Index", 0f);
        }

        private void UpdatePitchFromFinger(float finger01)
        {
            if (_scale.Count == 0) BuildSwaraScale();

            // Exponential pitch mapping from Mandra Sa (147.12) across octave into Taar register on the lower body
            float continuousHz = mandraSaHz * Mathf.Pow(2f, Mathf.Clamp(finger01, 0f, MaxFingerboardSpan01));

            int bestIdx = 0;
            float bestCents = float.MaxValue;
            for (int i = 0; i < _scale.Count; i++)
            {
                float cents = 1200f * Mathf.Log(continuousHz / _scale[i].frequencyHz, 2f);
                if (Mathf.Abs(cents) < Mathf.Abs(bestCents))
                {
                    bestCents = cents;
                    bestIdx = i;
                }
            }

            if (Application.isPlaying && bestIdx != _nearestSwaraIndex && FingerProximity01 > 0.35f)
            {
                if (_bowEnvelope < 0.08f && FingerProximity01 >= 0.72f)
                {
                    TriggerStringTouchPluck(0.32f);
                }
                else
                {
                    TriggerFingerTapTick(0.18f);
                }
            }

            _nearestSwaraIndex = bestIdx;
            SwaraEntry target = _scale[bestIdx];

            float baseFreq;
            float baseCents;
            string swaraName = target.swara;
            string shrutiName = target.shruti;
            string navarasa = target.navarasa;

            if (!quantizeToSwara && continuousHz > 304f)
            {
                baseFreq = continuousHz;
                if (continuousHz < 320f)
                {
                    swaraName = "re2'";
                    baseCents = 1200f * Mathf.Log(continuousHz / 311.13f, 2f);
                }
                else if (continuousHz < 348f)
                {
                    swaraName = "Re2'";
                    baseCents = 1200f * Mathf.Log(continuousHz / 330.29f, 2f);
                }
                else if (continuousHz < 380f)
                {
                    swaraName = "Ga1'";
                    baseCents = 1200f * Mathf.Log(continuousHz / 367.80f, 2f);
                }
                else if (continuousHz < 415f)
                {
                    swaraName = "ma1'";
                    baseCents = 1200f * Mathf.Log(continuousHz / 392.32f, 2f);
                }
                else
                {
                    swaraName = "Pa'";
                    baseCents = 1200f * Mathf.Log(continuousHz / 441.36f, 2f);
                }
                shrutiName = "Ati-Taar";
                navarasa = "Vira (Upper)";
            }
            else if (quantizeToSwara)
            {
                baseFreq = target.frequencyHz;
                baseCents = 0f;
            }
            else
            {
                baseFreq = continuousHz;
                baseCents = bestCents;
            }

            float andolanRatio = Mathf.Pow(2f, FingerAndolanCents / 1200f);
            CurrentFrequencyHz = baseFreq * andolanRatio;
            CurrentCentsDeviation = baseCents + FingerAndolanCents;

            CurrentSwaraName = swaraName;
            CurrentShrutiName = shrutiName;
            CurrentNavarasa = navarasa;

            SelectClosestBaajSample(CurrentFrequencyHz);

            if (fingerIndicator != null)
            {
                float visualNorm = quantizeToSwara ? target.normalizedPos : finger01;
                fingerIndicator.position = GetFingerboardWorldPos(visualNorm);
                if (_fingerContactRing != null)
                {
                    _fingerContactRing.position = fingerIndicator.position;
                    _fingerContactRing.rotation = transform.rotation * Quaternion.Euler(90f, 0f, 0f);
                }
            }

            UpdateMarkerHighlights(bestIdx);
        }

        private void UpdateMarkerHighlights(int activeIdx)
        {
            for (int i = 0; i < _swaraMarkerRenderers.Count; i++)
            {
                var rend = _swaraMarkerRenderers[i];
                if (rend == null || rend.sharedMaterial == null) continue;
                bool active = (i == activeIdx);
                bool primary = (i == 0 || i == 4 || i == 7 || i == 12);
                Color col = active
                    ? new Color(0.25f, 0.95f, 0.85f)
                    : (primary ? new Color(0.95f, 0.68f, 0.20f) : new Color(0.45f, 0.36f, 0.25f));
                rend.sharedMaterial.color = col;
                if (rend.sharedMaterial.HasProperty("_EmissionColor"))
                {
                    rend.sharedMaterial.SetColor("_EmissionColor", col * (active ? 1.5f : (primary ? 0.55f : 0.12f)));
                }
            }
        }

        private void Update()
        {
            PollGyroReceiver();

            if (shoulderRestMode)
            {
                Camera cam = Camera.main;
                bool vrActive = Application.platform == RuntimePlatform.Android || UnityEngine.XR.XRSettings.isDeviceActive;
                if (vrActive && cam != null)
                {
                    if (!_hasSeatedAnchor)
                    {
                        if ((_seatedAnchorWaitFrames >= 8 && cam.transform.localPosition.sqrMagnitude > 0.0001f) || _seatedAnchorWaitFrames >= 14)
                        {
                            RecenterSeatedAnchor(cam.transform.position, Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f));
                        }
                        _seatedAnchorWaitFrames++;
                    }
                    ApplyPoseForHoldMode(true, SeatedAnchorEye, SeatedAnchorYaw, 0f);
                }
                else
                {
                    Vector3 eye = cam != null ? cam.transform.position : new Vector3(0f, 1.50f, -0.18f);
                    Quaternion yaw = cam != null ? Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f) : Quaternion.identity;
                    ApplyPoseForHoldMode(true, eye, yaw, Time.time);
                }
            }
            else if (GyroscopeEulerOffset.sqrMagnitude > 0.001f)
            {
                transform.position = _pedestalWorldPos;
                transform.rotation = _pedestalWorldRot * Quaternion.Euler(GyroscopeEulerOffset);
            }

            if (_testStrokeTimer > 0f)
            {
                _testStrokeTimer -= Time.deltaTime;
                float strokeSpeed = 0.45f + 0.25f * Mathf.Sin(Time.time * 5.2f);
                ApplyBowFrame(Mathf.Abs(strokeSpeed), 0.72f, 0.5f + 0.35f * Mathf.Sin(Time.time * 3.1f));
            }
            else if (Time.time - _lastBowFrameTime > 0.08f)
            {
                CurrentBowSpeed = Mathf.MoveTowards(CurrentBowSpeed, 0f, Time.deltaTime * 4f);
                CurrentBowPressure = Mathf.MoveTowards(CurrentBowPressure, 0f, Time.deltaTime * 4f);
                _bowEnvelope = Mathf.MoveTowards(_bowEnvelope, 0f, Time.deltaTime * 6.5f);
            }

            // Sympathetic Tarab string shimmer strongest within ±18 cents of a Shruti
            float tuningMatch = Mathf.Clamp01(1f - Mathf.Abs(CurrentCentsDeviation) / 22f);
            SympatheticResonance = _bowEnvelope * tuningMatch;

            _touchPluckEnvelope = Mathf.MoveTowards(_touchPluckEnvelope, 0f, Time.deltaTime * 2.80f);
            _contactPulseTimer = Mathf.MoveTowards(_contactPulseTimer, 0f, Time.deltaTime);

            UpdateMoveHandleTransform();
            UpdateAudioSources();
            AnimateStrings(Time.time);
        }

        private void UpdateAudioSources()
        {
            if (_baajSource != null)
            {
                float ratio = Mathf.Clamp(CurrentFrequencyHz / _baajClipBaseHz, 0.5f, 3.0f);
                // Subtle organic vibrato (Andolan) when bowing
                float andolan = 1f + 0.0025f * _bowEnvelope * Mathf.Sin(Time.time * 28f);
                _baajSource.pitch = ratio * andolan;
                _baajSource.volume = _bowEnvelope * masterVolume;

                if (_baajFilter != null)
                {
                    _baajFilter.cutoffFrequency = Mathf.Lerp(1150f, 4400f, Mathf.Clamp01(_bowEnvelope * 0.8f + CurrentBowPressure * 0.3f));
                }
            }

            if (_droneSource != null)
            {
                _droneSource.pitch = 1.0f;
                _droneSource.volume = _bowEnvelope * droneLevel * masterVolume;
            }

            if (_tarabSource != null)
            {
                _tarabSource.pitch = Mathf.Clamp(CurrentFrequencyHz / madhyaSaHz, 0.5f, 2.0f);
                _tarabSource.volume = SympatheticResonance * tarabLevel * masterVolume;
            }

            if (_rosinSource != null)
            {
                float speedNorm = Mathf.Clamp01(CurrentBowSpeed * 1.15f);
                _rosinSource.pitch = Mathf.Lerp(0.84f, 1.24f, speedNorm);
                _rosinSource.volume = _bowEnvelope * speedNorm * Mathf.Lerp(0.35f, 1.0f, CurrentBowPressure) * 0.065f * masterVolume;
            }
        }

        private void AnimateStrings(float phaseTimeSec)
        {
            float soundEnv = Mathf.Max(_bowEnvelope, _touchPluckEnvelope);
            if (_ribbonsReady && _baajCoreLine != null)
            {
                float stopU = Mathf.Clamp(CurrentFinger01 * 0.55f, 0.02f, 0.88f);
                Vector3 stopBase = Vector3.Lerp(_baajNutLocal, _baajBridgeLocal, stopU);
                // Press string slightly toward Dandi neck at stopping point
                Vector3 stopDepressed = stopBase + new Vector3(0f, 0f, -0.003f);
                float osc = Mathf.Sin(phaseTimeSec * 195f);
                float amp = soundEnv * 0.015f;

                int n = _baajCorePts.Length;
                for (int i = 0; i < n; i++)
                {
                    float u = (float)i / (n - 1);
                    if (u <= stopU)
                    {
                        Vector3 p = Vector3.Lerp(_baajNutLocal, stopDepressed, u / Mathf.Max(0.01f, stopU));
                        _baajCorePts[i] = p;
                        _baajBlurPtsA[i] = p;
                        _baajBlurPtsB[i] = p;
                    }
                    else
                    {
                        float v = (u - stopU) / Mathf.Max(0.05f, 1f - stopU);
                        Vector3 p = Vector3.Lerp(stopDepressed, _baajBridgeLocal, v);
                        float shape = Mathf.Sin(v * Mathf.PI)
                                    + 0.35f * Mathf.Sin(v * 2f * Mathf.PI)
                                    + 0.15f * Mathf.Sin(v * 3f * Mathf.PI);
                        float env = shape * amp;
                        _baajCorePts[i] = p + new Vector3(env * osc, 0f, 0f);
                        _baajBlurPtsA[i] = p + new Vector3(env * 0.88f, 0f, 0f);
                        _baajBlurPtsB[i] = p - new Vector3(env * 0.88f, 0f, 0f);
                    }
                }
                _baajCoreLine.SetPositions(_baajCorePts);
                if (_baajBlurLineA != null)
                {
                    _baajBlurLineA.enabled = soundEnv > 0.03f;
                    _baajBlurLineA.SetPositions(_baajBlurPtsA);
                }
                if (_baajBlurLineB != null)
                {
                    _baajBlurLineB.enabled = soundEnv > 0.03f;
                    _baajBlurLineB.SetPositions(_baajBlurPtsB);
                }

                if (_jodaWaveLine != null)
                {
                    int jn = _jodaWavePts.Length;
                    float jAmp = _bowEnvelope * 0.0075f;
                    float jOsc = Mathf.Sin(phaseTimeSec * 142f);
                    for (int i = 0; i < jn; i++)
                    {
                        float u = (float)i / (jn - 1);
                        Vector3 p = Vector3.Lerp(_jodaNutLocal, _jodaBridgeLocal, u);
                        float disp = Mathf.Sin(u * Mathf.PI) * jAmp * jOsc;
                        _jodaWavePts[i] = p + new Vector3(disp, 0f, 0f);
                    }
                    _jodaWaveLine.SetPositions(_jodaWavePts);
                }

                float tAmp = SympatheticResonance * 0.0055f;
                for (int r = 0; r < _tarabRibbons.Count; r++)
                {
                    TarabRibbonData td = _tarabRibbons[r];
                    if (td.line == null || td.points == null) continue;
                    float tOsc = Mathf.Sin(phaseTimeSec * (210f + r * 29f) + r * 0.7f);
                    int tn = td.points.Length;
                    for (int i = 0; i < tn; i++)
                    {
                        float u = (float)i / (tn - 1);
                        Vector3 p = Vector3.Lerp(td.startLocal, td.endLocal, u);
                        td.points[i] = p + new Vector3(Mathf.Sin(u * Mathf.PI) * tAmp * tOsc, 0f, 0f);
                    }
                    td.line.SetPositions(td.points);
                }

                if (_rosinSparkleGlow != null)
                {
                    _rosinSparkleGlow.localPosition = _baajBridgeLocal;
                    _rosinSparkleGlow.gameObject.SetActive(_bowEnvelope > 0.04f);
                    float sScale = Mathf.Lerp(0.004f, 0.015f, _bowEnvelope);
                    _rosinSparkleGlow.localScale = Vector3.one * sScale;
                }
                return;
            }

            if (!_hasRestPositions || baajStringTransform == null) return;
            float vib = _bowEnvelope * 0.0028f;
            float wave = Mathf.Sin(phaseTimeSec * 160f) * vib;
            baajStringTransform.localPosition = _baajRestLocalPos + new Vector3(wave, 0f, 0f);
            if (jodaStringTransform != null)
            {
                jodaStringTransform.localPosition = _jodaRestLocalPos + new Vector3(-wave * 0.6f, 0f, 0f);
            }
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Equals(targetName, StringComparison.OrdinalIgnoreCase))
                    return t;
            }
            return null;
        }

        private static Vector3 GetObjectWorldCenter(Transform t)
        {
            var r = t.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : t.position;
        }
    }
}
