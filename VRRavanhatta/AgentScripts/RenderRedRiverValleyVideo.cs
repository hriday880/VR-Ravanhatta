using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using VRRavanhatta;

public static class RenderRedRiverValleyVideo
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const int Fps = 24;
    private const int Width = 1920;
    private const int Height = 1080;

    public static string PreviewVRPOVFrame()
    {
        return RenderPOVInternal(
            vrShoulderPov: true,
            outDir: null,
            heroPngPath: "/Users/admin/Downloads/vr ravanhatta/vr_ravanhatta_vr_pov.png",
            singleFrameTimeSec: 11.5f
        );
    }

    public static string PreviewLearnModeVRPOV()
    {
        return RenderPOVInternal(
            vrShoulderPov: true,
            outDir: null,
            heroPngPath: "/Users/admin/Downloads/vr ravanhatta/vr_ravanhatta_learn_mode_pov.png",
            singleFrameTimeSec: 1.65f,
            learnPreviewMode: true
        );
    }

    public static string RenderDesktopPOV()
    {
        return RenderPOVInternal(
            vrShoulderPov: false,
            outDir: "/Users/admin/Downloads/vr ravanhatta/video_frames_desktop",
            heroPngPath: "/Users/admin/Downloads/vr ravanhatta/vr_ravanhatta_playable.png"
        );
    }

    public static string RenderVRPOV()
    {
        return RenderPOVInternal(
            vrShoulderPov: true,
            outDir: "/Users/admin/Downloads/vr ravanhatta/video_frames_vr",
            heroPngPath: "/Users/admin/Downloads/vr ravanhatta/vr_ravanhatta_vr_pov.png"
        );
    }

    public static string Run()
    {
        string d = RenderDesktopPOV();
        string v = RenderVRPOV();
        return $"{{\"desktop\":{d},\"vr\":{v}}}";
    }

    private static string RenderPOVInternal(
        bool vrShoulderPov,
        string outDir,
        string heroPngPath,
        float? singleFrameTimeSec = null,
        bool learnPreviewMode = false)
    {
        if (EditorApplication.isPlaying)
        {
            return "{\"error\":\"Run in Edit Mode so deterministic capture does not compete with live Play Mode.\"}";
        }

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        if (!string.IsNullOrEmpty(outDir))
        {
            if (Directory.Exists(outDir))
            {
                Directory.Delete(outDir, true);
            }
            Directory.CreateDirectory(outDir);
        }

        var builder = Object.FindAnyObjectByType<RavanhattaVRSceneBuilder>();
        if (builder != null)
        {
            builder.BuildSceneNow();
        }

        var inst = Object.FindAnyObjectByType<RavanhattaInstrument>();
        var bow = Object.FindAnyObjectByType<GajBowController>();
        var learn = Object.FindAnyObjectByType<RavanhattaLearnController>();
        Camera cam = Camera.main;
        if (inst == null || bow == null || cam == null)
        {
            return $"{{\"error\":\"Missing scene objects: inst={inst != null}, bow={bow != null}, cam={cam != null}\"}}";
        }

        inst.EnsureInitializedForRender();
        bow.EnsureInitializedForRender();
        if (learn != null)
        {
            learn.EnsureInitializedForRender();
            learn.SetLearnModeEnabled(learnPreviewMode);
        }
        if (learnPreviewMode)
        {
            bow.SelectMelody(0); // Beethoven - Ode to Joy
        }
        else
        {
            bow.SelectRedRiverValley();
        }

        Vector3 vrEyePos = new Vector3(0f, 1.44f, -0.06f);
        Quaternion vrEyeYaw = Quaternion.identity;
        string vrLabel = "Quest Controllers (Taped / IMU Gyro)";
        if (vrShoulderPov)
        {
            GameObject rig = GameObject.Find("XROriginRig");
            if (rig != null)
            {
                rig.transform.position = Vector3.zero;
                rig.transform.rotation = Quaternion.identity;
            }
            cam.transform.position = vrEyePos;
            cam.transform.rotation = Quaternion.Euler(22f, -26f, 0f);
            cam.fieldOfView = 78f;
            bow.SetTrackingModeLabel(vrLabel);
            inst.ApplyPoseForHoldMode(true, vrEyePos, vrEyeYaw, 0f);
        }
        else
        {
            bow.SetTrackingModeLabel("Desktop (Mouse + Keys)");
            inst.ApplyPoseForHoldMode(false, Vector3.zero, Quaternion.identity, 0f);
        }

        var probe = Object.FindAnyObjectByType<ReflectionProbe>();
        if (probe != null)
        {
            probe.RenderProbe();
        }

        GameObject canvasGo = GameObject.Find("RavanhattaHUD");
        Canvas hudCanvas = canvasGo != null ? canvasGo.GetComponent<Canvas>() : null;
        RenderMode origRenderMode = RenderMode.ScreenSpaceOverlay;
        Camera origWorldCam = null;
        float origPlaneDist = 100f;
        if (hudCanvas != null)
        {
            origRenderMode = hudCanvas.renderMode;
            origWorldCam = hudCanvas.worldCamera;
            origPlaneDist = hudCanvas.planeDistance;
            hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudCanvas.worldCamera = cam;
            hudCanvas.planeDistance = 0.25f;
        }

        RenderTexture msaaRt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        msaaRt.antiAliasing = 4;
        msaaRt.Create();

        RenderTexture resolveRt = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32);
        resolveRt.Create();

        Texture2D tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        RenderTexture prevActive = RenderTexture.active;
        RenderTexture prevCamTarget = cam.targetTexture;
        cam.targetTexture = msaaRt;

        float totalDuration = bow.TotalSongDurationSec;
        int totalFrames = singleFrameTimeSec.HasValue ? 1 : Mathf.CeilToInt(totalDuration * Fps);
        int heroFrame = singleFrameTimeSec.HasValue ? 0 : Mathf.Clamp(Mathf.RoundToInt(11.5f * Fps), 0, totalFrames - 1);

        try
        {
            for (int f = 0; f < totalFrames; f++)
            {
                float t = singleFrameTimeSec.HasValue ? singleFrameTimeSec.Value : (float)f / Fps;
                if (vrShoulderPov)
                {
                    inst.ApplyPoseForHoldMode(true, vrEyePos, vrEyeYaw, t);
                    bow.SetTrackingModeLabel(vrLabel);
                }
                else
                {
                    inst.ApplyPoseForHoldMode(false, Vector3.zero, Quaternion.identity, t);
                    bow.SetTrackingModeLabel("Desktop (Mouse + Keys)");
                }

                if (learnPreviewMode && learn != null)
                {
                    learn.ApplyDeterministicLearnStateForRender(LearnStage.Stage4_SongMastery, 0, SongPracticePhase.WaitForMe, t);
                }
                else
                {
                    bow.EvaluateSongAtTime(t, out _);
                }
                if (builder != null)
                {
                    builder.RefreshHUDImmediate();
                }
                Canvas.ForceUpdateCanvases();

                cam.Render();
                Graphics.Blit(msaaRt, resolveRt);
                RenderTexture.active = resolveRt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply(false);

                if (!string.IsNullOrEmpty(outDir))
                {
                    byte[] jpg = ImageConversion.EncodeToJPG(tex, 96);
                    string filePath = Path.Combine(outDir, $"frame_{f:D4}.jpg");
                    File.WriteAllBytes(filePath, jpg);
                }

                if (f == heroFrame && !string.IsNullOrEmpty(heroPngPath))
                {
                    byte[] png = ImageConversion.EncodeToPNG(tex);
                    File.WriteAllBytes(heroPngPath, png);
                }
            }
        }
        finally
        {
            cam.targetTexture = prevCamTarget;
            RenderTexture.active = prevActive;
            Object.DestroyImmediate(msaaRt);
            Object.DestroyImmediate(resolveRt);
            Object.DestroyImmediate(tex);

            if (hudCanvas != null)
            {
                hudCanvas.renderMode = origRenderMode;
                hudCanvas.worldCamera = origWorldCam;
                hudCanvas.planeDistance = origPlaneDist;
            }
        }

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        return $"{{\"pov\":\"{(vrShoulderPov ? "vr" : "desktop")}\",\"frames\":{totalFrames},\"fps\":{Fps},\"width\":{Width},\"height\":{Height},\"durationSec\":{totalDuration:F2},\"heroPng\":\"{heroPngPath}\"}}";
    }
}
