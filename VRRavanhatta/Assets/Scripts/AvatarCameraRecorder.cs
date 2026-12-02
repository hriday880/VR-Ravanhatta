using System;
using System.Diagnostics;
using System.IO;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace VRRavanhatta
{
    public enum AvatarCamAngle
    {
        Off = 0,
        FrontThreeQuarter = 1,
        CloseUp = 2,
        SideStage = 3,
        Orbit = 4
    }

    /// <summary>
    /// Zero-GC 3rd-person avatar studio camera, live VR preview monitor, and hardware-accelerated
    /// MP4 recorder (72Hz VR friendly, layer-culled overlays, native DirectByteBuffer ring pool).
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class AvatarCameraRecorder : MonoBehaviour
    {
        private const int TexWidth = 960;
        private const int TexHeight = 544;
        private const int CaptureFps = 24;
        private const int PreviewFps = 15;
        public const int OverlayLayer = 30;
        public const int CamRigLayer = 31;

        [Header("Scene References")]
        public RavanhattaInstrument instrument;
        public GajBowController bowController;
        public RajasthaniAvatarController playerAvatar;

        public AvatarCamAngle CurrentAngle { get; private set; } = AvatarCamAngle.Off;
        public bool IsRecording { get; private set; }
        public bool IncludeOverlaysInRecording { get; private set; } = false;
        public float RecordedSeconds { get; private set; }
        public string LastSavedPath { get; private set; } = "";
        public string StatusMessage { get; private set; } = "Camera Off (Poke CAM Pad)";

        private Camera _recordCam;
        private RenderTexture _renderTex;
        private Transform _camPropRoot;
        private Renderer _tallyLedRend;
        private Material _tallyMat;

        private Transform _monitorRoot;
        private RawImage _monitorFeed;
        private Text _monitorStatusText;
        private Image _recDotImg;

        private GameObject _cachedGuidesRootGo;
        private int _cachedGuidesChildCount = -1;
        private GameObject _cachedConsoleGo;
        private int _cachedConsoleChildCount = -1;
        private GameObject _cachedHudGo;
        private int _cachedHudChildCount = -1;
        private Camera _lastMaskedMainCam;

        private byte[] _reusableRgbaBuf;
        private int _inFlightReadbacks;
        private float _nextCaptureTime;
        private float _orbitAngleDeg;
        private bool _built;

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _javaRecorder;
        private AndroidJavaObject _unityActivity;
        private readonly IntPtr[] _nativeSlotPtrs = new IntPtr[3];
#else
        private Process _desktopFfmpeg;
        private Stream _desktopStdin;
#endif

        public string AngleShortLabel
        {
            get
            {
                switch (CurrentAngle)
                {
                    case AvatarCamAngle.FrontThreeQuarter: return "FRONT";
                    case AvatarCamAngle.CloseUp: return "CLOSE";
                    case AvatarCamAngle.SideStage: return "SIDE";
                    case AvatarCamAngle.Orbit: return "ORBIT";
                    default: return "OFF";
                }
            }
        }

        private void Awake()
        {
            EnsureRigBuilt();
        }

        private void OnDisable()
        {
            StopRecordingIfActive();
        }

        private void OnDestroy()
        {
            StopRecordingIfActive();
            if (_renderTex != null)
            {
                _renderTex.Release();
                Destroy(_renderTex);
                _renderTex = null;
            }
        }

        private void EnsureRigBuilt()
        {
            if (_built) return;
            _built = true;

            _reusableRgbaBuf = new byte[TexWidth * TexHeight * 4];

            _renderTex = new RenderTexture(TexWidth, TexHeight, 24, RenderTextureFormat.ARGB32)
            {
                name = "AvatarRecordRT",
                antiAliasing = 1,
                useMipMap = false,
                autoGenerateMips = false,
                filterMode = FilterMode.Bilinear
            };
            _renderTex.Create();

            // Offscreen 3rd-person camera (renders manually at 24fps/15fps with MSAA & HDR off for 72fps VR)
            GameObject camGo = new GameObject("AvatarRecordCamera");
            camGo.transform.SetParent(transform, false);
            _recordCam = camGo.AddComponent<Camera>();
            _recordCam.enabled = false;
            _recordCam.stereoTargetEye = StereoTargetEyeMask.None;
            _recordCam.targetTexture = _renderTex;
            _recordCam.fieldOfView = 46f;
            _recordCam.nearClipPlane = 0.08f;
            _recordCam.farClipPlane = 30f;
            _recordCam.allowMSAA = false;
            _recordCam.allowHDR = false;
            _recordCam.backgroundColor = new Color(0.08f, 0.05f, 0.04f);
            _recordCam.clearFlags = CameraClearFlags.SolidColor;

            // Physical 3D camera prop on stage tripod (excluded from 3rd-person camera via CamRigLayer)
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _camPropRoot = new GameObject("StageCameraProp").transform;
            _camPropRoot.SetParent(transform, false);
            MakeBox("CamBody", _camPropRoot, Vector3.zero, new Vector3(0.11f, 0.08f, 0.14f), lit, new Color(0.10f, 0.11f, 0.13f), 0f);
            MakeBox("CamLens", _camPropRoot, new Vector3(0f, 0f, 0.085f), new Vector3(0.06f, 0.06f, 0.06f), lit, new Color(0.04f, 0.04f, 0.05f), 0f);
            var ledGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ledGo.name = "TallyLED";
            ledGo.transform.SetParent(_camPropRoot, false);
            ledGo.transform.localPosition = new Vector3(0f, 0.055f, 0.04f);
            ledGo.transform.localScale = Vector3.one * 0.022f;
            DestroySafe(ledGo.GetComponent<Collider>());
            _tallyLedRend = ledGo.GetComponent<Renderer>();
            if (lit != null)
            {
                _tallyMat = new Material(lit);
                _tallyLedRend.sharedMaterial = _tallyMat;
            }
            SetLayerRecursive(_camPropRoot.gameObject, CamRigLayer);

            // Floating live VR preview monitor on front-left side of stage (also on CamRigLayer)
            BuildPreviewMonitor(lit);
            SetLayerRecursive(_monitorRoot.gameObject, CamRigLayer);

            ApplyCameraCullingMasks();
            ApplyVisibilityState();
        }

        private void BuildPreviewMonitor(Shader lit)
        {
            var monGo = new GameObject("AvatarCamMonitor");
            monGo.transform.SetParent(transform, false);
            _monitorRoot = monGo.transform;

            var backing = MakeBox("MonitorFrame", _monitorRoot, new Vector3(0f, 0f, 0.008f),
                new Vector3(0.46f, 0.29f, 0.014f), lit, new Color(0.06f, 0.07f, 0.09f), 0f);
            var backRend = backing.GetComponent<Renderer>();
            if (backRend != null)
            {
                backRend.shadowCastingMode = ShadowCastingMode.Off;
                backRend.receiveShadows = false;
            }

            var canvasGo = new GameObject("MonitorCanvas");
            canvasGo.transform.SetParent(_monitorRoot, false);
            canvasGo.transform.localScale = Vector3.one * 0.001f;
            var cv = canvasGo.AddComponent<Canvas>();
            cv.renderMode = RenderMode.WorldSpace;
            cv.worldCamera = Camera.main;
            var rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(440f, 270f);

            var rawGo = new GameObject("LiveFeed");
            rawGo.transform.SetParent(canvasGo.transform, false);
            var rawRt = rawGo.AddComponent<RectTransform>();
            rawRt.anchorMin = Vector2.zero;
            rawRt.anchorMax = Vector2.one;
            rawRt.offsetMin = new Vector2(6f, 34f);
            rawRt.offsetMax = new Vector2(-6f, -6f);
            _monitorFeed = rawGo.AddComponent<RawImage>();
            _monitorFeed.texture = _renderTex;

            var barGo = new GameObject("StatusBar");
            barGo.transform.SetParent(canvasGo.transform, false);
            var barRt = barGo.AddComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(1f, 0f);
            barRt.pivot = new Vector2(0.5f, 0f);
            barRt.anchoredPosition = new Vector2(0f, 4f);
            barRt.sizeDelta = new Vector2(-12f, 28f);
            barGo.AddComponent<Image>().color = new Color(0.04f, 0.05f, 0.08f, 0.94f);

            var dotGo = new GameObject("RecDot");
            dotGo.transform.SetParent(barGo.transform, false);
            var dotRt = dotGo.AddComponent<RectTransform>();
            dotRt.anchorMin = new Vector2(0f, 0.5f);
            dotRt.anchorMax = new Vector2(0f, 0.5f);
            dotRt.pivot = new Vector2(0.5f, 0.5f);
            dotRt.anchoredPosition = new Vector2(14f, 0f);
            dotRt.sizeDelta = new Vector2(12f, 12f);
            _recDotImg = dotGo.AddComponent<Image>();
            _recDotImg.color = new Color(0.25f, 0.95f, 0.60f);

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null) uiFont = Font.CreateDynamicFontFromOSFont("Helvetica", 18);

            var txtGo = new GameObject("StatusText");
            txtGo.transform.SetParent(barGo.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(28f, 2f);
            txtRt.offsetMax = new Vector2(-6f, -2f);
            _monitorStatusText = txtGo.AddComponent<Text>();
            _monitorStatusText.font = uiFont;
            _monitorStatusText.fontSize = 15;
            _monitorStatusText.fontStyle = FontStyle.Bold;
            _monitorStatusText.alignment = TextAnchor.MiddleLeft;
            _monitorStatusText.color = Color.white;
            _monitorStatusText.text = "CAM MONITOR READY";
        }

        public void CycleCameraMode()
        {
            EnsureRigBuilt();
            int next = ((int)CurrentAngle + 1) % 5;
            SetCameraAngle((AvatarCamAngle)next);
        }

        public void SetCameraAngle(AvatarCamAngle angle)
        {
            EnsureRigBuilt();
            if (angle == AvatarCamAngle.Off && IsRecording)
            {
                StopRecordingIfActive();
            }
            CurrentAngle = angle;
            StatusMessage = angle == AvatarCamAngle.Off ? "Camera Off" : $"Avatar Cam: {AngleShortLabel}";
            ApplyVisibilityState();
        }

        public void ToggleIncludeOverlaysInRecording()
        {
            IncludeOverlaysInRecording = !IncludeOverlaysInRecording;
            StatusMessage = IncludeOverlaysInRecording
                ? "Rec UI: ON (Learn + Menu)"
                : "Rec UI: OFF (Clean Stage)";
            ApplyCameraCullingMasks();
        }

        public void ToggleRecording()
        {
            EnsureRigBuilt();
            if (IsRecording)
            {
                StopRecordingIfActive();
                return;
            }
            if (CurrentAngle == AvatarCamAngle.Off)
            {
                CurrentAngle = AvatarCamAngle.FrontThreeQuarter;
            }
            ApplyVisibilityState();
            StartRecordingInternal();
        }

        private void StartRecordingInternal()
        {
            RecordedSeconds = 0f;
            _inFlightReadbacks = 0;
            _nextCaptureTime = Time.unscaledTime;

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (_javaRecorder == null) _javaRecorder = new AndroidJavaObject("com.ravanhattavr.recorder.QuestVideoRecorder");
                if (_unityActivity == null)
                {
                    using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    {
                        _unityActivity = up.GetStatic<AndroidJavaObject>("currentActivity");
                    }
                }
                bool ok = _javaRecorder.Call<bool>("start", _unityActivity, TexWidth, TexHeight, CaptureFps);
                if (ok)
                {
                    for (int s = 0; s < _nativeSlotPtrs.Length; s++)
                    {
                        _nativeSlotPtrs[s] = IntPtr.Zero;
                        using (AndroidJavaObject bufObj = _javaRecorder.Call<AndroidJavaObject>("getDirectBuffer", s))
                        {
                            if (bufObj != null)
                            {
                                unsafe
                                {
                                    _nativeSlotPtrs[s] = (IntPtr)AndroidJNI.GetDirectBufferAddress(bufObj.GetRawObject());
                                }
                            }
                        }
                    }
                }
                IsRecording = ok;
                StatusMessage = ok
                    ? "REC 00:00 (Saves to Gallery)"
                    : "Rec Failed: " + _javaRecorder.Call<string>("getLastError");
            }
            catch (Exception ex)
            {
                IsRecording = false;
                StatusMessage = "Rec Init Err: " + ex.Message;
            }
#else
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "Recordings");
                Directory.CreateDirectory(dir);
                string fileName = $"Ravanhatta_Avatar_{DateTime.Now:yyyyMMdd_HHmmss}.mp4";
                string outPath = Path.Combine(dir, fileName);
                string ffPath = "/Users/admin/.local/bin/ffmpeg";
                if (File.Exists(ffPath))
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = ffPath,
                        Arguments = $"-y -f rawvideo -vcodec rawvideo -pix_fmt rgba -s {TexWidth}x{TexHeight} -r {CaptureFps} -i - " +
                                    $"-vf vflip -c:v libx264 -preset ultrafast -crf 20 -pix_fmt yuv420p -movflags +faststart \"{outPath}\"",
                        UseShellExecute = false,
                        RedirectStandardInput = true,
                        CreateNoWindow = true
                    };
                    _desktopFfmpeg = Process.Start(psi);
                    _desktopStdin = _desktopFfmpeg != null ? _desktopFfmpeg.StandardInput.BaseStream : null;
                    LastSavedPath = outPath;
                    IsRecording = _desktopStdin != null;
                    StatusMessage = IsRecording ? $"REC 00:00 -> {fileName}" : "ffmpeg start failed";
                }
                else
                {
                    IsRecording = false;
                    StatusMessage = "Preview active (ffmpeg missing on desktop)";
                }
            }
            catch (Exception ex)
            {
                IsRecording = false;
                StatusMessage = "Rec Err: " + ex.Message;
            }
