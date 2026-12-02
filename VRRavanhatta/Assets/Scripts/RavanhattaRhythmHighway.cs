using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace VRRavanhatta
{
    /// <summary>
    /// PianoVision / Synthesia-style translucent 3D incoming rhythm tab highway mounted alongside
    /// the right side of the Ravanhatta neck (away from the Swara labels & left hand).
    /// Scrolls upcoming notes right-to-left into a glowing NOW strike bar with a live Finger Cursor,
    /// String-Target Connector Beam, 4 pulsing BPM beat dots, and duration-proportional bars.
    /// </summary>
    public class RavanhattaRhythmHighway : MonoBehaviour
    {
        private const int MaxNotePool = 28;
        private const int MaxBeatPool = 12;
        private const float HighwayWidth = 0.34f;
        private const float LookaheadBeats = 4.5f;
        private const float RightOffsetFromNeck = 0.042f;

        private class TabSlot
        {
            public Transform root;
            public Renderer barRend;
            public Transform dirCap;
            public Renderer dirCapRend;
            public Text labelText;
            public Transform labelCanvas;
        }

        private Transform _highwayRoot;
        private Transform _glassCanvasTr;
        private Text _headerTitleText;
        private Text _verseSubtitleText;
        private readonly Image[] _beatDotImages = new Image[4];

        private Renderer _strikeBarRend;
        private Transform _liveFingerCursor;
        private Renderer _liveFingerCursorRend;
        private Transform _strikeConnector;
        private Renderer _strikeConnectorRend;

        private Material _matRail;
        private Material _matBeat;
        private Material _matDownbeat;
        private Material _matStrike;
        private Material _matStrikeHit;
        private Material _matIndex;
        private Material _matMiddle;
        private Material _matRing;
        private Material _matActiveHit;
        private Material _matBowDown;
        private Material _matBowUp;
        private Material _matCursorIdle;
        private Material _matCursorHit;
        private Material _matConnector;
        private Material _matConnectorHit;

        private readonly TabSlot[] _tabPool = new TabSlot[MaxNotePool];
        private readonly Transform[] _beatLines = new Transform[MaxBeatPool];
        private readonly Renderer[] _beatRends = new Renderer[MaxBeatPool];

        private Transform _builtGuidesRoot;
        private Vector3 _originLocal;
        private Quaternion _hwRot;
        private float _neckSpanDist = 0.48f;
        private float _totalHeight = 0.75f;
        private bool _built;

        private static Shader FindUnlitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s == null) s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Unlit/Color");
            return s;
        }

        private static Shader FindLitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = FindUnlitShader();
            return s;
        }

        private void EnsureBuilt(Transform guidesRoot, RavanhattaInstrument inst)
        {
            if (guidesRoot == null || inst == null) return;
            if (_built && _builtGuidesRoot == guidesRoot && _highwayRoot != null) return;

            if (_highwayRoot != null)
            {
                if (Application.isPlaying) Destroy(_highwayRoot.gameObject);
                else DestroyImmediate(_highwayRoot.gameObject);
            }

            _built = true;
            _builtGuidesRoot = guidesRoot;

            Shader unlit = FindUnlitShader();
            Shader lit = FindLitShader();

            _matRail = MakeMat(unlit, new Color(0.24f, 0.56f, 0.72f, 0.75f));
            _matBeat = MakeMat(unlit, new Color(0.32f, 0.46f, 0.62f, 0.70f));
            _matDownbeat = MakeMat(unlit, new Color(1.0f, 0.80f, 0.24f, 0.95f));
            _matStrike = MakeMat(unlit, new Color(0.22f, 0.96f, 1.0f, 1f));
            _matStrikeHit = MakeMat(unlit, new Color(0.18f, 1.0f, 0.55f, 1f));

            _matIndex = MakeLitMat(lit, new Color(0.14f, 0.90f, 1.0f), 1.35f);
            _matMiddle = MakeLitMat(lit, new Color(0.46f, 0.64f, 1.0f), 1.35f);
            _matRing = MakeLitMat(lit, new Color(1.0f, 0.78f, 0.20f), 1.35f);
            _matActiveHit = MakeLitMat(lit, new Color(0.18f, 1.0f, 0.52f), 1.85f);
            _matBowDown = MakeLitMat(lit, new Color(1.0f, 0.44f, 0.18f), 1.45f);
            _matBowUp = MakeLitMat(lit, new Color(1.0f, 0.92f, 0.26f), 1.45f);
            _matCursorIdle = MakeLitMat(lit, new Color(1.0f, 0.94f, 0.58f), 1.60f);
            _matCursorHit = MakeLitMat(lit, new Color(0.20f, 1.0f, 0.58f), 1.95f);
            _matConnector = MakeLitMat(lit, new Color(0.28f, 0.94f, 1.0f), 1.35f);
            _matConnectorHit = MakeLitMat(lit, new Color(0.20f, 1.0f, 0.58f), 1.85f);

            var rootGo = new GameObject("RhythmTabHighway");
            rootGo.transform.SetParent(guidesRoot, false);
            _highwayRoot = rootGo.transform;

            ComputePlacementFrame(guidesRoot, inst);
            _highwayRoot.localPosition = _originLocal;
            _highwayRoot.localRotation = _hwRot;

            Font tagFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (tagFont == null) tagFont = Font.CreateDynamicFontFromOSFont("Helvetica", 20);

            // 1. Sleek Translucent Glass Backing Canvas (+Z behind all bars/labels; UI/Default alpha blends in URP!)
            BuildTranslucentGlassDeck(tagFont);

            // 2. 10 Horizontal Swara Pitch Rails strictly in front of glass deck (z = +0.003)
            float[] swaraFracs =
            {
                0f, 2f / 12f, 4f / 12f, 5f / 12f, 7f / 12f, 8f / 12f, 11f / 12f, 12f / 12f, 14f / 12f, 15f / 12f
            };
            for (int i = 0; i < swaraFracs.Length; i++)
            {
                float y = -swaraFracs[i] * _neckSpanDist;
                CreateBox($"PitchRail_{i}", _highwayRoot,
                    new Vector3(HighwayWidth * 0.5f, y, 0.003f),
                    new Vector3(HighwayWidth, 0.0014f, 0.0012f),
                    _matRail);
            }

            // 3. Glowing NOW Strike Bar on left edge (x = 0, z = -0.002)
            float deckCenterY = -_totalHeight * 0.48f;
            var strikeGo = CreateBox("StrikeBar", _highwayRoot,
                new Vector3(0f, deckCenterY, -0.002f),
                new Vector3(0.0060f, _totalHeight, 0.0050f),
                _matStrike);
            _strikeBarRend = strikeGo.GetComponent<Renderer>();

            // 4. Live Player Finger Cursor sliding up/down the NOW strike line (x = 0, z = -0.007)
            var cursorGo = CreateBox("LiveFingerCursor", _highwayRoot,
                new Vector3(0f, 0f, -0.007f),
                new Vector3(0.018f, 0.018f, 0.007f),
                _matCursorIdle);
            cursorGo.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _liveFingerCursor = cursorGo.transform;
            _liveFingerCursorRend = cursorGo.GetComponent<Renderer>();

            // 5. Horizontal Connector Beam bridging the 4.2cm gap from NOW strike line (x=0) to string stop (x=-RightOffsetFromNeck)
            var connGo = CreateBox("StrikeConnectorBeam", _highwayRoot,
                new Vector3(-RightOffsetFromNeck * 0.5f, 0f, -0.003f),
                new Vector3(RightOffsetFromNeck, 0.0042f, 0.0035f),
                _matConnector);
            _strikeConnector = connGo.transform;
            _strikeConnectorRend = connGo.GetComponent<Renderer>();

            // 6. Pool of BPM Beat Grid Bars (z = +0.002)
            for (int b = 0; b < MaxBeatPool; b++)
            {
                var bg = CreateBox($"BeatLine_{b}", _highwayRoot,
                    new Vector3(0f, deckCenterY, 0.002f),
                    new Vector3(0.0020f, _totalHeight * 0.98f, 0.0015f),
                    _matBeat);
                _beatLines[b] = bg.transform;
                _beatRends[b] = bg.GetComponent<Renderer>();
                bg.SetActive(false);
            }

            // 7. Pool of Vibrant Incoming Piano-Style Note Tab Bars (z = -0.004, labels at z = -0.0095)
            for (int n = 0; n < MaxNotePool; n++)
            {
                var tabGo = new GameObject($"RhythmTab_{n}");
                tabGo.transform.SetParent(_highwayRoot, false);

                var bar = CreateBox("TabBar", tabGo.transform, Vector3.zero, new Vector3(0.04f, 0.018f, 0.005f), _matIndex);
                var cap = CreateBox("BowCap", tabGo.transform, Vector3.zero, new Vector3(0.006f, 0.020f, 0.0065f), _matBowDown);

                var lblGo = new GameObject("TabLabel");
                lblGo.transform.SetParent(tabGo.transform, false);
                lblGo.transform.localPosition = new Vector3(0.010f, 0f, -0.0095f);
                lblGo.transform.localRotation = Quaternion.identity;
                lblGo.transform.localScale = Vector3.one * 0.00050f;
                var cv = lblGo.AddComponent<Canvas>();
                cv.renderMode = RenderMode.WorldSpace;
                cv.worldCamera = Camera.main;
                var scaler = lblGo.AddComponent<CanvasScaler>();
                scaler.dynamicPixelsPerUnit = 4f;
                var rt = lblGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(170f, 32f);
                var txt = lblGo.AddComponent<Text>();
                txt.font = tagFont;
                txt.fontSize = 19;
                txt.fontStyle = FontStyle.Bold;
                txt.alignment = TextAnchor.MiddleLeft;
                txt.color = Color.white;
                var outline = lblGo.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
                outline.effectDistance = new Vector2(1.2f, -1.2f);

                tabGo.SetActive(false);
                _tabPool[n] = new TabSlot
                {
                    root = tabGo.transform,
                    barRend = bar.GetComponent<Renderer>(),
                    dirCap = cap.transform,
                    dirCapRend = cap.GetComponent<Renderer>(),
                    labelText = txt,
                    labelCanvas = lblGo.transform
                };
            }
        }

        private void ComputePlacementFrame(Transform guidesRoot, RavanhattaInstrument inst)
        {
            Vector3 pNut = guidesRoot.InverseTransformPoint(inst.GetFingerboardWorldPos(0f));
            Vector3 pOct = guidesRoot.InverseTransformPoint(inst.GetFingerboardWorldPos(1.0f));
            _neckSpanDist = Mathf.Max(0.18f, Vector3.Distance(pNut, pOct));
            _totalHeight = _neckSpanDist * 1.56f;

            Vector3 neckUp = (pNut - pOct).normalized;
            Vector3 towardViewer = Vector3.forward;
            if (Camera.main != null)
            {
                Vector3 localCam = guidesRoot.InverseTransformPoint(Camera.main.transform.position);
                if (Vector3.Dot(towardViewer, localCam - pNut) < 0f)
                {
                    towardViewer = -towardViewer;
                }
            }
            Vector3 awayFromViewer = -towardViewer;

            // Unity left-handed LookRotation(awayFromViewer, neckUp):
            //   +Z = awayFromViewer (into stage)
            //   -Z = towardViewer   (facing player -> WorldSpace UI reads L->R!)
            //   +Y = neckUp         (Sa at y=0, higher pitches down at y=-f01*span)
            //   +X = viewer's RIGHT (away from neck & Swara labels, into open space)
            _hwRot = Quaternion.LookRotation(awayFromViewer, neckUp);
            Vector3 rightToViewer = _hwRot * Vector3.right;
            _originLocal = pNut + rightToViewer * RightOffsetFromNeck + towardViewer * 0.010f;
        }

        private void BuildTranslucentGlassDeck(Font uiFont)
        {
            const float canvasCenterYOffset = 0.018f;
            float glassCenterY = -_totalHeight * 0.48f + canvasCenterYOffset;

            var glassGo = new GameObject("HighwayGlassCanvas");
            glassGo.transform.SetParent(_highwayRoot, false);
            glassGo.transform.localPosition = new Vector3(HighwayWidth * 0.5f, glassCenterY, 0.006f);
            glassGo.transform.localRotation = Quaternion.identity;
            glassGo.transform.localScale = Vector3.one * 0.001f;
            _glassCanvasTr = glassGo.transform;

            var cv = glassGo.AddComponent<Canvas>();
            cv.renderMode = RenderMode.WorldSpace;
            cv.worldCamera = Camera.main;
            var scaler = glassGo.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 4f;

            float widthPx = HighwayWidth * 1000f;
            float heightPx = _totalHeight * 1000f + 112f;
            var rt = glassGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(widthPx, heightPx);

            // Translucent smoked-glass backing (UI/Default always alpha-blends cleanly in URP)
            var glassBg = glassGo.AddComponent<Image>();
            glassBg.color = new Color(0.02f, 0.06f, 0.12f, 0.44f);

            // Top & bottom subtle cyan border accents
            CreateStrip(glassGo.transform, "TopBorder", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -2f), Vector2.zero, new Color(0.24f, 0.92f, 1.0f, 0.72f));
            CreateStrip(glassGo.transform, "BottomBorder", new Vector2(0f, 0f), new Vector2(1f, 0f),
                Vector2.zero, new Vector2(0f, 2f), new Color(0.24f, 0.92f, 1.0f, 0.55f));

            // Top header band with title + 4 pulsing BPM beat dots
            var hdrBgGo = new GameObject("HeaderStrip");
            hdrBgGo.transform.SetParent(glassGo.transform, false);
            var hRt = hdrBgGo.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.offsetMin = new Vector2(0f, -38f);
            hRt.offsetMax = Vector2.zero;
            hdrBgGo.AddComponent<Image>().color = new Color(0.03f, 0.11f, 0.19f, 0.88f);

            var titleGo = new GameObject("HeaderTitle");
            titleGo.transform.SetParent(hdrBgGo.transform, false);
            var tRt = titleGo.AddComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 0f);
            tRt.anchorMax = new Vector2(0.70f, 1f);
            tRt.offsetMin = new Vector2(10f, 2f);
            tRt.offsetMax = new Vector2(-4f, -2f);
            _headerTitleText = titleGo.AddComponent<Text>();
            _headerTitleText.font = uiFont;
            _headerTitleText.fontSize = 14;
            _headerTitleText.fontStyle = FontStyle.Bold;
            _headerTitleText.alignment = TextAnchor.MiddleLeft;
            _headerTitleText.color = new Color(0.40f, 0.96f, 1.0f);
            _headerTitleText.text = "NOW  <--  RHYTHM TABS";
            var outline = titleGo.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(1f, -1f);

            for (int b = 0; b < 4; b++)
            {
                var dotGo = new GameObject($"BeatDot_{b}");
                dotGo.transform.SetParent(hdrBgGo.transform, false);
                var dRt = dotGo.AddComponent<RectTransform>();
                dRt.anchorMin = new Vector2(1f, 0.5f);
                dRt.anchorMax = new Vector2(1f, 0.5f);
                dRt.pivot = new Vector2(0.5f, 0.5f);
                dRt.anchoredPosition = new Vector2(-16f - (3 - b) * 19f, 0f);
                dRt.sizeDelta = new Vector2(12f, 12f);
                _beatDotImages[b] = dotGo.AddComponent<Image>();
                _beatDotImages[b].color = new Color(0.22f, 0.34f, 0.45f, 0.65f);
            }

            // Full Sanskrit/English Verse Subtitle Banner Strip directly below HeaderStrip
            var verseBgGo = new GameObject("VerseBannerStrip");
            verseBgGo.transform.SetParent(glassGo.transform, false);
            var vRt = verseBgGo.AddComponent<RectTransform>();
            vRt.anchorMin = new Vector2(0f, 1f);
            vRt.anchorMax = new Vector2(1f, 1f);
            vRt.offsetMin = new Vector2(0f, -68f);
            vRt.offsetMax = new Vector2(0f, -38f);
            verseBgGo.AddComponent<Image>().color = new Color(0.08f, 0.06f, 0.02f, 0.84f);

            var verseTxtGo = new GameObject("VerseSubtitle");
            verseTxtGo.transform.SetParent(verseBgGo.transform, false);
            var vtRt = verseTxtGo.AddComponent<RectTransform>();
            vtRt.anchorMin = Vector2.zero;
            vtRt.anchorMax = Vector2.one;
            vtRt.offsetMin = new Vector2(10f, 2f);
            vtRt.offsetMax = new Vector2(-10f, -2f);
            _verseSubtitleText = verseTxtGo.AddComponent<Text>();
            _verseSubtitleText.font = uiFont;
            _verseSubtitleText.fontSize = 13;
            _verseSubtitleText.fontStyle = FontStyle.Bold;
            _verseSubtitleText.alignment = TextAnchor.MiddleLeft;
            _verseSubtitleText.color = new Color(1.0f, 0.88f, 0.38f);
            _verseSubtitleText.text = "";
            var vOutline = verseTxtGo.AddComponent<Outline>();
            vOutline.effectColor = Color.black;
            vOutline.effectDistance = new Vector2(1f, -1f);

            // Left-edge Swara lane tick labels along NOW bar inside the glass canvas
            string[] swaraNames = { "S", "R", "G", "m", "P", "D(K)", "N", "S'", "R'", "G'(K)" };
            float[] swaraFracs = { 0f, 2f / 12f, 4f / 12f, 5f / 12f, 7f / 12f, 8f / 12f, 11f / 12f, 12f / 12f, 14f / 12f, 15f / 12f };
            for (int i = 0; i < swaraNames.Length; i++)
            {
                float yFromRootPx = -swaraFracs[i] * _neckSpanDist * 1000f;
                float yInCanvasPx = yFromRootPx - (glassCenterY * 1000f);
                var swGo = new GameObject($"SwaraTick_{swaraNames[i]}");
                swGo.transform.SetParent(glassGo.transform, false);
                var sRt = swGo.AddComponent<RectTransform>();
                sRt.anchorMin = new Vector2(0f, 0.5f);
                sRt.anchorMax = new Vector2(0f, 0.5f);
                sRt.pivot = new Vector2(0f, 0.5f);
                sRt.anchoredPosition = new Vector2(8f, yInCanvasPx);
                sRt.sizeDelta = new Vector2(44f, 22f);
                var st = swGo.AddComponent<Text>();
                st.font = uiFont;
                st.fontSize = 13;
                st.fontStyle = FontStyle.Bold;
                st.alignment = TextAnchor.MiddleLeft;
                st.color = new Color(0.70f, 0.90f, 1.0f, 0.82f);
                st.text = swaraNames[i];
            }
        }

        private static void CreateStrip(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            go.AddComponent<Image>().color = color;
        }

        public void SetVisible(bool visible)
        {
            if (_highwayRoot != null && _highwayRoot.gameObject.activeSelf != visible)
            {
                _highwayRoot.gameObject.SetActive(visible);
            }
        }

        public void UpdateHighway(
            Transform guidesRoot,
            RavanhattaInstrument inst,
            GajBowController.SongNote[] notes,
            float currentTimeSec,
            int activeNoteIdx,
            float bpm,
            float speedMultiplier,
            bool activeNoteHit,
            bool visible,
            string songHeaderLabel = null,
            int beatsPerBar = 4,
            float pickupBeats = 0f,
            string verseSubtitle = null)
        {
            if (!visible || guidesRoot == null || inst == null || notes == null || notes.Length == 0)
            {
                SetVisible(false);
                return;
            }

            EnsureBuilt(guidesRoot, inst);
            ComputePlacementFrame(guidesRoot, inst);
            _highwayRoot.localPosition = _originLocal;
            _highwayRoot.localRotation = _hwRot;
            SetVisible(true);

            int safeBeatsPerBar = Mathf.Clamp(beatsPerBar, 2, 4);
            float beatSec = 60f / Mathf.Clamp(bpm, 40f, 220f);
            float lookaheadSec = LookaheadBeats * beatSec;
            float scrollSpeed = HighwayWidth / lookaheadSec;
            float offsetBeats = ((safeBeatsPerBar - pickupBeats) % safeBeatsPerBar + safeBeatsPerBar) % safeBeatsPerBar;

            float baseSa = Mathf.Max(40f, inst.mandraSaHz);
            if (_strikeBarRend != null)
            {
                _strikeBarRend.sharedMaterial = activeNoteHit ? _matStrikeHit : _matStrike;
            }

            if (_headerTitleText != null)
            {
                _headerTitleText.text = !string.IsNullOrEmpty(songHeaderLabel)
                    ? songHeaderLabel
                    : $"NOW  <--  RHYTHM TABS ({bpm * Mathf.Clamp(speedMultiplier, 0.25f, 2f):F0} BPM)";
            }

            if (_verseSubtitleText != null)
            {
                string sub = verseSubtitle;
                if (string.IsNullOrEmpty(sub))
                {
                    int safeI = Mathf.Clamp(activeNoteIdx, 0, notes.Length - 1);
                    sub = !string.IsNullOrEmpty(notes[safeI].verseLine) ? notes[safeI].verseLine : notes[safeI].lyric;
                }
                _verseSubtitleText.text = sub ?? "";
            }

            // 1. Update Live Player Finger Cursor + String Target Connector Beam
            int safeActiveIdx = Mathf.Clamp(activeNoteIdx, 0, notes.Length - 1);
            float activeTargetF01 = Mathf.Clamp(
                Mathf.Log(Mathf.Max(40f, notes[safeActiveIdx].hz) / baseSa, 2f),
                0f, RavanhattaInstrument.MaxFingerboardSpan01);
            float activeTargetY = -activeTargetF01 * _neckSpanDist;

            if (_liveFingerCursor != null)
            {
                float playerF01 = Mathf.Clamp(inst.CurrentFinger01, 0f, RavanhattaInstrument.MaxFingerboardSpan01);
                float cursorY = -playerF01 * _neckSpanDist;
                _liveFingerCursor.localPosition = new Vector3(0f, cursorY, -0.007f);
                if (_liveFingerCursorRend != null)
                {
                    _liveFingerCursorRend.sharedMaterial = activeNoteHit ? _matCursorHit : _matCursorIdle;
                }
            }

            if (_strikeConnector != null)
            {
                _strikeConnector.localPosition = new Vector3(-RightOffsetFromNeck * 0.5f, activeTargetY, -0.003f);
                if (_strikeConnectorRend != null)
                {
                    _strikeConnectorRend.sharedMaterial = activeNoteHit ? _matConnectorHit : _matConnector;
                }
            }

            // 2. Update Phase-Locked BPM Beat Dots (3/4 or 4/4)
            float beatFloat = currentTimeSec / beatSec + offsetBeats;
            int curBeatInt = Mathf.FloorToInt(beatFloat + 0.001f);
            int curBeatInBar = ((curBeatInt % safeBeatsPerBar) + safeBeatsPerBar) % safeBeatsPerBar;
            float beatFrac = Mathf.Clamp01(beatFloat - curBeatInt);
            float pulse = Mathf.Clamp01(1f - beatFrac * 2.2f);
            for (int b = 0; b < 4; b++)
            {
                if (_beatDotImages[b] == null) continue;
                bool dotEnabled = b < safeBeatsPerBar;
                _beatDotImages[b].gameObject.SetActive(dotEnabled);
                if (!dotEnabled) continue;

                bool isActiveDot = (b == curBeatInBar);
                if (isActiveDot)
                {
                    Color baseCol = (b == 0)
                        ? new Color(1.0f, 0.84f, 0.22f, 1f)
                        : new Color(0.24f, 0.96f, 1.0f, 1f);
                    _beatDotImages[b].color = Color.Lerp(baseCol * 0.55f, baseCol, pulse);
                    _beatDotImages[b].transform.localScale = Vector3.one * Mathf.Lerp(1.0f, 1.40f, pulse);
                }
                else
                {
                    _beatDotImages[b].color = new Color(0.20f, 0.30f, 0.42f, 0.55f);
                    _beatDotImages[b].transform.localScale = Vector3.one;
                }
            }

            // 3. Update Phase-Locked BPM Beat Grid Lines (downbeats match exact bar Beat 1!)
            int firstBeat = Mathf.FloorToInt(currentTimeSec / beatSec + offsetBeats - 0.05f);
            int beatSlot = 0;
            float deckCenterY = -_totalHeight * 0.48f;
            for (int b = firstBeat; beatSlot < MaxBeatPool; b++)
            {
                float bTime = (b - offsetBeats) * beatSec;
                float dt = bTime - currentTimeSec;
                if (dt < 0f) continue;
                if (dt > lookaheadSec) break;
                float x = Mathf.Clamp(dt * scrollSpeed, 0f, HighwayWidth);
                Transform bt = _beatLines[beatSlot];
                bt.gameObject.SetActive(true);
                bt.localPosition = new Vector3(x, deckCenterY, 0.002f);
                if (_beatRends[beatSlot] != null)
                {
                    int modBar = ((b % safeBeatsPerBar) + safeBeatsPerBar) % safeBeatsPerBar;
                    _beatRends[beatSlot].sharedMaterial = (modBar == 0) ? _matDownbeat : _matBeat;
                }
                beatSlot++;
            }
            for (int b = beatSlot; b < MaxBeatPool; b++)
            {
                _beatLines[b].gameObject.SetActive(false);
            }

            // 4. Populate active + upcoming piano-style tabs across [0 .. lookaheadSec]
            float cursor = 0f;
            int used = 0;
            for (int i = 0; i < notes.Length && used < MaxNotePool; i++)
            {
                float dur = Mathf.Max(0.05f, notes[i].duration);
                float start = cursor;
                float end = cursor + dur;
                cursor = end;

                if (end < currentTimeSec - 0.04f) continue;
                if (start > currentTimeSec + lookaheadSec) break;

                float visStart = Mathf.Max(0f, start - currentTimeSec);
                float visEnd = Mathf.Min(lookaheadSec, end - currentTimeSec);
                float lenDt = visEnd - visStart;
                if (lenDt <= 0.012f) continue;

                float xStart = visStart * scrollSpeed;
                float xWidth = Mathf.Max(0.014f, lenDt * scrollSpeed);
                float xCenter = xStart + xWidth * 0.5f;

                float f01 = Mathf.Clamp(
                    Mathf.Log(Mathf.Max(40f, notes[i].hz) / baseSa, 2f),
                    0f, RavanhattaInstrument.MaxFingerboardSpan01);
                float yPos = -f01 * _neckSpanDist;

                TabSlot slot = _tabPool[used];
                slot.root.gameObject.SetActive(true);
                slot.root.localPosition = new Vector3(xCenter, yPos, -0.004f);

                bool isCurrent = (i == activeNoteIdx && currentTimeSec >= start - 0.08f);
                float barH = isCurrent ? 0.024f : 0.018f;
                float barZ = isCurrent ? 0.007f : 0.005f;
                slot.barRend.transform.localScale = new Vector3(xWidth, barH, barZ);
                slot.barRend.sharedMaterial = (isCurrent && activeNoteHit)
                    ? _matActiveHit
                    : MaterialForFinger(notes[i].finger);

                slot.dirCap.localPosition = new Vector3(-xWidth * 0.5f + 0.003f, 0f, -0.0015f);
                slot.dirCap.localScale = new Vector3(0.006f, barH * 1.12f, barZ + 0.002f);
                slot.dirCapRend.sharedMaterial = notes[i].bowDir >= 0 ? _matBowDown : _matBowUp;

                if (used < 10 && slot.labelText != null && slot.labelCanvas != null)
                {
                    slot.labelCanvas.gameObject.SetActive(true);
                    string dirArrow = notes[i].bowDir >= 0 ? ">" : "<";
                    string sargam = SwaraNameForHz(notes[i].hz);
                    string txt = !string.IsNullOrEmpty(notes[i].lyric) ? $"{notes[i].lyric} ({sargam})" : sargam;
                    slot.labelText.text = $"{dirArrow}{txt}";
                }
                else if (slot.labelCanvas != null)
                {
                    slot.labelCanvas.gameObject.SetActive(false);
                }

                used++;
            }

            for (int u = used; u < MaxNotePool; u++)
            {
                _tabPool[u].root.gameObject.SetActive(false);
            }
        }

        private Material MaterialForFinger(string finger)
        {
            if (string.Equals(finger, "Ring", StringComparison.OrdinalIgnoreCase)) return _matRing;
            if (string.Equals(finger, "Middle", StringComparison.OrdinalIgnoreCase)) return _matMiddle;
            return _matIndex;
        }

        private static string SwaraNameForHz(float hz)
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

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                if (mat != null) r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return go;
        }

        private static Material MakeMat(Shader sh, Color col)
        {
            if (sh == null) return null;
            var m = new Material(sh);
            m.color = col;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            return m;
        }

        private static Material MakeLitMat(Shader sh, Color col, float emissionScale)
        {
            if (sh == null) return null;
            var m = new Material(sh);
            m.color = col;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", col * emissionScale);
            }
            return m;
        }
    }
}
