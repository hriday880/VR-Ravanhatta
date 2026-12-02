using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace VRRavanhatta
{
    public enum LearnStage
    {
        Stage1_PostureAndBow = 1,
        Stage2_SwaraStopping = 2,
        Stage3_RajasthaniTechniques = 3,
        Stage4_SongMastery = 4
    }

    public enum SongPracticePhase
    {
        WaitForMe = 0,
        TempoFlow = 1,
        InstructorDemo = 2
    }

    /// <summary>
    /// 4-Stage progressive Ravanhatta coach with direct 3D on-instrument guides,
    /// hands-free 3D bow-tip holographic pads for taped VR controllers, and full 12-melody scoring.
    /// </summary>
    public class RavanhattaLearnController : MonoBehaviour
    {
        [Header("Scene References")]
        public RavanhattaInstrument instrument;
        public GajBowController bowController;

        [Header("Coach Tuning")]
        public float swaraHoldDurationSec = 0.45f;
        public float pitchToleranceCents = 45f;
        public float bowTipPadRadius = 0.068f;
        public float padDwellDurationSec = 0.55f;

        public bool LearnModeEnabled { get; private set; } = true;
        public LearnStage CurrentStage { get; private set; } = LearnStage.Stage1_PostureAndBow;
        public SongPracticePhase PracticePhase { get; private set; } = SongPracticePhase.WaitForMe;
        public float SpeedMultiplier { get; private set; } = 0.75f;
        public int CurrentStepIndex { get; private set; }
        public int TotalStepsInStage { get; private set; } = 4;
        public float CurrentStepHold01 { get; private set; }
        public float SessionAccuracyPercent { get; private set; } = 100f;
        public int CurrentStreak { get; private set; }
        public string StageTitleLabel { get; private set; } = "Stage 1/4: Posture & Bow Control";
        public string PromptHeadline { get; private set; } = "Hold level wrist cradle (-18..18 deg)";
        public string CoachFeedbackLabel { get; private set; } = "Level instrument & rest bow on bridge";
        public string RequiredFingerLabel { get; private set; } = "Index";
        public string RequiredNoteLabel { get; private set; } = "Sa (D3)";
        public int RequiredBowDir { get; private set; } = 1;
        public float TargetFrequencyHz { get; private set; } = 147.12f;
        public int TouchPadCount => _touchPads.Count;

        private struct SwaraDrill
        {
            public string label;
            public float hz;
            public string finger;
            public int bowDir;
        }

        private static readonly SwaraDrill[] Stage2Swaras =
        {
            new SwaraDrill { label = "Sa (D3 Open)",    hz = 147.12f, finger = "Index",  bowDir = +1 },
            new SwaraDrill { label = "Re (E3 Shuddha)", hz = 165.34f, finger = "Index",  bowDir = -1 },
            new SwaraDrill { label = "Ga (F#3 Tivra)",  hz = 183.90f, finger = "Middle", bowDir = +1 },
            new SwaraDrill { label = "Ma (G3 Komal)",   hz = 196.16f, finger = "Middle", bowDir = -1 },
            new SwaraDrill { label = "Pa (A3 Pancham)", hz = 220.68f, finger = "Ring",   bowDir = +1 },
            new SwaraDrill { label = "Dha (B3)",        hz = 248.27f, finger = "Ring",   bowDir = -1 },
            new SwaraDrill { label = "Ni (C#4)",        hz = 277.18f, finger = "Middle", bowDir = +1 },
            new SwaraDrill { label = "Taar Sa (D4)",    hz = 294.24f, finger = "Ring",   bowDir = -1 }
        };

        private static readonly string[] Stage1DrillPrompts =
        {
            "Wrist Cradle: Level Dandi (-18..18 deg)",
            "Down-Bow Stroke (-->): Draw smoothly",
            "Up-Bow Stroke (<--): Push smoothly",
            "Rosin Pressure Swell: Roll wrist >= 65%"
        };

        private static readonly string[] Stage3DrillPrompts =
        {
            "Meend Glide: Slide Sa (D3) up to Taar Sa (D4)",
            "Wrist-Gyro Andolan: Vibrato on Pa (220.68 Hz)",
            "Ghungroo Accent: Flick wrist > 6.5 rad/s"
        };

        private enum PadAction
        {
            ToggleLearnMode = 0,
            CycleStage = 1,
            PrevSong = 2,
            NextSong = 3,
            CyclePhase = 4,
            CycleSpeed = 5,
            ToggleHold = 6,
            CycleInputMode = 7,
            ToggleMoveMode = 8,
            ResetPosition = 9,
            CalibrateWrist = 10,
            CycleCameraMode = 11,
            ToggleRecordAvatar = 12,
            ToggleKeyLight = 13,
            ToggleSpotlight = 14,
            ToggleWarmRim = 15,
            ToggleDiyaGlow = 16,
            ToggleCoolFill = 17,
            ToggleRecordOverlays = 18
        }

        private class HolographicPad
        {
            public PadAction action;
            public Transform root;
            public Renderer panelRenderer;
            public Image bgImage;
            public Image fillBar;
            public Text labelText;
            public string baseText;
            public float dwellSec;
            public float cooldownUntil;
            public Color customIdleColor;
            public bool hasCustomIdleColor;
        }

        private class AxisJoystick3D
        {
            public int axis;
            public Transform baseRoot;
            public Transform pivotStem;
            public Transform knobBall;
            public Renderer knobRend;
            public Renderer stemRend;
            public Text titleLabel;
            public Text valueLabel;
            public Color baseColor;
            public float currentDeflect;
        }

        private readonly List<HolographicPad> _touchPads = new List<HolographicPad>(10);
        private readonly List<AxisJoystick3D> _axisJoysticks = new List<AxisJoystick3D>(3);
        private int _activeJoystickIdx = -1;
        private bool _activeJoyUsesLeftHand;
        private Transform _guidesRoot;
        private LineRenderer _targetHalo;
        private Transform _targetDisc;
        private Renderer _targetDiscRend;
        private LineRenderer _nextHalo;
        private LineRenderer _slideTrail;
        private Transform _bowArrowRoot;
        private Renderer[] _bowArrowRenderers;
        private Transform _padsRoot;

        private Transform _targetHaloTagRoot;
        private Image _targetHaloTagBg;
        private Text _targetHaloTagText;
        private Transform _nextHaloTagRoot;
        private Image _nextHaloTagBg;
        private Text _nextHaloTagText;
        private Transform _bowArrowTagRoot;
        private Image _bowArrowTagBg;
        private Text _bowArrowTagText;

        private float _stepHoldSec;
        private float _stepGraceUntil;
        private bool _meendStartCaptured;
        private float _tempoSongTimeSec;
        private int _scoreSamples;
        private int _scoreHits;
        private Shader _cachedLitShader;
        private float _stage3GhungrooLatchUntil;
        private string _customTargetTagOverride;
        private RavanhattaVRSceneBuilder _sceneBuilder;
        private RavanhattaRhythmHighway _rhythmHighway;
        private GajBowController.SongNote[] _stage2NotesCache;
        private GameObject _learnCoachPanelGo;
        private GameObject _cachedSwaraMarkersGo;
        private int _lastMetronomeBeatIndex = int.MinValue;
        private float _waitVisualCursor;

        private void Awake()
        {
            ResolveReferences();
            EnsureVisualObjects();
            ApplyStageMetadata();
        }

        private void Start()
        {
            if (Application.platform == RuntimePlatform.Android && CurrentStage == LearnStage.Stage1_PostureAndBow)
            {
                if (bowController != null) bowController.SelectMelody(0);
                PracticePhase = SongPracticePhase.TempoFlow;
                SpeedMultiplier = 0.75f;
                if (bowController != null) bowController.SongPlaybackRate = SpeedMultiplier;
                SetStage(LearnStage.Stage4_SongMastery);
                CoachFeedbackLabel = "Match your Finger Cursor to the Incoming Tabs + Bow!";
            }
        }

        public void EnsureInitializedForRender()
        {
            ResolveReferences();
            EnsureVisualObjects();
        }

        private void ResolveReferences()
        {
            if (instrument == null) instrument = FindAnyObjectByType<RavanhattaInstrument>();
            if (bowController == null) bowController = FindAnyObjectByType<GajBowController>();
            if (_sceneBuilder == null) _sceneBuilder = FindAnyObjectByType<RavanhattaVRSceneBuilder>();
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        public void SetLearnModeEnabled(bool enabled)
        {
            LearnModeEnabled = enabled;
            if (_guidesRoot != null) _guidesRoot.gameObject.SetActive(LearnModeEnabled);
            if (_rhythmHighway != null && !LearnModeEnabled) _rhythmHighway.SetVisible(false);
            if (!LearnModeEnabled) SetSwaraMarkersVisible(true);
            if (_learnCoachPanelGo == null) _learnCoachPanelGo = GameObject.Find("LearnCoachPanel");
            if (_learnCoachPanelGo != null) _learnCoachPanelGo.SetActive(LearnModeEnabled);
            CoachFeedbackLabel = LearnModeEnabled ? "Learn Guides Active" : "Free Play (Guides Hidden)";
        }

        private void SetSwaraMarkersVisible(bool visible)
        {
            if (_cachedSwaraMarkersGo == null && instrument != null)
            {
                Transform sm = instrument.transform.Find("SwaraMarkers");
                if (sm != null) _cachedSwaraMarkersGo = sm.gameObject;
            }
            if (_cachedSwaraMarkersGo != null && _cachedSwaraMarkersGo.activeSelf != visible)
            {
                _cachedSwaraMarkersGo.SetActive(visible);
            }
        }

        public void SetStage(LearnStage stage)
        {
            CurrentStage = stage;
            CurrentStepIndex = 0;
            _stepHoldSec = 0f;
            _stepGraceUntil = Time.time + 0.45f;
            CurrentStepHold01 = 0f;
            _meendStartCaptured = false;
            _tempoSongTimeSec = 0f;
            _lastMetronomeBeatIndex = int.MinValue;
            _waitVisualCursor = 0f;
            if (bowController != null && bowController.IsPlayingSong)
            {
                bowController.StopSong();
            }
            ApplyStageMetadata();
        }

        public void SetPracticePhase(SongPracticePhase phase)
        {
            PracticePhase = phase;
            _tempoSongTimeSec = 0f;
            _lastMetronomeBeatIndex = int.MinValue;
            _waitVisualCursor = 0f;
            _stepHoldSec = 0f;
            CurrentStepHold01 = 0f;
            if (bowController != null)
            {
                if (PracticePhase != SongPracticePhase.InstructorDemo && bowController.IsPlayingSong)
                {
                    bowController.StopSong();
                }
                if (PracticePhase == SongPracticePhase.InstructorDemo && CurrentStage == LearnStage.Stage4_SongMastery)
                {
                    bowController.SelectMelody(bowController.CurrentMelodyIndex);
                }
            }
            ApplyStageMetadata();
        }

        public void CycleSpeed()
        {
            if (SpeedMultiplier < 0.62f) SpeedMultiplier = 0.75f;
            else if (SpeedMultiplier < 0.88f) SpeedMultiplier = 1.00f;
            else SpeedMultiplier = 0.50f;

            if (bowController != null) bowController.SongPlaybackRate = SpeedMultiplier;
            CoachFeedbackLabel = $"Tempo set to {SpeedMultiplier:0.00}x";
        }

        public void SelectSong(int melodyIndex)
        {
            ResolveReferences();
            if (bowController != null) bowController.SelectMelody(melodyIndex);
            CurrentStage = LearnStage.Stage4_SongMastery;
            CurrentStepIndex = 0;
            _tempoSongTimeSec = 0f;
            _lastMetronomeBeatIndex = int.MinValue;
            _waitVisualCursor = 0f;
            _stepHoldSec = 0f;
            _stepGraceUntil = Time.time + 0.45f;
            CurrentStepHold01 = 0f;
            ApplyStageMetadata();
        }

        public void CycleSong(int delta)
        {
            ResolveReferences();
            int nextIdx = bowController != null ? bowController.CurrentMelodyIndex + delta : 0;
            SelectSong(nextIdx);
        }

        private void Update()
        {
            ResolveReferences();
            if (instrument == null) return;
            if (_guidesRoot == null || _padsRoot == null) EnsureVisualObjects();

            HandleKeyboardHotkeys();

            // Always keep VR console touch pads (Quit/Resume Learn, Lights, Camera, Joysticks) active
            UpdateThreeAxisJoysticks();
            UpdateBowTipTouchPads();

            if (!LearnModeEnabled) return;

            switch (CurrentStage)
            {
                case LearnStage.Stage1_PostureAndBow:
                    UpdateStage1PostureAndBow();
                    break;
                case LearnStage.Stage2_SwaraStopping:
                    UpdateStage2SwaraStopping();
                    break;
                case LearnStage.Stage3_RajasthaniTechniques:
                    UpdateStage3Techniques();
                    break;
                case LearnStage.Stage4_SongMastery:
                    UpdateStage4SongMastery();
                    break;
            }
        }

        private void HandleKeyboardHotkeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.tKey.wasPressedThisFrame) SetLearnModeEnabled(!LearnModeEnabled);
            if (kb.f1Key.wasPressedThisFrame) SetStage(LearnStage.Stage1_PostureAndBow);
            if (kb.f2Key.wasPressedThisFrame) SetStage(LearnStage.Stage2_SwaraStopping);
            if (kb.f3Key.wasPressedThisFrame) SetStage(LearnStage.Stage3_RajasthaniTechniques);
            if (kb.f4Key.wasPressedThisFrame) SetStage(LearnStage.Stage4_SongMastery);
            if (kb.zKey.wasPressedThisFrame)
            {
                int next = ((int)CurrentStage % 4) + 1;
                SetStage((LearnStage)next);
            }
            if (kb.nKey.wasPressedThisFrame || kb.rightBracketKey.wasPressedThisFrame) CycleSong(+1);
            if (kb.pKey.wasPressedThisFrame || kb.leftBracketKey.wasPressedThisFrame) CycleSong(-1);
            if (kb.mKey.wasPressedThisFrame)
            {
                SongPracticePhase nextPhase = (SongPracticePhase)(((int)PracticePhase + 1) % 3);
                SetPracticePhase(nextPhase);
            }
            if (kb.sKey.wasPressedThisFrame) CycleSpeed();
            if (kb.cKey.wasPressedThisFrame)
            {
                QuestXRHeadSync.RecenterActivePlayerToStage();
                if (bowController != null)
                {
                    bowController.CalibrateTapedWristZero();
                    CoachFeedbackLabel = bowController.IsBareHandsActive
                        ? "Centered on Stage & Calibrated!"
                        : "Centered on Stage & Wrist Zero Calibrated!";
                }
            }
            if (kb.gKey.wasPressedThisFrame && bowController != null)
            {
                bowController.CycleVRInputMode();
                CoachFeedbackLabel = $"Input -> {bowController.InputModeShortLabel}";
            }
            if (kb.lKey.wasPressedThisFrame && _sceneBuilder != null)
            {
                _sceneBuilder.ToggleStageSpotlight();
                CoachFeedbackLabel = _sceneBuilder.IsSpotlightOn ? "Stage Spotlight ON" : "Stage Spotlight OFF";
            }
        }

        private void ApplyStageMetadata()
        {
            switch (CurrentStage)
            {
                case LearnStage.Stage1_PostureAndBow:
                    StageTitleLabel = "Stage 1/4: Posture & Bow Stroke";
                    TotalStepsInStage = Stage1DrillPrompts.Length;
                    PromptHeadline = Stage1DrillPrompts[Mathf.Clamp(CurrentStepIndex, 0, Stage1DrillPrompts.Length - 1)];
                    RequiredFingerLabel = "Index";
                    RequiredNoteLabel = "Sa (147 Hz)";
                    TargetFrequencyHz = 147.12f;
                    RequiredBowDir = CurrentStepIndex == 2 ? -1 : 1;
                    break;

                case LearnStage.Stage2_SwaraStopping:
                    StageTitleLabel = "Stage 2/4: Swara Stopping (Sa–Sa')";
                    TotalStepsInStage = Stage2Swaras.Length;
                    SwaraDrill sd = Stage2Swaras[Mathf.Clamp(CurrentStepIndex, 0, Stage2Swaras.Length - 1)];
                    PromptHeadline = $"Stop {sd.label} with {sd.finger}";
                    RequiredFingerLabel = sd.finger;
                    RequiredNoteLabel = sd.label;
                    TargetFrequencyHz = sd.hz;
                    RequiredBowDir = sd.bowDir;
                    break;

                case LearnStage.Stage3_RajasthaniTechniques:
                    StageTitleLabel = "Stage 3/4: Meend, Andolan & Ghungroo";
                    TotalStepsInStage = Stage3DrillPrompts.Length;
                    PromptHeadline = Stage3DrillPrompts[Mathf.Clamp(CurrentStepIndex, 0, Stage3DrillPrompts.Length - 1)];
                    RequiredFingerLabel = CurrentStepIndex == 0 ? "Index" : "Ring";
                    RequiredNoteLabel = CurrentStepIndex == 1 ? "Pa (220.68 Hz)" : "Taar Sa (294.24 Hz)";
                    TargetFrequencyHz = CurrentStepIndex == 1 ? 220.68f : 294.24f;
                    RequiredBowDir = CurrentStepIndex == 1 ? -1 : 1;
                    break;

                case LearnStage.Stage4_SongMastery:
                    RavanhattaSongLibrary.MelodyDefinition mel = bowController != null ? bowController.CurrentMelody : RavanhattaSongLibrary.GetMelody(0);
                    int songNum = (bowController != null ? bowController.CurrentMelodyIndex : 0) + 1;
                    int len = mel != null && mel.notes != null ? mel.notes.Length : 1;
                    TotalStepsInStage = len;
                    CurrentStepIndex = Mathf.Clamp(CurrentStepIndex, 0, Mathf.Max(0, len - 1));
                    string phaseShort = PracticePhase == SongPracticePhase.WaitForMe
                        ? "WAIT"
                        : (PracticePhase == SongPracticePhase.TempoFlow ? "FLOW" : "DEMO");
                    StageTitleLabel = $"Stage 4/4: [{songNum}/{RavanhattaSongLibrary.Count}] {phaseShort} ({SpeedMultiplier:0.00}x)";
                    if (mel != null && mel.notes != null && mel.notes.Length > 0)
                    {
                        GajBowController.SongNote n = mel.notes[CurrentStepIndex];
                        TargetFrequencyHz = n.hz;
                        RequiredFingerLabel = n.finger;
                        RequiredNoteLabel = n.lyric;
                        RequiredBowDir = n.bowDir;
                        string strokeText = n.bowDir >= 0 ? "-->" : "<--";
                        string linePart = !string.IsNullOrEmpty(n.verseLine) ? n.verseLine : mel.title;
                        PromptHeadline = $"{linePart}\nNow: \"{n.lyric}\" — {SwaraNameFromHz(n.hz)} ({n.finger}, {strokeText})";
                    }
                    break;
            }
        }

        private void UpdateStage1PostureAndBow()
        {
            ApplyStageMetadata();
            float speed = instrument.CurrentBowSpeed;
            int dir = bowController != null ? bowController.CurrentBowDirectionSign : 1;
            float tension = bowController != null ? bowController.RightPinchStrength01 : 0.72f;
            float baseSa = Mathf.Max(40f, instrument.mandraSaHz);
            float openF01 = Mathf.Log(147.12f / baseSa, 2f);

            bool pass = false;
            float targetSec = 0.60f;
            switch (CurrentStepIndex)
            {
                case 0:
                    targetSec = 0.75f;
                    bool gyroLevel = Mathf.Abs(instrument.WristGyroEulerOffset.z) <= 18f
                                  && Mathf.Abs(instrument.WristGyroEulerOffset.x) <= 18f;
                    pass = gyroLevel;
                    CoachFeedbackLabel = pass ? "Hold steady... good wrist tilt!" : "Level Left Wrist Gyro (+/-18 deg)";
                    break;
                case 1:
                    pass = speed >= 0.08f && speed <= 1.40f && dir > 0 && tension >= 0.35f;
                    CoachFeedbackLabel = pass ? "Smooth Down-Bow! Keep going..." : "Draw Bow RIGHT / Down-Bow (-->)";
                    break;
                case 2:
                    pass = speed >= 0.08f && speed <= 1.40f && dir < 0 && tension >= 0.35f;
                    CoachFeedbackLabel = pass ? "Smooth Up-Bow! Hold steady..." : "Push Bow LEFT / Up-Bow (<--)";
                    break;
                default:
                    pass = speed >= 0.05f && tension >= 0.65f;
                    CoachFeedbackLabel = pass ? "Strong rosin pressure!" : "Roll Right Wrist / Hold to bump tension >= 65%";
                    break;
            }

            if (AdvanceHoldTimer(pass, targetSec, 4, () => SetStage(LearnStage.Stage2_SwaraStopping)))
            {
                CoachFeedbackLabel = "Stage 1 Complete -> Advancing to Stage 2 Swaras!";
            }

            _customTargetTagOverride = pass ? "GREAT BOW CONTROL!\nHold Steady..." : "OPEN STRING WARMUP\nFollow Bow Direction Below";
            if (_rhythmHighway != null) _rhythmHighway.SetVisible(false);
            Update3DGuidesOnNeck(openF01, openF01, false, "Index", RequiredBowDir, pass, speed);
        }

        private GajBowController.SongNote[] GetStage2Notes()
        {
            if (_stage2NotesCache != null && _stage2NotesCache.Length == Stage2Swaras.Length) return _stage2NotesCache;
            _stage2NotesCache = new GajBowController.SongNote[Stage2Swaras.Length];
            for (int i = 0; i < Stage2Swaras.Length; i++)
            {
                _stage2NotesCache[i] = new GajBowController.SongNote
                {
                    duration = 1.15f,
                    hz = Stage2Swaras[i].hz,
                    lyric = Stage2Swaras[i].label.Split(' ')[0],
                    bowDir = Stage2Swaras[i].bowDir,
                    finger = Stage2Swaras[i].finger,
                    phraseEndGhungroo = (i == Stage2Swaras.Length - 1)
                };
            }
            return _stage2NotesCache;
        }

        private void UpdateStage2SwaraStopping()
        {
            ApplyStageMetadata();
            _customTargetTagOverride = null;
            SwaraDrill sd = Stage2Swaras[Mathf.Clamp(CurrentStepIndex, 0, Stage2Swaras.Length - 1)];
            float baseSa = Mathf.Max(40f, instrument.mandraSaHz);
            float targetF01 = Mathf.Log(sd.hz / baseSa, 2f);
            float nextF01 = CurrentStepIndex + 1 < Stage2Swaras.Length
                ? Mathf.Log(Stage2Swaras[CurrentStepIndex + 1].hz / baseSa, 2f)
                : targetF01;

            bool pitchOk = IsPitchWithinTolerance(sd.hz, targetF01, pitchToleranceCents);
            bool bowing = instrument.CurrentBowSpeed >= 0.04f;
            bool pass = pitchOk && bowing;

            CoachFeedbackLabel = BuildPitchFeedback(sd.hz, bowing, bowController != null && bowController.CurrentBowDirectionSign == sd.bowDir);
            RecordScoreSample(bowing, pitchOk);

            if (AdvanceHoldTimer(pass, swaraHoldDurationSec, Stage2Swaras.Length, () => SetStage(LearnStage.Stage3_RajasthaniTechniques)))
            {
                CoachFeedbackLabel = "Stage 2 Complete -> Unlocking Stage 3 Techniques!";
            }

            if (_rhythmHighway != null)
            {
                float targetWaitCursor = CurrentStepIndex * 1.15f + _stepHoldSec;
                _waitVisualCursor = Mathf.Lerp(_waitVisualCursor, targetWaitCursor, Time.deltaTime * 10f);
                _rhythmHighway.UpdateHighway(_guidesRoot, instrument, GetStage2Notes(), _waitVisualCursor, CurrentStepIndex, 76f, 1.0f, pass, true, "SWARA DRILL  <--  TABS");
            }
            Update3DGuidesOnNeck(targetF01, nextF01, CurrentStepIndex + 1 < Stage2Swaras.Length, sd.finger, sd.bowDir, pitchOk, instrument.CurrentBowSpeed, _rhythmHighway != null);
        }

        private void UpdateStage3Techniques()
        {
            ApplyStageMetadata();
            float baseSa = Mathf.Max(40f, instrument.mandraSaHz);
            float fStart = Mathf.Log(147.12f / baseSa, 2f);
            float fPa = Mathf.Log(220.68f / baseSa, 2f);
            float fTaar = Mathf.Log(294.24f / baseSa, 2f);
            bool bowing = instrument.CurrentBowSpeed >= 0.04f;

            bool pass = false;
            bool ringMatched = false;
            float targetF = fTaar;
            float previewF = fTaar;
            bool showNext = false;
            float holdTarget = 0.55f;

            if (CurrentStepIndex == 0)
            {
                targetF = fTaar;
                previewF = fStart;
                showNext = true;
                if (instrument.CurrentFrequencyHz <= 170f && bowing) _meendStartCaptured = true;
                ringMatched = _meendStartCaptured || instrument.CurrentFrequencyHz <= 170f;
                pass = _meendStartCaptured && instrument.CurrentFrequencyHz >= 275f && bowing;
                CoachFeedbackLabel = !_meendStartCaptured
                    ? "1) Touch Sa (D3) near Nut and bow"
                    : (pass ? "Great Meend glide to Taar Sa!" : "2) Slide finger smoothly down string to D4!");
                _customTargetTagOverride = !_meendStartCaptured
                    ? "MEEND GLIDE (1/2)\nTouch Top Sa & Bow"
                    : (pass ? "GREAT MEEND GLIDE!\nHold Taar Sa..." : "MEEND GLIDE (2/2)\nSlide Finger Down Here!");
            }
            else if (CurrentStepIndex == 1)
            {
                targetF = fPa;
                bool nearPa = IsPitchWithinTolerance(220.68f, fPa, 60f);
                bool hasVibrato = Mathf.Abs(instrument.FingerAndolanCents) >= 5f;
                ringMatched = nearPa;
                pass = nearPa && hasVibrato && bowing;
                CoachFeedbackLabel = !nearPa
                    ? "Stop Pa (220.68 Hz) first"
                    : (pass ? "Beautiful Andolan vibrato!" : "Rock Left Wrist / finger gently while bowing");
                _customTargetTagOverride = !nearPa
                    ? "ANDOLAN VIBRATO\nPress Ring Finger Here (Pa)"
                    : (pass ? "GREAT VIBRATO!\nHold Steady..." : "TOUCHED Pa! WIGGLE FINGER\n+ Draw Gaj Bow");
                RecordScoreSample(bowing, nearPa);
            }
            else
            {
                targetF = fTaar;
                bool nearTaar = IsPitchWithinTolerance(294.24f, fTaar, 75f);
                bool ghungroo = bowController != null && bowController.IsGhungrooRinging;
                if (ghungroo) _stage3GhungrooLatchUntil = Time.time + 0.75f;
                bool ghungrooLatched = ghungroo || Time.time < _stage3GhungrooLatchUntil;
                holdTarget = 0.25f;
                pass = ghungrooLatched && bowing;
                ringMatched = nearTaar || pass;
                CoachFeedbackLabel = pass ? "Ghungroo Bell Ring Matched!" : "Flick Right Bow Wrist quickly while bowing!";
                _customTargetTagOverride = pass
                    ? "GHUNGROO BELLS RUNG!\nAdvancing to Songs..."
                    : (nearTaar ? "ON TARGET! NOW FLICK\nRight Bow Wrist Quickly!" : "FLICK RIGHT BOW WRIST!\nQuick Wrist Snap Rings Bells");
            }

            if (AdvanceHoldTimer(pass, holdTarget, Stage3DrillPrompts.Length, () => SetStage(LearnStage.Stage4_SongMastery)))
            {
                CoachFeedbackLabel = "Stage 3 Complete -> Entering Full Song Repertoire!";
            }

            if (_rhythmHighway != null) _rhythmHighway.SetVisible(false);
            Update3DGuidesOnNeck(targetF, previewF, showNext, RequiredFingerLabel, RequiredBowDir, ringMatched, instrument.CurrentBowSpeed);
        }

        private static float GetSongLeadInSec(RavanhattaSongLibrary.MelodyDefinition mel)
        {
            float bpm = mel != null ? Mathf.Clamp(mel.defaultBpm, 40f, 220f) : 96f;
            int bpb = mel != null ? Mathf.Clamp(mel.beatsPerBar, 2, 6) : 4;
            float pickup = mel != null ? Mathf.Max(0f, mel.pickupBeats) : 0f;
            float offsetBeats = ((bpb - pickup) % bpb + bpb) % bpb;
            float leadBeats = offsetBeats > 0.01f ? (bpb + offsetBeats) : bpb;
            return leadBeats * (60f / bpm);
        }

        private void UpdatePhaseLockedMetronome(float cursorSec, float bpm, int beatsPerBar, float pickupBeats)
        {
            if (instrument == null) return;
            float beatSec = 60f / Mathf.Clamp(bpm, 40f, 220f);
            int safeBpb = Mathf.Clamp(beatsPerBar, 2, 6);
            float offsetBeats = ((safeBpb - pickupBeats) % safeBpb + safeBpb) % safeBpb;
            int curBeat = Mathf.FloorToInt(cursorSec / beatSec + offsetBeats + 0.001f);
            if (curBeat != _lastMetronomeBeatIndex)
            {
                _lastMetronomeBeatIndex = curBeat;
            }
        }

        private void UpdateStage4SongMastery()
        {
            _customTargetTagOverride = null;
            RavanhattaSongLibrary.MelodyDefinition mel = bowController != null
                ? bowController.CurrentMelody
                : RavanhattaSongLibrary.GetMelody(0);
            if (mel == null || mel.notes == null || mel.notes.Length == 0) return;

            float baseSa = Mathf.Max(40f, instrument.mandraSaHz);
            int len = mel.notes.Length;
            float songBpm = Mathf.Clamp(mel.defaultBpm, 40f, 220f);
            int bpb = Mathf.Clamp(mel.beatsPerBar, 2, 4);
            float pickup = Mathf.Max(0f, mel.pickupBeats);
            float beatSec = 60f / songBpm;
            float offsetBeats = ((bpb - pickup) % bpb + bpb) % bpb;
            float leadInSec = GetSongLeadInSec(mel);

            if (PracticePhase == SongPracticePhase.InstructorDemo)
            {
                _tempoSongTimeSec += Time.deltaTime * SpeedMultiplier;
                float cursor = _tempoSongTimeSec - leadInSec;
                UpdatePhaseLockedMetronome(cursor, songBpm, bpb, pickup);

                if (bowController != null)
                {
                    bowController.SetTrackingModeLabel($"Learn Demo ({mel.title})");
                    float evalTime = cursor + GajBowController.SongIntroSec;
                    if (evalTime < 0f)
                    {
                        bowController.EvaluateSongAtTime(0f, out _);
                        CurrentStepIndex = 0;
                    }
                    else if (!bowController.EvaluateSongAtTime(evalTime, out float totalDur) || evalTime >= totalDur)
                    {
                        _tempoSongTimeSec = 0f;
                        _lastMetronomeBeatIndex = int.MinValue;
                        CurrentStepIndex = 0;
                    }
                    else
                    {
                        CurrentStepIndex = Mathf.Clamp(bowController.CurrentSongNoteIndex, 0, len - 1);
                    }
                }
                ApplyStageMetadata();
                GajBowController.SongNote demoNote = mel.notes[CurrentStepIndex];
                float targetF = Mathf.Log(demoNote.hz / baseSa, 2f);
                int nextIdx = Mathf.Min(len - 1, CurrentStepIndex + 1);
                float nextF = Mathf.Log(mel.notes[nextIdx].hz / baseSa, 2f);
                CurrentStepHold01 = cursor < 0f
                    ? Mathf.Clamp01(_tempoSongTimeSec / Mathf.Max(0.1f, leadInSec))
                    : (float)(CurrentStepIndex + 1) / len;
                CoachFeedbackLabel = cursor < 0f
                    ? $"Count-In: Beat {((Mathf.FloorToInt(cursor / beatSec + offsetBeats + 0.001f) % bpb) + bpb) % bpb + 1}/{bpb} — Watch!"
                    : $"Watch Rhythm Tabs & Mirror: {mel.composerOrOrigin}";
                if (_rhythmHighway != null)
                {
                    _rhythmHighway.UpdateHighway(_guidesRoot, instrument, mel.notes, cursor, CurrentStepIndex, songBpm, SpeedMultiplier, cursor >= 0f, true, $"DEMO: {mel.title}", bpb, pickup, demoNote.verseLine);
                }
                Update3DGuidesOnNeck(targetF, nextF, nextIdx != CurrentStepIndex, demoNote.finger, demoNote.bowDir, true, instrument.CurrentBowSpeed, _rhythmHighway != null);
                return;
            }

            if (PracticePhase == SongPracticePhase.TempoFlow)
            {
                _tempoSongTimeSec += Time.deltaTime * SpeedMultiplier;
                float cursor = _tempoSongTimeSec - leadInSec;
                int activeIdx = 0;
                float acc = 0f;
                if (cursor >= 0f)
                {
                    for (int i = 0; i < len; i++)
                    {
                        acc += mel.notes[i].duration;
                        if (cursor < acc || i == len - 1)
                        {
                            activeIdx = i;
                            break;
                        }
                    }
                    if (cursor >= acc + 0.55f)
                    {
                        _tempoSongTimeSec = 0f;
                        _lastMetronomeBeatIndex = int.MinValue;
                        activeIdx = 0;
                        cursor = -leadInSec;
                    }
                }

                UpdatePhaseLockedMetronome(cursor, songBpm, bpb, pickup);

                CurrentStepIndex = activeIdx;
                ApplyStageMetadata();
                GajBowController.SongNote flowNote = mel.notes[activeIdx];
                float targetF = Mathf.Log(flowNote.hz / baseSa, 2f);
                int nextIdx = Mathf.Min(len - 1, activeIdx + 1);
                float nextF = Mathf.Log(mel.notes[nextIdx].hz / baseSa, 2f);
                bool bowing = instrument.CurrentBowSpeed >= 0.04f;
                bool pitchOk = IsPitchWithinTolerance(flowNote.hz, targetF, pitchToleranceCents + 10f);
                if (cursor >= 0f)
                {
                    RecordScoreSample(bowing, pitchOk);
                }
                CurrentStepHold01 = cursor < 0f
                    ? Mathf.Clamp01(_tempoSongTimeSec / Mathf.Max(0.1f, leadInSec))
                    : (float)(activeIdx + 1) / len;

                int countInBeat = ((Mathf.FloorToInt(cursor / beatSec + offsetBeats + 0.001f) % bpb) + bpb) % bpb + 1;
                CoachFeedbackLabel = cursor < 0f
                    ? $"Count-In: Beat {countInBeat}/{bpb} — Get Ready!"
                    : BuildPitchFeedback(flowNote.hz, bowing, bowController != null && bowController.CurrentBowDirectionSign == flowNote.bowDir);
                if (_rhythmHighway != null)
                {
                    _rhythmHighway.UpdateHighway(_guidesRoot, instrument, mel.notes, cursor, activeIdx, songBpm, SpeedMultiplier, cursor >= 0f && bowing && pitchOk, true, $"FLOW: {mel.title}", bpb, pickup, flowNote.verseLine);
                }
                Update3DGuidesOnNeck(targetF, nextF, nextIdx != activeIdx, flowNote.finger, flowNote.bowDir, pitchOk, instrument.CurrentBowSpeed, _rhythmHighway != null);
                return;
            }

            // Phase A: Wait-for-Me interactive step progression + aligned incoming rhythm highway
            CurrentStepIndex = Mathf.Clamp(CurrentStepIndex, 0, len - 1);
            ApplyStageMetadata();
            GajBowController.SongNote note = mel.notes[CurrentStepIndex];
            float targetF01 = Mathf.Log(note.hz / baseSa, 2f);
            int nextNoteIdx = Mathf.Min(len - 1, CurrentStepIndex + 1);
            float nextF01 = Mathf.Log(mel.notes[nextNoteIdx].hz / baseSa, 2f);

            bool isBowing = instrument.CurrentBowSpeed >= 0.04f;
            bool isOnPitch = IsPitchWithinTolerance(note.hz, targetF01, pitchToleranceCents);
            bool dirOk = bowController != null && bowController.CurrentBowDirectionSign == note.bowDir;
            bool passNote = isOnPitch && isBowing;

            RecordScoreSample(isBowing, isOnPitch);
            CoachFeedbackLabel = BuildPitchFeedback(note.hz, isBowing, dirOk);

            float reqHold = Mathf.Clamp(note.duration * 0.45f, 0.16f, 0.38f);
            if (AdvanceHoldTimer(passNote, reqHold, len, () =>
            {
                PracticePhase = SongPracticePhase.TempoFlow;
                _tempoSongTimeSec = 0f;
                _lastMetronomeBeatIndex = int.MinValue;
                CoachFeedbackLabel = $"Finished Wait-for-Me! Flowing @ {SpeedMultiplier:0.00}x";
            }))
            {
                ApplyStageMetadata();
            }

            if (_rhythmHighway != null)
            {
                float waitCursor = 0f;
                for (int i = 0; i < CurrentStepIndex && i < len; i++)
                {
                    waitCursor += Mathf.Max(0.05f, mel.notes[i].duration);
                }
                waitCursor += Mathf.Clamp01(_stepHoldSec / Mathf.Max(0.05f, reqHold)) * Mathf.Max(0.05f, note.duration) * 0.65f;
                _waitVisualCursor = Mathf.Lerp(_waitVisualCursor, waitCursor, Time.deltaTime * 10f);
                _rhythmHighway.UpdateHighway(_guidesRoot, instrument, mel.notes, _waitVisualCursor, CurrentStepIndex, songBpm, SpeedMultiplier, passNote, true, $"WAIT: {mel.title}", bpb, pickup, note.verseLine);
            }
            Update3DGuidesOnNeck(targetF01, nextF01, nextNoteIdx != CurrentStepIndex, note.finger, note.bowDir, isOnPitch, instrument.CurrentBowSpeed, _rhythmHighway != null);
        }

        private bool IsPitchWithinTolerance(float targetHz, float targetF01, float tolCents)
        {
            float curHz = Mathf.Max(40f, instrument.CurrentFrequencyHz);
            float cents = Mathf.Abs(1200f * Mathf.Log(curHz / Mathf.Max(40f, targetHz), 2f));
            return cents <= tolCents || Mathf.Abs(instrument.CurrentFinger01 - targetF01) <= 0.055f;
        }

        private string BuildPitchFeedback(float targetHz, bool bowing, bool dirOk)
        {
            if (!bowing) return "Draw Gaj bow across bridge to sound note";
            float curHz = Mathf.Max(40f, instrument.CurrentFrequencyHz);
            float cents = 1200f * Mathf.Log(curHz / Mathf.Max(40f, targetHz), 2f);
            if (Mathf.Abs(cents) <= pitchToleranceCents)
            {
                return dirOk ? "On Pitch! Hold steady..." : "On Pitch! Match Bow Arrow dir";
            }
            return cents < 0f ? "Slide hand DOWN neck (Pitch Low)" : "Slide hand UP neck toward nut (Pitch High)";
        }

        private void RecordScoreSample(bool activeInput, bool hit)
        {
            if (!activeInput || Time.time < _stepGraceUntil) return;
            if (!hit && CurrentStage != LearnStage.Stage1_PostureAndBow && instrument != null && instrument.FingerProximity01 <= 0.25f)
            {
                return;
            }
            _scoreSamples++;
            if (hit) _scoreHits++;
            if (_scoreSamples > 0)
            {
                SessionAccuracyPercent = Mathf.Clamp(100f * _scoreHits / _scoreSamples, 0f, 100f);
            }
        }

        private bool AdvanceHoldTimer(bool condition, float requiredSec, int totalSteps, Action onStageComplete)
        {
            if (condition)
            {
                _stepHoldSec += Time.deltaTime;
                CurrentStepHold01 = Mathf.Clamp01(_stepHoldSec / Mathf.Max(0.05f, requiredSec));
                if (_stepHoldSec >= requiredSec)
                {
                    _stepHoldSec = 0f;
                    _stepGraceUntil = Time.time + 0.45f;
                    CurrentStepHold01 = 0f;
                    CurrentStreak++;
                    CurrentStepIndex++;
                    instrument.TriggerFingerTapTick(0.28f);
                    if (CurrentStepIndex >= totalSteps)
                    {
                        CurrentStepIndex = 0;
                        onStageComplete?.Invoke();
                        return true;
                    }
                    ApplyStageMetadata();
                }
            }
            else
            {
                _stepHoldSec = Mathf.MoveTowards(_stepHoldSec, 0f, Time.deltaTime * 0.65f);
                CurrentStepHold01 = Mathf.Clamp01(_stepHoldSec / Mathf.Max(0.05f, requiredSec));
            }
            return false;
        }

        private void UpdateBowTipTouchPads()
        {
            if (bowController == null) return;
            UpdateConsolePose();

            Vector3 tip = bowController.BowTipWorldPos;
            Vector3 palm = bowController.RightPalmWorldPos;
            Vector3 rightIndex = bowController.RightIndexTipWorldPos;
            Vector3 leftIndex = bowController.LeftIndexTipWorldPos;
            const float pokeRadius = 0.042f;
            const float bareFingerDwell = 0.35f;
            const float bowTipDwell = 0.50f;
            bool systemGestureBlocking = bowController.IsRightSystemGesture || bowController.IsLeftSystemGesture;

            int bestIdx = -1;
            float bestDist = float.MaxValue;
            float bestDwellTarget = bowTipDwell;
            float minDistAnyPad = 99f;

            for (int i = 0; i < _touchPads.Count; i++)
            {
                HolographicPad pad = _touchPads[i];
                if (pad == null || pad.root == null) continue;

                UpdatePadDynamicLabel(pad);

                float distTip = Vector3.Distance(tip, pad.root.position);
                float distPalm = palm.sqrMagnitude > 0.0001f ? Vector3.Distance(palm, pad.root.position) : 99f;
                float distRightIdx = rightIndex.sqrMagnitude > 0.0001f ? Vector3.Distance(rightIndex, pad.root.position) : 99f;
                float distLeftIdx = leftIndex.sqrMagnitude > 0.0001f ? Vector3.Distance(leftIndex, pad.root.position) : 99f;

                float handDist = Mathf.Min(distRightIdx, Mathf.Min(distLeftIdx, distPalm));
                if (handDist < minDistAnyPad) minDistAnyPad = handDist;

                bool inCooldown = Time.time < pad.cooldownUntil;
                if (inCooldown || systemGestureBlocking) continue;

                float candDist = bowController.IsBareHandsActive
                    ? Mathf.Min(distRightIdx, distLeftIdx)
                    : Mathf.Min(distTip, distPalm);
                if (candDist <= pokeRadius && candDist < bestDist)
                {
                    bestDist = candDist;
                    bestIdx = i;
                    bestDwellTarget = bowController.IsBareHandsActive ? bareFingerDwell : bowTipDwell;
                }
            }

            bowController.IsHoveringConsole = (minDistAnyPad <= 0.085f) || (_activeJoystickIdx >= 0);

            for (int i = 0; i < _touchPads.Count; i++)
            {
                HolographicPad pad = _touchPads[i];
                if (pad == null || pad.root == null) continue;

                bool inCooldown = Time.time < pad.cooldownUntil;
                bool touched = (i == bestIdx);
                float dwellTarget = touched ? bestDwellTarget : bareFingerDwell;

                if (touched)
                {
                    pad.dwellSec += Time.deltaTime;
                    if (pad.dwellSec >= dwellTarget)
                    {
                        pad.dwellSec = 0f;
                        pad.cooldownUntil = Time.time + 1.0f;
                        ExecutePadAction(pad.action);
                    }
                }
                else
                {
                    pad.dwellSec = Mathf.MoveTowards(pad.dwellSec, 0f, Time.deltaTime * 1.4f);
                }

                float fill01 = Mathf.Clamp01(pad.dwellSec / Mathf.Max(0.05f, dwellTarget));
                Color idleCol = pad.hasCustomIdleColor ? pad.customIdleColor : new Color(0.06f, 0.12f, 0.20f, 0.94f);
                Color activeCol = new Color(0.14f, 0.56f, 0.44f, 0.98f);
                Color coolCol = new Color(0.45f, 0.32f, 0.08f, 0.95f);
                Color cardCol = inCooldown ? coolCol : Color.Lerp(idleCol, activeCol, fill01);

                if (pad.bgImage != null) pad.bgImage.color = cardCol;
                if (pad.fillBar != null) pad.fillBar.rectTransform.anchorMax = new Vector2(fill01, 0f);
                if (pad.panelRenderer != null)
                {
                    ApplyEmissiveMaterial(pad.panelRenderer, cardCol, Mathf.Lerp(0.08f, 0.95f, fill01), true);
                }
            }
        }

        private void UpdatePadDynamicLabel(HolographicPad pad)
        {
            if (pad == null || pad.labelText == null) return;
            pad.hasCustomIdleColor = false;
            switch (pad.action)
            {
                case PadAction.ToggleLearnMode:
                    pad.labelText.text = LearnModeEnabled ? "QUIT LEARN" : "ENTER LEARN";
                    pad.hasCustomIdleColor = true;
                    pad.customIdleColor = LearnModeEnabled
                        ? new Color(0.38f, 0.09f, 0.09f, 0.95f)
                        : new Color(0.08f, 0.34f, 0.18f, 0.95f);
                    break;
                case PadAction.CycleStage:
                    pad.labelText.text = $"STAGE {(int)CurrentStage}/4";
                    break;
                case PadAction.CyclePhase:
                    string phaseShort = PracticePhase == SongPracticePhase.WaitForMe
                        ? "WAIT"
                        : (PracticePhase == SongPracticePhase.TempoFlow ? "FLOW" : "DEMO");
                    pad.labelText.text = $"MODE: {phaseShort}";
                    break;
                case PadAction.CycleSpeed:
                    pad.labelText.text = $"SPEED: {SpeedMultiplier:0.00}x";
                    break;
                case PadAction.ToggleHold:
                    string holdShort = (instrument != null && instrument.shoulderRestMode) ? "CHEST" : "STAND";
                    pad.labelText.text = $"HOLD: {holdShort}";
                    break;
                case PadAction.CycleInputMode:
                    string inShort = bowController != null ? bowController.InputModeShortLabel : "AUTO";
                    pad.labelText.text = $"INPUT: {inShort}";
                    break;
                case PadAction.ToggleMoveMode:
                    bool rotMode = instrument != null && instrument.JoystickControlsRotation;
                    pad.labelText.text = rotMode ? "JOY: TILT 3D" : "JOY: MOVE 3D";
                    break;
                case PadAction.CycleCameraMode:
                    AvatarCameraRecorder camRec = _sceneBuilder != null ? _sceneBuilder.cameraRecorder : null;
                    string angStr = camRec != null ? camRec.AngleShortLabel : "OFF";
                    pad.labelText.text = $"CAM: {angStr}";
                    if (camRec != null && camRec.CurrentAngle != AvatarCamAngle.Off)
                    {
                        pad.hasCustomIdleColor = true;
                        pad.customIdleColor = new Color(0.08f, 0.24f, 0.36f, 0.95f);
                    }
                    break;
                case PadAction.ToggleRecordAvatar:
                    AvatarCameraRecorder rec = _sceneBuilder != null ? _sceneBuilder.cameraRecorder : null;
                    bool isRec = rec != null && rec.IsRecording;
                    if (isRec)
                    {
                        int mins = Mathf.FloorToInt(rec.RecordedSeconds / 60f);
                        int secs = Mathf.FloorToInt(rec.RecordedSeconds % 60f);
                        pad.labelText.text = $"STOP {mins:00}:{secs:00}";
                        pad.hasCustomIdleColor = true;
                        pad.customIdleColor = new Color(0.55f, 0.08f, 0.08f, 0.96f);
                    }
                    else
                    {
                        pad.labelText.text = "REC VIDEO";
                        pad.hasCustomIdleColor = true;
                        pad.customIdleColor = new Color(0.18f, 0.12f, 0.26f, 0.95f);
                    }
                    break;
                case PadAction.ToggleRecordOverlays:
                    AvatarCameraRecorder recUi = _sceneBuilder != null ? _sceneBuilder.cameraRecorder : null;
                    bool uiOn = recUi != null && recUi.IncludeOverlaysInRecording;
                    pad.labelText.text = uiOn ? "REC UI: ON" : "REC UI: OFF";
                    pad.hasCustomIdleColor = true;
                    pad.customIdleColor = uiOn
                        ? new Color(0.10f, 0.34f, 0.42f, 0.95f)
                        : new Color(0.10f, 0.12f, 0.17f, 0.95f);
                    break;
                case PadAction.ToggleKeyLight:
                    SetLightSwitchVisual(pad, "KEY", _sceneBuilder == null || _sceneBuilder.IsKeyLightOn);
                    break;
                case PadAction.ToggleSpotlight:
                    SetLightSwitchVisual(pad, "SPOT", _sceneBuilder == null || _sceneBuilder.IsSpotlightOn);
                    break;
                case PadAction.ToggleWarmRim:
                    SetLightSwitchVisual(pad, "RIM", _sceneBuilder == null || _sceneBuilder.IsWarmRimOn);
                    break;
                case PadAction.ToggleDiyaGlow:
                    SetLightSwitchVisual(pad, "DIYA", _sceneBuilder == null || _sceneBuilder.IsDiyaGlowOn);
                    break;
                case PadAction.ToggleCoolFill:
                    SetLightSwitchVisual(pad, "FILL", _sceneBuilder == null || _sceneBuilder.IsCoolFillOn);
                    break;
                default:
                    pad.labelText.text = pad.baseText;
                    break;
            }
        }

        private static void SetLightSwitchVisual(HolographicPad pad, string shortName, bool isOn)
        {
            pad.labelText.text = $"{shortName}\n{(isOn ? "ON" : "OFF")}";
            pad.hasCustomIdleColor = true;
            pad.customIdleColor = isOn
                ? new Color(0.32f, 0.22f, 0.05f, 0.95f)
                : new Color(0.08f, 0.09f, 0.12f, 0.94f);
        }

        private void UpdateConsolePose()
        {
            if (_padsRoot == null || instrument == null) return;
            bool vrActive = Application.platform == RuntimePlatform.Android || UnityEngine.XR.XRSettings.isDeviceActive;
            if (vrActive)
            {
                Vector3 eye = instrument.SeatedAnchorEye;
                Quaternion yaw = instrument.SeatedAnchorYaw;
                _padsRoot.position = eye + yaw * new Vector3(0.45f, 0.04f, 0.46f);
                _padsRoot.rotation = yaw * Quaternion.Euler(-2f, 28f, 0f);
            }
            else
            {
                _padsRoot.position = instrument.transform.position + new Vector3(0.34f, 0.28f, 0.05f);
                _padsRoot.rotation = Quaternion.identity;
            }
        }

        private void ExecutePadAction(PadAction action)
        {
            instrument.TriggerFingerTapTick(0.35f);
            switch (action)
            {
                case PadAction.ToggleLearnMode:
                    SetLearnModeEnabled(!LearnModeEnabled);
                    break;
                case PadAction.CycleStage:
                    SetLearnModeEnabled(true);
                    SetStage((LearnStage)(((int)CurrentStage % 4) + 1));
                    break;
                case PadAction.PrevSong:
                    CycleSong(-1);
                    break;
                case PadAction.NextSong:
                    CycleSong(+1);
                    break;
                case PadAction.CyclePhase:
                    SetPracticePhase((SongPracticePhase)(((int)PracticePhase + 1) % 3));
                    break;
                case PadAction.CycleSpeed:
                    CycleSpeed();
                    break;
                case PadAction.ToggleHold:
                    instrument.ToggleShoulderRestMode();
                    if (bowController != null) bowController.SyncBowBaseToInstrument();
                    CoachFeedbackLabel = $"Hold -> {instrument.HoldModeLabel}";
                    break;
                case PadAction.CalibrateWrist:
                    QuestXRHeadSync.RecenterActivePlayerToStage();
                    if (bowController != null)
                    {
                        bowController.CalibrateTapedWristZero();
                        bowController.SyncBowBaseToInstrument();
                    }
                    CoachFeedbackLabel = "Centered on Stage & Calibrated!";
                    break;
                case PadAction.CycleInputMode:
                    if (bowController != null)
                    {
                        bowController.CycleVRInputMode();
                        CoachFeedbackLabel = $"Input -> {bowController.InputModeShortLabel}";
                    }
                    break;
                case PadAction.ToggleMoveMode:
                    if (instrument != null)
                    {
                        instrument.JoystickControlsRotation = !instrument.JoystickControlsRotation;
                        instrument.FreeMoveModeUnlocked = false;
                        instrument.UpdateMoveHandleFeedback(false, instrument.IsBeingMoved);
                        CoachFeedbackLabel = instrument.JoystickControlsRotation
                            ? "3 Joysticks -> 3D Tilt (Pitch/Yaw/Roll)"
                            : "3 Joysticks -> 3D Position (X / Y / Z)";
                    }
                    break;
                case PadAction.ResetPosition:
                    QuestXRHeadSync.RecenterActivePlayerToStage();
                    if (instrument != null)
                    {
                        instrument.ResetDefaultChestOffset();
                    }
                    if (bowController != null) bowController.SyncBowBaseToInstrument();
                    CoachFeedbackLabel = "Centered on Stage & Pose Reset!";
                    break;
                case PadAction.CycleCameraMode:
                    if (_sceneBuilder != null && _sceneBuilder.cameraRecorder != null)
                    {
                        _sceneBuilder.cameraRecorder.CycleCameraMode();
                        CoachFeedbackLabel = $"Avatar Cam -> {_sceneBuilder.cameraRecorder.AngleShortLabel}";
                    }
                    break;
                case PadAction.ToggleRecordAvatar:
                    if (_sceneBuilder != null && _sceneBuilder.cameraRecorder != null)
                    {
                        _sceneBuilder.cameraRecorder.ToggleRecording();
                        CoachFeedbackLabel = _sceneBuilder.cameraRecorder.StatusMessage;
                    }
                    break;
                case PadAction.ToggleRecordOverlays:
                    if (_sceneBuilder != null && _sceneBuilder.cameraRecorder != null)
                    {
                        _sceneBuilder.cameraRecorder.ToggleIncludeOverlaysInRecording();
                        CoachFeedbackLabel = _sceneBuilder.cameraRecorder.StatusMessage;
                    }
                    break;
                case PadAction.ToggleKeyLight:
                    if (_sceneBuilder != null)
                    {
                        _sceneBuilder.ToggleKeyLight();
                        CoachFeedbackLabel = _sceneBuilder.IsKeyLightOn ? "Key Light ON" : "Key Light OFF";
                    }
                    break;
                case PadAction.ToggleSpotlight:
                    if (_sceneBuilder != null)
                    {
                        _sceneBuilder.ToggleStageSpotlight();
                        CoachFeedbackLabel = _sceneBuilder.IsSpotlightOn ? "Stage Spotlight ON" : "Stage Spotlight OFF";
                    }
                    break;
                case PadAction.ToggleWarmRim:
                    if (_sceneBuilder != null)
                    {
                        _sceneBuilder.ToggleWarmRimLight();
                        CoachFeedbackLabel = _sceneBuilder.IsWarmRimOn ? "Warm Rim Light ON" : "Warm Rim Light OFF";
                    }
                    break;
                case PadAction.ToggleDiyaGlow:
                    if (_sceneBuilder != null)
                    {
                        _sceneBuilder.ToggleDiyaGlow();
                        CoachFeedbackLabel = _sceneBuilder.IsDiyaGlowOn ? "Diya Wall Lamps ON" : "Diya Wall Lamps OFF";
                    }
                    break;
                case PadAction.ToggleCoolFill:
                    if (_sceneBuilder != null)
                    {
                        _sceneBuilder.ToggleCoolFillLight();
                        CoachFeedbackLabel = _sceneBuilder.IsCoolFillOn ? "Cool Fill Light ON" : "Cool Fill Light OFF";
                    }
                    break;
            }
        }

        public void ApplyDeterministicLearnStateForRender(
            LearnStage stage,
            int melodyIndex,
            SongPracticePhase phase,
            float songTimeSec)
        {
            ResolveReferences();
            if (instrument == null) return;
            EnsureVisualObjects();
            SetLearnModeEnabled(true);

            CurrentStage = stage;
            PracticePhase = phase;
            if (bowController != null)
            {
                bowController.SelectMelody(melodyIndex);
                if (stage == LearnStage.Stage4_SongMastery)
                {
                    bowController.EvaluateSongAtTime(songTimeSec, out _);
                    CurrentStepIndex = bowController.CurrentSongNoteIndex;
                }
            }

            ApplyStageMetadata();
            RavanhattaSongLibrary.MelodyDefinition mel = bowController != null
                ? bowController.CurrentMelody
                : RavanhattaSongLibrary.GetMelody(melodyIndex);
            float baseSa = Mathf.Max(40f, instrument.mandraSaHz);
            if (stage == LearnStage.Stage4_SongMastery && mel != null && mel.notes != null && mel.notes.Length > 0)
            {
                int idx = Mathf.Clamp(CurrentStepIndex, 0, mel.notes.Length - 1);
                int nextIdx = Mathf.Min(mel.notes.Length - 1, idx + 1);
                GajBowController.SongNote curN = mel.notes[idx];
                GajBowController.SongNote nextN = mel.notes[nextIdx];
                float targetF = Mathf.Log(curN.hz / baseSa, 2f);
                float nextF = Mathf.Log(nextN.hz / baseSa, 2f);
                CurrentStepHold01 = 0.65f;
                CoachFeedbackLabel = "Match glowing halo on Dandi + Down/Up Bow Arrow";
                Update3DGuidesOnNeck(targetF, nextF, nextIdx != idx, curN.finger, curN.bowDir, true, 0.52f);
            }
            else
            {
                float targetF = Mathf.Log(TargetFrequencyHz / baseSa, 2f);
                Update3DGuidesOnNeck(targetF, targetF, false, RequiredFingerLabel, RequiredBowDir, true, 0.40f);
            }
        }

        private void EnsureVisualObjects()
        {
            if (instrument == null) return;
            if (_cachedLitShader == null)
            {
                _cachedLitShader = Shader.Find("Universal Render Pipeline/Lit");
                if (_cachedLitShader == null) _cachedLitShader = Shader.Find("Standard");
            }

            Vector3 pScale = instrument.transform.localScale;
            Vector3 invScale = new Vector3(
                Mathf.Abs(pScale.x) > 1e-4f ? 1f / pScale.x : 1f,
                Mathf.Abs(pScale.y) > 1e-4f ? 1f / pScale.y : 1f,
                Mathf.Abs(pScale.z) > 1e-4f ? 1f / pScale.z : 1f
            );

            Transform existingGuides = instrument.transform.Find("LearnGuidesRoot");
            if (existingGuides != null && _guidesRoot == null) SafeDestroy(existingGuides.gameObject);
            if (_guidesRoot == null)
            {
                var root = new GameObject("LearnGuidesRoot");
                root.transform.SetParent(instrument.transform, false);
                root.transform.localScale = invScale;
                _guidesRoot = root.transform;

                _targetHalo = CreateHaloLine(_guidesRoot, "LearnTargetRing", 0.024f, 0.0042f, new Color(0.25f, 0.96f, 0.85f));
                _nextHalo = CreateHaloLine(_guidesRoot, "LearnNextNoteRing", 0.015f, 0.0030f, new Color(1.0f, 0.84f, 0.35f));

                _slideTrail = CreateLineRenderer(_guidesRoot, "LearnSlideTrail", 2, 0.0035f, new Color(1.0f, 0.78f, 0.25f));
                BuildBowDirectionArrow();

                Font tagFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (tagFont == null) tagFont = Font.CreateDynamicFontFromOSFont("Helvetica", 20);
                CreateGuideCalloutTag(_guidesRoot, "TargetHaloTag", tagFont, new Vector2(244f, 62f), 0.00058f, 18,
                    new Color(0.03f, 0.12f, 0.18f, 0.96f), new Color(0.35f, 0.96f, 1.0f),
                    "BLUE CIRCLE = TARGET\nPush Here + Bow",
                    out _targetHaloTagRoot, out _targetHaloTagBg, out _targetHaloTagText);
                CreateGuideCalloutTag(_guidesRoot, "NextHaloTag", tagFont, new Vector2(206f, 50f), 0.00050f, 16,
                    new Color(0.12f, 0.09f, 0.02f, 0.96f), new Color(1.0f, 0.88f, 0.36f),
                    "YELLOW = NEXT NOTE\nPrepare / Slide Next",
                    out _nextHaloTagRoot, out _nextHaloTagBg, out _nextHaloTagText);
                CreateGuideCalloutTag(_guidesRoot, "BowArrowTag", tagFont, new Vector2(206f, 44f), 0.00050f, 16,
                    new Color(0.12f, 0.08f, 0.02f, 0.96f), new Color(1.0f, 0.84f, 0.34f),
                    "BOW HERE -->",
                    out _bowArrowTagRoot, out _bowArrowTagBg, out _bowArrowTagText);
            }
            else
            {
                _guidesRoot.localScale = invScale;
            }

            if (_rhythmHighway == null)
            {
                _rhythmHighway = gameObject.GetComponent<RavanhattaRhythmHighway>();
                if (_rhythmHighway == null) _rhythmHighway = gameObject.AddComponent<RavanhattaRhythmHighway>();
            }

            GameObject oldWorldPads = GameObject.Find("LearnTouchConsole");
            if (oldWorldPads != null && _padsRoot == null) SafeDestroy(oldWorldPads);
            Transform existingPads = instrument.transform.Find("LearnTouchPadsRoot");
            if (existingPads != null) SafeDestroy(existingPads.gameObject);

            if (_padsRoot == null)
            {
                var pRoot = new GameObject("LearnTouchConsole");
                _padsRoot = pRoot.transform;
                _touchPads.Clear();
                _axisJoysticks.Clear();

                UpdateConsolePose();

                var consoleCanvasGo = new GameObject("ConsoleCanvas");
                consoleCanvasGo.transform.SetParent(_padsRoot, false);
                consoleCanvasGo.transform.localPosition = new Vector3(0f, 0f, -0.008f);
                var canvas = consoleCanvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = Camera.main;
                ConfigureCrispWorldCanvas(canvas);
                var canvasRt = consoleCanvasGo.GetComponent<RectTransform>();
                canvasRt.sizeDelta = new Vector2(420f, 620f);
                canvasGoScale(consoleCanvasGo.transform);

                Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (uiFont == null) uiFont = Font.CreateDynamicFontFromOSFont("Helvetica", 20);

                BuildConsoleLegendCard(_padsRoot, consoleCanvasGo.transform, uiFont);

                var padDefs = new (PadAction action, string label)[]
                {
                    (PadAction.ToggleLearnMode,"QUIT LEARN"),
                    (PadAction.CycleStage,     "STAGE 2/4"),
                    (PadAction.PrevSong,       "< PREV SONG"),
                    (PadAction.NextSong,       "NEXT SONG >"),
                    (PadAction.CyclePhase,     "MODE: WAIT"),
                    (PadAction.CycleSpeed,     "SPEED: 0.75x"),
                    (PadAction.ToggleHold,     "HOLD: CHEST"),
                    (PadAction.CycleInputMode, "INPUT: AUTO"),
                    (PadAction.ToggleMoveMode, "JOY: MOVE 3D"),
                    (PadAction.ResetPosition,  "RESET POS"),
                    (PadAction.CalibrateWrist, "RECENTER"),
                    (PadAction.CycleCameraMode,"CAM: OFF")
                };
                for (int i = 0; i < padDefs.Length; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    float x = col == 0 ? -0.090f : 0.090f;
                    float y = 0.130f - row * 0.041f;
                    CreateTouchPad(padDefs[i].action, padDefs[i].label, new Vector3(x, y, 0f), consoleCanvasGo.transform, uiFont, 0.162f, 0.036f, 16);
                }

                // Avatar Video Recorder + Optional Overlays (Learn/Menu) toggles
                CreateTouchPad(PadAction.ToggleRecordAvatar, "REC VIDEO", new Vector3(-0.090f, -0.116f, 0f), consoleCanvasGo.transform, uiFont, 0.162f, 0.036f, 15);
                CreateTouchPad(PadAction.ToggleRecordOverlays, "REC UI: OFF", new Vector3(0.090f, -0.116f, 0f), consoleCanvasGo.transform, uiFont, 0.162f, 0.036f, 15);

                // Row of 5 Individual Stage Light Switches
                var lightDefs = new (PadAction action, string label)[]
                {
                    (PadAction.ToggleKeyLight,  "KEY\nON"),
                    (PadAction.ToggleSpotlight, "SPOT\nON"),
                    (PadAction.ToggleWarmRim,   "RIM\nON"),
                    (PadAction.ToggleDiyaGlow,  "DIYA\nON"),
                    (PadAction.ToggleCoolFill,  "FILL\nON")
                };
                for (int i = 0; i < lightDefs.Length; i++)
                {
                    float lx = (i - 2) * 0.074f;
                    CreateTouchPad(lightDefs[i].action, lightDefs[i].label, new Vector3(lx, -0.162f, 0f), consoleCanvasGo.transform, uiFont, 0.068f, 0.038f, 13);
                }

                BuildThreeAxisJoystickDeck(_padsRoot, consoleCanvasGo.transform, uiFont);
            }
        }

        private void BuildConsoleLegendCard(Transform padsRoot, Transform canvasParent, Font uiFont)
        {
            var backingGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backingGo.name = "LegendBacking";
            backingGo.transform.SetParent(padsRoot, false);
            backingGo.transform.localPosition = new Vector3(0f, 0.228f, 0f);
            backingGo.transform.localScale = new Vector3(0.392f, 0.140f, 0.012f);
            SafeDestroy(backingGo.GetComponent<Collider>());
            ApplyEmissiveMaterial(backingGo.GetComponent<Renderer>(), new Color(0.05f, 0.08f, 0.12f), 0.10f, true);

            var cardGo = new GameObject("GuideLegendCard");
            cardGo.transform.SetParent(canvasParent, false);
            var cardRt = cardGo.AddComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = new Vector2(0f, 228f);
            cardRt.sizeDelta = new Vector2(392f, 140f);
            var bg = cardGo.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.07f, 0.12f, 0.97f);

            var titleGo = new GameObject("LegendTitle");
            titleGo.transform.SetParent(cardGo.transform, false);
            var titleRt = titleGo.AddComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -6f);
            titleRt.sizeDelta = new Vector2(-14f, 24f);
            var titleTxt = titleGo.AddComponent<Text>();
            titleTxt.font = uiFont;
            titleTxt.fontSize = 16;
            titleTxt.fontStyle = FontStyle.Bold;
            titleTxt.alignment = TextAnchor.MiddleLeft;
            titleTxt.color = new Color(1.0f, 0.88f, 0.36f);
            titleTxt.text = "RAVANHATTA STUDIO & RHYTHM CONSOLE";
            AddCrispOutline(titleTxt);

            var bodyGo = new GameObject("LegendBody");
            bodyGo.transform.SetParent(cardGo.transform, false);
            var bodyRt = bodyGo.AddComponent<RectTransform>();
            bodyRt.anchorMin = Vector2.zero;
            bodyRt.anchorMax = Vector2.one;
            bodyRt.offsetMin = new Vector2(10f, 6f);
            bodyRt.offsetMax = new Vector2(-10f, -32f);
            var bodyTxt = bodyGo.AddComponent<Text>();
            bodyTxt.font = uiFont;
            bodyTxt.fontSize = 13;
            bodyTxt.fontStyle = FontStyle.Bold;
            bodyTxt.supportRichText = true;
            bodyTxt.verticalOverflow = VerticalWrapMode.Overflow;
            bodyTxt.alignment = TextAnchor.UpperLeft;
            bodyTxt.lineSpacing = 1.15f;
            bodyTxt.color = new Color(0.95f, 0.97f, 1.0f);
            bodyTxt.text =
                "<color=#42F2FF>● RHYTHM TABS:</color> Incoming bars scroll into NOW Strike Line\n" +
                "<color=#FFD859>● CAM & REC:</color> Preview & film 3rd-person Rajasthani Avatar\n" +
                "<color=#45F5C8>● LIGHT SWITCHES:</color> Toggle Key / Spot / Rim / Diya / Fill\n" +
                "<color=#FF9E44>● 3D JOYSTICKS (Bottom):</color> Move / Tilt Ravanhatta freely";
            AddCrispOutline(bodyTxt);
        }

        private void BuildThreeAxisJoystickDeck(Transform padsRoot, Transform canvasParent, Font uiFont)
        {
            var deckBacking = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deckBacking.name = "JoystickDeckBacking";
            deckBacking.transform.SetParent(padsRoot, false);
            deckBacking.transform.localPosition = new Vector3(0f, -0.246f, -0.014f);
            deckBacking.transform.localScale = new Vector3(0.392f, 0.120f, 0.036f);
            SafeDestroy(deckBacking.GetComponent<Collider>());
            ApplyEmissiveMaterial(deckBacking.GetComponent<Renderer>(), new Color(0.05f, 0.08f, 0.12f), 0.10f, true);

            var headerGo = new GameObject("JoystickDeckHeader");
            headerGo.transform.SetParent(canvasParent, false);
            var headerRt = headerGo.AddComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0.5f, 0.5f);
            headerRt.anchorMax = new Vector2(0.5f, 0.5f);
            headerRt.pivot = new Vector2(0.5f, 0.5f);
            headerRt.anchoredPosition = new Vector2(0f, -196f);
            headerRt.sizeDelta = new Vector2(390f, 22f);
            var headerTxt = headerGo.AddComponent<Text>();
            headerTxt.font = uiFont;
            headerTxt.fontSize = 13;
            headerTxt.fontStyle = FontStyle.Bold;
            headerTxt.alignment = TextAnchor.MiddleCenter;
            headerTxt.color = new Color(1.0f, 0.88f, 0.36f);
            headerTxt.text = "3D INSTRUMENT JOYSTICKS  (Push or Pinch Knob)";
            AddCrispOutline(headerTxt);

            string[] titles = { "X: LEFT / RIGHT", "Y: DOWN / UP", "Z: NEAR / FAR" };
            Color[] colors =
            {
                new Color(1.0f, 0.34f, 0.34f),
                new Color(0.24f, 0.96f, 0.52f),
                new Color(0.25f, 0.86f, 1.0f)
            };

            for (int axis = 0; axis < 3; axis++)
            {
                float x = (axis - 1) * 0.126f;
                var joyRootGo = new GameObject($"AxisJoystick_{axis}");
                joyRootGo.transform.SetParent(padsRoot, false);
                joyRootGo.transform.localPosition = new Vector3(x, -0.242f, -0.032f);

                var socketGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                socketGo.name = "BaseSocket";
                socketGo.transform.SetParent(joyRootGo.transform, false);
                socketGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                socketGo.transform.localScale = new Vector3(0.054f, 0.006f, 0.054f);
                SafeDestroy(socketGo.GetComponent<Collider>());
                ApplyEmissiveMaterial(socketGo.GetComponent<Renderer>(), new Color(0.10f, 0.14f, 0.20f), 0.18f, true);

                var pivotGo = new GameObject("PivotStem");
                pivotGo.transform.SetParent(joyRootGo.transform, false);

                var stemGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stemGo.name = "Stem";
                stemGo.transform.SetParent(pivotGo.transform, false);
                stemGo.transform.localPosition = new Vector3(0f, 0f, -0.026f);
                stemGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                stemGo.transform.localScale = new Vector3(0.009f, 0.026f, 0.009f);
                SafeDestroy(stemGo.GetComponent<Collider>());
                Renderer stemRend = stemGo.GetComponent<Renderer>();
                ApplyEmissiveMaterial(stemRend, colors[axis] * 0.65f, 0.35f, false);

                var knobGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                knobGo.name = "KnobBall";
                knobGo.transform.SetParent(pivotGo.transform, false);
                knobGo.transform.localPosition = new Vector3(0f, 0f, -0.054f);
                knobGo.transform.localScale = Vector3.one * 0.030f;
                SafeDestroy(knobGo.GetComponent<Collider>());
                Renderer knobRend = knobGo.GetComponent<Renderer>();
                ApplyEmissiveMaterial(knobRend, colors[axis], 0.95f, false);

                var lblPanelGo = new GameObject($"JoyLabelPanel_{axis}");
                lblPanelGo.transform.SetParent(canvasParent, false);
                var lblRt = lblPanelGo.AddComponent<RectTransform>();
                lblRt.anchorMin = new Vector2(0.5f, 0.5f);
                lblRt.anchorMax = new Vector2(0.5f, 0.5f);
                lblRt.pivot = new Vector2(0.5f, 0.5f);
                lblRt.anchoredPosition = new Vector2(x * 1000f, -286f);
                lblRt.sizeDelta = new Vector2(118f, 34f);

                var titleGo = new GameObject("Title");
                titleGo.transform.SetParent(lblPanelGo.transform, false);
                var tRt = titleGo.AddComponent<RectTransform>();
                tRt.anchorMin = new Vector2(0f, 0.45f);
                tRt.anchorMax = new Vector2(1f, 1f);
                tRt.offsetMin = Vector2.zero;
                tRt.offsetMax = Vector2.zero;
                var tTxt = titleGo.AddComponent<Text>();
                tTxt.font = uiFont;
                tTxt.fontSize = 12;
                tTxt.fontStyle = FontStyle.Bold;
                tTxt.alignment = TextAnchor.MiddleCenter;
                tTxt.color = colors[axis];
                tTxt.text = titles[axis];
                AddCrispOutline(tTxt);

                var valGo = new GameObject("Value");
                valGo.transform.SetParent(lblPanelGo.transform, false);
                var vRt = valGo.AddComponent<RectTransform>();
                vRt.anchorMin = new Vector2(0f, 0f);
                vRt.anchorMax = new Vector2(1f, 0.52f);
                vRt.offsetMin = Vector2.zero;
                vRt.offsetMax = Vector2.zero;
                var vTxt = valGo.AddComponent<Text>();
                vTxt.font = uiFont;
                vTxt.fontSize = 12;
                vTxt.fontStyle = FontStyle.Bold;
                vTxt.alignment = TextAnchor.MiddleCenter;
                vTxt.color = new Color(0.92f, 0.96f, 1.0f);
                vTxt.text = "0.00";
                AddCrispOutline(vTxt);

                _axisJoysticks.Add(new AxisJoystick3D
                {
                    axis = axis,
                    baseRoot = joyRootGo.transform,
                    pivotStem = pivotGo.transform,
                    knobBall = knobGo.transform,
                    knobRend = knobRend,
                    stemRend = stemRend,
                    titleLabel = tTxt,
                    valueLabel = vTxt,
                    baseColor = colors[axis]
                });
            }
        }

        private void UpdateThreeAxisJoysticks()
        {
            if (bowController == null || instrument == null || _padsRoot == null || _axisJoysticks.Count == 0) return;

            bool hasLeft = bowController.IsBareHandsActive && bowController.LeftIndexTipWorldPos.sqrMagnitude > 0.0001f;
            bool hasRight = bowController.IsBareHandsActive
                && !bowController.IsActivelyBowingBridge
                && bowController.RightIndexTipWorldPos.sqrMagnitude > 0.0001f;

            Vector3 leftPt = bowController.LeftIndexPinch01 >= 0.55f
                ? bowController.LeftThumbIndexMidWorldPos
                : bowController.LeftIndexTipWorldPos;
            Vector3 rightPt = bowController.RightIndexTipWorldPos;

            bool nearAnyJoystick = false;
            for (int j = 0; j < _axisJoysticks.Count; j++)
            {
                AxisJoystick3D joy = _axisJoysticks[j];
                if (joy == null || joy.knobBall == null || joy.baseRoot == null) continue;
                float dL = hasLeft ? Vector3.Distance(leftPt, joy.knobBall.position) : 99f;
                float dR = hasRight ? Vector3.Distance(rightPt, joy.knobBall.position) : 99f;
                if (Mathf.Min(dL, dR) <= 0.095f)
                {
                    nearAnyJoystick = true;
                    break;
                }
            }
            if (nearAnyJoystick || _activeJoystickIdx >= 0)
            {
                bowController.IsHoveringConsole = true;
            }

            if (_activeJoystickIdx >= 0 && _activeJoystickIdx < _axisJoysticks.Count)
            {
                AxisJoystick3D active = _axisJoysticks[_activeJoystickIdx];
                bool tracked = _activeJoyUsesLeftHand ? hasLeft : hasRight;
                Vector3 handPt = _activeJoyUsesLeftHand ? leftPt : rightPt;
                float keepRadius = (_activeJoyUsesLeftHand && bowController.LeftIndexPinch01 >= 0.50f) ? 0.15f : 0.095f;
                if (!tracked || Vector3.Distance(handPt, active.baseRoot.position) > keepRadius)
                {
                    _activeJoystickIdx = -1;
                    instrument.ApplyAxisJoystickDelta(-1, 0f, 0f);
                }
            }

            if (_activeJoystickIdx < 0)
            {
                float bestDist = float.MaxValue;
                int bestIdx = -1;
                bool bestLeft = true;
                for (int j = 0; j < _axisJoysticks.Count; j++)
                {
                    AxisJoystick3D joy = _axisJoysticks[j];
                    if (joy == null || joy.knobBall == null) continue;
                    float dL = hasLeft && !bowController.IsLeftSystemGesture ? Vector3.Distance(leftPt, joy.knobBall.position) : 99f;
                    float dR = hasRight && !bowController.IsRightSystemGesture ? Vector3.Distance(rightPt, joy.knobBall.position) : 99f;
                    float dMin = Mathf.Min(dL, dR);
                    if (dMin <= 0.046f && dMin < bestDist)
                    {
                        bestDist = dMin;
                        bestIdx = j;
                        bestLeft = dL <= dR;
                    }
                }
                if (bestIdx >= 0)
                {
                    _activeJoystickIdx = bestIdx;
                    _activeJoyUsesLeftHand = bestLeft;
                    instrument.TriggerFingerTapTick(0.24f);
                }
            }

            string[] rotTitles = { "X: PITCH TILT", "Y: YAW TURN", "Z: ROLL TILT" };
            string[] moveTitles = { "X: LEFT / RIGHT", "Y: DOWN / UP", "Z: NEAR / FAR" };

            for (int j = 0; j < _axisJoysticks.Count; j++)
            {
                AxisJoystick3D joy = _axisJoysticks[j];
                if (joy == null || joy.pivotStem == null || joy.knobBall == null) continue;

                bool isActive = (j == _activeJoystickIdx);
                if (isActive)
                {
                    Vector3 handPt = _activeJoyUsesLeftHand ? leftPt : rightPt;
                    Vector3 axisDir = j == 0 ? _padsRoot.right.normalized : (j == 1 ? Vector3.up : _padsRoot.forward.normalized);
                    float centerProj = j == 2 ? Vector3.Dot(joy.baseRoot.forward * -0.054f, axisDir) : 0f;
                    float rawProj = Vector3.Dot(handPt - joy.baseRoot.position, axisDir) - centerProj;
                    if (Mathf.Abs(rawProj) < 0.005f) rawProj = 0f;
                    joy.currentDeflect = Mathf.Clamp(rawProj / 0.042f, -1f, 1f);

                    instrument.ApplyAxisJoystickDelta(j, joy.currentDeflect, Time.deltaTime);
                    bowController.SyncBowBaseToInstrument();
                }
                else
                {
                    joy.currentDeflect = Mathf.MoveTowards(joy.currentDeflect, 0f, Time.deltaTime * 8f);
                }

                if (j == 0)
                {
                    joy.pivotStem.localRotation = Quaternion.Euler(0f, -joy.currentDeflect * 34f, 0f);
                    joy.knobBall.localPosition = new Vector3(0f, 0f, -0.054f);
                }
                else if (j == 1)
                {
                    joy.pivotStem.localRotation = Quaternion.Euler(joy.currentDeflect * 34f, 0f, 0f);
                    joy.knobBall.localPosition = new Vector3(0f, 0f, -0.054f);
                }
                else
                {
                    joy.pivotStem.localRotation = Quaternion.Euler(joy.currentDeflect * 16f, 0f, 0f);
                    joy.knobBall.localPosition = new Vector3(0f, 0f, -0.054f + joy.currentDeflect * 0.022f);
                }

                ApplyEmissiveMaterial(joy.knobRend, isActive ? Color.Lerp(joy.baseColor, Color.white, 0.35f) : joy.baseColor, isActive ? 1.85f : 0.85f);

                if (joy.titleLabel != null)
                {
                    joy.titleLabel.text = instrument.JoystickControlsRotation ? rotTitles[j] : moveTitles[j];
                }
                if (joy.valueLabel != null)
                {
                    if (instrument.JoystickControlsRotation)
                    {
                        joy.valueLabel.text = $"{instrument.CustomRotationEulerOffset[j]:+0;-0;0} deg";
                    }
                    else
                    {
                        float meters = instrument.shoulderRestMode
                            ? instrument.shoulderLocalOffset[j]
                            : instrument.transform.position[j];
                        joy.valueLabel.text = $"{meters:+0.00;-0.00;0.00}m";
                    }
                }
            }
        }

        private static void ConfigureCrispWorldCanvas(Canvas cv)
        {
            if (cv == null) return;
            var scaler = cv.gameObject.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = cv.gameObject.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 4f;
        }

        private static void AddCrispOutline(Text t)
        {
            if (t == null) return;
            var outline = t.gameObject.GetComponent<Outline>();
            if (outline == null) outline = t.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.90f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
        }

        private static void CreateGuideCalloutTag(
            Transform parent,
            string name,
            Font uiFont,
            Vector2 size,
            float scale,
            int fontSize,
            Color bgCol,
            Color textCol,
            string initialText,
            out Transform tagRoot,
            out Image bgImg,
            out Text txt)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            var cv = go.AddComponent<Canvas>();
            cv.renderMode = RenderMode.WorldSpace;
            cv.worldCamera = Camera.main;
            ConfigureCrispWorldCanvas(cv);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            bgImg = go.AddComponent<Image>();
            bgImg.color = bgCol;

            var lblGo = new GameObject("Text");
            lblGo.transform.SetParent(go.transform, false);
            var lblRt = lblGo.AddComponent<RectTransform>();
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = new Vector2(8f, 4f);
            lblRt.offsetMax = new Vector2(-8f, -4f);
            txt = lblGo.AddComponent<Text>();
            txt.font = uiFont;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = textCol;
            txt.text = initialText;
            AddCrispOutline(txt);
            tagRoot = go.transform;
        }

        private static string SwaraNameFromHz(float hz)
        {
            if (hz < 151.5f) return "S";
            if (hz < 160.5f) return "R(K)";
            if (hz < 171f) return "R";
            if (hz < 180f) return "G(K)";
            if (hz < 190f) return "G";
            if (hz < 202f) return "m";
            if (hz < 214f) return "M";
            if (hz < 227f) return "P";
            if (hz < 241f) return "D(K)";
            if (hz < 256f) return "D";
            if (hz < 271f) return "N(K)";
            if (hz < 285f) return "N";
            if (hz < 312f) return "S'";
            if (hz < 340f) return "R'";
            return "G'(K)";
        }

        private static string ShortSwaraLabel(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Note";
            int sp = raw.IndexOf(' ');
            if (sp > 0 && sp <= 7) return raw.Substring(0, sp);
            return raw.Length > 10 ? raw.Substring(0, 10) : raw;
        }

        private static void BillboardTagToCamera(Transform tagRoot)
        {
            if (tagRoot == null || Camera.main == null) return;
            Vector3 toTag = tagRoot.position - Camera.main.transform.position;
            if (toTag.sqrMagnitude > 0.0001f)
            {
                tagRoot.rotation = Quaternion.LookRotation(toTag.normalized, Vector3.up);
            }
        }

        private static void canvasGoScale(Transform t)
        {
            t.localScale = Vector3.one * 0.001f;
        }

        private void BuildBowDirectionArrow()
        {
            var arrowGo = new GameObject("LearnBowDirectionArrow");
            arrowGo.transform.SetParent(_guidesRoot, false);
            arrowGo.transform.localScale = Vector3.one * 0.55f;
            _bowArrowRoot = arrowGo.transform;

            var parts = new List<Renderer>(3);
            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shaft.name = "ArrowShaft";
            shaft.transform.SetParent(_bowArrowRoot, false);
            shaft.transform.localScale = new Vector3(0.088f, 0.007f, 0.007f);
            SafeDestroy(shaft.GetComponent<Collider>());
            parts.Add(shaft.GetComponent<Renderer>());

            var tipTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tipTop.name = "ArrowHeadTop";
            tipTop.transform.SetParent(_bowArrowRoot, false);
            tipTop.transform.localPosition = new Vector3(0.036f, 0.011f, 0f);
            tipTop.transform.localRotation = Quaternion.Euler(0f, 0f, -38f);
            tipTop.transform.localScale = new Vector3(0.028f, 0.006f, 0.007f);
            SafeDestroy(tipTop.GetComponent<Collider>());
            parts.Add(tipTop.GetComponent<Renderer>());

            var tipBot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tipBot.name = "ArrowHeadBot";
            tipBot.transform.SetParent(_bowArrowRoot, false);
            tipBot.transform.localPosition = new Vector3(0.036f, -0.011f, 0f);
            tipBot.transform.localRotation = Quaternion.Euler(0f, 0f, 38f);
            tipBot.transform.localScale = new Vector3(0.028f, 0.006f, 0.007f);
            SafeDestroy(tipBot.GetComponent<Collider>());
            parts.Add(tipBot.GetComponent<Renderer>());

            _bowArrowRenderers = parts.ToArray();
            for (int i = 0; i < _bowArrowRenderers.Length; i++)
            {
                ApplyEmissiveMaterial(_bowArrowRenderers[i], new Color(0.98f, 0.72f, 0.22f), 1.2f);
            }
        }

        private void CreateTouchPad(
            PadAction action,
            string label,
            Vector3 localPos,
            Transform canvasParent,
            Font uiFont,
            float widthMeters = 0.150f,
            float heightMeters = 0.048f,
            int fontSize = 18)
        {
            var padGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            padGo.name = $"Pad_{action}";
            padGo.transform.SetParent(_padsRoot, false);
            padGo.transform.localPosition = localPos;
            padGo.transform.localScale = new Vector3(widthMeters, heightMeters, 0.012f);
            SafeDestroy(padGo.GetComponent<Collider>());

            Renderer r = padGo.GetComponent<Renderer>();
            ApplyEmissiveMaterial(r, new Color(0.06f, 0.12f, 0.20f), 0.12f, true);

            // Crisp WorldSpace UI card mounted cleanly on the front (-Z) face of the tactile backing plate
            var cardGo = new GameObject($"Card_{action}");
            cardGo.transform.SetParent(canvasParent, false);
            var cardRt = cardGo.AddComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = new Vector2(localPos.x * 1000f, localPos.y * 1000f);
            cardRt.sizeDelta = new Vector2(widthMeters * 1000f, heightMeters * 1000f);
            var bgImg = cardGo.AddComponent<Image>();
            bgImg.color = new Color(0.06f, 0.12f, 0.20f, 0.94f);

            var fillGo = new GameObject("FillBar");
            fillGo.transform.SetParent(cardGo.transform, false);
            var fillRt = fillGo.AddComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(0f, 0f);
            fillRt.pivot = new Vector2(0f, 0f);
            fillRt.anchoredPosition = Vector2.zero;
            fillRt.sizeDelta = new Vector2(0f, 5f);
            fillRt.offsetMin = new Vector2(0f, 0f);
            fillRt.offsetMax = new Vector2(0f, 5f);
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.color = new Color(0.24f, 0.96f, 0.78f, 1f);

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(cardGo.transform, false);
            var labelRt = labelGo.AddComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(4f, 4f);
            labelRt.offsetMax = new Vector2(-4f, -2f);
            var t = labelGo.AddComponent<Text>();
            t.font = uiFont;
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.color = new Color(1.0f, 0.97f, 0.86f);
            t.text = label;
            AddCrispOutline(t);

            _touchPads.Add(new HolographicPad
            {
                action = action,
                root = padGo.transform,
                panelRenderer = r,
                bgImage = bgImg,
                fillBar = fillImg,
                labelText = t,
                baseText = label
            });
        }

        private void Update3DGuidesOnNeck(
            float targetF01,
            float nextF01,
            bool showNext,
            string finger,
            int bowDir,
            bool onTarget,
            float bowSpeed,
            bool highwayVisible = false)
        {
            SetSwaraMarkersVisible(!highwayVisible);
            if (_guidesRoot == null || instrument == null) return;

            Vector3 targetWorld = instrument.GetFingerboardWorldPos(targetF01);
            Vector3 targetLocal = _guidesRoot.InverseTransformPoint(targetWorld);
            if (_targetHalo != null)
            {
                _targetHalo.transform.localPosition = targetLocal;
                float pulse = onTarget ? 1.14f : (1f + 0.10f * Mathf.Sin(Time.time * 5.8f));
                _targetHalo.transform.localScale = Vector3.one * pulse;
                Color ringCol = onTarget
                    ? (bowSpeed >= 0.035f ? new Color(0.15f, 1.0f, 0.62f) : new Color(0.28f, 1.0f, 0.50f))
                    : ColorForFinger(finger);
                SetLineColor(_targetHalo, ringCol);
                ApplyEmissiveMaterial(_targetDiscRend, ringCol, onTarget ? 1.8f : 1.0f);
            }

            if (_targetHaloTagRoot != null)
            {
                _targetHaloTagRoot.gameObject.SetActive(!highwayVisible);
                if (!highwayVisible)
                {
                    _targetHaloTagRoot.position = targetWorld - instrument.transform.right * 0.130f + instrument.transform.forward * 0.032f;
                    BillboardTagToCamera(_targetHaloTagRoot);
                    string swaraShort = ShortSwaraLabel(RequiredNoteLabel);
                    string fingerWord = string.IsNullOrEmpty(finger) ? "Finger" : $"{finger} Finger";
                    string arrowTxt = bowDir >= 0 ? "-->" : "<--";
                    if (!string.IsNullOrEmpty(_customTargetTagOverride))
                    {
                        _targetHaloTagText.text = _customTargetTagOverride;
                        _targetHaloTagText.color = onTarget ? new Color(0.55f, 1.0f, 0.72f) : new Color(0.32f, 0.94f, 1.0f);
                        if (_targetHaloTagBg != null) _targetHaloTagBg.color = onTarget
                            ? new Color(0.05f, 0.26f, 0.15f, 0.94f)
                            : new Color(0.04f, 0.12f, 0.18f, 0.92f);
                    }
                    else if (onTarget && bowSpeed >= 0.035f)
                    {
                        _targetHaloTagText.text = $"GREAT SOUND! ({swaraShort})\nHold Steady...";
                        _targetHaloTagText.color = new Color(0.55f, 1.0f, 0.72f);
                        if (_targetHaloTagBg != null) _targetHaloTagBg.color = new Color(0.05f, 0.28f, 0.16f, 0.94f);
                    }
                    else if (onTarget)
                    {
                        _targetHaloTagText.text = $"TOUCHED! ({swaraShort})\nNow Draw Gaj Bow {arrowTxt}";
                        _targetHaloTagText.color = new Color(0.60f, 1.0f, 0.75f);
                        if (_targetHaloTagBg != null) _targetHaloTagBg.color = new Color(0.05f, 0.24f, 0.14f, 0.94f);
                    }
                    else
                    {
                        _targetHaloTagText.text = $"BLUE CIRCLE = TARGET\nPush {fingerWord} ({swaraShort})";
                        _targetHaloTagText.color = ColorForFinger(finger);
                        if (_targetHaloTagBg != null) _targetHaloTagBg.color = new Color(0.04f, 0.12f, 0.18f, 0.92f);
                    }
                }
            }

            Vector3 nextWorld = instrument.GetFingerboardWorldPos(nextF01);
            Vector3 nextLocal = _guidesRoot.InverseTransformPoint(nextWorld);
            if (_nextHalo != null)
            {
                _nextHalo.gameObject.SetActive(showNext);
                _nextHalo.transform.localPosition = nextLocal;
            }
            if (_nextHaloTagRoot != null)
            {
                bool showNextTag = showNext && !highwayVisible;
                _nextHaloTagRoot.gameObject.SetActive(showNextTag);
                if (showNextTag)
                {
                    Vector3 nextTagWorld = nextWorld - instrument.transform.right * 0.125f + instrument.transform.forward * 0.028f;
                    if (_targetHaloTagRoot != null && Vector3.Distance(nextTagWorld, _targetHaloTagRoot.position) < 0.105f)
                    {
                        float dirSign = nextWorld.y >= targetWorld.y ? 1f : -1f;
                        nextTagWorld = _targetHaloTagRoot.position + Vector3.up * (dirSign * 0.072f);
                    }
                    _nextHaloTagRoot.position = nextTagWorld;
                    BillboardTagToCamera(_nextHaloTagRoot);
                    bool slideActive = Vector3.Distance(targetLocal, nextLocal) > 0.006f;
                    _nextHaloTagText.text = slideActive
                        ? "YELLOW = NEXT NOTE\nSlide Along Gold Line"
                        : "YELLOW = NEXT NOTE\nPrepare / Hold Next";
                }
            }

            if (_slideTrail != null)
            {
                bool showTrail = showNext && Vector3.Distance(targetLocal, nextLocal) > 0.006f;
                _slideTrail.enabled = showTrail;
                if (showTrail)
                {
                    _slideTrail.SetPosition(0, targetLocal);
                    _slideTrail.SetPosition(1, nextLocal);
                }
            }

            if (_bowArrowRoot != null)
            {
                Vector3 bridgeWorld = instrument.bridgePoint != null
                    ? instrument.bridgePoint.position
                    : instrument.GetFingerboardWorldPos(1.0f);
                Vector3 bridgeLocal = _guidesRoot.InverseTransformPoint(bridgeWorld);
                _bowArrowRoot.localPosition = bridgeLocal + new Vector3(0f, 0.095f, 0.024f);
                _bowArrowRoot.localRotation = Quaternion.Euler(0f, bowDir >= 0 ? 0f : 180f, 0f);

                bool bowMatch = bowSpeed > 0.03f && (bowController == null || bowController.CurrentBowDirectionSign == bowDir);
                Color arrowCol = bowMatch ? new Color(0.20f, 1.0f, 0.55f) : new Color(0.98f, 0.72f, 0.22f);
                if (_bowArrowRenderers != null)
                {
                    for (int i = 0; i < _bowArrowRenderers.Length; i++)
                    {
                        ApplyEmissiveMaterial(_bowArrowRenderers[i], arrowCol, bowMatch ? 1.7f : 1.1f);
                    }
                }
                if (_bowArrowTagRoot != null)
                {
                    _bowArrowTagRoot.gameObject.SetActive(!highwayVisible);
                    if (!highwayVisible)
                    {
                        _bowArrowTagRoot.position = bridgeWorld - instrument.transform.right * 0.145f + instrument.transform.up * 0.055f + instrument.transform.forward * 0.035f;
                        BillboardTagToCamera(_bowArrowTagRoot);
                        _bowArrowTagText.text = bowMatch
                            ? "GOOD BOWING!"
                            : $"BOW ACROSS BRIDGE {(bowDir >= 0 ? "-->" : "<--")}";
                        _bowArrowTagText.color = bowMatch ? new Color(0.55f, 1.0f, 0.72f) : new Color(1.0f, 0.84f, 0.34f);
                    }
                }
            }
        }

        private static void SetLineColor(LineRenderer lr, Color col)
        {
            if (lr == null) return;
            lr.startColor = col;
            lr.endColor = col;
            if (lr.sharedMaterial != null)
            {
                lr.sharedMaterial.color = col;
                if (lr.sharedMaterial.HasProperty("_BaseColor"))
                {
                    lr.sharedMaterial.SetColor("_BaseColor", col);
                }
            }
        }

        private static Color ColorForFinger(string finger)
        {
            if (string.Equals(finger, "Ring", StringComparison.OrdinalIgnoreCase)) return new Color(0.42f, 0.86f, 1.0f);
            if (string.Equals(finger, "Middle", StringComparison.OrdinalIgnoreCase)) return new Color(0.32f, 0.80f, 1.0f);
            return new Color(0.22f, 0.92f, 1.0f);
        }

        private LineRenderer CreateHaloLine(Transform parent, string name, float radius, float width, Color color)
        {
            const int segs = 24;
            LineRenderer lr = CreateLineRenderer(parent, name, segs, width, color);
            lr.loop = true;
            Vector3[] pts = new Vector3[segs];
            for (int i = 0; i < segs; i++)
            {
                float a = (2f * Mathf.PI * i) / segs;
                pts[i] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
            }
            lr.SetPositions(pts);
            return lr;
        }

        private LineRenderer CreateLineRenderer(Transform parent, string name, int count, float width, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = count;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.numCapVertices = 4;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            if (unlit != null) lr.sharedMaterial = new Material(unlit) { color = color };
            lr.startColor = color;
            lr.endColor = color;
            return lr;
        }

        private void ApplyEmissiveMaterial(Renderer rend, Color col, float emissionScale, bool mattePad = false)
        {
            if (rend == null || _cachedLitShader == null) return;
            if (rend.sharedMaterial == null || rend.sharedMaterial.shader != _cachedLitShader)
            {
                rend.sharedMaterial = new Material(_cachedLitShader);
            }
            Material mat = rend.sharedMaterial;
            mat.color = col;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", col * emissionScale);
            }
            if (mattePad)
            {
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.08f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
                if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 0f);
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
        }
    }
}
