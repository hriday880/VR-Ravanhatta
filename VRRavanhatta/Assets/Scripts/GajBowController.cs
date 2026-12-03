using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace VRRavanhatta
{
    public class GajBowController : MonoBehaviour
    {
        [Header("Scene References")]
        public RavanhattaInstrument instrument;
        public Transform bowHairFrog;
        public Transform bowHairTip;

        [Header("Desktop / Editor Controls")]
        public float desktopBowSweepAmplitude = 0.20f;
        public float contactRadius = 0.17f;

        [Header("Ghungroo Bell Settings")]
        public float jerkThreshold = 14.0f;
        public float ghungrooCooldown = 0.22f;

        [Header("VR Input Mode")]
        public VRInputMode vrInputMode = VRInputMode.Auto;

        [Header("Meta Quest Hand Tracking")]
        public float pinchToggleThreshold = 0.025f;
        public float openPinchDistance = 0.075f;
        public float closedPinchDistance = 0.018f;

        [System.Serializable]
        public struct SongNote
        {
            public float duration;
            public float hz;
            public string lyric;
            public int bowDir;
            public string finger;
            public bool phraseEndGhungroo;
            public string verseLine;
        }

        public bool IsVRControllerActive { get; private set; }
        public bool IsHandSkeletonTracked { get; private set; }
        public bool IsBareHandsActive { get; private set; }
        public bool IsLeftSystemGesture => _bareLeft.IsSystemGesture;
        public bool IsRightSystemGesture => _bareRight.IsSystemGesture;
        public bool IsHoveringConsole { get; set; }
        public bool IsBareBowGrabbed => _bareBowGrabbed;
        public string HandTrackingDiagnostic => _questHands.DiagnosticShortLabel;
        public string InputModeShortLabel => vrInputMode == VRInputMode.BareHandsOnly
            ? "HANDS ONLY"
            : (vrInputMode == VRInputMode.TapedControllers ? "TAPED CTRL" : "AUTO");
        public float RightPinchStrength01 { get; private set; } = 0.72f;
        public bool IsBowGrasped { get; private set; } = true;
        public string TrackingModeLabel { get; private set; } = "Desktop (Mouse + Keys)";
        public bool IsDesktopBowing { get; private set; }
        public bool IsAutoBowing { get; private set; }
        public bool IsPlayingSong { get; private set; }
        public string CurrentSongTitle { get; private set; } = "";
        public string CurrentSongLyric { get; private set; } = "";
        public float CurrentSongTimeSec { get; private set; }
        public int CurrentMelodyIndex { get; private set; } = 0;
        public RavanhattaSongLibrary.MelodyDefinition CurrentMelody => RavanhattaSongLibrary.GetMelody(CurrentMelodyIndex);
        public Vector3 BowTipWorldPos => bowHairTip != null ? bowHairTip.position : transform.position + transform.up * 0.25f;
        public Vector3 RightPalmWorldPos { get; private set; }
        public Vector3 LeftWristWorldPos { get; private set; }
        public Vector3 RightWristWorldPos { get; private set; }
        public Quaternion LeftWristWorldRot { get; private set; } = Quaternion.identity;
        public Quaternion RightWristWorldRot { get; private set; } = Quaternion.identity;
        public bool HasTrackedWrists { get; private set; }
        public bool HasTrackedLeftWrist { get; private set; }
        public bool HasTrackedRightWrist { get; private set; }
        public bool IsHandMeshRendered { get; private set; }
        private bool _offlineBareHandSim;
        public void SetOfflineBareHandSimulation(bool enable)
        {
            _offlineBareHandSim = enable;
            IsBareHandsActive = enable;
            if (!enable)
            {
                _hasLeftBareSkeletonBones = false;
                _hasRightBareSkeletonBones = false;
            }
        }
        public Vector3 LeftIndexTipWorldPos => _leftTips[1];
        public Vector3 RightIndexTipWorldPos => _rightTips[1];
        public Vector3 LeftThumbIndexMidWorldPos => (_leftTips[0] + _leftTips[1]) * 0.5f;
        public Vector3 RightThumbIndexMidWorldPos => (_rightTips[0] + _rightTips[1]) * 0.5f;
        public float LeftIndexPinch01 => IsBareHandsActive
            ? Mathf.Max(_bareLeft.PinchStrength[1], Mathf.InverseLerp(0.042f, 0.018f, Vector3.Distance(_leftTips[0], _leftTips[1])))
            : 0f;
        public bool IsActivelyBowingBridge => IsBareHandsActive
            && _bareBowGrabbed
            && MeasuredBowSpeed > 0.06f
            && ComputeBridgeContactDepth01() > 0.25f;
        public int CurrentBowDirectionSign { get; private set; } = 1;
        public float SongPlaybackRate { get; set; } = 1f;
        public float TotalSongDurationSec => RavanhattaSongLibrary.GetTotalDuration(CurrentMelody);
        public bool IsGhungrooRinging => _simulatedGhungrooActive || (Time.time - _lastGhungrooTime < 0.30f);
        public float MeasuredBowSpeed { get; private set; }
        public bool IsTapedWristCalibrated { get; private set; }
        public string CalibrationStatusLabel => IsTapedWristCalibrated ? "Calib OK" : "Hold 2s/Pad";

        public const float SongIntroSec = 0.35f;
        public const float SongTailSec = 0.42f;

        public static readonly SongNote[] RedRiverValleyNotes =
        {
            // Chorus @ ~80 BPM ("Come and sit by my side if you love me...") spanning D3 (147.12 Hz) to E4 (330.29 Hz)
            // Phrase 1: "Come and sit by my side if you love me"
            new SongNote { duration = 0.36f, hz = 147.12f, lyric = "Come",  bowDir = +1, finger = "Index",  phraseEndGhungroo = false },
            new SongNote { duration = 0.36f, hz = 196.16f, lyric = "and",   bowDir = -1, finger = "Middle", phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 248.27f, lyric = "sit",   bowDir = +1, finger = "Ring",   phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 248.27f, lyric = "by",    bowDir = -1, finger = "Ring",   phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 248.27f, lyric = "my",    bowDir = +1, finger = "Ring",   phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 248.27f, lyric = "side",  bowDir = -1, finger = "Ring",   phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 220.68f, lyric = "if",    bowDir = +1, finger = "Middle", phraseEndGhungroo = false },
            new SongNote { duration = 0.36f, hz = 248.27f, lyric = "you",   bowDir = -1, finger = "Ring",   phraseEndGhungroo = false },
            new SongNote { duration = 0.36f, hz = 220.68f, lyric = "love",  bowDir = +1, finger = "Middle", phraseEndGhungroo = false },
            new SongNote { duration = 1.86f, hz = 196.16f, lyric = "me",    bowDir = -1, finger = "Index",  phraseEndGhungroo = true  },

            // Phrase 2: "Do not hasten to bid me adieu"
            new SongNote { duration = 0.36f, hz = 147.12f, lyric = "Do",    bowDir = +1, finger = "Index",  phraseEndGhungroo = false },
            new SongNote { duration = 0.36f, hz = 196.16f, lyric = "not",   bowDir = -1, finger = "Middle", phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 248.27f, lyric = "has-",  bowDir = +1, finger = "Ring",   phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 196.16f, lyric = "-ten",  bowDir = -1, finger = "Index",  phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 248.27f, lyric = "to",    bowDir = +1, finger = "Middle", phraseEndGhungroo = false },
            new SongNote { duration = 0.72f, hz = 294.24f, lyric = "bid",   bowDir = -1, finger = "Ring",   phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 264.82f, lyric = "me",    bowDir = +1, finger = "Middle", phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 248.27f, lyric = "a-",    bowDir = -1, finger = "Index",  phraseEndGhungroo = false },
            new SongNote { duration = 1.86f, hz = 220.68f, lyric = "-dieu", bowDir = +1, finger = "Index",  phraseEndGhungroo = true  },

            // Phrase 3: "Just remember the Red River Valley"
            new SongNote { duration = 0.36f, hz = 294.24f, lyric = "Just",  bowDir = -1, finger = "Ring",   phraseEndGhungroo = false },
            new SongNote { duration = 0.36f, hz = 264.82f, lyric = "re-",   bowDir = +1, finger = "Middle", phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 248.27f, lyric = "-mem-", bowDir = -1, finger = "Index",  phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 248.27f, lyric = "-ber",  bowDir = +1, finger = "Index",  phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 220.68f, lyric = "the",   bowDir = -1, finger = "Middle", phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 196.16f, lyric = "Red",   bowDir = +1, finger = "Index",  phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 220.68f, lyric = "Ri-",   bowDir = -1, finger = "Middle", phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 248.27f, lyric = "-ver",  bowDir = +1, finger = "Ring",   phraseEndGhungroo = false },
            new SongNote { duration = 0.72f, hz = 264.82f, lyric = "Val-",  bowDir = -1, finger = "Middle", phraseEndGhungroo = false },
            new SongNote { duration = 1.92f, hz = 330.29f, lyric = "-ley",  bowDir = +1, finger = "Ring",   phraseEndGhungroo = true  },

            // Phrase 4: "And the cowboy who loved you so true"
            new SongNote { duration = 0.36f, hz = 294.24f, lyric = "And",   bowDir = -1, finger = "Ring",   phraseEndGhungroo = false },
            new SongNote { duration = 0.36f, hz = 264.82f, lyric = "the",   bowDir = +1, finger = "Middle", phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 248.27f, lyric = "cow-",  bowDir = -1, finger = "Index",  phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 248.27f, lyric = "-boy",  bowDir = +1, finger = "Index",  phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 220.68f, lyric = "who",   bowDir = -1, finger = "Middle", phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 196.16f, lyric = "loved", bowDir = +1, finger = "Index",  phraseEndGhungroo = false },
            new SongNote { duration = 0.68f, hz = 183.90f, lyric = "you",   bowDir = -1, finger = "Index",  phraseEndGhungroo = false },
            new SongNote { duration = 0.72f, hz = 220.68f, lyric = "so",    bowDir = +1, finger = "Middle", phraseEndGhungroo = false },
            new SongNote { duration = 2.10f, hz = 196.16f, lyric = "true",  bowDir = -1, finger = "Index",  phraseEndGhungroo = true  }
        };

        private static readonly float SongTotalDuration = ComputeTotalSongDuration();

        private static float ComputeTotalSongDuration()
        {
            float sum = SongIntroSec + SongTailSec;
            for (int i = 0; i < RedRiverValleyNotes.Length; i++) sum += RedRiverValleyNotes[i].duration;
            return sum;
        }

        private static readonly HandFinger[] FingerOrder =
        {
            HandFinger.Thumb,
            HandFinger.Index,
            HandFinger.Middle,
            HandFinger.Ring,
            HandFinger.Pinky
        };

        private static readonly string[] StoppingFingerNames = { "Index", "Middle", "Ring", "Pinky" };

        private AudioSource _ghungrooSource;
        private AudioClip _ghungrooClip;

        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private Vector3 _prevRightHandPos;
        private Vector3 _prevVelocity;
        private float _lastGhungrooTime = -10f;
        private float _desktopSweepOffset;
        private float _desktopFinger01 = 0.32f;
        private int _lastLeftSwaraHaptic = -1;
        private bool _wasPrimaryPressed;
        private bool _wasLeftPinkyPinched;
        private float _smoothedLeftT = 0.32f;
        private float _songPlayElapsed;
        private int _lastSongGhungrooNote = -1;
        private bool _simulatedGhungrooActive;
        private Vector3 _relToInstrumentPos;
        private Quaternion _relToInstrumentRot = Quaternion.identity;
        private bool _hasInstrumentAnchor;
        private bool _isMovingInstrument;
        private bool _moveUsedLeftHand;
        private Vector3 _moveGrabInstrumentOffset;

        private readonly List<UnityEngine.XR.InputDevice> _xrDevices = new List<UnityEngine.XR.InputDevice>();
        private readonly List<Bone> _boneBuffer = new List<Bone>(8);
        private readonly Vector3[] _rightTips = new Vector3[5];
        private readonly Vector3[] _leftTips = new Vector3[5];

        private Transform _handVisualRoot;
        private Transform _leftPalmMarker;
        private Transform[] _leftFingerMarkers;
        private Renderer[] _leftMarkerRenderers;
        private Transform _rightPalmMarker;
        private Transform[] _rightFingerMarkers;
        private Renderer[] _rightMarkerRenderers;
        private Transform _rightPinchBridge;
        private Renderer _rightPinchBridgeRenderer;
        private Transform _leftWristGyroPod;
        private Transform _rightWristGyroPod;
        private Quaternion _latestLeftPalmRot = Quaternion.identity;
        private Quaternion _latestRightPalmRot = Quaternion.identity;
        private Quaternion _rightWristZeroInv = Quaternion.identity;
        private Quaternion _rightBowCalibLocalOffset = Quaternion.Euler(75f, 0f, 0f);
        private bool _hasRightWristZero;
        private Quaternion _lastRawLeftRot = Quaternion.identity;
        private Quaternion _lastRawRightRot = Quaternion.identity;
        private Vector3 _lastWorldLeftPalm;
        private Vector3 _lastWorldRightPalm;
        private float _startupStationarySec;
        private bool _autoCalibratedOnStartup;

        private readonly QuestHandTrackingBridge _questHands = new QuestHandTrackingBridge();
        private readonly TrackedBareHand _bareLeft = new TrackedBareHand();
        private readonly TrackedBareHand _bareRight = new TrackedBareHand();
        private readonly Vector3[] _worldLeftBones = new Vector3[QuestHandTrackingBridge.MaxHandBones];
        private readonly Vector3[] _worldRightBones = new Vector3[QuestHandTrackingBridge.MaxHandBones];
        private readonly Vector3[] _resolvedLeftBones = new Vector3[QuestHandTrackingBridge.MaxHandBones];
        private readonly Vector3[] _resolvedRightBones = new Vector3[QuestHandTrackingBridge.MaxHandBones];
        private readonly Vector3[] _smoothedLeftBones = new Vector3[QuestHandTrackingBridge.MaxHandBones];
        private readonly Vector3[] _smoothedRightBones = new Vector3[QuestHandTrackingBridge.MaxHandBones];
        private bool _hasSmoothedLeftBones;
        private bool _hasSmoothedRightBones;
        private Quaternion _rightBareBowOffset = Quaternion.Euler(15f, 0f, -82f);
        private Vector3 _bowHandleMetricOffset = new Vector3(0f, 0.025f, 0f);
        private Vector3 _bowHairFrogMetricOffset = new Vector3(0f, 0.04f, 0f);
        private Vector3 _bowHairTipMetricOffset = new Vector3(0f, 0.56f, 0f);
        private bool _bareBowGrabbed = true;
        private float _bareReleaseTimer;
        private float _bareGrabBlend01;
        private Vector3 _smoothedBowPos;
        private Quaternion _smoothedBowRot = Quaternion.identity;
        private bool _hasRightBareSkeletonBones;
        private bool _hasLeftBareSkeletonBones;
        private LineRenderer[] _leftFingerLines;
        private LineRenderer[] _rightFingerLines;
        [Header("Hand Visuals")]
        public bool useRealisticHands = true;
        private ProceduralHandMesh _leftHandMesh;
        private ProceduralHandMesh _rightHandMesh;
        private Vector3? _leftElbowHintWorld;
        private Vector3? _rightElbowHintWorld;
        private Vector3? _leftWristSocketHintWorld;
        private Vector3? _rightWristSocketHintWorld;

        public void UpdateHandForearmAnchors(Vector3? leftElbowWorld, Vector3? rightElbowWorld)
        {
            UpdateHandForearmAnchors(leftElbowWorld, rightElbowWorld, null, null);
        }

        public void UpdateHandForearmAnchors(
            Vector3? leftElbowWorld,
            Vector3? rightElbowWorld,
            Vector3? leftWristSocketWorld,
            Vector3? rightWristSocketWorld)
        {
            _leftElbowHintWorld = leftElbowWorld;
            _rightElbowHintWorld = rightElbowWorld;
            _leftWristSocketHintWorld = leftWristSocketWorld;
            _rightWristSocketHintWorld = rightWristSocketWorld;
            if (!IsBareHandsActive || !useRealisticHands) return;
            bool leftVisible = _leftPalmMarker != null && _leftPalmMarker.parent != null && _leftPalmMarker.parent.gameObject.activeSelf;
            bool rightVisible = _rightPalmMarker != null && _rightPalmMarker.parent != null && _rightPalmMarker.parent.gameObject.activeSelf;
            Vector3[] leftBones = instrument != null ? _resolvedLeftBones : _worldLeftBones;
            Vector3[] rightBones = instrument != null ? _resolvedRightBones : _worldRightBones;
            if (_leftHandMesh != null && leftVisible && _hasLeftBareSkeletonBones)
            {
                _leftHandMesh.UpdateMesh(leftBones, true, _leftElbowHintWorld, _leftWristSocketHintWorld);
            }
            if (_rightHandMesh != null && rightVisible && _hasRightBareSkeletonBones)
            {
                _rightHandMesh.UpdateMesh(rightBones, true, _rightElbowHintWorld, _rightWristSocketHintWorld);
            }
        }

        private static readonly int[][] FingerBoneChains =
        {
            new[] { 0, 2, 3, 4, 5, 19 },
            new[] { 0, 6, 7, 8, 20 },
            new[] { 0, 9, 10, 11, 21 },
            new[] { 0, 12, 13, 14, 22 },
            new[] { 0, 15, 16, 17, 18, 23 }
        };

        private void Awake()
        {
            if (instrument == null) instrument = FindAnyObjectByType<RavanhattaInstrument>();
            ResetBowPose();
            ResolveHairEndpoints();
            SetupGhungrooAudio();
            EnsureVisualHandMarkers();
            _questHands.EnsureHandTrackingPermission();
        }

        public void EnsureInitializedForRender()
        {
            if (instrument == null) instrument = FindAnyObjectByType<RavanhattaInstrument>();
            if (instrument != null) instrument.EnsureInitializedForRender();
            if (!_hasInstrumentAnchor) ResetBowPose();
            ResolveHairEndpoints();
            if (_handVisualRoot == null) EnsureVisualHandMarkers();
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void ResolveHairEndpoints()
        {
            Renderer handleRend = null;
            Renderer frogRend = null;
            Renderer hairRend = null;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.Contains("Gaj_Hair") && hairRend == null) hairRend = r;
                if (r.name.Contains("Gaj_Handle_Wrap") && handleRend == null) handleRend = r;
                if (r.name.Contains("Gaj_Frog") && frogRend == null) frogRend = r;
            }

            if (bowHairFrog == null || bowHairTip == null)
            {
                if (hairRend != null)
                {
                    Bounds b = hairRend.bounds;
                    Vector3 center = b.center;
                    Vector3 upAxis = transform.up;
                    float halfLen = Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z));
                    halfLen = Mathf.Max(0.22f, halfLen);

                    if (bowHairFrog == null)
                    {
                        var frog = new GameObject("BowHairFrog");
                        frog.transform.SetParent(transform, true);
                        frog.transform.position = center - upAxis * halfLen;
                        bowHairFrog = frog.transform;
                    }
                    if (bowHairTip == null)
                    {
                        var tip = new GameObject("BowHairTip");
                        tip.transform.SetParent(transform, true);
                        tip.transform.position = center + upAxis * halfLen;
                        bowHairTip = tip.transform;
                    }
                }
                else
                {
                    if (bowHairFrog == null)
                    {
                        var frog = new GameObject("BowHairFrog");
                        frog.transform.SetParent(transform, false);
                        frog.transform.localPosition = new Vector3(0f, -0.24f, 0f);
                        bowHairFrog = frog.transform;
                    }
                    if (bowHairTip == null)
                    {
                        var tip = new GameObject("BowHairTip");
                        tip.transform.SetParent(transform, false);
                        tip.transform.localPosition = new Vector3(0f, 0.24f, 0f);
                        bowHairTip = tip.transform;
                    }
                }
            }

            Quaternion invRot = Quaternion.Inverse(transform.rotation);
            Renderer gripRend = handleRend != null ? handleRend : frogRend;
            Vector3 gripWorldCenter = gripRend != null
                ? gripRend.bounds.center
                : (bowHairFrog != null ? bowHairFrog.position : transform.position);
            _bowHandleMetricOffset = Vector3.ClampMagnitude(invRot * (gripWorldCenter - transform.position), 0.45f);
            if (bowHairFrog != null)
            {
                _bowHairFrogMetricOffset = Vector3.ClampMagnitude(invRot * (bowHairFrog.position - transform.position), 0.80f);
            }
            if (bowHairTip != null)
            {
                _bowHairTipMetricOffset = Vector3.ClampMagnitude(invRot * (bowHairTip.position - transform.position), 0.80f);
            }
        }

        private void SetupGhungrooAudio()
        {
            _ghungrooClip = BuildGhungrooClip();
            Transform child = transform.Find("GhungrooAudio");
            GameObject go = child != null ? child.gameObject : new GameObject("GhungrooAudio");
            if (child == null) go.transform.SetParent(transform, false);
            _ghungrooSource = go.GetComponent<AudioSource>();
            if (_ghungrooSource == null) _ghungrooSource = go.AddComponent<AudioSource>();
            _ghungrooSource.playOnAwake = false;
            _ghungrooSource.spatialBlend = 0.7f;
            _ghungrooSource.clip = _ghungrooClip;
        }

        private static AudioClip BuildGhungrooClip()
        {
            const int sampleRate = 44100;
            int samples = (int)(sampleRate * 0.42f);
            float[] data = new float[samples];
            float[] freqs = { 3420f, 4185f, 5290f, 6410f, 7850f };

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 14.5f) * Mathf.Clamp01(t * 250f);
                float env2 = t > 0.06f ? Mathf.Exp(-(t - 0.06f) * 16f) * 0.65f : 0f;
                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    sum += Mathf.Sin(2f * Mathf.PI * freqs[f] * t) * (1f / (1f + f * 0.35f));
                }
                data[i] = sum * (env + env2) * 0.16f;
            }
            var clip = AudioClip.Create("GhungrooJingle", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void EnsureVisualHandMarkers()
        {
            GameObject existing = GameObject.Find("VRHandVisuals");
            if (existing != null) SafeDestroy(existing);

            var root = new GameObject("VRHandVisuals");
            _handVisualRoot = root.transform;

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");

            Color leftColor = new Color(0.25f, 0.95f, 0.85f);
            Color rightColor = new Color(0.96f, 0.72f, 0.24f);

            CreateHandJointGroup(
                _handVisualRoot,
                "LeftHandVisuals",
                leftColor,
                litShader,
                out _leftPalmMarker,
                out _leftFingerMarkers,
                out _leftMarkerRenderers
            );

            CreateHandJointGroup(
                _handVisualRoot,
                "RightHandVisuals",
                rightColor,
                litShader,
                out _rightPalmMarker,
                out _rightFingerMarkers,
                out _rightMarkerRenderers
            );

            // Pinch tension bridge between Right ThumbTip and Right IndexTip
            var bridge = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bridge.name = "RightPinchTensionBridge";
            bridge.transform.SetParent(_handVisualRoot, false);
            bridge.transform.localScale = new Vector3(0.005f, 0.02f, 0.005f);
            var bridgeCol = bridge.GetComponent<Collider>();
            SafeDestroy(bridgeCol);
            _rightPinchBridgeRenderer = bridge.GetComponent<Renderer>();
            if (_rightPinchBridgeRenderer != null && litShader != null)
            {
                var mat = new Material(litShader);
                mat.color = rightColor;
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", rightColor * 1.1f);
                }
                _rightPinchBridgeRenderer.sharedMaterial = mat;
            }
            _rightPinchBridge = bridge.transform;

            _leftWristGyroPod = CreateWristGyroPod(_handVisualRoot, "LeftWristGyroPod", leftColor, litShader);
            _rightWristGyroPod = CreateWristGyroPod(_handVisualRoot, "RightWristGyroPod", rightColor, litShader);
            _leftFingerLines = CreateFingerLineGroup(_handVisualRoot, "LeftFingerLine", leftColor);
            _rightFingerLines = CreateFingerLineGroup(_handVisualRoot, "RightFingerLine", rightColor);

            Material skinMat = new Material(litShader);
            Color skinCol = new Color(0.43f, 0.26f, 0.16f);
            skinMat.color = skinCol;
            if (skinMat.HasProperty("_BaseColor")) skinMat.SetColor("_BaseColor", skinCol);
            if (skinMat.HasProperty("_Metallic")) skinMat.SetFloat("_Metallic", 0f);
            if (skinMat.HasProperty("_Smoothness")) skinMat.SetFloat("_Smoothness", 0.28f);
            _leftHandMesh = new ProceduralHandMesh(_handVisualRoot, "RealisticLeftHand", skinMat);
            _rightHandMesh = new ProceduralHandMesh(_handVisualRoot, "RealisticRightHand", skinMat);
        }

        private static void SetRenderersEnabled(Renderer[] rends, bool enabled)
        {
            if (rends == null) return;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] != null && rends[i].enabled != enabled) rends[i].enabled = enabled;
            }
        }

        private static LineRenderer[] CreateFingerLineGroup(Transform parent, string prefix, Color color)
        {
            Shader lineShader = Shader.Find("Sprites/Default");
            if (lineShader == null) lineShader = Shader.Find("Universal Render Pipeline/Unlit");
            var group = new GameObject(prefix + "Group");
            group.transform.SetParent(parent, false);

            Color lineColor = new Color(color.r, color.g, color.b, 0.62f);
            var lines = new LineRenderer[5];
            for (int f = 0; f < 5; f++)
            {
                var go = new GameObject($"{prefix}_{f}");
                go.transform.SetParent(group.transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = FingerBoneChains[f].Length;
                lr.startWidth = 0.0030f;
                lr.endWidth = 0.0018f;
                lr.startColor = lineColor;
                lr.endColor = lineColor;
                lr.numCapVertices = 2;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                if (lineShader != null)
                {
                    var mat = new Material(lineShader);
                    mat.color = lineColor;
                    lr.sharedMaterial = mat;
                }
                lr.enabled = false;
                lines[f] = lr;
            }
            return lines;
        }

        private static Transform CreateWristGyroPod(Transform parent, string objName, Color accentColor, Shader litShader)
        {
            var pod = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pod.name = objName;
            pod.transform.SetParent(parent, false);
            pod.transform.localScale = new Vector3(0.022f, 0.010f, 0.030f);
            var col = pod.GetComponent<Collider>();
            SafeDestroy(col);
            var rend = pod.GetComponent<Renderer>();
            if (rend != null && litShader != null)
            {
                var mat = new Material(litShader);
                mat.color = new Color(0.09f, 0.10f, 0.12f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.15f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", accentColor * 0.25f);
                }
                rend.sharedMaterial = mat;
            }
            return pod.transform;
        }

        private static void CreateHandJointGroup(
            Transform parent,
            string groupName,
            Color baseColor,
            Shader litShader,
            out Transform palm,
            out Transform[] fingerTips,
            out Renderer[] renderers)
        {
            var group = new GameObject(groupName);
            group.transform.SetParent(parent, false);

            fingerTips = new Transform[5];
            renderers = new Renderer[6];

            palm = CreateJointSphere(group.transform, "Palm", 0.011f, baseColor, 0.50f, litShader, out renderers[5]);
            string[] names = { "ThumbTip", "IndexTip", "MiddleTip", "RingTip", "PinkyTip" };
            for (int i = 0; i < 5; i++)
            {
                float diameter = (i == 0 || i == 1) ? 0.0090f : 0.0075f;
                fingerTips[i] = CreateJointSphere(group.transform, names[i], diameter, baseColor, 0.85f, litShader, out renderers[i]);
            }
        }

        private static Transform CreateJointSphere(
            Transform parent,
            string objName,
            float diameter,
            Color color,
            float emissionScale,
            Shader litShader,
            out Renderer rend)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = objName;
            sphere.transform.SetParent(parent, false);
            sphere.transform.localScale = Vector3.one * diameter;
            var col = sphere.GetComponent<Collider>();
            SafeDestroy(col);

            rend = sphere.GetComponent<Renderer>();
            if (rend != null && litShader != null)
            {
                var mat = new Material(litShader);
                mat.color = color;
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", color * emissionScale);
                }
                rend.sharedMaterial = mat;
            }
            return sphere.transform;
        }

        public void ResetBowPose()
        {
            ResolveHairEndpoints();
            _restPosition = transform.position;
            _restRotation = transform.rotation;
            if (instrument != null)
            {
                _relToInstrumentPos = instrument.transform.InverseTransformPoint(_restPosition);
                _relToInstrumentRot = Quaternion.Inverse(instrument.transform.rotation) * _restRotation;
                _hasInstrumentAnchor = true;
            }
        }

        public void SyncBowBaseToInstrument()
        {
            if (instrument == null || !_hasInstrumentAnchor) return;
            _restPosition = instrument.transform.TransformPoint(_relToInstrumentPos);
            _restRotation = instrument.transform.rotation * _relToInstrumentRot;
        }

        public void TriggerGhungroo(float volume = 0.75f)
        {
            if (Time.time - _lastGhungrooTime < ghungrooCooldown) return;
            _lastGhungrooTime = Time.time;
            if (_ghungrooSource != null && _ghungrooClip != null)
            {
                _ghungrooSource.pitch = Random.Range(0.94f, 1.07f);
                _ghungrooSource.PlayOneShot(_ghungrooClip, Mathf.Clamp01(volume));
            }
            if (IsVRControllerActive && !IsBareHandsActive)
            {
                var rightDev = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
                if (rightDev.isValid) rightDev.SendHapticImpulse(0u, Mathf.Clamp01(volume * 0.65f), 0.035f);
            }
        }

        public void SetVRInputMode(VRInputMode mode)
        {
            vrInputMode = mode;
            _startupStationarySec = 0f;
            _autoCalibratedOnStartup = false;
            IsBareHandsActive = mode == VRInputMode.BareHandsOnly;
            if (!IsVRControllerActive)
            {
                TrackingModeLabel = IsBareHandsActive
                    ? "Bare Hands Only (Desktop Preview / No Ctrl)"
                    : (mode == VRInputMode.TapedControllers
                        ? "Desktop (Taped Ctrl Mode)"
                        : "Desktop (Mouse + Keys)");
            }
            SetWristPodVisibility(!IsBareHandsActive);
        }

        public void CycleVRInputMode()
        {
            VRInputMode next = (VRInputMode)(((int)vrInputMode + 1) % 3);
            SetVRInputMode(next);
            if (instrument != null) instrument.TriggerFingerTapTick(0.28f);
        }

        private void SetWristPodVisibility(bool visible)
        {
            if (_leftWristGyroPod != null && _leftWristGyroPod.gameObject.activeSelf != visible)
            {
                _leftWristGyroPod.gameObject.SetActive(visible);
            }
            if (_rightWristGyroPod != null && _rightWristGyroPod.gameObject.activeSelf != visible)
            {
                _rightWristGyroPod.gameObject.SetActive(visible);
            }
        }

        private void SetHandVisualsVisible(bool showLeft, bool showRight)
        {
            if (_leftPalmMarker != null && _leftPalmMarker.parent != null && _leftPalmMarker.parent.gameObject.activeSelf != showLeft)
            {
                _leftPalmMarker.parent.gameObject.SetActive(showLeft);
            }
            if (_rightPalmMarker != null && _rightPalmMarker.parent != null && _rightPalmMarker.parent.gameObject.activeSelf != showRight)
            {
                _rightPalmMarker.parent.gameObject.SetActive(showRight);
            }
            bool showPinchRod = showRight && !IsBareHandsActive
                && Application.platform != RuntimePlatform.Android
                && !UnityEngine.XR.XRSettings.isDeviceActive;
            if (_rightPinchBridge != null && _rightPinchBridge.gameObject.activeSelf != showPinchRod)
            {
                _rightPinchBridge.gameObject.SetActive(showPinchRod);
            }
            if (!showLeft && !showRight)
            {
                HasTrackedLeftWrist = false;
                HasTrackedRightWrist = false;
                HasTrackedWrists = false;
                _hasSmoothedLeftBones = false;
                _hasSmoothedRightBones = false;
                SetWristPodVisibility(false);
                UpdateAllFingerLines(Vector3.zero, Vector3.zero, _worldLeftBones, _worldRightBones);
            }
            else
            {
                bool pods = !IsBareHandsActive;
                if (_leftWristGyroPod != null && _leftWristGyroPod.gameObject.activeSelf != (pods && showLeft))
                {
                    _leftWristGyroPod.gameObject.SetActive(pods && showLeft);
                }
                if (_rightWristGyroPod != null && _rightWristGyroPod.gameObject.activeSelf != (pods && showRight))
                {
                    _rightWristGyroPod.gameObject.SetActive(pods && showRight);
                }
            }
        }

        private void Update()
        {
            if (instrument == null)
            {
                instrument = FindAnyObjectByType<RavanhattaInstrument>();
                if (instrument == null) return;
            }

            if (TryUpdateVRInput())
            {
                IsVRControllerActive = true;
                return;
            }

            IsVRControllerActive = false;
            IsHandSkeletonTracked = false;
            IsBareHandsActive = vrInputMode == VRInputMode.BareHandsOnly;
            _hasLeftBareSkeletonBones = false;
            _hasRightBareSkeletonBones = false;
            _hasSmoothedLeftBones = false;
            _hasSmoothedRightBones = false;
            SetHandVisualsVisible(true, true);
            TrackingModeLabel = IsBareHandsActive
                ? "Bare Hands Only (Desktop Preview / No Ctrl)"
                : (vrInputMode == VRInputMode.TapedControllers
                    ? "Desktop (Taped Ctrl Mode)"
                    : "Desktop (Mouse + Keys)");
            UpdateDesktopInput();
        }

        private bool TryUpdateVRInput()
        {
            Transform xrOrigin = (Camera.main != null && Camera.main.transform.parent != null)
                ? Camera.main.transform.parent
                : null;

            bool xrRuntimeActive = Application.platform == RuntimePlatform.Android || UnityEngine.XR.XRSettings.isDeviceActive;
            if (xrRuntimeActive)
            {
                _questHands.TryEnableSimultaneousHands();
            }

            // 1. Poll Meta Quest Optical Bare-Hand Tracking first (unless locked to TapedControllers)
            if (vrInputMode != VRInputMode.TapedControllers)
            {
                bool hasRightBare = _questHands.TryPollNativeHand(false, Time.deltaTime, _bareRight);
                bool hasLeftBare = _questHands.TryPollNativeHand(true, Time.deltaTime, _bareLeft);

                if (!hasRightBare && TryReadHandData(
                    XRNode.RightHand, out _, out Vector3 rPos, out Quaternion rRot,
                    out Vector3 rVel, out Vector3 rAng, _rightTips, out bool rSkel) && rSkel)
                {
                    PopulateBareHandFromXRInputDevice(_bareRight, rPos, rRot, rVel, rAng, _rightTips);
                    hasRightBare = true;
                }

                if (!hasLeftBare && TryReadHandData(
                    XRNode.LeftHand, out _, out Vector3 lPos, out Quaternion lRot,
                    out Vector3 lVel, out Vector3 lAng, _leftTips, out bool lSkel) && lSkel)
                {
                    PopulateBareHandFromXRInputDevice(_bareLeft, lPos, lRot, lVel, lAng, _leftTips);
                    hasLeftBare = true;
                }

                if (hasRightBare || hasLeftBare)
                {
                    UpdateBareHandsInput(hasRightBare, hasLeftBare, xrOrigin);
                    return true;
                }

                if (vrInputMode == VRInputMode.BareHandsOnly)
                {
                    if (xrRuntimeActive)
                    {
                        IsBareHandsActive = true;
                        IsHandSkeletonTracked = false;
                        _hasLeftBareSkeletonBones = false;
                        _hasRightBareSkeletonBones = false;
                        _hasSmoothedLeftBones = false;
                        _hasSmoothedRightBones = false;
                        TrackingModeLabel = "Bare Hands Only (Show Hands to Quest)";
                        MeasuredBowSpeed = 0f;
                        SetHandVisualsVisible(false, false);
                        SyncBowBaseToInstrument();
                        transform.position = _restPosition;
                        transform.rotation = _restRotation;
                        return true;
                    }
                    return false;
                }
            }

            // 2. Fallback / Explicit Taped-Controller IMU Gyro Mode
            bool hasRight = TryReadHandData(
                XRNode.RightHand,
                out UnityEngine.XR.InputDevice rightDevice,
                out Vector3 rightPalmPos,
                out Quaternion rightPalmRot,
                out Vector3 rightVel,
                out Vector3 rightAngVel,
                _rightTips,
                out bool rightHasSkeleton
            );

            if (!hasRight)
            {
                if (xrRuntimeActive)
                {
                    IsBareHandsActive = false;
                    IsHandSkeletonTracked = false;
                    _hasLeftBareSkeletonBones = false;
                    _hasRightBareSkeletonBones = false;
                    _hasSmoothedLeftBones = false;
                    _hasSmoothedRightBones = false;
                    MeasuredBowSpeed = 0f;
                    SetHandVisualsVisible(false, false);
                    SyncBowBaseToInstrument();
                    transform.position = _restPosition;
                    transform.rotation = _restRotation;
                    TrackingModeLabel = "VR Ready — Raise Hands or Controllers";
                    return true;
                }
                return false;
            }

            IsBareHandsActive = false;
            _hasLeftBareSkeletonBones = false;
            _hasRightBareSkeletonBones = false;
            _hasSmoothedLeftBones = false;
            _hasSmoothedRightBones = false;

            Vector3 worldRightPalm = xrOrigin != null ? xrOrigin.TransformPoint(rightPalmPos) : rightPalmPos;
            Quaternion worldRightRot = xrOrigin != null ? xrOrigin.rotation * rightPalmRot : rightPalmRot;
            _latestRightPalmRot = worldRightRot;
            _lastRawRightRot = rightPalmRot;
            _lastWorldRightPalm = worldRightPalm;
            if (rightHasSkeleton && xrOrigin != null)
            {
                for (int i = 0; i < 5; i++)
                {
                    _rightTips[i] = xrOrigin.TransformPoint(_rightTips[i]);
                }
            }

            rightDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float triggerVal);
            rightDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool primaryBtn);

            if (primaryBtn && !_wasPrimaryPressed) instrument.ToggleQuantizeMode();
            _wasPrimaryPressed = primaryBtn;

            float bridgeDepth01 = ComputeBridgeContactDepth01();
            Quaternion relRightRot = _hasRightWristZero ? (_rightWristZeroInv * rightPalmRot) : rightPalmRot;
            float rightWristRoll01 = Mathf.InverseLerp(-35f, 35f, Mathf.DeltaAngle(0f, relRightRot.eulerAngles.z));
            float imuPressure01 = Mathf.Clamp01(0.32f + 0.38f * rightWristRoll01 + 0.30f * bridgeDepth01);

            float skeletonPinch = rightHasSkeleton
                ? Mathf.InverseLerp(openPinchDistance, closedPinchDistance, Vector3.Distance(_rightTips[0], _rightTips[1]))
                : 0f;
            RightPinchStrength01 = Mathf.Clamp01(rightHasSkeleton
                ? Mathf.Max(skeletonPinch, triggerVal)
                : Mathf.Max(imuPressure01, triggerVal));
            IsBowGrasped = true; // Taped controller cradle hold

            // Attach Gaj bow frog ergonomically relative to Right Hand using calibrated taped-controller offset
            Quaternion tapedRot = worldRightRot * _rightBowCalibLocalOffset;
            RavanhattaPhysicsSolver.ResolveBowPose(
                instrument,
                worldRightPalm,
                tapedRot,
                _bowHairFrogMetricOffset,
                _bowHairTipMetricOffset,
                out Vector3 resolvedTapedPos
            );
            transform.position = resolvedTapedPos;
            transform.rotation = tapedRot;

            if (rightVel.sqrMagnitude < 0.0001f && Time.deltaTime > 0f)
            {
                rightVel = (worldRightPalm - _prevRightHandPos) / Time.deltaTime;
            }
            else if (xrOrigin != null)
            {
                rightVel = xrOrigin.TransformDirection(rightVel);
            }
            _prevRightHandPos = worldRightPalm;

            float speed = rightVel.magnitude;
            MeasuredBowSpeed = speed;
            RightPalmWorldPos = worldRightPalm;
            float dirDot = Vector3.Dot(rightVel, instrument.transform.right);
            if (Mathf.Abs(dirDot) > 0.025f)
            {
                CurrentBowDirectionSign = dirDot >= 0f ? 1 : -1;
            }

            // Ghungroo wrist-jerk or angular-velocity flick detection
            Vector3 accel = (rightVel - _prevVelocity) / Mathf.Max(Time.deltaTime, 0.001f);
            _prevVelocity = rightVel;
            if (accel.magnitude > jerkThreshold || rightAngVel.magnitude > 6.5f)
            {
                float ghungrooStrength = Mathf.Max(
                    accel.magnitude / (jerkThreshold * 2.5f),
                    (rightAngVel.magnitude - 4.0f) / 6.5f
                );
                TriggerGhungroo(Mathf.Clamp01(ghungrooStrength));
            }

            // Left hand cradle, wrist-gyro tilt & Andolan / Meend stopping
            bool hasLeft = TryReadHandData(
                XRNode.LeftHand,
                out UnityEngine.XR.InputDevice leftDevice,
                out Vector3 leftPalmPos,
                out Quaternion leftPalmRot,
                out _,
                out Vector3 leftAngVel,
                _leftTips,
                out bool leftHasSkeleton
            );

            Vector3 worldLeftPalm = xrOrigin != null ? xrOrigin.TransformPoint(leftPalmPos) : leftPalmPos;
            Quaternion worldLeftRot = xrOrigin != null ? xrOrigin.rotation * leftPalmRot : leftPalmRot;
            if (hasLeft)
            {
                _latestLeftPalmRot = worldLeftRot;
                _lastRawLeftRot = leftPalmRot;
                _lastWorldLeftPalm = worldLeftPalm;
                instrument.SetWristGyroTilt(leftPalmRot);
            }

            TryAdvanceStartupAutoCalibration(hasLeft, speed, rightAngVel.magnitude, leftAngVel.magnitude, rightDevice, leftDevice);

            if (leftHasSkeleton && xrOrigin != null)
            {
                for (int i = 0; i < 5; i++)
                {
                    _leftTips[i] = xrOrigin.TransformPoint(_leftTips[i]);
                }
            }

            IsHandSkeletonTracked = rightHasSkeleton || leftHasSkeleton;
            TrackingModeLabel = IsHandSkeletonTracked ? "Meta Quest Hand Tracking" : "Quest Controllers (Taped / IMU Gyro)";

            if (hasLeft)
            {
                float fingerT = ApplyLeftFingerStoppingAndAndolan(
                    leftHasSkeleton,
                    worldLeftPalm,
                    leftAngVel,
                    false
                );

                int swaraIdx = Mathf.RoundToInt(fingerT * 12f);
                if (swaraIdx != _lastLeftSwaraHaptic)
                {
                    _lastLeftSwaraHaptic = swaraIdx;
                    if (leftDevice.isValid) leftDevice.SendHapticImpulse(0u, 0.15f, 0.03f);
                }
            }

            if (!rightHasSkeleton)
            {
                SynthesizeFallbackTips(worldRightPalm, worldRightRot, false, _rightTips);
            }
            if (hasLeft && !leftHasSkeleton)
            {
                SynthesizeFallbackTips(worldLeftPalm, worldLeftRot, true, _leftTips);
            }

            SetHandVisualsVisible(hasLeft, true);
            UpdateVisualHandPositions(worldLeftPalm, worldRightPalm, RightPinchStrength01);

            float hairTensionPressure = Mathf.Lerp(0.28f, 1.0f, RightPinchStrength01);
            EvaluateBowBridgeContact(speed, hairTensionPressure, rightDevice);
            return true;
        }

        private float ComputeBridgeContactDepth01()
        {
            if (instrument == null || instrument.bridgePoint == null || bowHairFrog == null || bowHairTip == null)
            {
                return 0.55f;
            }
            Vector3 c = ClosestPointOnSegment(bowHairFrog.position, bowHairTip.position, instrument.bridgePoint.position, out _);
            return Mathf.Clamp01(1f - Vector3.Distance(c, instrument.bridgePoint.position) / Mathf.Max(0.05f, contactRadius));
        }

        private void PopulateBareHandFromXRInputDevice(
            TrackedBareHand dst,
            Vector3 palmPos,
            Quaternion palmRot,
            Vector3 vel,
            Vector3 angVel,
            Vector3[] rawTips)
        {
            dst.IsTracked = true;
            dst.IsHighConfidence = true;
            dst.IsSystemGesture = false;
            dst.HasFullBonePositions = false;
            dst.PalmPos = palmPos;
            dst.WristPos = palmPos;
            dst.PalmRot = palmRot;
            dst.WristRot = palmRot;
            dst.LinearVelocity = vel;
            dst.AngularVelocity = angVel;
            for (int i = 0; i < 5; i++) dst.FingerTips[i] = rawTips[i];
            dst.PinchFlags = 0;
            dst.PinchStrength[0] = 0f;
            dst.PinchStrength[1] = Mathf.InverseLerp(openPinchDistance, closedPinchDistance, Vector3.Distance(rawTips[0], rawTips[1]));
            dst.PinchStrength[2] = Mathf.InverseLerp(openPinchDistance, closedPinchDistance, Vector3.Distance(rawTips[0], rawTips[2]));
            dst.PinchStrength[3] = Mathf.InverseLerp(openPinchDistance, closedPinchDistance, Vector3.Distance(rawTips[0], rawTips[3]));
            dst.PinchStrength[4] = Vector3.Distance(rawTips[0], rawTips[4]) < pinchToggleThreshold ? 0.9f : 0f;
        }

        private static void TransformBareHandToWorld(
            TrackedBareHand src,
            Transform xrOrigin,
            out Vector3 worldPalm,
            out Quaternion worldRot,
            out Vector3 worldVel,
            out Vector3 worldAngVel,
            Vector3[] worldTips,
            Vector3[] worldBones)
        {
            if (xrOrigin != null)
            {
                worldPalm = xrOrigin.TransformPoint(src.PalmPos);
                worldRot = xrOrigin.rotation * src.PalmRot;
                worldVel = xrOrigin.TransformDirection(src.LinearVelocity);
                worldAngVel = xrOrigin.TransformDirection(src.AngularVelocity);
                for (int i = 0; i < 5; i++) worldTips[i] = xrOrigin.TransformPoint(src.FingerTips[i]);
                if (src.HasFullBonePositions)
                {
                    for (int b = 0; b < QuestHandTrackingBridge.MaxHandBones; b++)
                    {
                        worldBones[b] = xrOrigin.TransformPoint(src.BonePositions[b]);
                    }
                }
            }
            else
            {
                worldPalm = src.PalmPos;
                worldRot = src.PalmRot;
                worldVel = src.LinearVelocity;
                worldAngVel = src.AngularVelocity;
                for (int i = 0; i < 5; i++) worldTips[i] = src.FingerTips[i];
                if (src.HasFullBonePositions)
                {
                    for (int b = 0; b < QuestHandTrackingBridge.MaxHandBones; b++)
                    {
                        worldBones[b] = src.BonePositions[b];
                    }
                }
            }
        }

        private void UpdateBareHandsInput(bool hasRightBare, bool hasLeftBare, Transform xrOrigin)
        {
            IsBareHandsActive = true;
            IsHandSkeletonTracked = true;
            IsBowGrasped = true;
            TrackingModeLabel = vrInputMode == VRInputMode.BareHandsOnly
                ? "Meta Quest Bare Hands Only (Zero Ctrl)"
                : "Meta Quest Bare Hands (Auto)";

            Vector3 worldRightPalm = _lastWorldRightPalm;
            float bowSpeed = 0f;
            Vector3 rightAngVel = Vector3.zero;

            if (hasRightBare)
            {
                TransformBareHandToWorld(
                    _bareRight, xrOrigin,
                    out worldRightPalm, out Quaternion worldRightRot,
                    out Vector3 rightVel, out rightAngVel,
                    _rightTips, _worldRightBones
                );

                _hasRightBareSkeletonBones = _bareRight.HasFullBonePositions;
                _latestRightPalmRot = worldRightRot;
                _lastRawRightRot = _bareRight.WristRot;
                _lastWorldRightPalm = worldRightPalm;
                RightPalmWorldPos = worldRightPalm;

                Vector3 pinchMid = (_rightTips[0] + _rightTips[1]) * 0.5f;
                Vector3 gripWorld = Vector3.Lerp(worldRightPalm, pinchMid, 0.38f);
                float grabSignal = Mathf.Max(_bareRight.PinchGrabStrength, _bareRight.PalmGrabStrength);

                SyncBowBaseToInstrument();
                if (!_bareBowGrabbed)
                {
                    if (!IsHoveringConsole && !_bareRight.IsSystemGesture &&
                        grabSignal >= 0.45f && Vector3.Distance(gripWorld, _restPosition) <= 0.45f)
                    {
                        _bareBowGrabbed = true;
                        _bareReleaseTimer = 0f;
                        instrument.TriggerFingerTapTick(0.24f);
                    }
                }
                else
                {
                    if (IsHoveringConsole && grabSignal <= 0.30f)
                    {
                        _bareBowGrabbed = false;
                        _bareReleaseTimer = 0f;
                    }
                    else if (grabSignal <= 0.20f && !_bareRight.IsSystemGesture)
                    {
                        _bareReleaseTimer += Time.deltaTime;
                        if (_bareReleaseTimer >= 0.28f)
                        {
                            _bareBowGrabbed = false;
                            _bareReleaseTimer = 0f;
                        }
                    }
                    else
                    {
                        _bareReleaseTimer = 0f;
                    }
                }

                if (_bareBowGrabbed)
                {
                    Vector3 worldGripAxis = xrOrigin != null
                        ? xrOrigin.TransformDirection(_bareRight.AnatomicalGripAxis)
                        : _bareRight.AnatomicalGripAxis;
                    Vector3 worldDorsal = xrOrigin != null
                        ? xrOrigin.TransformDirection(_bareRight.DorsalNormal)
                        : _bareRight.DorsalNormal;

                    Quaternion seatedYaw = instrument.SeatedAnchorYaw;
                    Vector3 idealLeft = -(seatedYaw * Vector3.right);
                    if (Vector3.Dot(worldGripAxis, idealLeft) < 0f) worldGripAxis = -worldGripAxis;
                    Vector3 bowUp = Vector3.Slerp(worldGripAxis.normalized, idealLeft, 0.35f).normalized;
                    if (Vector3.Dot(bowUp, idealLeft) < 0.20f)
                    {
                        bowUp = Vector3.Slerp(bowUp, idealLeft, 0.55f).normalized;
                    }

                    Vector3 dorsalUp = worldDorsal.sqrMagnitude > 1e-4f ? worldDorsal.normalized : Vector3.up;
                    if (dorsalUp.y < 0f) dorsalUp = -dorsalUp;
                    Vector3 bowArchUp = Vector3.Slerp(Vector3.up, dorsalUp, 0.35f).normalized;
                    // In Gaj_Bow local space, -right is the wooden arch stick (+right faces the horsehair)
                    Vector3 bowRight = -bowArchUp;
                    Vector3 bowForward = Vector3.Cross(bowRight, bowUp);
                    if (bowForward.sqrMagnitude < 1e-4f) bowForward = -(seatedYaw * Vector3.forward);
                    bowForward.Normalize();

                    Quaternion targetRot = Quaternion.LookRotation(bowForward, bowUp);
                    Vector3 targetPos = gripWorld - (targetRot * _bowHandleMetricOffset);

                    // Scale-invariant soft soundboard bow rail clamp (keeps hair riding ON strings above bridge)
                    if (instrument != null && instrument.bridgePoint != null)
                    {
                        Vector3 bridgePos = instrument.bridgePoint.position;
                        Vector3 faceNormal = instrument.transform.forward;
                        if (Vector3.Dot(faceNormal, Camera.main != null ? (Camera.main.transform.position - bridgePos) : -Vector3.forward) < 0f)
                        {
                            faceNormal = -faceNormal;
                        }
                        Vector3 candFrog = targetPos + targetRot * _bowHairFrogMetricOffset;
                        Vector3 candTip = targetPos + targetRot * _bowHairTipMetricOffset;
                        Vector3 closest = ClosestPointOnSegment(candFrog, candTip, bridgePos, out _);
                        Vector3 radial = Vector3.ProjectOnPlane(closest - bridgePos, faceNormal);
                        if (radial.magnitude < 0.28f)
                        {
                            float signedDepth = Vector3.Dot(closest - bridgePos, faceNormal);
                            if (signedDepth < 0.008f)
                            {
                                targetPos += faceNormal * (0.008f - signedDepth);
                            }
                        }
                    }

                    // Keep Gaj bow outside Katori coconut, Dandi neck, and Takht floor while riding above bridge
                    RavanhattaPhysicsSolver.ResolveBowPose(
                        instrument,
                        targetPos,
                        targetRot,
                        _bowHairFrogMetricOffset,
                        _bowHairTipMetricOffset,
                        out targetPos
                    );

                    float blend = Mathf.Clamp01(Time.deltaTime * 22f);
                    if (_bareGrabBlend01 < 0.05f)
                    {
                        _smoothedBowPos = targetPos;
                        _smoothedBowRot = targetRot;
                    }
                    else
                    {
                        _smoothedBowPos = Vector3.Lerp(_smoothedBowPos, targetPos, blend);
                        _smoothedBowRot = Quaternion.Slerp(_smoothedBowRot, targetRot, blend);
                    }
                    _bareGrabBlend01 = 1f;
                    transform.position = _smoothedBowPos;
                    transform.rotation = _smoothedBowRot;

                    float bridgeDepth01 = ComputeBridgeContactDepth01();
                    float geomPinch01 = Mathf.InverseLerp(openPinchDistance, closedPinchDistance, Vector3.Distance(_rightTips[0], _rightTips[1]));
                    float nativePinch01 = Mathf.Max(_bareRight.PinchStrength[1], _bareRight.PinchStrength[2] * 0.85f);
                    float pinch01 = Mathf.Clamp01(Mathf.Max(nativePinch01, geomPinch01));
                    RightPinchStrength01 = Mathf.Clamp01(0.30f + 0.45f * pinch01 + 0.25f * bridgeDepth01);

                    if (rightVel.sqrMagnitude < 0.0001f && Time.deltaTime > 0f && (_prevRightHandPos - worldRightPalm).sqrMagnitude < 0.25f)
                    {
                        rightVel = (worldRightPalm - _prevRightHandPos) / Time.deltaTime;
                    }
                    _prevRightHandPos = worldRightPalm;

                    bowSpeed = rightVel.magnitude;
                    MeasuredBowSpeed = bowSpeed;
                    float dirDot = Vector3.Dot(rightVel, instrument.transform.right);
                    if (Mathf.Abs(dirDot) > 0.025f)
                    {
                        CurrentBowDirectionSign = dirDot >= 0f ? 1 : -1;
                    }

                    Vector3 accel = (rightVel - _prevVelocity) / Mathf.Max(Time.deltaTime, 0.001f);
                    _prevVelocity = rightVel;
                    if (!_bareRight.IsSystemGesture && (accel.magnitude > jerkThreshold * 0.60f || rightAngVel.magnitude > 3.5f))
                    {
                        float ghungrooStrength = Mathf.Max(
                            accel.magnitude / (jerkThreshold * 2.0f),
                            (rightAngVel.magnitude - 2.5f) / 4.5f
                        );
                        TriggerGhungroo(Mathf.Clamp01(ghungrooStrength));
                    }

                    if (!IsHoveringConsole)
                    {
                        float hairTensionPressure = Mathf.Lerp(0.32f, 1.0f, RightPinchStrength01);
                        EvaluateBowBridgeContact(bowSpeed, hairTensionPressure, default);
                    }
                }
                else
                {
                    _bareGrabBlend01 = 0f;
                    MeasuredBowSpeed = 0f;
                    RightPinchStrength01 = Vector3.Distance(gripWorld, _restPosition) <= 0.38f ? 0.65f : 0.25f;
                    transform.position = Vector3.Lerp(transform.position, _restPosition, Mathf.Clamp01(Time.deltaTime * 12f));
                    transform.rotation = Quaternion.Slerp(transform.rotation, _restRotation, Mathf.Clamp01(Time.deltaTime * 12f));
                }
            }
            else
            {
                _hasRightBareSkeletonBones = false;
                _hasSmoothedRightBones = false;
                _bareGrabBlend01 = 0f;
                MeasuredBowSpeed = 0f;
                SyncBowBaseToInstrument();
                transform.position = _restPosition;
                transform.rotation = _restRotation;
            }

            Vector3 worldLeftPalm = _lastWorldLeftPalm;
            Vector3 leftAngVel = Vector3.zero;
            if (hasLeftBare)
            {
                TransformBareHandToWorld(
                    _bareLeft, xrOrigin,
                    out worldLeftPalm, out Quaternion worldLeftRot,
                    out _, out leftAngVel,
                    _leftTips, _worldLeftBones
                );

                _hasLeftBareSkeletonBones = _bareLeft.HasFullBonePositions;
                _latestLeftPalmRot = worldLeftRot;
                _lastRawLeftRot = _bareLeft.WristRot;
                _lastWorldLeftPalm = worldLeftPalm;
                instrument.ClearWristGyroTilt();
            }
            else
            {
                _hasLeftBareSkeletonBones = false;
                _hasSmoothedLeftBones = false;
            }

            bool movingInstrumentWithLeftHand = UpdateBareHandInstrumentMove(
                hasLeftBare,
                worldLeftPalm,
                hasRightBare,
                worldRightPalm
            );

            if (hasLeftBare && !movingInstrumentWithLeftHand)
            {
                ApplyLeftFingerStoppingAndAndolan(
                    true,
                    worldLeftPalm,
                    leftAngVel,
                    _bareLeft.IsSystemGesture,
                    _bareLeft.PinchStrength[4]
                );
            }

            TryAdvanceStartupAutoCalibration(hasLeftBare && hasRightBare, bowSpeed, rightAngVel.magnitude, leftAngVel.magnitude, default, default);
            SetHandVisualsVisible(hasLeftBare, hasRightBare);
            UpdateVisualHandPositions(worldLeftPalm, worldRightPalm, RightPinchStrength01);
        }

        private bool UpdateBareHandInstrumentMove(
            bool hasLeftBare,
            Vector3 worldLeftPalm,
            bool hasRightBare,
            Vector3 worldRightPalm)
        {
            if (instrument == null) return false;

            Vector3 leftPinchMid = hasLeftBare ? (_leftTips[0] + _leftTips[1]) * 0.5f : Vector3.zero;
            float tipGap = hasLeftBare ? Vector3.Distance(_leftTips[0], _leftTips[1]) : 1f;
            float geomPinch = hasLeftBare ? Mathf.InverseLerp(0.042f, 0.018f, tipGap) : 0f;
            float leftPinch = hasLeftBare ? Mathf.Max(_bareLeft.PinchStrength[1], geomPinch) : 0f;

            if (_isMovingInstrument)
            {
                if (!hasLeftBare || _bareLeft.IsSystemGesture || leftPinch <= 0.45f || tipGap >= 0.036f)
                {
                    _isMovingInstrument = false;
                    SyncBowBaseToInstrument();
                    instrument.TriggerFingerTapTick(0.25f);
                    instrument.UpdateMoveHandleFeedback(false, false);
                    return false;
                }

                instrument.ApplyGrabMoveWorldPosition(leftPinchMid + _moveGrabInstrumentOffset);
                SyncBowBaseToInstrument();
                instrument.UpdateMoveHandleFeedback(true, true);
                return true;
            }

            Vector3 orbPos = instrument.MoveHandleWorldPos;
            bool nearOrb = hasLeftBare && Vector3.Distance(leftPinchMid, orbPos) <= 0.085f;
            bool nearBody = false;
            if (hasLeftBare && instrument.FreeMoveModeUnlocked)
            {
                Vector3 neckTop = instrument.nutPoint != null
                    ? instrument.nutPoint.position
                    : instrument.transform.position + instrument.transform.up * 0.45f;
                Vector3 closest = ClosestPointOnSegment(instrument.transform.position, neckTop, leftPinchMid, out _);
                nearBody = Vector3.Distance(leftPinchMid, closest) <= 0.18f;
            }

            bool hovered = nearOrb || nearBody;
            if (hovered && leftPinch >= 0.68f && tipGap <= 0.026f && !_bareLeft.IsSystemGesture)
            {
                _moveUsedLeftHand = true;
                _isMovingInstrument = true;
                _moveGrabInstrumentOffset = instrument.transform.position - leftPinchMid;
                instrument.TriggerFingerTapTick(0.32f);
                instrument.UpdateMoveHandleFeedback(true, true);
                return true;
            }

            instrument.UpdateMoveHandleFeedback(hovered, false);
            return false;
        }

        private float ApplyLeftFingerStoppingAndAndolan(
            bool hasFingerSkeleton,
            Vector3 worldLeftPalm,
            Vector3 leftAngVel,
            bool ignorePinkyPinch,
            float nativePinkyPinch = 0f)
        {
            if (instrument == null || instrument.nutPoint == null || instrument.bridgePoint == null)
            {
                return _smoothedLeftT;
            }

            Vector3 nut = instrument.GetFingerboardWorldPos(0f);
            Vector3 bodyLowerEnd = instrument.GetFingerboardWorldPos(RavanhattaInstrument.MaxFingerboardSpan01);

            float fingerT = _smoothedLeftT;
            string activeFinger = "Index";
            float proximity = 1f;
            bool fingerTouching = true;

            if (hasFingerSkeleton)
            {
                float pinkyGap = Vector3.Distance(_leftTips[0], _leftTips[4]);
                bool allowPinkyStop = !_wasLeftPinkyPinched && nativePinkyPinch < 0.55f && pinkyGap > pinchToggleThreshold * 1.25f;
                int maxFingerIdx = allowPinkyStop ? 4 : 3;

                int bestIdx = 1;
                float bestDist = float.MaxValue;
                for (int f = 1; f <= maxFingerIdx; f++)
                {
                    Vector3 proj = ClosestPointOnSegment(nut, bodyLowerEnd, _leftTips[f], out float unitU);
                    float d = Vector3.Distance(_leftTips[f], proj);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestIdx = f;
                        fingerT = unitU * RavanhattaInstrument.MaxFingerboardSpan01;
                    }
                }
                activeFinger = StoppingFingerNames[bestIdx - 1];
                if (bestDist > 0.115f)
                {
                    fingerTouching = false;
                    proximity = 0f;
                    fingerT = _smoothedLeftT;
                }
                else
                {
                    proximity = Mathf.Clamp01(1f - bestDist / 0.115f);
                }

                if (!ignorePinkyPinch)
                {
                    float pinkyDist = Vector3.Distance(_leftTips[0], _leftTips[4]);
                    bool pinkyPinched = nativePinkyPinch > 0.72f || pinkyDist < pinchToggleThreshold;
                    bool pinkyReleased = nativePinkyPinch < 0.40f && pinkyDist > pinchToggleThreshold * 1.35f;
                    if (pinkyPinched && !_wasLeftPinkyPinched)
                    {
                        _wasLeftPinkyPinched = true;
                        instrument.ToggleQuantizeMode();
                        instrument.TriggerFingerTapTick(0.30f);
                    }
                    else if (pinkyReleased)
                    {
                        _wasLeftPinkyPinched = false;
                    }
                }
            }
            else
            {
                Vector3 proj = ClosestPointOnSegment(nut, bodyLowerEnd, worldLeftPalm, out float unitU);
                fingerT = unitU * RavanhattaInstrument.MaxFingerboardSpan01;
                proximity = Mathf.Clamp01(1f - Vector3.Distance(worldLeftPalm, proj) / 0.22f);
            }

            instrument.SetFingerTouchProximity(proximity);
            _smoothedLeftT = Mathf.Lerp(_smoothedLeftT, fingerT, Time.deltaTime * 5.0f);
            float andolanOffset01 = 0f;
            if (fingerTouching)
            {
                float microOsc = Mathf.Clamp((fingerT - _smoothedLeftT) * 18f, -1f, 1f);
                float wristGyroAndolan = Mathf.Clamp(leftAngVel.z * (IsBareHandsActive ? 0.18f : 0.22f), -1f, 1f);
                float rawAndolan = IsBareHandsActive
                    ? Mathf.Clamp(wristGyroAndolan + microOsc * 0.65f, -1f, 1f)
                    : (!hasFingerSkeleton ? Mathf.Clamp(wristGyroAndolan + microOsc * 0.45f, -1f, 1f) : microOsc);
                andolanOffset01 = instrument.quantizeToSwara ? rawAndolan : rawAndolan * 0.30f;
            }
            instrument.SetFingerPosition01(fingerT, activeFinger, andolanOffset01);
            return fingerT;
        }

        private void TryAdvanceStartupAutoCalibration(
            bool handsPresent,
            float rightSpeed,
            float rightAngMag,
            float leftAngMag,
            UnityEngine.XR.InputDevice rightDevice,
            UnityEngine.XR.InputDevice leftDevice)
        {
            if (_autoCalibratedOnStartup || !handsPresent || IsBareHandsActive) return;

            if (rightSpeed < 0.08f && rightAngMag < 0.6f && leftAngMag < 0.6f)
            {
                _startupStationarySec += Time.deltaTime;
                if (_startupStationarySec >= 2.0f)
                {
                    IsVRControllerActive = true;
                    CalibrateTapedWristZero();
                    if (rightDevice.isValid)
                    {
                        rightDevice.SendHapticImpulse(0u, 0.35f, 0.06f);
                        rightDevice.SendHapticImpulse(0u, 0.55f, 0.08f);
                    }
                    if (leftDevice.isValid)
                    {
                        leftDevice.SendHapticImpulse(0u, 0.35f, 0.06f);
                        leftDevice.SendHapticImpulse(0u, 0.55f, 0.08f);
                    }
                }
            }
            else
            {
                _startupStationarySec = Mathf.MoveTowards(_startupStationarySec, 0f, Time.deltaTime * 0.5f);
            }
        }

        private bool TryReadHandData(
            XRNode node,
            out UnityEngine.XR.InputDevice device,
            out Vector3 palmPos,
            out Quaternion palmRot,
            out Vector3 velocity,
            out Vector3 angVelocity,
            Vector3[] tipsOut,
            out bool hasSkeleton)
        {
            palmPos = Vector3.zero;
            palmRot = Quaternion.identity;
            velocity = Vector3.zero;
            angVelocity = Vector3.zero;
            hasSkeleton = false;
            device = default;

            _xrDevices.Clear();
            InputDevices.GetDevicesAtXRNode(node, _xrDevices);
            if (_xrDevices.Count == 0) return false;

            device = _xrDevices[0];
            if (!device.isValid) return false;

            bool hasHandData = device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.handData, out Hand hand);
            bool hasDevicePos = device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out palmPos);
            device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out palmRot);
            device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceVelocity, out velocity);
            device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceAngularVelocity, out angVelocity);

            if (hasHandData)
            {
                if (hand.TryGetRootBone(out Bone rootBone))
                {
                    if (rootBone.TryGetPosition(out Vector3 rootPos))
                    {
                        palmPos = rootPos;
                        hasDevicePos = true;
                    }
                    if (rootBone.TryGetRotation(out Quaternion rootRot))
                    {
                        palmRot = rootRot;
                    }
                }

                int validTips = 0;
                for (int i = 0; i < FingerOrder.Length; i++)
                {
                    _boneBuffer.Clear();
                    if (hand.TryGetFingerBones(FingerOrder[i], _boneBuffer) && _boneBuffer.Count > 0)
                    {
                        Bone tip = _boneBuffer[_boneBuffer.Count - 1];
                        if (tip.TryGetPosition(out Vector3 tipPos))
                        {
                            tipsOut[i] = tipPos;
                            validTips++;
                        }
                        else
                        {
                            tipsOut[i] = palmPos;
                        }
                    }
                    else
                    {
                        tipsOut[i] = palmPos;
                    }
                }
                hasSkeleton = validTips >= 4;
            }

            return hasDevicePos;
        }

        private void EvaluateBowBridgeContact(float bowSpeed, float bowPressure, UnityEngine.XR.InputDevice rightHand)
        {
            if (instrument.bridgePoint == null || bowHairFrog == null || bowHairTip == null) return;

            Vector3 bridge = instrument.bridgePoint.position;
            Vector3 closest = ClosestPointOnSegment(bowHairFrog.position, bowHairTip.position, bridge, out float tHair);
            float dist = Vector3.Distance(closest, bridge);

            if (dist <= contactRadius && bowSpeed > 0.015f)
            {
                float depthPressure = Mathf.Clamp01(1f - dist / contactRadius);
                float pressure = Mathf.Clamp01(0.45f * depthPressure + 0.55f * bowPressure);
                instrument.ApplyBowFrame(bowSpeed, pressure, tHair);

                if (rightHand.isValid)
                {
                    float slipTex = 0.80f + 0.20f * Mathf.Sin(Time.time * 195f * Mathf.Clamp(bowSpeed, 0.3f, 2.5f));
                    float hapticAmp = Mathf.Clamp01(bowSpeed * 0.48f * pressure * slipTex);
                    rightHand.SendHapticImpulse(0u, hapticAmp, Mathf.Clamp(Time.deltaTime, 0.01f, 0.05f));
                }
            }
        }

        public int CurrentSongNoteIndex { get; private set; }

        public void SelectMelody(int index)
        {
            int count = RavanhattaSongLibrary.Count;
            if (count <= 0)
            {
                CurrentMelodyIndex = 0;
                return;
            }
            CurrentMelodyIndex = ((index % count) + count) % count;
            RavanhattaSongLibrary.MelodyDefinition def = CurrentMelody;
            if (def != null)
            {
                CurrentSongTitle = def.title;
            }
            _songPlayElapsed = 0f;
            _lastSongGhungrooNote = -1;
            CurrentSongNoteIndex = 0;
        }

        public void CycleMelody(int delta)
        {
            SelectMelody(CurrentMelodyIndex + delta);
        }

        public void SelectRedRiverValley()
        {
            SelectMelody(RavanhattaSongLibrary.FindIndexById("red_river_valley"));
        }

        public void StartSelectedMelody(int index, float playbackRate = 1f)
        {
            SelectMelody(index);
            SongPlaybackRate = Mathf.Clamp(playbackRate, 0.25f, 2.0f);
            if (instrument != null) instrument.quantizeToSwara = false;
            IsPlayingSong = true;
            IsAutoBowing = false;
            _songPlayElapsed = 0f;
            _lastSongGhungrooNote = -1;
            _simulatedGhungrooActive = false;
        }

        public void StartRedRiverValley()
        {
            StartSelectedMelody(RavanhattaSongLibrary.FindIndexById("red_river_valley"), 1f);
        }

        public void StopSong()
        {
            IsPlayingSong = false;
            CurrentSongTitle = "";
            CurrentSongLyric = "";
            _simulatedGhungrooActive = false;
            transform.rotation = _restRotation;
        }

        public bool EvaluateSongAtTime(float songTimeSec, out float totalDurationSec)
        {
            RavanhattaSongLibrary.MelodyDefinition activeDef = CurrentMelody;
            SongNote[] notes = (activeDef != null && activeDef.notes != null && activeDef.notes.Length > 0)
                ? activeDef.notes
                : RedRiverValleyNotes;
            string songTitle = (activeDef != null && !string.IsNullOrEmpty(activeDef.title))
                ? activeDef.title
                : "Red River Valley";

            float computedTotal = SongIntroSec + SongTailSec;
            for (int i = 0; i < notes.Length; i++) computedTotal += notes[i].duration;
            totalDurationSec = computedTotal;

            if (instrument == null)
            {
                instrument = FindAnyObjectByType<RavanhattaInstrument>();
                if (instrument == null) return false;
            }
            if (instrument.quantizeToSwara) instrument.quantizeToSwara = false;

            SyncBowBaseToInstrument();

            IsPlayingSong = true;
            CurrentSongTitle = songTitle;
            CurrentSongTimeSec = Mathf.Clamp(songTimeSec, 0f, totalDurationSec);

            float halfTravel = desktopBowSweepAmplitude * 0.80f;
            float baseSa = Mathf.Max(40f, instrument.mandraSaHz);
            float sweepOffset = -halfTravel;
            float bowSpeed = 0f;
            float tiltDeg = 0f;
            float pinch = 0.68f;
            float finger01 = Mathf.Log(196.16f / baseSa, 2f);
            float andolan = 0f;
            string activeFinger = "Index";
            _simulatedGhungrooActive = false;

            if (CurrentSongTimeSec < SongIntroSec)
            {
                CurrentSongLyric = "(Intro)";
                CurrentSongNoteIndex = 0;
                float introU = CurrentSongTimeSec / Mathf.Max(0.01f, SongIntroSec);
                sweepOffset = Mathf.Lerp(0f, -halfTravel, introU);
            }
            else if (CurrentSongTimeSec < totalDurationSec - SongTailSec)
            {
                float tCursor = CurrentSongTimeSec - SongIntroSec;
                int noteIdx = notes.Length - 1;
                float elapsedInNote = 0f;
                float acc = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float nextAcc = acc + notes[i].duration;
                    if (tCursor < nextAcc || i == notes.Length - 1)
                    {
                        noteIdx = i;
                        elapsedInNote = Mathf.Max(0f, tCursor - acc);
                        break;
                    }
                    acc = nextAcc;
                }

                CurrentSongNoteIndex = noteIdx;
                SongNote note = notes[noteIdx];
                float prevHz = noteIdx > 0 ? notes[noteIdx - 1].hz : note.hz;
                float targetF01 = Mathf.Log(note.hz / baseSa, 2f);
                float prevF01 = Mathf.Log(prevHz / baseSa, 2f);

                float dur = Mathf.Max(0.05f, note.duration);
                float u = Mathf.Clamp01(elapsedInNote / dur);
                float slideWin = Mathf.Min(0.14f, dur * 0.28f);
                float slideT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsedInNote / Mathf.Max(0.01f, slideWin)));
                finger01 = Mathf.Lerp(prevF01, targetF01, slideT);

                if (dur >= 0.65f && u > 0.24f)
                {
                    float vibFade = Mathf.Clamp01((u - 0.24f) / 0.20f);
                    andolan = 0.42f * vibFade * Mathf.Sin(CurrentSongTimeSec * 26f);
                }

                float s = u * u * (3f - 2f * u);
                float ds = (6f * u * (1f - u)) / dur;
                float startX = -note.bowDir * halfTravel;
                float endX = note.bowDir * halfTravel;
                sweepOffset = Mathf.Lerp(startX, endX, s);
                bowSpeed = Mathf.Max(0.14f, Mathf.Abs(endX - startX) * ds);
                tiltDeg = Mathf.Sin(u * Mathf.PI) * note.bowDir * 4.5f;
                pinch = dur >= 0.80f ? Mathf.Lerp(0.64f, 0.90f, Mathf.Sin(u * Mathf.PI)) : 0.72f;
                activeFinger = note.finger;
                CurrentSongLyric = note.lyric;
                CurrentBowDirectionSign = note.bowDir >= 0 ? 1 : -1;

                if (note.phraseEndGhungroo && u >= 0.72f)
                {
                    _simulatedGhungrooActive = true;
                    if (Application.isPlaying && _lastSongGhungrooNote != noteIdx)
                    {
                        _lastSongGhungrooNote = noteIdx;
                        TriggerGhungroo(0.75f);
                    }
                }
            }
            else
            {
                SongNote lastNote = notes[notes.Length - 1];
                CurrentSongNoteIndex = notes.Length - 1;
                finger01 = Mathf.Log(lastNote.hz / baseSa, 2f);
                activeFinger = lastNote.finger;
                float tailU = Mathf.Clamp01((CurrentSongTimeSec - (totalDurationSec - SongTailSec)) / Mathf.Max(0.01f, SongTailSec));
                sweepOffset = Mathf.Lerp(lastNote.bowDir * halfTravel, 0f, tailU);
                bowSpeed = Mathf.Lerp(0.18f, 0f, tailU);
                pinch = Mathf.Lerp(0.65f, 0.42f, tailU);
                CurrentSongLyric = "(Fine)";
                _simulatedGhungrooActive = tailU < 0.45f;
            }

            _desktopSweepOffset = sweepOffset;
            MeasuredBowSpeed = bowSpeed;
            RightPinchStrength01 = pinch;

            transform.position = _restPosition + (_restRotation * Vector3.up) * _desktopSweepOffset;
            transform.rotation = _restRotation * Quaternion.Euler(0f, 0f, tiltDeg);

            if (Application.isPlaying)
            {
                instrument.SetFingerPosition01(finger01, activeFinger, andolan);
                if (bowSpeed > 0.015f)
                {
                    instrument.ApplyBowFrame(bowSpeed, pinch, 0.5f + 0.5f * (_desktopSweepOffset / Mathf.Max(0.05f, desktopBowSweepAmplitude)));
                }
            }
            else
            {
                instrument.ApplySimulatedStateForRender(finger01, activeFinger, andolan, bowSpeed, pinch, CurrentSongTimeSec);
            }

            UpdateDesktopHandVisualPose();
            return CurrentSongTimeSec < totalDurationSec;
        }

        public void SetTrackingModeLabel(string label)
        {
            if (!string.IsNullOrEmpty(label)) TrackingModeLabel = label;
        }

        public void CalibrateTapedWristZero()
        {
            _rightWristZeroInv = Quaternion.Inverse(_lastRawRightRot);
            _hasRightWristZero = true;
            SyncBowBaseToInstrument();

            if (IsVRControllerActive)
            {
                if (IsBareHandsActive)
                {
                    _rightBareBowOffset = Quaternion.Inverse(_latestRightPalmRot) * _restRotation;
                }
                else
                {
                    _rightBowCalibLocalOffset = Quaternion.Inverse(_latestRightPalmRot) * _restRotation;
                }
            }
            else
            {
                _rightBowCalibLocalOffset = Quaternion.Euler(75f, 0f, 0f);
                _rightBareBowOffset = Quaternion.Euler(15f, 0f, -82f);
            }

            if (instrument != null)
            {
                instrument.CalibrateLeftWristZero(_lastRawLeftRot);
                if (IsVRControllerActive && Camera.main != null)
                {
                    Quaternion camYaw = Quaternion.Euler(0f, Camera.main.transform.eulerAngles.y, 0f);
                    instrument.RecenterSeatedAnchor(Camera.main.transform.position, camYaw);
                    instrument.CalibrateChestOffset(
                        Camera.main.transform.position,
                        camYaw,
                        _lastWorldLeftPalm,
                        RightPalmWorldPos
                    );
                    if (instrument.shoulderRestMode)
                    {
                        instrument.SetShoulderRestMode(true);
                    }
                    SyncBowBaseToInstrument();
                }
                instrument.TriggerFingerTapTick(0.35f);
            }

            IsTapedWristCalibrated = true;
            _autoCalibratedOnStartup = true;
        }

        private void UpdateDesktopInput()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null)
            {
                if (kb.tabKey.wasPressedThisFrame) instrument.ToggleQuantizeMode();
                if (kb.spaceKey.wasPressedThisFrame) TriggerGhungroo(0.85f);
                if (kb.hKey.wasPressedThisFrame)
                {
                    instrument.ToggleShoulderRestMode();
                    SyncBowBaseToInstrument();
                }
                if (kb.jKey.isPressed) instrument.AdjustSimulatedGyroTilt(new Vector3(0f, 0f, -35f * Time.deltaTime));
                if (kb.kKey.isPressed) instrument.AdjustSimulatedGyroTilt(new Vector3(0f, 0f, 35f * Time.deltaTime));
                if (kb.lKey.wasPressedThisFrame) instrument.AdjustSimulatedGyroTilt(-instrument.GyroscopeEulerOffset);
                if (kb.uKey.wasPressedThisFrame)
                {
                    var ota = FindAnyObjectByType<RavanhattaRemoteUpdater>();
                    if (ota != null) ota.TriggerRemoteUpdateCheck();
                }
                if (kb.bKey.wasPressedThisFrame)
                {
                    if (IsPlayingSong) StopSong();
                    IsAutoBowing = !IsAutoBowing;
                }
                if (kb.rKey.wasPressedThisFrame)
                {
                    if (IsPlayingSong) StopSong();
                    else StartSelectedMelody(CurrentMelodyIndex, SongPlaybackRate);
                }
                if (kb.vKey.wasPressedThisFrame) instrument.ToggleSoundBank();

                Key[] keys =
                {
                    Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6,
                    Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0, Key.Minus, Key.Equals
                };
                for (int i = 0; i < keys.Length; i++)
                {
                    if (kb[keys[i]].wasPressedThisFrame)
                    {
                        if (IsPlayingSong) StopSong();
                        _desktopFinger01 = (float)i / 12f;
                    }
                }
                if (kb.upArrowKey.isPressed)
                {
                    if (IsPlayingSong) StopSong();
                    _desktopFinger01 = Mathf.Clamp01(_desktopFinger01 - Time.deltaTime * 0.45f);
                }
                if (kb.downArrowKey.isPressed)
                {
                    if (IsPlayingSong) StopSong();
                    _desktopFinger01 = Mathf.Clamp01(_desktopFinger01 + Time.deltaTime * 0.45f);
                }
            }

            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    if (IsPlayingSong) StopSong();
                    _desktopFinger01 = Mathf.Clamp01(_desktopFinger01 - Mathf.Sign(scroll) * 0.035f);
                }
                if (mouse.leftButton.isPressed && IsPlayingSong)
                {
                    StopSong();
                }
            }

            if (IsPlayingSong)
            {
                RavanhattaSongLibrary.MelodyDefinition active = CurrentMelody;
                string title = active != null ? active.title : "Red River Valley";
                TrackingModeLabel = $"Auto Performance ({title})";
                IsDesktopBowing = true;
                _songPlayElapsed += Time.deltaTime * Mathf.Clamp(SongPlaybackRate, 0.25f, 2.0f);
                if (!EvaluateSongAtTime(_songPlayElapsed, out float totalDur) || _songPlayElapsed >= totalDur)
                {
                    _songPlayElapsed = 0f;
                    _lastSongGhungrooNote = -1;
                }
                return;
            }

            if (!instrument.IsTestStrokeActive)
            {
                instrument.SetFingerPosition01(_desktopFinger01, "Index", 0f);
            }

            SyncBowBaseToInstrument();

            bool mouseBowing = mouse != null && mouse.leftButton.isPressed;
            IsDesktopBowing = mouseBowing || IsAutoBowing;

            if (mouseBowing && mouse != null)
            {
                float nx = (mouse.position.ReadValue().x / Mathf.Max(Screen.width, 1)) - 0.5f;
                float targetOffset = Mathf.Clamp(nx * 2.2f, -1f, 1f) * desktopBowSweepAmplitude;
                float prevOffset = _desktopSweepOffset;
                _desktopSweepOffset = Mathf.Lerp(_desktopSweepOffset, targetOffset, Time.deltaTime * 16f);
                float delta = _desktopSweepOffset - prevOffset;
                if (Mathf.Abs(delta) > 0.0004f) CurrentBowDirectionSign = delta >= 0f ? 1 : -1;
                float speed = Mathf.Abs(delta) / Mathf.Max(Time.deltaTime, 0.001f);
                MeasuredBowSpeed = speed;
                RightPinchStrength01 = 0.72f;
                transform.position = _restPosition + (_restRotation * Vector3.up) * _desktopSweepOffset;
                transform.rotation = _restRotation;
                if (speed > 0.015f)
                {
                    instrument.ApplyBowFrame(speed, 0.72f, 0.5f + 0.5f * (_desktopSweepOffset / desktopBowSweepAmplitude));
                }
                if (speed > 1.8f) TriggerGhungroo(0.45f);
            }
            else if (IsAutoBowing || instrument.IsTestStrokeActive)
            {
                float prevOffset = _desktopSweepOffset;
                _desktopSweepOffset = Mathf.Sin(Time.time * 3.4f) * (desktopBowSweepAmplitude * 0.78f);
                float delta = _desktopSweepOffset - prevOffset;
                if (Mathf.Abs(delta) > 0.0004f) CurrentBowDirectionSign = delta >= 0f ? 1 : -1;
                float speed = Mathf.Abs(delta) / Mathf.Max(Time.deltaTime, 0.001f);
                MeasuredBowSpeed = speed;
                RightPinchStrength01 = 0.72f;
                transform.position = _restPosition + (_restRotation * Vector3.up) * _desktopSweepOffset;
                transform.rotation = _restRotation;
            }
            else
            {
                _desktopSweepOffset = Mathf.MoveTowards(_desktopSweepOffset, 0f, Time.deltaTime * 0.4f);
                transform.position = _restPosition + (_restRotation * Vector3.up) * _desktopSweepOffset;
                transform.rotation = _restRotation;
                MeasuredBowSpeed = 0f;
            }

            UpdateDesktopHandVisualPose();
        }

        private void UpdateDesktopHandVisualPose()
        {
            if (instrument == null) return;

            Vector3 activeFingerPos = instrument.fingerIndicator != null
                ? instrument.fingerIndicator.position
                : instrument.GetFingerboardWorldPos(instrument.CurrentFinger01);

            Vector3 ravOuter = instrument.transform.right;
            Vector3 ravUp = instrument.transform.up;
            Vector3 ravFront = instrument.transform.forward;

            // Left hand: cradle bamboo Dandi underneath/outer-left while active stopping fingertip presses the front melody string
            float activeOffsetIdx = instrument.ActiveLeftFingerName == "Ring" ? 2f
                : (instrument.ActiveLeftFingerName == "Middle" ? 1f : 0f);
            Vector3 indexBase = activeFingerPos + ravUp * (activeOffsetIdx * 0.021f);

            Vector3 leftPalm = indexBase + ravOuter * 0.030f + ravFront * 0.002f - ravUp * 0.024f;
            Vector3 leftFallbackToElbow = (ravFront * 0.58f + ravOuter * 0.52f - ravUp * 0.63f).normalized;
            Vector3 leftToElbow = _leftElbowHintWorld.HasValue && (_leftElbowHintWorld.Value - leftPalm).sqrMagnitude > 0.0025f
                ? Vector3.Slerp((_leftElbowHintWorld.Value - leftPalm).normalized, leftFallbackToElbow, 0.15f).normalized
                : leftFallbackToElbow;
            Vector3 leftWrist = leftPalm + leftToElbow * 0.052f;

            _leftTips[0] = indexBase + ravOuter * 0.020f - ravFront * 0.010f + ravUp * 0.010f;
            _leftTips[1] = indexBase + ravFront * (activeOffsetIdx == 0f ? 0.006f : 0.015f);
            _leftTips[2] = indexBase - ravUp * 0.021f + ravFront * (activeOffsetIdx == 1f ? 0.006f : 0.015f);
            _leftTips[3] = indexBase - ravUp * 0.042f + ravFront * (activeOffsetIdx == 2f ? 0.006f : 0.016f);
            _leftTips[4] = indexBase - ravUp * 0.061f + ravOuter * 0.010f + ravFront * 0.016f;

            Vector3 leftAim = (leftPalm - leftWrist).sqrMagnitude > 1e-5f
                ? (leftPalm - leftWrist).normalized
                : -leftFallbackToElbow;
            Vector3 leftDorsal = Vector3.ProjectOnPlane(ravOuter * 0.80f - ravFront * 0.35f - ravUp * 0.30f, leftAim);
            if (leftDorsal.sqrMagnitude < 1e-5f) leftDorsal = ravOuter;
            leftDorsal.Normalize();
            _latestLeftPalmRot = Quaternion.LookRotation(leftAim, leftDorsal);

            // Right hand: anchor firmly on the red wrapped wooden bow handle (Gaj_Handle_Wrap)
            Vector3 handleCenter = transform.position + transform.rotation * _bowHandleMetricOffset;
            Vector3 bowHairDir = (bowHairTip != null && bowHairFrog != null && (bowHairTip.position - bowHairFrog.position).sqrMagnitude > 1e-4f)
                ? (bowHairTip.position - bowHairFrog.position).normalized
                : transform.up;

            Vector3 bodyRight = -ravOuter;
            Vector3 rightFallbackToElbow = (ravFront * 0.62f + bodyRight * 0.56f - Vector3.up * 0.55f).normalized;
            Vector3 rightToElbow = _rightElbowHintWorld.HasValue && (_rightElbowHintWorld.Value - handleCenter).sqrMagnitude > 0.0025f
                ? Vector3.Slerp((_rightElbowHintWorld.Value - handleCenter).normalized, rightFallbackToElbow, 0.15f).normalized
                : rightFallbackToElbow;
            Vector3 rightWrist = handleCenter + rightToElbow * 0.054f;
            Vector3 rightPalm = Vector3.Lerp(rightWrist, handleCenter, 0.62f);

            Vector3 rightAim = (handleCenter - rightWrist).sqrMagnitude > 1e-5f
                ? (handleCenter - rightWrist).normalized
                : -rightFallbackToElbow;
            Vector3 rawRightDorsal = Vector3.up * 0.82f + bodyRight * 0.30f - ravFront * 0.22f;
            Vector3 rightDorsal = Vector3.ProjectOnPlane(rawRightDorsal, rightAim);
            if (rightDorsal.sqrMagnitude < 1e-4f) rightDorsal = Vector3.up;
            rightDorsal.Normalize();
            _latestRightPalmRot = Quaternion.LookRotation(rightAim, rightDorsal);

            Vector3 gripWrapOut = Vector3.Cross(bowHairDir, rightDorsal);
            if (gripWrapOut.sqrMagnitude < 1e-4f) gripWrapOut = rightAim;
            gripWrapOut.Normalize();
            if (Vector3.Dot(gripWrapOut, rightAim) < 0f) gripWrapOut = -gripWrapOut;

            _rightTips[0] = handleCenter + bowHairDir * 0.014f - rightDorsal * 0.015f + gripWrapOut * 0.006f;
            _rightTips[1] = handleCenter + bowHairDir * 0.022f - rightDorsal * 0.008f + gripWrapOut * 0.014f;
            _rightTips[2] = handleCenter + bowHairDir * 0.004f - rightDorsal * 0.011f + gripWrapOut * 0.015f;
            _rightTips[3] = handleCenter - bowHairDir * 0.014f - rightDorsal * 0.013f + gripWrapOut * 0.013f;
            _rightTips[4] = handleCenter - bowHairDir * 0.030f - rightDorsal * 0.014f + gripWrapOut * 0.009f;

            if (_offlineBareHandSim)
            {
                IsBareHandsActive = true;
                Synthesize24BonesFromPalmAndTips(leftWrist, leftPalm, leftDorsal, _leftTips, _worldLeftBones, true);
                Synthesize24BonesFromPalmAndTips(rightWrist, rightPalm, rightDorsal, _rightTips, _worldRightBones, false);
                _hasLeftBareSkeletonBones = true;
                _hasRightBareSkeletonBones = true;
                SetHandVisualsVisible(true, true);
            }

            if (instrument != null && !_offlineBareHandSim)
            {
                leftPalm = RavanhattaPhysicsSolver.ResolveFingerAgainstDandi(instrument, leftPalm, 0.012f);
                rightPalm = RavanhattaPhysicsSolver.ResolvePalmAgainstKatori(instrument, rightPalm, 0.018f);
                for (int i = 0; i < 5; i++)
                {
                    _leftTips[i] = RavanhattaPhysicsSolver.ResolveFingerAgainstDandi(instrument, _leftTips[i], 0.005f);
                    _rightTips[i] = RavanhattaPhysicsSolver.ResolvePalmAgainstKatori(instrument, _rightTips[i], 0.005f);
                }
            }
            UpdateVisualHandPositions(leftPalm, rightPalm, RightPinchStrength01);
        }

        private static void Synthesize24BonesFromPalmAndTips(
            Vector3 wristPos,
            Vector3 palmPos,
            Vector3 dorsalUp,
            Vector3[] tips,
            Vector3[] outBones,
            bool isLeftHand)
        {
            if (outBones == null || outBones.Length < 24 || tips == null || tips.Length < 5) return;
            Vector3 up = dorsalUp.sqrMagnitude > 1e-4f ? dorsalUp.normalized : Vector3.up;
            Vector3 palmDir = (palmPos - wristPos).sqrMagnitude > 1e-5f ? (palmPos - wristPos).normalized : Vector3.forward;
            Vector3 thumbSide = Vector3.Cross(up, palmDir).normalized * (isLeftHand ? 1f : -1f);

            outBones[0] = wristPos;
            outBones[1] = wristPos + palmDir * 0.015f;

            // Thumb: 0 -> 2 -> 3 -> 4 -> 5 -> 19
            Vector3 thBase = Vector3.Lerp(wristPos, palmPos, 0.44f) + thumbSide * 0.022f;
            outBones[2] = thBase;
            outBones[3] = Vector3.Lerp(thBase, tips[0], 0.34f) + up * 0.008f;
            outBones[4] = Vector3.Lerp(thBase, tips[0], 0.68f) + up * 0.008f;
            outBones[5] = Vector3.Lerp(thBase, tips[0], 0.88f) + up * 0.004f;
            outBones[19] = tips[0];

            // Index (6,7,8,20), Middle (9,10,11,21), Ring (12,13,14,22), Pinky (15,16,17,18,23)
            float[] sideOffsets = { 0.021f, 0.005f, -0.011f, -0.026f };
            int[] mcpIdx = { 6, 9, 12, 16 };
            for (int f = 0; f < 4; f++)
            {
                Vector3 tip = tips[f + 1];
                Vector3 mcp = palmPos + palmDir * 0.026f + thumbSide * sideOffsets[f] + up * 0.005f;
                Vector3 pip = Vector3.Lerp(mcp, tip, 0.44f) + up * 0.016f;
                Vector3 dip = Vector3.Lerp(mcp, tip, 0.74f) + up * 0.010f;
                if (f < 3)
                {
                    int b = mcpIdx[f];
                    outBones[b] = mcp;
                    outBones[b + 1] = pip;
                    outBones[b + 2] = dip;
                    outBones[20 + f] = tip;
                }
                else
                {
                    outBones[15] = Vector3.Lerp(wristPos, mcp, 0.55f) - thumbSide * 0.010f;
                    outBones[16] = mcp;
                    outBones[17] = pip;
                    outBones[18] = dip;
                    outBones[23] = tip;
                }
            }
        }

        private static void SynthesizeFallbackTips(Vector3 palmPos, Quaternion rot, bool isLeft, Vector3[] tipsOut)
        {
            float side = isLeft ? -1f : 1f;
            tipsOut[0] = palmPos + rot * new Vector3(-side * 0.032f, 0.018f, 0.025f);
            tipsOut[1] = palmPos + rot * new Vector3(0.015f, 0.022f, 0.055f);
            tipsOut[2] = palmPos + rot * new Vector3(0.0f, 0.020f, 0.060f);
            tipsOut[3] = palmPos + rot * new Vector3(-side * 0.015f, 0.015f, 0.055f);
            tipsOut[4] = palmPos + rot * new Vector3(-side * 0.028f, 0.008f, 0.045f);
        }

        private void UpdateVisualHandPositions(Vector3 leftPalm, Vector3 rightPalm, float pinchStrength)
        {
            Vector3[] leftRenderBones = _worldLeftBones;
            Vector3[] rightRenderBones = _worldRightBones;
            Vector3 visLeftPalm = leftPalm;
            Vector3 visRightPalm = rightPalm;

            float solverDt = Application.isPlaying ? Mathf.Max(Time.deltaTime, 0.001f) : (1f / 24f);

            if (_hasLeftBareSkeletonBones && _worldLeftBones != null)
            {
                if (instrument != null)
                {
                    RavanhattaPhysicsSolver.ResolveHandSkeletonAgainstInstrument(
                        instrument, _worldLeftBones, _resolvedLeftBones,
                        _offlineBareHandSim ? null : _smoothedLeftBones,
                        ref _hasSmoothedLeftBones, true, solverDt);
                    leftRenderBones = _resolvedLeftBones;
                    visLeftPalm = (_resolvedLeftBones[0] + _resolvedLeftBones[9]) * 0.5f;
                }
            }
            else
            {
                _hasSmoothedLeftBones = false;
            }

            if (_hasRightBareSkeletonBones && _worldRightBones != null)
            {
                if (instrument != null)
                {
                    RavanhattaPhysicsSolver.ResolveHandSkeletonAgainstInstrument(
                        instrument, _worldRightBones, _resolvedRightBones,
                        _offlineBareHandSim ? null : _smoothedRightBones,
                        ref _hasSmoothedRightBones, false, solverDt);
                    rightRenderBones = _resolvedRightBones;
                    visRightPalm = (_resolvedRightBones[0] + _resolvedRightBones[9]) * 0.5f;
                }
            }
            else
            {
                _hasSmoothedRightBones = false;
            }

            RightPalmWorldPos = visRightPalm;
            LeftWristWorldPos = _hasLeftBareSkeletonBones && leftRenderBones != null
                ? leftRenderBones[0]
                : (visLeftPalm - (_latestLeftPalmRot * Vector3.forward) * 0.052f);
            RightWristWorldPos = _hasRightBareSkeletonBones && rightRenderBones != null
                ? rightRenderBones[0]
                : (visRightPalm - (_latestRightPalmRot * Vector3.forward) * 0.052f);
            LeftWristWorldRot = _latestLeftPalmRot;
            RightWristWorldRot = _latestRightPalmRot;
            bool leftActive = _leftPalmMarker != null && _leftPalmMarker.parent != null && _leftPalmMarker.parent.gameObject.activeSelf;
            bool rightActive = _rightPalmMarker != null && _rightPalmMarker.parent != null && _rightPalmMarker.parent.gameObject.activeSelf;
            HasTrackedLeftWrist = leftActive && (_hasLeftBareSkeletonBones || visLeftPalm.sqrMagnitude > 0.0001f);
            HasTrackedRightWrist = rightActive && (_hasRightBareSkeletonBones || visRightPalm.sqrMagnitude > 0.0001f);
            HasTrackedWrists = HasTrackedLeftWrist || HasTrackedRightWrist;
            if (_leftPalmMarker != null)
            {
                _leftPalmMarker.position = visLeftPalm;
                _leftPalmMarker.localScale = Vector3.one * (IsBareHandsActive ? 0.0065f : 0.011f);
            }
            if (_leftFingerMarkers != null)
            {
                int activeStopIdx = instrument != null && instrument.ActiveLeftFingerName == "Ring"
                    ? 3
                    : (instrument != null && instrument.ActiveLeftFingerName == "Middle" ? 2 : 1);
                for (int i = 0; i < 5; i++)
                {
                    if (_leftFingerMarkers[i] == null) continue;
                    _leftFingerMarkers[i].position = (_hasLeftBareSkeletonBones && leftRenderBones != null)
                        ? leftRenderBones[19 + i]
                        : _leftTips[i];
                    if (IsBareHandsActive)
                    {
                        float dotSize = (i == activeStopIdx) ? 0.0095f : (i == 0 ? 0.0060f : 0.0042f);
                        _leftFingerMarkers[i].localScale = Vector3.one * dotSize;
                    }
                }
            }

            if (_rightPalmMarker != null) _rightPalmMarker.position = visRightPalm;
            if (_rightFingerMarkers != null)
            {
                for (int i = 0; i < 5; i++)
                {
                    if (_rightFingerMarkers[i] == null) continue;
                    _rightFingerMarkers[i].position = (_hasRightBareSkeletonBones && rightRenderBones != null)
                        ? rightRenderBones[19 + i]
                        : _rightTips[i];
                }
            }

            SetWristPodVisibility(!IsBareHandsActive);
            if (_leftWristGyroPod != null && !IsBareHandsActive)
            {
                _leftWristGyroPod.position = visLeftPalm - (_latestLeftPalmRot * Vector3.forward) * 0.026f + (_latestLeftPalmRot * Vector3.up) * 0.012f;
                _leftWristGyroPod.rotation = _latestLeftPalmRot;
            }
            if (_rightWristGyroPod != null && !IsBareHandsActive)
            {
                _rightWristGyroPod.position = visRightPalm - (_latestRightPalmRot * Vector3.forward) * 0.024f + (_latestRightPalmRot * Vector3.up) * 0.012f;
                _rightWristGyroPod.rotation = _latestRightPalmRot;
            }
            UpdateAllFingerLines(visLeftPalm, visRightPalm, leftRenderBones, rightRenderBones);

            if (_rightPinchBridge != null)
            {
                bool showPinchRod = !IsBareHandsActive
                    && Application.platform != RuntimePlatform.Android
                    && !UnityEngine.XR.XRSettings.isDeviceActive;
                if (_rightPinchBridge.gameObject.activeSelf != showPinchRod)
                {
                    _rightPinchBridge.gameObject.SetActive(showPinchRod);
                }
                if (showPinchRod)
                {
                    Vector3 a = _rightTips[0];
                    Vector3 b = _rightTips[1];
                    Vector3 delta = b - a;
                    float len = Mathf.Max(0.004f, delta.magnitude);
                    _rightPinchBridge.position = (a + b) * 0.5f;
                    if (delta.sqrMagnitude > 1e-6f)
                    {
                        _rightPinchBridge.rotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
                    }
                    _rightPinchBridge.localScale = new Vector3(0.0045f, len * 0.5f, 0.0045f);
                }
            }

            if (_rightMarkerRenderers != null)
            {
                Color gold = new Color(0.96f, 0.72f, 0.24f);
                float glow = Mathf.Lerp(0.55f, 1.95f, pinchStrength);
                for (int i = 0; i < 2; i++)
                {
                    var r = _rightMarkerRenderers[i];
                    if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_EmissionColor"))
                    {
                        r.sharedMaterial.SetColor("_EmissionColor", gold * glow);
                    }
                }
            }
        }

        private void UpdateAllFingerLines(Vector3 leftPalm, Vector3 rightPalm, Vector3[] leftBones, Vector3[] rightBones)
        {
            bool leftVisible = _leftPalmMarker != null && _leftPalmMarker.parent != null && _leftPalmMarker.parent.gameObject.activeSelf;
            bool rightVisible = _rightPalmMarker != null && _rightPalmMarker.parent != null && _rightPalmMarker.parent.gameObject.activeSelf;
            bool showLeft = IsBareHandsActive && leftVisible && (_hasLeftBareSkeletonBones || leftPalm.sqrMagnitude > 0.0001f);
            bool showRight = IsBareHandsActive && rightVisible && (_hasRightBareSkeletonBones || rightPalm.sqrMagnitude > 0.0001f);
            bool drawLeftMesh = useRealisticHands && showLeft && _hasLeftBareSkeletonBones && _leftHandMesh != null;
            bool drawRightMesh = useRealisticHands && showRight && _hasRightBareSkeletonBones && _rightHandMesh != null;
            IsHandMeshRendered = drawLeftMesh || drawRightMesh;
            if (_leftHandMesh != null) _leftHandMesh.UpdateMesh(leftBones, drawLeftMesh, _leftElbowHintWorld, _leftWristSocketHintWorld);
            if (_rightHandMesh != null) _rightHandMesh.UpdateMesh(rightBones, drawRightMesh, _rightElbowHintWorld, _rightWristSocketHintWorld);
            SetRenderersEnabled(_leftMarkerRenderers, !drawLeftMesh);
            SetRenderersEnabled(_rightMarkerRenderers, !drawRightMesh);
            UpdateFingerLineGroup(_leftFingerLines, showLeft && !drawLeftMesh, _hasLeftBareSkeletonBones, leftBones, leftPalm, _leftTips, 0.0016f);
            UpdateFingerLineGroup(_rightFingerLines, showRight && !drawRightMesh, _hasRightBareSkeletonBones, rightBones, rightPalm, _rightTips, 0.0026f);
        }

        private static void UpdateFingerLineGroup(
            LineRenderer[] lines,
            bool active,
            bool hasFullBones,
            Vector3[] worldBones,
            Vector3 fallbackPalm,
            Vector3[] fallbackTips,
            float lineWidth)
        {
            if (lines == null) return;
            for (int f = 0; f < lines.Length && f < 5; f++)
            {
                LineRenderer lr = lines[f];
                if (lr == null) continue;
                lr.startWidth = lineWidth;
                lr.endWidth = lineWidth;
                if (!active)
                {
                    lr.enabled = false;
                    continue;
                }

                lr.enabled = true;
                if (hasFullBones)
                {
                    int[] chain = FingerBoneChains[f];
                    if (lr.positionCount != chain.Length) lr.positionCount = chain.Length;
                    for (int k = 0; k < chain.Length; k++)
                    {
                        lr.SetPosition(k, worldBones[chain[k]]);
                    }
                }
                else
                {
                    if (lr.positionCount != 2) lr.positionCount = 2;
                    lr.SetPosition(0, fallbackPalm);
                    lr.SetPosition(1, fallbackTips[f]);
                }
            }
        }

        private static Vector3 ClosestPointOnSegment(Vector3 a, Vector3 b, Vector3 p, out float t)
        {
            Vector3 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-6f)
            {
                t = 0f;
                return a;
            }
            t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq);
            return a + ab * t;
        }
    }
}