#endif
        }

        private void StopRecordingIfActive()
        {
            if (!IsRecording) return;
            IsRecording = false;
            _inFlightReadbacks = 0;

#if UNITY_ANDROID && !UNITY_EDITOR
            for (int s = 0; s < _nativeSlotPtrs.Length; s++)
            {
                _nativeSlotPtrs[s] = IntPtr.Zero;
            }
            try
            {
                if (_javaRecorder != null)
                {
                    _javaRecorder.Call("stop", _unityActivity);
                    LastSavedPath = _javaRecorder.Call<string>("getLastSavedPath");
                }
                StatusMessage = string.IsNullOrEmpty(LastSavedPath) ? "Saved MP4" : $"Saved: {LastSavedPath}";
            }
            catch (Exception ex)
            {
                StatusMessage = "Stop Err: " + ex.Message;
            }
#else
            try
            {
                if (_desktopStdin != null)
                {
                    _desktopStdin.Flush();
                    _desktopStdin.Close();
                    _desktopStdin = null;
                }
                if (_desktopFfmpeg != null)
                {
                    _desktopFfmpeg.WaitForExit(3000);
                    _desktopFfmpeg.Dispose();
                    _desktopFfmpeg = null;
                }
                StatusMessage = $"Saved: {Path.GetFileName(LastSavedPath)}";
            }
            catch (Exception ex)
            {
                StatusMessage = "Stop Err: " + ex.Message;
            }
#endif
        }

        private void ApplyVisibilityState()
        {
            bool active = CurrentAngle != AvatarCamAngle.Off;
            if (_camPropRoot != null) _camPropRoot.gameObject.SetActive(active);
            if (_monitorRoot != null) _monitorRoot.gameObject.SetActive(active);
        }

        private void SyncOverlayLayers()
        {
            SyncRootOverlayLayer(ref _cachedGuidesRootGo, ref _cachedGuidesChildCount, "LearnGuidesRoot");
            SyncRootOverlayLayer(ref _cachedConsoleGo, ref _cachedConsoleChildCount, "LearnTouchConsole");
            SyncRootOverlayLayer(ref _cachedHudGo, ref _cachedHudChildCount, "RavanhattaHUD");
        }

        private static void SyncRootOverlayLayer(ref GameObject cachedGo, ref int lastCount, string goName)
        {
            if (cachedGo == null)
            {
                cachedGo = GameObject.Find(goName);
                lastCount = -1;
            }
            if (cachedGo == null) return;

            int count = cachedGo.transform.childCount;
            if (cachedGo.layer != OverlayLayer || count != lastCount)
            {
                SetLayerRecursive(cachedGo, OverlayLayer);
                lastCount = count;
            }
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            Transform tr = go.transform;
            int childCount = tr.childCount;
            for (int i = 0; i < childCount; i++)
            {
                SetLayerRecursive(tr.GetChild(i).gameObject, layer);
            }
        }

        private void ApplyCameraCullingMasks()
        {
            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam != _lastMaskedMainCam)
            {
                mainCam.cullingMask = (mainCam.cullingMask | (1 << OverlayLayer) | (1 << CamRigLayer))
                    & ~(1 << RajasthaniAvatarController.ThirdPersonOnlyLayer);
                _lastMaskedMainCam = mainCam;
            }

            if (_recordCam != null)
            {
                int mask = ~(1 << CamRigLayer);
                if (!IncludeOverlaysInRecording)
                {
                    mask &= ~(1 << OverlayLayer);
                }
                _recordCam.cullingMask = mask;
            }
        }

        private void LateUpdate()
        {
            if (!_built || CurrentAngle == AvatarCamAngle.Off || _recordCam == null || _renderTex == null) return;

            if (playerAvatar == null)
            {
                GameObject pGo = GameObject.Find("PlayerRajasthaniAvatar");
                if (pGo != null) playerAvatar = pGo.GetComponent<RajasthaniAvatarController>();
            }

            SyncOverlayLayers();
            ApplyCameraCullingMasks();
            UpdateCameraAndMonitorPlacement();

            if (IsRecording) RecordedSeconds += Time.unscaledDeltaTime;

            float now = Time.unscaledTime;
            if (now < _nextCaptureTime) return;
            float interval = 1f / (IsRecording ? CaptureFps : PreviewFps);
            _nextCaptureTime += interval;
            if (now - _nextCaptureTime > 0.12f)
            {
                _nextCaptureTime = now + interval;
            }

            Quaternion headRot = Camera.main != null ? Camera.main.transform.rotation : Quaternion.identity;
            bool toggledHead = false;
            if (playerAvatar != null)
            {
                playerAvatar.SetThirdPersonCapturePose(true, headRot);
                toggledHead = true;
            }

            _recordCam.Render();

            if (toggledHead)
            {
                playerAvatar.SetThirdPersonCapturePose(false, Quaternion.identity);
            }

            if (IsRecording && _inFlightReadbacks < 2)
            {
                _inFlightReadbacks++;
                AsyncGPUReadback.Request(_renderTex, 0, TextureFormat.RGBA32, OnGpuReadbackComplete);
            }
        }

        private void OnGpuReadbackComplete(AsyncGPUReadbackRequest req)
        {
            _inFlightReadbacks = Mathf.Max(0, _inFlightReadbacks - 1);
            if (req.hasError || !IsRecording || _reusableRgbaBuf == null) return;

            var nativeData = req.GetData<byte>();
            int byteLen = TexWidth * TexHeight * 4;
            if (nativeData.Length < byteLen) return;

#if UNITY_ANDROID && !UNITY_EDITOR
            if (_javaRecorder != null)
            {
                int slot = _javaRecorder.Call<int>("acquireFreeSlot");
                if (slot >= 0 && slot < _nativeSlotPtrs.Length && _nativeSlotPtrs[slot] != IntPtr.Zero)
                {
                    unsafe
                    {
                        Buffer.MemoryCopy(nativeData.GetUnsafeReadOnlyPtr(), (void*)_nativeSlotPtrs[slot], byteLen, byteLen);
                    }
                    _javaRecorder.Call("commitSlot", slot);
                }
            }
#else
            if (_desktopStdin != null)
            {
                try
                {
                    nativeData.CopyTo(_reusableRgbaBuf);
                    _desktopStdin.Write(_reusableRgbaBuf, 0, byteLen);
                }
                catch { }
            }
#endif
        }

        private void UpdateCameraAndMonitorPlacement()
        {
            Vector3 anchorCenter = playerAvatar != null
                ? playerAvatar.TorsoWorldCenter
                : new Vector3(0f, 1.05f, -0.02f);
            Quaternion bodyRot = playerAvatar != null
                ? playerAvatar.TorsoWorldRotation
                : Quaternion.identity;

            Vector3 camOffset;
            Vector3 lookTarget = anchorCenter + Vector3.up * 0.14f;
            float fov = 46f;

            switch (CurrentAngle)
            {
                case AvatarCamAngle.CloseUp:
                    camOffset = bodyRot * new Vector3(0.45f, 0.30f, 1.05f);
                    lookTarget = anchorCenter + Vector3.up * 0.24f;
                    fov = 38f;
                    break;
                case AvatarCamAngle.SideStage:
                    camOffset = bodyRot * new Vector3(1.55f, 0.35f, 0.35f);
                    fov = 45f;
                    break;
                case AvatarCamAngle.Orbit:
                    _orbitAngleDeg = (_orbitAngleDeg + Time.unscaledDeltaTime * 22f) % 360f;
                    float rad = _orbitAngleDeg * Mathf.Deg2Rad;
                    camOffset = new Vector3(Mathf.Sin(rad) * 1.55f, 0.34f, Mathf.Cos(rad) * 1.55f);
                    fov = 46f;
                    break;
                default: // FrontThreeQuarter
                    camOffset = bodyRot * new Vector3(0.85f, 0.36f, 1.45f);
                    break;
            }

            Vector3 camPos = anchorCenter + camOffset;
            camPos.y = Mathf.Max(camPos.y, RavanhattaVRSceneBuilder.StageFloorY + 0.35f);
            _recordCam.transform.position = camPos;
            _recordCam.transform.LookAt(lookTarget, Vector3.up);
            _recordCam.fieldOfView = fov;

            if (_camPropRoot != null)
            {
                _camPropRoot.position = camPos;
                _camPropRoot.rotation = _recordCam.transform.rotation;
            }

            // Place live preview monitor cleanly on left-front corner of player's seated stage anchor
            Vector3 eye = instrument != null ? instrument.SeatedAnchorEye : RavanhattaVRSceneBuilder.DefaultStageSeatedEye;
            Quaternion yaw = instrument != null ? instrument.SeatedAnchorYaw : RavanhattaVRSceneBuilder.DefaultStageYaw;
            if (_monitorRoot != null)
            {
                Vector3 monPos = eye + yaw * new Vector3(-0.56f, 0.16f, 0.88f);
                _monitorRoot.position = monPos;
                _monitorRoot.rotation = Quaternion.LookRotation((monPos - eye).normalized, Vector3.up);
            }

            if (_tallyMat != null)
            {
                bool pulse = IsRecording && (Mathf.Sin(Time.unscaledTime * 6f) > 0f);
                Color led = IsRecording
                    ? (pulse ? new Color(1f, 0.12f, 0.12f) : new Color(0.35f, 0.04f, 0.04f))
                    : new Color(0.18f, 0.95f, 0.45f);
                _tallyMat.color = led;
                if (_tallyMat.HasProperty("_EmissionColor"))
                {
                    _tallyMat.EnableKeyword("_EMISSION");
                    _tallyMat.SetColor("_EmissionColor", led * 2.2f);
                }
            }

            if (_recDotImg != null)
            {
                _recDotImg.color = IsRecording
                    ? (Mathf.Sin(Time.unscaledTime * 6f) > 0f ? Color.red : new Color(0.4f, 0.05f, 0.05f))
                    : new Color(0.22f, 0.92f, 0.56f);
            }

            if (_monitorStatusText != null)
            {
                string uiFlag = IncludeOverlaysInRecording ? "ON" : "OFF";
                if (IsRecording)
                {
                    int mins = Mathf.FloorToInt(RecordedSeconds / 60f);
                    int secs = Mathf.FloorToInt(RecordedSeconds % 60f);
                    _monitorStatusText.text = $"REC {mins:00}:{secs:00} | CAM:{AngleShortLabel} | UI:{uiFlag} | Gallery";
                    _monitorStatusText.color = new Color(1.0f, 0.52f, 0.48f);
                }
                else
                {
                    _monitorStatusText.text = $"CAM:{AngleShortLabel} | UI:{uiFlag} | {StatusMessage}";
                    _monitorStatusText.color = new Color(0.88f, 0.96f, 1.0f);
                }
            }
        }

        private static GameObject MakeBox(string name, Transform parent, Vector3 pos, Vector3 scale, Shader lit, Color col, float em)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            DestroySafe(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            if (r != null && lit != null)
            {
                var mat = new Material(lit) { color = col };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                if (em > 0f && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", col * em);
                }
                r.sharedMaterial = mat;
            }
            return go;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
