using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRRavanhatta;

/// <summary>
/// Portable, cross-platform headless GPU batch renderer for the pure solo Ravanhatta
/// "Shiv Tandav Stotram" performance.
/// Renders clean cinematic MP4s (100% stripped of HUD, Learn Mode, swara labels, stand, and props):
///   1) shiv_tandav_vr_pov.mp4      (First-person seated VR-POV)
///   2) shiv_tandav_avatar_cam.mp4  (3rd-person "Record Yourself" Rajasthani avatar view)
/// Automatically syncs duration and finger/bow animation to shiv_tandav_audio.wav + shiv_tandav_timeline.tsv.
/// </summary>
public static class RenderShivTandavSimulation
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string SongId = "shiv_tandav_rudraveena";

    private sealed class FfmpegPipe : IDisposable
    {
        public Process Process;
        public Stream Stdin;
        public readonly StringBuilder Stderr = new StringBuilder();
        public string OutputPath;

        public void Dispose()
        {
            if (Stdin != null)
            {
                try { Stdin.Dispose(); } catch { }
                Stdin = null;
            }
            if (Process != null)
            {
                try { Process.Dispose(); } catch { }
                Process = null;
            }
        }
    }

    private struct CamPose
    {
        public Vector3 Offset;
        public Vector3 LookTarget;
        public float Fov;
    }

    public static void RunBatch()
    {
        try
        {
            ExecuteRender();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogError("[ShivTandavRender] Failed: " + ex);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    private static void ExecuteRender()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        string mode = GetEnv("SHIV_TANDAV_MODE", "both").Trim().ToLowerInvariant();
        if (mode != "both" && mode != "pov" && mode != "avatar")
        {
            throw new ArgumentException($"Invalid SHIV_TANDAV_MODE '{mode}'. Expected both, pov, or avatar.");
        }
        bool renderPov = mode == "both" || mode == "pov";
        bool renderAvatar = mode == "both" || mode == "avatar";

        int width = Mathf.Max(160, GetEnvInt("SHIV_TANDAV_WIDTH", 1280));
        int height = Mathf.Max(120, GetEnvInt("SHIV_TANDAV_HEIGHT", 720));
        int fps = Mathf.Clamp(GetEnvInt("SHIV_TANDAV_FPS", 24), 1, 120);

        string audioWav = GetEnv("SHIV_TANDAV_AUDIO_WAV", Path.Combine(repoRoot, "shiv_tandav_audio.wav"));
        if (!File.Exists(audioWav))
        {
            throw new FileNotFoundException("Missing pre-synthesized audio WAV: " + audioWav);
        }

        float requestedDur = GetEnvFloat("SHIV_TANDAV_DURATION", -1f);
        float durationSec = requestedDur > 0f ? requestedDur : ReadWavDurationSeconds(audioWav);
        int totalFrames = Mathf.Max(1, Mathf.RoundToInt(durationSec * fps));

        string timelineTsv = GetEnv("SHIV_TANDAV_TIMELINE_TSV", Path.Combine(repoRoot, "shiv_tandav_timeline.tsv"));
        string avatarAngle = GetEnv("SHIV_TANDAV_AVATAR_ANGLE", "auto").Trim().ToLowerInvariant();
        string encoder = GetEnv("SHIV_TANDAV_ENCODER", "libx264").Trim().ToLowerInvariant();
        bool lowCpuMode = GetEnv("SHIV_TANDAV_LOW_CPU", "0").Trim() == "1";
        int frameSleepMs = Mathf.Clamp(GetEnvInt("SHIV_TANDAV_FRAME_SLEEP_MS", lowCpuMode ? 30 : 0), 0, 500);
        string outDir = GetEnv("SHIV_TANDAV_OUT_DIR", repoRoot);
        string qaDir = GetEnv("SHIV_TANDAV_QA_DIR", "").Trim();
        string ffmpegBin = ResolveFfmpegBinary();

        Directory.CreateDirectory(outDir);
        string povMp4 = Path.Combine(outDir, "shiv_tandav_vr_pov.mp4");
        string avatarMp4 = Path.Combine(outDir, "shiv_tandav_avatar_cam.mp4");

        if (!string.IsNullOrEmpty(qaDir))
        {
            Directory.CreateDirectory(qaDir);
        }

        UnityEngine.Debug.Log(
            $"[ShivTandavRender] Starting mode={mode}, angle={avatarAngle}, res={width}x{height}@{fps}fps, " +
            $"duration={durationSec:F2}s ({totalFrames} frames), encoder={encoder}, ffmpeg={ffmpegBin}");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var builder = UnityEngine.Object.FindAnyObjectByType<RavanhattaVRSceneBuilder>();
        if (builder == null)
        {
            var go = new GameObject("RavanhattaVRScene");
            builder = go.AddComponent<RavanhattaVRSceneBuilder>();
        }
        builder.BuildSceneNow();

        var inst = builder.instrument != null ? builder.instrument : UnityEngine.Object.FindAnyObjectByType<RavanhattaInstrument>();
        var bow = builder.bowController != null ? builder.bowController : UnityEngine.Object.FindAnyObjectByType<GajBowController>();
        var learn = builder.learnController != null ? builder.learnController : UnityEngine.Object.FindAnyObjectByType<RavanhattaLearnController>();
        var playerAv = builder.PlayerAvatar;
        var camRec = builder.cameraRecorder != null ? builder.cameraRecorder : UnityEngine.Object.FindAnyObjectByType<AvatarCameraRecorder>();

        if (inst == null || bow == null)
        {
            throw new InvalidOperationException("Missing RavanhattaInstrument or GajBowController in SampleScene.");
        }

        Vector3 seatedEyeBase = new Vector3(0f, RavanhattaVRSceneBuilder.StageFloorY + 0.86f, -0.02f);
        if (playerAv != null) playerAv.forceFloorCrossLeggedSit = true;

        inst.EnsureInitializedForRender();
        inst.shoulderLocalOffset = new Vector3(-0.08f, -0.40f, 0.19f);
        inst.SetShoulderRestMode(true);
        inst.RecenterSeatedAnchor(seatedEyeBase, Quaternion.identity);
        inst.ApplyPoseForHoldMode(true, seatedEyeBase, Quaternion.identity, 0f);
        inst.quantizeToSwara = false;

        // Initialize procedural bare hands in EditMode before song evaluation
        bow.EnsureInitializedForRender();
        int shivIdx = RavanhattaSongLibrary.FindIndexById(SongId);
        if (shivIdx < 0)
        {
            throw new InvalidOperationException($"Song '{SongId}' not found in RavanhattaSongLibrary.");
        }

        if (!string.IsNullOrEmpty(timelineTsv) && File.Exists(timelineTsv))
        {
            GajBowController.SongNote[] syncedNotes = LoadTimelineNotes(timelineTsv);
            var melodyDef = RavanhattaSongLibrary.GetMelody(shivIdx);
            if (melodyDef != null && syncedNotes.Length > 0)
            {
                melodyDef.notes = syncedNotes;
                UnityEngine.Debug.Log($"[ShivTandavRender] Loaded {syncedNotes.Length} synced notes from {timelineTsv}");
            }
        }
        else
        {
            UnityEngine.Debug.LogWarning($"[ShivTandavRender] Timeline TSV not found at '{timelineTsv}'; using built-in library notes.");
        }

        bow.SelectMelody(shivIdx);
        // Tightened so both wrists remain strictly inside natural arm reach with zero cuff gap
        bow.desktopBowSweepAmplitude = 0.115f;
        bow.SyncBowBaseToInstrument();
        bow.SetOfflineBareHandSimulation(true);

        // 100% clean cinematic stripping: remove stand, cushion, extra human, gizmos, HUD, Learn UI, and swara labels
        DestroyImmediateIfFound(GameObject.Find("SandstoneStand"));
        DestroyImmediateIfFound(GameObject.Find("VelvetCushion"));
        DestroyImmediateIfFound(GameObject.Find("BhopaGuruAvatar"));
        Transform padTr = inst.transform.Find("ShoulderRestPad");
        if (padTr != null) DestroyImmediateIfFound(padTr.gameObject);
        Transform moveRootTr = inst.transform.Find("MoveHandleRoot");
        if (moveRootTr != null) DestroyImmediateIfFound(moveRootTr.gameObject);

        // Disable LearnMode FIRST (SetLearnModeEnabled(false) re-enables SwaraMarkers in updated runtime),
        // then permanently strip SwaraMarkers / LeftHandFingerGuide / FingerContactRing for clean cinema frames.
        if (learn != null) learn.SetLearnModeEnabled(false);
        foreach (var hw in Resources.FindObjectsOfTypeAll<RavanhattaRhythmHighway>())
        {
            if (hw != null && hw.gameObject.scene.IsValid())
            {
                hw.gameObject.SetActive(false);
            }
        }

        if (builder.HudCanvas != null) builder.HudCanvas.gameObject.SetActive(false);
        SetInactiveIfFound("ControlsPanel");
        SetInactiveIfFound("LearnCoachPanel");
        SetInactiveIfFound("VRHandControlConsole");
        SetInactiveIfFound("LearnTouchConsole");
        SetInactiveIfFound("RavanhattaHUD");
        SetInactiveIfFound("LearnGuidesRoot");

        if (camRec != null)
        {
            camRec.SetCameraAngle(AvatarCamAngle.Off);
            camRec.enabled = false;
        }
        SetInactiveIfFound("StageCameraProp");
        SetInactiveIfFound("AvatarCamMonitor");

        ConfigureOfflineCinemaLighting(seatedEyeBase);

        Transform swaraMarkers = inst.transform.Find("SwaraMarkers");
        if (swaraMarkers != null) DestroyImmediateIfFound(swaraMarkers.gameObject);
        Transform fingerGuide = inst.transform.Find("LeftHandFingerGuide");
        if (fingerGuide != null) DestroyImmediateIfFound(fingerGuide.gameObject);
        Transform contactRing = inst.transform.Find("FingerContactRing");
        if (contactRing != null) DestroyImmediateIfFound(contactRing.gameObject);
        if (inst.fingerIndicator != null) DestroyImmediateIfFound(inst.fingerIndicator.gameObject);

        // Runtime URP Post-Processing Volume (ACES + subtle Bloom + Color Grading + Vignette)
        var volumeGo = new GameObject("ShivTandavCinemaVolume");
        var vol = volumeGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 100f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);
        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.92f);
        bloom.intensity.Override(0.24f);
        bloom.scatter.Override(0.65f);
        bloom.tint.Override(new Color(1.0f, 0.90f, 0.76f));
        var colorAdj = profile.Add<ColorAdjustments>(true);
        colorAdj.postExposure.Override(0.12f);
        colorAdj.contrast.Override(12f);
        colorAdj.saturation.Override(8f);
        var wb = profile.Add<WhiteBalance>(true);
        wb.temperature.Override(7f);
        wb.tint.Override(2f);
        var vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.22f);
        vig.smoothness.Override(0.40f);
        vig.rounded.Override(true);
        vol.sharedProfile = profile;

        // Camera 1: First-person VR-POV (keep as Camera.main so avatar aligns to seated player pose)
        Camera povCam = Camera.main;
        if (povCam == null)
        {
            throw new InvalidOperationException("Main Camera missing.");
        }
        povCam.stereoTargetEye = StereoTargetEyeMask.None;
        povCam.allowHDR = !lowCpuMode;
        povCam.allowMSAA = !lowCpuMode;
        povCam.fieldOfView = 72f;
        povCam.nearClipPlane = 0.04f;
        povCam.farClipPlane = 40f;
        povCam.cullingMask &= ~((1 << RajasthaniAvatarController.ThirdPersonOnlyLayer)
            | (1 << AvatarCameraRecorder.OverlayLayer)
            | (1 << AvatarCameraRecorder.CamRigLayer));
        ConfigureUrpCameraData(povCam, lowCpuMode);

        // Camera 2: Offscreen 3rd-person "Record Yourself" avatar camera
        GameObject avatarCamGo = new GameObject("ShivTandavAvatarCam");
        Camera avatarCam = avatarCamGo.AddComponent<Camera>();
        avatarCam.enabled = false;
        avatarCam.stereoTargetEye = StereoTargetEyeMask.None;
        avatarCam.allowHDR = !lowCpuMode;
        avatarCam.allowMSAA = !lowCpuMode;
        avatarCam.clearFlags = povCam.clearFlags;
        avatarCam.backgroundColor = povCam.backgroundColor;
        avatarCam.nearClipPlane = 0.08f;
        avatarCam.farClipPlane = 35f;
        avatarCam.cullingMask = ~((1 << AvatarCameraRecorder.OverlayLayer)
            | (1 << AvatarCameraRecorder.CamRigLayer));
        ConfigureUrpCameraData(avatarCam, lowCpuMode);

        RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = lowCpuMode ? 1 : 4;
        rt.Create();
        Texture2D readTex = new Texture2D(width, height, TextureFormat.RGB24, false);

        var qaTargets = BuildQaFrameMap(fps, totalFrames);
        int logStep = Mathf.Max(1, fps * 10);

        FfmpegPipe ffPov = null;
        FfmpegPipe ffAvatar = null;

        try
        {
            string videoCodecArgs = BuildVideoCodecArgs(encoder, lowCpuMode);
            if (renderPov)
            {
                ffPov = StartFfmpegPipe(ffmpegBin, width, height, fps, durationSec, videoCodecArgs, audioWav, povMp4);
            }
            if (renderAvatar)
            {
                ffAvatar = StartFfmpegPipe(ffmpegBin, width, height, fps, durationSec, videoCodecArgs, audioWav, avatarMp4);
            }

            for (int f = 0; f < totalFrames; f++)
            {
                float t = f / (float)fps;

                // Natural seated musical breathing & gentle gaze across Ravanhatta neck, bow bridge, and hands
                float breathY = Mathf.Sin(t * 1.35f) * 0.004f;
                float swayYaw = -2.5f + Mathf.Sin(t * 0.45f) * 3.2f;
                float pitchDown = 26.0f + Mathf.Sin(t * 0.85f) * 1.4f;
                float roll = Mathf.Sin(t * 0.70f) * 0.8f;

                Vector3 eyePos = seatedEyeBase + new Vector3(Mathf.Sin(t * 0.40f) * 0.007f, breathY, 0f);
                povCam.transform.position = eyePos;
                povCam.transform.rotation = Quaternion.Euler(pitchDown, swayYaw, roll);

                inst.ApplyPoseForHoldMode(true, seatedEyeBase + new Vector3(0f, breathY * 0.5f, 0f), Quaternion.identity, t);
                if (f == 0)
                {
                    for (int warm = 0; warm < 2; warm++)
                    {
                        bow.EvaluateSongAtTime(t, out _);
                        if (playerAv != null) playerAv.EvaluatePoseAtTime(t);
                    }
                }
                bow.EvaluateSongAtTime(t, out _);

                if (playerAv != null) playerAv.EvaluatePoseAtTime(t);
                builder.EvaluateAtmosphereAtTime(t);

                qaTargets.TryGetValue(f, out string qaTag);

                if (renderPov)
                {
                    if (playerAv != null) playerAv.SetThirdPersonCapturePose(false, Quaternion.identity);
                    RenderCameraFrame(povCam, rt, readTex, width, height, ffPov);
                    if (!string.IsNullOrEmpty(qaDir) && !string.IsNullOrEmpty(qaTag))
                    {
                        File.WriteAllBytes(Path.Combine(qaDir, $"qa_pov_{qaTag}.png"), readTex.EncodeToPNG());
                    }
                }

                if (renderAvatar)
                {
                    if (playerAv != null) playerAv.SetThirdPersonCapturePose(true, povCam.transform.rotation);
                    PositionAvatarCamera(avatarCam, playerAv, avatarAngle, t, durationSec);
                    RenderCameraFrame(avatarCam, rt, readTex, width, height, ffAvatar);
                    if (!string.IsNullOrEmpty(qaDir) && !string.IsNullOrEmpty(qaTag))
                    {
                        File.WriteAllBytes(Path.Combine(qaDir, $"qa_avatar_{qaTag}.png"), readTex.EncodeToPNG());
                    }
                    if (playerAv != null) playerAv.SetThirdPersonCapturePose(false, Quaternion.identity);
                }

                if (f % logStep == 0 || f == totalFrames - 1)
                {
                    float pct = (100f * (f + 1)) / totalFrames;
                    UnityEngine.Debug.Log($"[ShivTandavRender] Frame {f + 1}/{totalFrames} ({t:F1}s / {durationSec:F1}s, {pct:F1}%)");
                }

                if (frameSleepMs > 0)
                {
                    Thread.Sleep(frameSleepMs);
                }
            }

            if (ffPov != null) FinishFfmpegPipe(ffPov);
            if (ffAvatar != null) FinishFfmpegPipe(ffAvatar);
        }
        finally
        {
            if (ffPov != null) ffPov.Dispose();
            if (ffAvatar != null) ffAvatar.Dispose();

            povCam.targetTexture = null;
            avatarCam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(readTex);
            UnityEngine.Object.DestroyImmediate(avatarCamGo);
            UnityEngine.Object.DestroyImmediate(profile);
            UnityEngine.Object.DestroyImmediate(volumeGo);
        }

        if (renderPov) UnityEngine.Debug.Log($"[ShivTandavRender] Finished POV -> {povMp4}");
        if (renderAvatar) UnityEngine.Debug.Log($"[ShivTandavRender] Finished Avatar Cam -> {avatarMp4}");
    }

    private static GajBowController.SongNote[] LoadTimelineNotes(string tsvPath)
    {
        var notes = new List<GajBowController.SongNote>(300);
        foreach (string rawLine in File.ReadAllLines(tsvPath))
        {
            if (string.IsNullOrWhiteSpace(rawLine)) continue;
            string[] cols = rawLine.Split('\t');
            if (cols.Length < 5) continue;
            if (!float.TryParse(cols[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float dur)) continue;
            if (!float.TryParse(cols[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float hz)) continue;
            int bowDir = int.TryParse(cols[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int bd) ? bd : 1;
            string finger = string.IsNullOrEmpty(cols[3]) ? "Index" : cols[3];
            bool gh = cols[4] == "1";
            string lyric = cols.Length >= 6 ? cols[5] : "Shiv Tandav";

            notes.Add(new GajBowController.SongNote
            {
                duration = dur,
                hz = hz,
                bowDir = bowDir >= 0 ? 1 : -1,
                finger = finger,
                phraseEndGhungroo = gh,
                lyric = lyric
            });
        }
        return notes.ToArray();
    }

    private static float ReadWavDurationSeconds(string wavPath)
    {
        try
        {
            using (var fs = new FileStream(wavPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var br = new BinaryReader(fs))
            {
                if (fs.Length < 44) return 80.04f;
                fs.Seek(12, SeekOrigin.Begin);
                int byteRate = 0;
                int dataSize = 0;
                while (fs.Position + 8 <= fs.Length)
                {
                    string chunkId = Encoding.ASCII.GetString(br.ReadBytes(4));
                    int chunkSize = br.ReadInt32();
                    if (chunkId == "fmt " && chunkSize >= 16)
                    {
                        br.ReadInt16(); // audioFormat
                        br.ReadInt16(); // channels
                        br.ReadInt32(); // sampleRate
                        byteRate = br.ReadInt32();
                        fs.Seek(chunkSize - 12, SeekOrigin.Current);
                    }
                    else if (chunkId == "data")
                    {
                        dataSize = chunkSize;
                        break;
                    }
                    else
                    {
                        fs.Seek(chunkSize + (chunkSize % 2), SeekOrigin.Current);
                    }
                }
                if (byteRate > 0 && dataSize > 0)
                {
                    return (float)dataSize / byteRate;
                }
            }
        }
        catch { }
        return 80.04f;
    }

    private static void RenderCameraFrame(Camera cam, RenderTexture rt, Texture2D readTex, int width, int height, FfmpegPipe pipe)
    {
        RenderTexture prevActive = RenderTexture.active;
        cam.targetTexture = rt;
        RenderTexture.active = rt;
        cam.Render();
        readTex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        readTex.Apply(false, false);
        cam.targetTexture = null;
        RenderTexture.active = prevActive;

        byte[] rawRgb = readTex.GetRawTextureData();
        pipe.Stdin.Write(rawRgb, 0, rawRgb.Length);
    }

    private static void PositionAvatarCamera(Camera avatarCam, RajasthaniAvatarController playerAv, string angleMode, float t, float durationSec)
    {
        Vector3 anchorCenter = playerAv != null
            ? playerAv.TorsoWorldCenter
            : new Vector3(0f, 1.05f, -0.02f);
        Quaternion bodyRot = playerAv != null
            ? playerAv.TorsoWorldRotation
            : Quaternion.identity;

        CamPose pose = angleMode == "auto"
            ? EvaluateAutoMovementPose(anchorCenter, bodyRot, t, durationSec)
            : EvaluateSingleAnglePose(angleMode, anchorCenter, bodyRot, t);

        Vector3 camPos = anchorCenter + pose.Offset;
        camPos.y = Mathf.Max(camPos.y, RavanhattaVRSceneBuilder.StageFloorY + 0.35f);
        avatarCam.transform.position = camPos;
        avatarCam.transform.LookAt(pose.LookTarget, Vector3.up);
        avatarCam.fieldOfView = pose.Fov;
    }

    private static CamPose EvaluateAutoMovementPose(Vector3 anchorCenter, Quaternion bodyRot, float t, float durationSec)
    {
        // Proportional cinematic camera transitions across the performance:
        //   0.00..0.22 (Shloka 1): FrontThreeQuarter
        //   0.22..0.46 (Shloka 2): CloseUp
        //   0.46..0.72 (Shloka 3): Front-hemisphere Orbit
        //   0.72..0.90 (Shloka 4): SideStage
        //   0.90..1.00 (Om namah shivaay): FrontThreeQuarter
        float dur = Mathf.Max(1f, durationSec);
        float u = Mathf.Clamp01(t / dur);
        float blendSec = Mathf.Min(2.0f, dur * 0.08f);

        if (u < 0.22f)
        {
            return EvaluateTransitionPose("front", "close", t, 0.22f * dur, blendSec, anchorCenter, bodyRot);
        }
        if (u < 0.46f)
        {
            return EvaluateTransitionPose("close", "orbit", t, 0.46f * dur, blendSec, anchorCenter, bodyRot);
        }
        if (u < 0.72f)
        {
            return EvaluateTransitionPose("orbit", "side", t, 0.72f * dur, blendSec, anchorCenter, bodyRot);
        }
        if (u < 0.90f)
        {
            return EvaluateTransitionPose("side", "front", t, 0.90f * dur, blendSec, anchorCenter, bodyRot);
        }
        return EvaluateSingleAnglePose("front", anchorCenter, bodyRot, t);
    }

    private static CamPose EvaluateTransitionPose(
        string currentMode,
        string nextMode,
        float t,
        float boundarySec,
        float blendSec,
        Vector3 anchorCenter,
        Quaternion bodyRot)
    {
        CamPose cur = EvaluateSingleAnglePose(currentMode, anchorCenter, bodyRot, t);
        float startBlend = boundarySec - blendSec;
        if (t <= startBlend) return cur;

        float u = Mathf.Clamp01((t - startBlend) / Mathf.Max(0.01f, blendSec));
        float smooth = u * u * (3f - 2f * u);
        CamPose nxt = EvaluateSingleAnglePose(nextMode, anchorCenter, bodyRot, t);

        return new CamPose
        {
            Offset = Vector3.Lerp(cur.Offset, nxt.Offset, smooth),
            LookTarget = Vector3.Lerp(cur.LookTarget, nxt.LookTarget, smooth),
            Fov = Mathf.Lerp(cur.Fov, nxt.Fov, smooth)
        };
    }

    private static CamPose EvaluateSingleAnglePose(string angleMode, Vector3 anchorCenter, Quaternion bodyRot, float t)
    {
        switch (angleMode)
        {
            case "close":
                return new CamPose
                {
                    Offset = bodyRot * new Vector3(0.48f, 0.26f + Mathf.Sin(t * 0.4f) * 0.01f, 1.28f),
                    LookTarget = anchorCenter + Vector3.up * 0.14f + bodyRot * new Vector3(0f, 0f, 0.08f),
                    Fov = 46f
                };
            case "side":
                return new CamPose
                {
                    Offset = bodyRot * new Vector3(1.58f, 0.28f + Mathf.Sin(t * 0.35f) * 0.015f, 0.65f),
                    LookTarget = anchorCenter + Vector3.up * 0.08f + bodyRot * new Vector3(0f, 0f, 0.05f),
                    Fov = 46f
                };
            case "orbit":
            {
                // Front-hemisphere sweep (-55 deg to +75 deg) so the camera stays inside the courtyard
                float angleDeg = Mathf.Sin(t * 0.14f) * 65f + 10f;
                float rad = angleDeg * Mathf.Deg2Rad;
                return new CamPose
                {
                    Offset = bodyRot * new Vector3(Mathf.Sin(rad) * 1.78f, 0.30f, Mathf.Cos(rad) * 1.78f),
                    LookTarget = anchorCenter + Vector3.up * 0.08f + bodyRot * new Vector3(0f, 0f, 0.05f),
                    Fov = 46f
                };
            }
            default: // "front" (FrontThreeQuarter)
                return new CamPose
                {
                    Offset = bodyRot * new Vector3(0.88f + Mathf.Sin(t * 0.28f) * 0.03f, 0.30f + Mathf.Sin(t * 0.42f) * 0.012f, 1.65f),
                    LookTarget = anchorCenter + Vector3.up * 0.08f + bodyRot * new Vector3(0f, 0f, 0.05f),
                    Fov = 46f
                };
        }
    }

    private static Dictionary<int, string> BuildQaFrameMap(int fps, int totalFrames)
    {
        var map = new Dictionary<int, string>();
        float[] fracs = { 0.02f, 0.25f, 0.55f, 0.85f };
        foreach (float fr in fracs)
        {
            int frame = Mathf.Clamp(Mathf.RoundToInt(fr * (totalFrames - 1)), 0, totalFrames - 1);
            int sec = Mathf.RoundToInt(frame / (float)fps);
            if (!map.ContainsKey(frame))
            {
                map[frame] = $"{sec:000}s";
            }
        }
        return map;
    }

    private static FfmpegPipe StartFfmpegPipe(
        string ffmpegBin,
        int width,
        int height,
        int fps,
        float durationSec,
        string videoCodecArgs,
        string audioWav,
        string outMp4)
    {
        string durStr = durationSec.ToString("0.###", CultureInfo.InvariantCulture);
        string args =
            $"-y -nostats -loglevel warning -f rawvideo -vcodec rawvideo -pix_fmt rgb24 -s {width}x{height} -r {fps} -i - " +
            $"-i \"{audioWav}\" -t {durStr} -vf vflip {videoCodecArgs} -pix_fmt yuv420p " +
            $"-c:a aac -ar 48000 -b:a 320k -movflags +faststart -shortest \"{outMp4}\"";

        var psi = new ProcessStartInfo
        {
            FileName = ffmpegBin,
            Arguments = args,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        var pipe = new FfmpegPipe { OutputPath = outMp4 };
        pipe.Process = new Process { StartInfo = psi };
        pipe.Process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data != null)
            {
                lock (pipe.Stderr)
                {
                    if (pipe.Stderr.Length < 16384)
                    {
                        pipe.Stderr.AppendLine(e.Data);
                    }
                }
            }
        };

        if (!pipe.Process.Start())
        {
            throw new InvalidOperationException($"Failed to start ffmpeg ({ffmpegBin}) for {outMp4}");
        }
        pipe.Process.BeginErrorReadLine();
        pipe.Stdin = pipe.Process.StandardInput.BaseStream;
        return pipe;
    }

    private static void FinishFfmpegPipe(FfmpegPipe pipe)
    {
        if (pipe.Stdin != null)
        {
            pipe.Stdin.Flush();
            pipe.Stdin.Close();
            pipe.Stdin = null;
        }
        pipe.Process.WaitForExit();
        if (pipe.Process.ExitCode != 0)
        {
            string err;
            lock (pipe.Stderr)
            {
                err = pipe.Stderr.ToString();
            }
            throw new InvalidOperationException($"ffmpeg exited with code {pipe.Process.ExitCode} for '{pipe.OutputPath}':\n{err}");
        }
    }

    private static string BuildVideoCodecArgs(string encoder, bool lowCpuMode)
    {
        switch (encoder)
        {
            case "nvenc":
                return "-c:v h264_nvenc -preset p4 -cq 19 -b:v 0";
            case "videotoolbox":
                return "-c:v h264_videotoolbox -b:v 4M";
            case "libx264":
                return lowCpuMode
                    ? "-c:v libx264 -preset ultrafast -crf 23 -threads 1"
                    : "-c:v libx264 -preset fast -crf 18";
            default:
                throw new ArgumentException($"Unsupported SHIV_TANDAV_ENCODER '{encoder}'. Use libx264, nvenc, or videotoolbox.");
        }
    }

    private static string ResolveFfmpegBinary()
    {
        string envPath = GetEnv("SHIV_TANDAV_FFMPEG", "").Trim();
        if (!string.IsNullOrEmpty(envPath))
        {
            if (File.Exists(envPath)) return envPath;
            throw new FileNotFoundException($"SHIV_TANDAV_FFMPEG points to missing file: {envPath}");
        }

        bool isWin = Application.platform == RuntimePlatform.WindowsEditor;
        string exeName = isWin ? "ffmpeg.exe" : "ffmpeg";
        string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (string dir in pathEnv.Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(dir)) continue;
            string candidate = Path.Combine(dir.Trim(), exeName);
            if (File.Exists(candidate)) return candidate;
        }

        string[] fallbacks =
        {
            "/Users/admin/.local/bin/ffmpeg",
            "/opt/homebrew/bin/ffmpeg",
            "/usr/local/bin/ffmpeg",
            "/usr/bin/ffmpeg"
        };
        foreach (string fb in fallbacks)
        {
            if (File.Exists(fb)) return fb;
        }

        throw new FileNotFoundException("Could not find ffmpeg in PATH or standard locations. Set SHIV_TANDAV_FFMPEG or pass --ffmpeg.");
    }

    private static string GetEnv(string key, string fallback)
    {
        string val = Environment.GetEnvironmentVariable(key);
        return string.IsNullOrEmpty(val) ? fallback : val;
    }

    private static int GetEnvInt(string key, int fallback)
    {
        string val = Environment.GetEnvironmentVariable(key);
        return int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : fallback;
    }

    private static float GetEnvFloat(string key, float fallback)
    {
        string val = Environment.GetEnvironmentVariable(key);
        return float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) ? parsed : fallback;
    }

    private static void DestroyImmediateIfFound(GameObject go)
    {
        if (go != null) UnityEngine.Object.DestroyImmediate(go);
    }

    private static void SetInactiveIfFound(string name)
    {
        GameObject go = GameObject.Find(name);
        if (go != null) go.SetActive(false);
    }

    private static void ConfigureUrpCameraData(Camera cam, bool lowCpuMode)
    {
        if (cam == null) return;
        var urpData = cam.GetComponent<UniversalAdditionalCameraData>();
        if (urpData == null) urpData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        urpData.renderPostProcessing = !lowCpuMode;
        urpData.antialiasing = lowCpuMode ? AntialiasingMode.None : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        urpData.antialiasingQuality = AntialiasingQuality.High;
    }

    private static void ConfigureOfflineCinemaLighting(Vector3 seatedEyeBase)
    {
        GameObject coolFillGo = GameObject.Find("CoolFillLight");
        if (coolFillGo != null)
        {
            Light coolFill = coolFillGo.GetComponent<Light>();
            if (coolFill != null) coolFill.intensity = 0.25f;
        }

        CreateFillLight("CinemaFrontFill", seatedEyeBase + new Vector3(0.42f, 0.55f, 1.35f),
            new Color(1.0f, 0.90f, 0.76f), 1.25f, 7.5f);
        CreateFillLight("CinemaLeftFill", seatedEyeBase + new Vector3(-0.65f, 0.35f, 1.15f),
            new Color(0.95f, 0.86f, 0.78f), 0.65f, 6.5f);
    }

    private static void CreateFillLight(string name, Vector3 pos, Color color, float intensity, float range)
    {
        GameObject go = GameObject.Find(name);
        if (go == null) go = new GameObject(name);
        go.transform.position = pos;
        Light l = go.GetComponent<Light>();
        if (l == null) l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
    }
}
