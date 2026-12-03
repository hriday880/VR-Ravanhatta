using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRRavanhatta;

/// <summary>
/// Photorealistic multi-camera-angle URP batch renderer for both "Shiv Tandav Stotram"
/// and "Happy Birthday" on solo Ravanhatta, synchronized to the latest BhopaRavanhattaAudio
/// runtime, multi-mesh *_HiddenHeadSplit rig, 0.04m IK cap, and SwaraMarkers toggle behavior.
/// Produces crisp 1080p30+ cinema reels with ACES Tonemapping, Bokeh Depth of Field,
/// Bloom, Color Grading, SMAA+4xMSAA, warm Haveli lighting, and dynamic camera choreography:
///   - master      : 7-angle Director's Cut (Low Hero, Macro Bow/Katori, Macro Dandi, OTS POV,
///                   Courtyard Crane, Side-Profile Rim, Regal Orbit Finale)
///   - closeup     : Intimate Macro Performance Reel (Macro Bow, Macro Neck, Portrait, OTS POV)
///   - pov         : First-person seated VR-POV using multi-mesh *_HiddenHeadSplit
///   - low_hero / ots_pov / crane_sweep : Individual standalone reels
/// </summary>
public static class RenderCinematicVideos
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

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

    private struct SongSpec
    {
        public string Key;
        public string SongId;
        public string WavPath;
        public string TimelinePath;
    }

    private struct CinemaShot
    {
        public Vector3 CamPos;
        public Vector3 LookTarget;
        public float Fov;
        public float FocusDist;
        public float FocalLengthMm;
        public float Aperture;
    }

    private sealed class CinemaRigContext : IDisposable
    {
        public Camera MainCam;
        public Camera CinemaCam;
        public GameObject CinemaCamGo;
        public GameObject VolumeGo;
        public VolumeProfile Profile;
        public DepthOfField Dof;
        public RenderTexture Rt;
        public Texture2D ReadTex;

        public void Dispose()
        {
            if (CinemaCam != null) CinemaCam.targetTexture = null;
            if (MainCam != null) MainCam.targetTexture = null;
            RenderTexture.active = null;
            if (Rt != null)
            {
                Rt.Release();
                UnityEngine.Object.DestroyImmediate(Rt);
                Rt = null;
            }
            if (ReadTex != null)
            {
                UnityEngine.Object.DestroyImmediate(ReadTex);
                ReadTex = null;
            }
            if (CinemaCamGo != null)
            {
                UnityEngine.Object.DestroyImmediate(CinemaCamGo);
                CinemaCamGo = null;
            }
            if (Profile != null)
            {
                UnityEngine.Object.DestroyImmediate(Profile);
                Profile = null;
            }
            if (VolumeGo != null)
            {
                UnityEngine.Object.DestroyImmediate(VolumeGo);
                VolumeGo = null;
            }
        }
    }

    public static void RunBatch()
    {
        try
        {
            ExecuteAll();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogError("[CinematicRender] Failed: " + ex);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    private static void ExecuteAll()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        string songFilter = GetEnv("CINEMATIC_SONG", "both").Trim().ToLowerInvariant();
        string reelsCsv = GetEnv("CINEMATIC_REELS", "master,closeup").Trim().ToLowerInvariant();
        int width = Mathf.Max(320, GetEnvInt("CINEMATIC_WIDTH", 1920));
        int height = Mathf.Max(240, GetEnvInt("CINEMATIC_HEIGHT", 1080));
        int fps = Mathf.Clamp(GetEnvInt("CINEMATIC_FPS", 30), 1, 120);
        float requestedDur = GetEnvFloat("CINEMATIC_DURATION", -1f);
        string encoder = GetEnv("CINEMATIC_ENCODER", "libx264").Trim().ToLowerInvariant();
        string outDir = GetEnv("CINEMATIC_OUT_DIR", Path.Combine(repoRoot, "CinematicVideos"));
        string qaDir = GetEnv("CINEMATIC_QA_DIR", "").Trim();
        string ffmpegBin = ResolveFfmpegBinary();

        List<SongSpec> songs = ResolveSongs(repoRoot, songFilter);
        List<string> reels = ParseReels(reelsCsv);
        Directory.CreateDirectory(outDir);
        if (!string.IsNullOrEmpty(qaDir)) Directory.CreateDirectory(qaDir);

        UnityEngine.Debug.Log(
            $"[CinematicRender] Starting songs={songs.Count}, reels={string.Join("+", reels)}, " +
            $"res={width}x{height}@{fps}fps, encoder={encoder}, outDir={outDir}");

        string videoCodecArgs = BuildVideoCodecArgs(encoder);
        for (int i = 0; i < songs.Count; i++)
        {
            RenderSong(songs[i], reels, width, height, fps, requestedDur, videoCodecArgs, ffmpegBin, outDir, qaDir);
        }
    }

    private static List<SongSpec> ResolveSongs(string repoRoot, string songFilter)
    {
        var list = new List<SongSpec>(2);
        bool addTandav = songFilter == "both" || songFilter == "all" || songFilter == "shiv_tandav";
        bool addBday = songFilter == "both" || songFilter == "all" || songFilter == "happy_birthday";
        if (!addTandav && !addBday)
        {
            throw new ArgumentException($"Invalid CINEMATIC_SONG '{songFilter}'. Use both, shiv_tandav, or happy_birthday.");
        }

        if (addTandav)
        {
            list.Add(new SongSpec
            {
                Key = "shiv_tandav",
                SongId = "shiv_tandav_rudraveena",
                WavPath = GetEnv("CINEMATIC_TANDAV_WAV", Path.Combine(repoRoot, "shiv_tandav_audio.wav")),
                TimelinePath = GetEnv("CINEMATIC_TANDAV_TSV", Path.Combine(repoRoot, "shiv_tandav_timeline.tsv"))
            });
        }
        if (addBday)
        {
            list.Add(new SongSpec
            {
                Key = "happy_birthday",
                SongId = "happy_birthday",
                WavPath = GetEnv("CINEMATIC_BDAY_WAV", Path.Combine(repoRoot, "happy_birthday_audio.wav")),
                TimelinePath = GetEnv("CINEMATIC_BDAY_TSV", Path.Combine(repoRoot, "happy_birthday_timeline.tsv"))
            });
        }

        for (int i = 0; i < list.Count; i++)
        {
            if (!File.Exists(list[i].WavPath))
            {
                throw new FileNotFoundException($"Missing audio WAV for {list[i].Key}: {list[i].WavPath}");
            }
        }
        return list;
    }

    private static List<string> ParseReels(string reelsCsv)
    {
        var valid = new HashSet<string> { "master", "closeup", "pov", "low_hero", "ots_pov", "crane_sweep" };
        var result = new List<string>();
        foreach (string raw in reelsCsv.Split(','))
        {
            string r = raw.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(r)) continue;
            if (!valid.Contains(r))
            {
                throw new ArgumentException($"Unsupported CINEMATIC_REELS item '{r}'. Supported: master, closeup, pov, low_hero, ots_pov, crane_sweep.");
            }
            if (!result.Contains(r)) result.Add(r);
        }
        if (result.Count == 0) result.Add("master");
        return result;
    }

    private static void RenderSong(
        SongSpec song,
        List<string> reels,
        int width,
        int height,
        int fps,
        float requestedDur,
        string videoCodecArgs,
        string ffmpegBin,
        string outDir,
        string qaDir)
    {
        float durationSec = requestedDur > 0f ? requestedDur : ReadWavDurationSeconds(song.WavPath);
        int totalFrames = Mathf.Max(1, Mathf.RoundToInt(durationSec * fps));

        UnityEngine.Debug.Log(
            $"[CinematicRender] [{song.Key}] {totalFrames} frames ({durationSec:F2}s) -> {string.Join(", ", reels)}");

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

        bow.EnsureInitializedForRender();
        int songIdx = RavanhattaSongLibrary.FindIndexById(song.SongId);
        if (songIdx < 0)
        {
            throw new InvalidOperationException($"Song '{song.SongId}' not found in RavanhattaSongLibrary.");
        }

        if (!string.IsNullOrEmpty(song.TimelinePath) && File.Exists(song.TimelinePath))
        {
            GajBowController.SongNote[] syncedNotes = LoadTimelineNotes(song.TimelinePath);
            var melodyDef = RavanhattaSongLibrary.GetMelody(songIdx);
            if (melodyDef != null && syncedNotes.Length > 0)
            {
                melodyDef.notes = syncedNotes;
                UnityEngine.Debug.Log($"[CinematicRender] [{song.Key}] Loaded {syncedNotes.Length} synced notes from {song.TimelinePath}");
            }
        }

        bow.SelectMelody(songIdx);
        // Tightened so both wrists remain strictly inside natural arm reach with zero cuff gap
        bow.desktopBowSweepAmplitude = 0.115f;
        bow.SyncBowBaseToInstrument();
        bow.SetOfflineBareHandSimulation(true);

        StripNonCinematicSceneObjects(inst, builder, learn, camRec);
        ConfigurePhotorealCinemaLighting(seatedEyeBase);

        Transform bowHandleAnchor = FindChildContains(bow.transform, "Gaj_Handle_Wrap");
        var pipes = new Dictionary<string, FfmpegPipe>(reels.Count);
        var qaTargets = BuildQaFrameMap(fps, totalFrames);
        int logStep = Mathf.Max(1, fps * 10);

        bool hasPovReel = reels.Contains("pov");
        bool hasThirdPersonReel = reels.Count > (hasPovReel ? 1 : 0);

        using (CinemaRigContext rig = SetupCinemaRig(width, height))
        {
            try
            {
                foreach (string reel in reels)
                {
                    string outMp4 = Path.Combine(outDir, $"{song.Key}_cinematic_{reel}.mp4");
                    pipes[reel] = StartFfmpegPipe(ffmpegBin, width, height, fps, durationSec, videoCodecArgs, song.WavPath, outMp4);
                }

                for (int f = 0; f < totalFrames; f++)
                {
                    float t = f / (float)fps;
                    UpdateMusicianAndAtmosphereAtTime(t, f == 0, seatedEyeBase, rig.MainCam, inst, bow, playerAv, builder);

                    qaTargets.TryGetValue(f, out string qaTag);

                    if (hasPovReel)
                    {
                        if (playerAv != null) playerAv.SetThirdPersonCapturePose(false, Quaternion.identity);
                        if (rig.Dof != null) rig.Dof.active = false;
                        RenderCameraFrame(rig.MainCam, rig.Rt, rig.ReadTex, width, height, pipes["pov"]);
                        if (!string.IsNullOrEmpty(qaDir) && !string.IsNullOrEmpty(qaTag))
                        {
                            File.WriteAllBytes(Path.Combine(qaDir, $"qa_{song.Key}_pov_{qaTag}.png"), rig.ReadTex.EncodeToPNG());
                        }
                    }

                    if (hasThirdPersonReel)
                    {
                        if (playerAv != null)
                        {
                            playerAv.SetThirdPersonCapturePose(true, rig.MainCam.transform.rotation);
                        }
                        if (rig.Dof != null) rig.Dof.active = true;

                        foreach (string reel in reels)
                        {
                            if (reel == "pov") continue;
                            CinemaShot shot = EvaluateReelShot(reel, t, durationSec, playerAv, inst, bow, bowHandleAnchor);
                            ApplyCinemaShot(rig, shot);
                            RenderCameraFrame(rig.CinemaCam, rig.Rt, rig.ReadTex, width, height, pipes[reel]);

                            if (!string.IsNullOrEmpty(qaDir) && !string.IsNullOrEmpty(qaTag))
                            {
                                File.WriteAllBytes(Path.Combine(qaDir, $"qa_{song.Key}_{reel}_{qaTag}.png"), rig.ReadTex.EncodeToPNG());
                            }
                        }

                        if (playerAv != null)
                        {
                            playerAv.SetThirdPersonCapturePose(false, Quaternion.identity);
                        }
                    }

                    if (f % logStep == 0 || f == totalFrames - 1)
                    {
                        float pct = (100f * (f + 1)) / totalFrames;
                        UnityEngine.Debug.Log($"[CinematicRender] [{song.Key}] Frame {f + 1}/{totalFrames} ({t:F1}s / {durationSec:F1}s, {pct:F1}%)");
                    }
                }

                foreach (var kv in pipes)
                {
                    FinishFfmpegPipe(kv.Value);
                    UnityEngine.Debug.Log($"[CinematicRender] [{song.Key}] Finished {kv.Key} -> {kv.Value.OutputPath}");
                }
            }
            finally
            {
                foreach (var kv in pipes)
                {
                    if (kv.Value != null) kv.Value.Dispose();
                }
            }
        }
    }

    private static void StripNonCinematicSceneObjects(
        RavanhattaInstrument inst,
        RavanhattaVRSceneBuilder builder,
        RavanhattaLearnController learn,
        AvatarCameraRecorder camRec)
    {
        DestroyImmediateIfFound(GameObject.Find("SandstoneStand"));
        DestroyImmediateIfFound(GameObject.Find("VelvetCushion"));
        DestroyImmediateIfFound(GameObject.Find("BhopaGuruAvatar"));

        Transform padTr = inst.transform.Find("ShoulderRestPad");
        if (padTr != null) DestroyImmediateIfFound(padTr.gameObject);
        Transform moveRootTr = inst.transform.Find("MoveHandleRoot");
        if (moveRootTr != null) DestroyImmediateIfFound(moveRootTr.gameObject);

        // Disable LearnMode FIRST (its SetLearnModeEnabled(false) re-enables SwaraMarkers in updated runtime),
        // then permanently strip SwaraMarkers / LeftHandFingerGuide / FingerContactRing for clean cinema frames.
        if (learn != null) learn.SetLearnModeEnabled(false);
        foreach (var hw in Resources.FindObjectsOfTypeAll<RavanhattaRhythmHighway>())
        {
            if (hw != null && hw.gameObject.scene.IsValid()) hw.gameObject.SetActive(false);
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

        Transform swaraMarkers = inst.transform.Find("SwaraMarkers");
        if (swaraMarkers != null) DestroyImmediateIfFound(swaraMarkers.gameObject);
        Transform fingerGuide = inst.transform.Find("LeftHandFingerGuide");
        if (fingerGuide != null) DestroyImmediateIfFound(fingerGuide.gameObject);
        Transform contactRing = inst.transform.Find("FingerContactRing");
        if (contactRing != null) DestroyImmediateIfFound(contactRing.gameObject);
        if (inst.fingerIndicator != null) DestroyImmediateIfFound(inst.fingerIndicator.gameObject);
    }

    private static CinemaRigContext SetupCinemaRig(int width, int height)
    {
        Camera mainCam = Camera.main;
        if (mainCam == null) throw new InvalidOperationException("Main Camera missing.");
        mainCam.stereoTargetEye = StereoTargetEyeMask.None;
        mainCam.allowHDR = true;
        mainCam.allowMSAA = true;
        mainCam.fieldOfView = 72f;
        mainCam.nearClipPlane = 0.04f;
        mainCam.farClipPlane = 45f;
        mainCam.cullingMask &= ~((1 << RajasthaniAvatarController.ThirdPersonOnlyLayer)
            | (1 << AvatarCameraRecorder.OverlayLayer)
            | (1 << AvatarCameraRecorder.CamRigLayer));

        var mainUrp = mainCam.GetComponent<UniversalAdditionalCameraData>();
        if (mainUrp == null) mainUrp = mainCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        mainUrp.renderPostProcessing = true;
        mainUrp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        mainUrp.antialiasingQuality = AntialiasingQuality.High;

        var volumeGo = new GameObject("PhotorealCinemaVolume");
        var vol = volumeGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 100f;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();

        var tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.92f);
        bloom.intensity.Override(0.28f);
        bloom.scatter.Override(0.68f);
        bloom.tint.Override(new Color(1.0f, 0.90f, 0.76f));

        var colorAdj = profile.Add<ColorAdjustments>(true);
        colorAdj.postExposure.Override(0.15f);
        colorAdj.contrast.Override(14f);
        colorAdj.saturation.Override(10f);

        var wb = profile.Add<WhiteBalance>(true);
        wb.temperature.Override(8f);
        wb.tint.Override(2f);

        var vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.26f);
        vig.smoothness.Override(0.42f);
        vig.rounded.Override(true);

        var dof = profile.Add<DepthOfField>(true);
        dof.mode.Override(DepthOfFieldMode.Bokeh);
        dof.focusDistance.Override(1.5f);
        dof.focalLength.Override(50f);
        dof.aperture.Override(3.2f);

        vol.sharedProfile = profile;

        var cinemaCamGo = new GameObject("PhotorealCinemaCam");
        var cinemaCam = cinemaCamGo.AddComponent<Camera>();
        cinemaCam.enabled = false;
        cinemaCam.stereoTargetEye = StereoTargetEyeMask.None;
        cinemaCam.allowHDR = true;
        cinemaCam.allowMSAA = true;
        cinemaCam.clearFlags = mainCam.clearFlags;
        cinemaCam.backgroundColor = mainCam.backgroundColor;
        cinemaCam.nearClipPlane = 0.05f;
        cinemaCam.farClipPlane = 45f;
        cinemaCam.cullingMask = ~((1 << AvatarCameraRecorder.OverlayLayer)
            | (1 << AvatarCameraRecorder.CamRigLayer));

        var urpData = cinemaCamGo.GetComponent<UniversalAdditionalCameraData>();
        if (urpData == null) urpData = cinemaCamGo.AddComponent<UniversalAdditionalCameraData>();
        urpData.renderPostProcessing = true;
        urpData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        urpData.antialiasingQuality = AntialiasingQuality.High;
        urpData.requiresDepthTexture = true;
        urpData.requiresColorTexture = true;

        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.Create();

        var readTex = new Texture2D(width, height, TextureFormat.RGB24, false);

        return new CinemaRigContext
        {
            MainCam = mainCam,
            CinemaCam = cinemaCam,
            CinemaCamGo = cinemaCamGo,
            VolumeGo = volumeGo,
            Profile = profile,
            Dof = dof,
            Rt = rt,
            ReadTex = readTex
        };
    }

    private static void ConfigurePhotorealCinemaLighting(Vector3 seatedEyeBase)
    {
        foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (l != null && l.type == LightType.Directional)
            {
                l.shadows = LightShadows.Soft;
                l.shadowStrength = 0.78f;
                l.shadowResolution = LightShadowResolution.VeryHigh;
                l.color = new Color(1.0f, 0.92f, 0.80f);
                l.intensity = Mathf.Max(l.intensity, 1.35f);
            }
        }

        GameObject coolFillGo = GameObject.Find("CoolFillLight");
        if (coolFillGo != null)
        {
            Light coolFill = coolFillGo.GetComponent<Light>();
            if (coolFill != null) coolFill.intensity = 0.22f;
        }

        UpsertLight("CinemaKeyFill", seatedEyeBase + new Vector3(0.75f, 0.72f, 1.45f),
            new Color(1.0f, 0.90f, 0.76f), 1.35f, 8.0f);
        UpsertLight("CinemaBackRim", seatedEyeBase + new Vector3(-0.78f, 0.42f, -0.75f),
            new Color(1.0f, 0.68f, 0.30f), 1.85f, 7.0f);
        UpsertLight("CinemaDiyaBounce", new Vector3(0.32f, RavanhattaVRSceneBuilder.StageFloorY + 0.16f, 0.65f),
            new Color(1.0f, 0.64f, 0.28f), 0.72f, 4.5f);
    }

    private static void UpsertLight(string name, Vector3 pos, Color color, float intensity, float range)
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

    private static void UpdateMusicianAndAtmosphereAtTime(
        float t,
        bool isFirstFrame,
        Vector3 seatedEyeBase,
        Camera mainCam,
        RavanhattaInstrument inst,
        GajBowController bow,
        RajasthaniAvatarController playerAv,
        RavanhattaVRSceneBuilder builder)
    {
        float breathY = Mathf.Sin(t * 1.35f) * 0.004f;
        float gazeShift = Mathf.Lerp(-4.5f, 1.8f, Mathf.Clamp01(inst.CurrentFinger01));
        float swayYaw = gazeShift + Mathf.Sin(t * 0.52f) * 2.8f;
        float pitchDown = 25.0f + Mathf.Sin(t * 0.85f) * 1.6f;
        float roll = Mathf.Sin(t * 0.70f) * 0.9f;

        mainCam.transform.position = seatedEyeBase + new Vector3(Mathf.Sin(t * 0.40f) * 0.007f, breathY, 0f);
        mainCam.transform.rotation = Quaternion.Euler(pitchDown, swayYaw, roll);

        inst.ApplyPoseForHoldMode(true, seatedEyeBase + new Vector3(0f, breathY * 0.5f, 0f), Quaternion.identity, t);
        if (isFirstFrame)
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
    }

    private static CinemaShot EvaluateReelShot(
        string reel,
        float t,
        float durationSec,
        RajasthaniAvatarController playerAv,
        RavanhattaInstrument inst,
        GajBowController bow,
        Transform bowHandleAnchor)
    {
        Vector3 chest = playerAv != null ? playerAv.TorsoWorldCenter : new Vector3(0f, 0.72f, -0.10f);
        Quaternion bodyRot = playerAv != null ? playerAv.TorsoWorldRotation : Quaternion.identity;

        Vector3 bridgePos = inst.bridgePoint != null ? inst.bridgePoint.position : inst.transform.position;
        Vector3 nutPos = inst.nutPoint != null ? inst.nutPoint.position : (inst.transform.position + inst.transform.up * 0.35f);
        Vector3 fingerPos = inst.GetFingerboardWorldPos(inst.CurrentFinger01);
        Vector3 neckMid = Vector3.Lerp(nutPos, bridgePos, 0.42f);
        Vector3 bowHandle = bowHandleAnchor != null ? bowHandleAnchor.position : bow.transform.position;
        Vector3 bowCenter = Vector3.Lerp(bridgePos, bowHandle, 0.55f);

        float dur = Mathf.Max(1f, durationSec);
        float u = Mathf.Clamp01(t / dur);

        if (reel == "low_hero") return ShotLowHero(chest, bodyRot, t, u);
        if (reel == "ots_pov") return ShotOtsPov(chest, bodyRot, neckMid, bridgePos, t);
        if (reel == "crane_sweep") return ShotCraneSweep(chest, bodyRot, t, u);

        if (reel == "closeup")
        {
            float cyc = (u * 4f) % 4f;
            float segU = cyc - Mathf.Floor(cyc);
            int idx = Mathf.FloorToInt(cyc) % 4;
            switch (idx)
            {
                case 0: return ShotMacroBow(bowCenter, bridgePos, bodyRot, t, segU);
                case 1: return ShotMacroNeck(neckMid, fingerPos, bodyRot, t, segU);
                case 2: return ShotTightPortrait(chest, neckMid, bodyRot, t, segU);
                default: return ShotOtsPov(chest, bodyRot, neckMid, bridgePos, t);
            }
        }

        // Default "master": 7-angle Director's Cut distributed evenly across musical phrases
        if (u < 0.14f) return ShotLowHero(chest, bodyRot, t, u / 0.14f);
        if (u < 0.28f) return ShotMacroBow(bowCenter, bridgePos, bodyRot, t, (u - 0.14f) / 0.14f);
        if (u < 0.42f) return ShotMacroNeck(neckMid, fingerPos, bodyRot, t, (u - 0.28f) / 0.14f);
        if (u < 0.56f) return ShotOtsPov(chest, bodyRot, neckMid, bridgePos, t);
        if (u < 0.72f) return ShotCraneSweep(chest, bodyRot, t, (u - 0.56f) / 0.16f);
        if (u < 0.86f) return ShotSideProfileRim(chest, bowCenter, bodyRot, t, (u - 0.72f) / 0.14f);
        return ShotRegalOrbitFinale(chest, bodyRot, t, (u - 0.86f) / 0.14f);
    }

    private static CinemaShot ShotLowHero(Vector3 chest, Quaternion bodyRot, float t, float segU)
    {
        float dolly = Mathf.Lerp(1.68f, 1.38f, segU);
        Vector3 camPos = chest + bodyRot * new Vector3(0.58f + Mathf.Sin(t * 0.35f) * 0.04f, -0.06f + segU * 0.14f, dolly);
        Vector3 look = chest + Vector3.up * 0.06f + bodyRot * new Vector3(0f, 0f, 0.06f);
        return BuildShot(camPos, look, 40f, 52f, 3.5f);
    }

    private static CinemaShot ShotMacroBow(Vector3 bowCenter, Vector3 bridgePos, Quaternion bodyRot, float t, float segU)
    {
        Vector3 focus = Vector3.Lerp(bridgePos, bowCenter, 0.55f);
        Vector3 camPos = focus + bodyRot * new Vector3(Mathf.Lerp(-0.14f, -0.26f, segU), 0.12f + Mathf.Sin(t * 0.6f) * 0.015f, 0.78f);
        return BuildShot(camPos, focus, 26f, 82f, 2.4f);
    }

    private static CinemaShot ShotMacroNeck(Vector3 neckMid, Vector3 fingerPos, Quaternion bodyRot, float t, float segU)
    {
        Vector3 focus = Vector3.Lerp(neckMid, fingerPos, 0.45f);
        Vector3 camPos = focus + bodyRot * new Vector3(Mathf.Lerp(-0.24f, -0.10f, segU), 0.08f + Mathf.Cos(t * 0.55f) * 0.015f, 0.74f);
        return BuildShot(camPos, focus, 27f, 80f, 2.4f);
    }

    private static CinemaShot ShotTightPortrait(Vector3 chest, Vector3 neckMid, Quaternion bodyRot, float t, float segU)
    {
        Vector3 focus = Vector3.Lerp(chest + Vector3.up * 0.16f, neckMid, 0.30f);
        Vector3 camPos = focus + bodyRot * new Vector3(Mathf.Lerp(0.32f, 0.22f, segU), 0.08f, 1.05f);
        return BuildShot(camPos, focus, 32f, 68f, 2.5f);
    }

    private static CinemaShot ShotOtsPov(Vector3 chest, Quaternion bodyRot, Vector3 neckMid, Vector3 bridgePos, float t)
    {
        Vector3 camPos = chest + bodyRot * new Vector3(-0.38f + Mathf.Sin(t * 0.45f) * 0.02f, 0.34f + Mathf.Cos(t * 0.6f) * 0.012f, -0.20f);
        Vector3 look = Vector3.Lerp(neckMid, bridgePos, 0.48f);
        return BuildShot(camPos, look, 44f, 44f, 3.2f);
    }

    private static CinemaShot ShotCraneSweep(Vector3 chest, Quaternion bodyRot, float t, float segU)
    {
        float ang = Mathf.Lerp(-38f, 46f, segU) * Mathf.Deg2Rad;
        float r = Mathf.Lerp(1.88f, 1.62f, Mathf.Sin(segU * Mathf.PI));
        float yOff = Mathf.Lerp(0.76f, 0.24f, segU);
        Vector3 camPos = chest + bodyRot * new Vector3(Mathf.Sin(ang) * r, yOff, Mathf.Cos(ang) * r);
        Vector3 look = chest + Vector3.up * 0.08f;
        return BuildShot(camPos, look, 44f, 46f, 4.2f);
    }

    private static CinemaShot ShotSideProfileRim(Vector3 chest, Vector3 bowCenter, Quaternion bodyRot, float t, float segU)
    {
        Vector3 focus = Vector3.Lerp(chest + Vector3.up * 0.12f, bowCenter, 0.35f);
        Vector3 camPos = focus + bodyRot * new Vector3(1.42f, 0.14f + Mathf.Sin(t * 0.4f) * 0.02f, Mathf.Lerp(0.55f, 0.28f, segU));
        return BuildShot(camPos, focus, 34f, 65f, 2.8f);
    }

    private static CinemaShot ShotRegalOrbitFinale(Vector3 chest, Quaternion bodyRot, float t, float segU)
    {
        float ang = Mathf.Lerp(32f, -18f, segU) * Mathf.Deg2Rad;
        float r = Mathf.Lerp(1.52f, 1.98f, segU);
        Vector3 camPos = chest + bodyRot * new Vector3(Mathf.Sin(ang) * r, 0.24f + segU * 0.18f, Mathf.Cos(ang) * r);
        Vector3 look = chest + Vector3.up * 0.10f;
        return BuildShot(camPos, look, 38f, 56f, 3.8f);
    }

    private static CinemaShot BuildShot(Vector3 camPos, Vector3 lookTarget, float fov, float focalMm, float aperture)
    {
        camPos.y = Mathf.Max(camPos.y, RavanhattaVRSceneBuilder.StageFloorY + 0.18f);
        return new CinemaShot
        {
            CamPos = camPos,
            LookTarget = lookTarget,
            Fov = fov,
            FocusDist = Mathf.Max(0.25f, Vector3.Distance(camPos, lookTarget)),
            FocalLengthMm = focalMm,
            Aperture = aperture
        };
    }

    private static void ApplyCinemaShot(CinemaRigContext rig, CinemaShot shot)
    {
        rig.CinemaCam.transform.position = shot.CamPos;
        rig.CinemaCam.transform.LookAt(shot.LookTarget, Vector3.up);
        rig.CinemaCam.fieldOfView = shot.Fov;

        if (rig.Dof != null)
        {
            rig.Dof.focusDistance.Override(shot.FocusDist);
            rig.Dof.focalLength.Override(shot.FocalLengthMm);
            rig.Dof.aperture.Override(shot.Aperture);
        }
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
            string lyric = cols.Length >= 6 ? cols[5] : "Ravanhatta";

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
                if (fs.Length < 44) return 38.0f;
                fs.Seek(12, SeekOrigin.Begin);
                int byteRate = 0;
                int dataSize = 0;
                while (fs.Position + 8 <= fs.Length)
                {
                    string chunkId = Encoding.ASCII.GetString(br.ReadBytes(4));
                    int chunkSize = br.ReadInt32();
                    if (chunkId == "fmt " && chunkSize >= 16)
                    {
                        br.ReadInt16();
                        br.ReadInt16();
                        br.ReadInt32();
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
                if (byteRate > 0 && dataSize > 0) return (float)dataSize / byteRate;
            }
        }
        catch { }
        return 38.0f;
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

    private static Dictionary<int, string> BuildQaFrameMap(int fps, int totalFrames)
    {
        var map = new Dictionary<int, string>();
        float[] fracs = { 0.05f, 0.22f, 0.36f, 0.50f, 0.65f, 0.80f, 0.94f };
        foreach (float fr in fracs)
        {
            int frame = Mathf.Clamp(Mathf.RoundToInt(fr * (totalFrames - 1)), 0, totalFrames - 1);
            int sec = Mathf.RoundToInt(frame / (float)fps);
            if (!map.ContainsKey(frame)) map[frame] = $"{sec:000}s";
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
                    if (pipe.Stderr.Length < 16384) pipe.Stderr.AppendLine(e.Data);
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
            lock (pipe.Stderr) { err = pipe.Stderr.ToString(); }
            throw new InvalidOperationException($"ffmpeg exited with code {pipe.Process.ExitCode} for '{pipe.OutputPath}':\n{err}");
        }
    }

    private static string BuildVideoCodecArgs(string encoder)
    {
        switch (encoder)
        {
            case "nvenc":
                return "-c:v h264_nvenc -preset p6 -cq 16 -profile:v high -b:v 0";
            case "videotoolbox":
                return "-c:v h264_videotoolbox -b:v 14M";
            case "libx264":
                return "-c:v libx264 -preset slow -crf 16 -profile:v high";
            default:
                throw new ArgumentException($"Unsupported CINEMATIC_ENCODER '{encoder}'. Use libx264, nvenc, or videotoolbox.");
        }
    }

    private static string ResolveFfmpegBinary()
    {
        string envPath = GetEnv("CINEMATIC_FFMPEG", "").Trim();
        if (!string.IsNullOrEmpty(envPath))
        {
            if (File.Exists(envPath)) return envPath;
            throw new FileNotFoundException($"CINEMATIC_FFMPEG points to missing file: {envPath}");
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

        throw new FileNotFoundException("Could not find ffmpeg in PATH or standard locations. Set CINEMATIC_FFMPEG.");
    }

    private static Transform FindChildContains(Transform root, string substr)
    {
        if (root == null) return null;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.IndexOf(substr, StringComparison.OrdinalIgnoreCase) >= 0) return t;
        }
        return null;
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
}
