using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRRavanhatta;

/// <summary>
/// Headless GPU batch renderer for a clean "Bella Ciao" Ravanhatta performance video
/// (no app UI): the seated Rajasthani avatar plays the song exactly like the app's
/// auto-performance, with anatomically proportioned hands that are mounted on the
/// avatar's real wrists every frame (hands can never leave the sleeves) and fingers
/// curled by per-joint IK onto the string / around the Gaj bow handle.
///
/// Output (synced to bella_ciao_audio.wav + bella_ciao_timeline.tsv):
///   BELLA_CIAO_ANGLE=auto  -> bella_ciao_performance.mp4 (cinematic multi-camera cut)
///   BELLA_CIAO_ANGLE=front -> bella_ciao_front.mp4       (locked straight-on audience view)
///   BELLA_CIAO_ANGLE=pov   -> bella_ciao_pov.mp4         (first-person VR view through the player's eyes)
/// QA:     BELLA_CIAO_QA_TIMES="3,12.5" BELLA_CIAO_QA_ANGLES="front,close,handL,handR" renders PNG stills only.
/// </summary>
public static class RenderBellaCiaoVideo
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string SongId = "bella_ciao";
    private const string Tag = "[BellaCiaoRender]";

    // ------------------------------------------------------------------ entry points

    public static void RunBatch()
    {
        try
        {
            ExecuteRender();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogError(Tag + " Failed: " + ex);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    public static void DiagAvatarSkin()
    {
        try
        {
            Scene s = SetupScene("");
            foreach (var smr in s.Avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh m = smr.sharedMesh;
                if (m == null) continue;
                var bones = smr.bones;
                var sb = new StringBuilder();
                sb.Append($"{Tag} SKIN '{smr.name}' verts={m.vertexCount} bones={bones.Length}: ");
                var weights = m.boneWeights;
                for (int bi = 0; bi < bones.Length; bi++)
                {
                    if (bones[bi] == null) continue;
                    string bn = bones[bi].name;
                    if (!bn.StartsWith("Hand_") && !bn.StartsWith("Forearm_")) continue;
                    int any = 0, full = 0, partial = 0;
                    Vector3 mn = Vector3.one * 99f, mx = -Vector3.one * 99f;
                    var verts = m.vertices;
                    for (int v = 0; v < weights.Length; v++)
                    {
                        BoneWeight w = weights[v];
                        float ww = (w.boneIndex0 == bi ? w.weight0 : 0f) + (w.boneIndex1 == bi ? w.weight1 : 0f)
                                 + (w.boneIndex2 == bi ? w.weight2 : 0f) + (w.boneIndex3 == bi ? w.weight3 : 0f);
                        if (ww <= 0.01f) continue;
                        any++;
                        if (ww > 0.99f) full++; else partial++;
                        mn = Vector3.Min(mn, verts[v]); mx = Vector3.Max(mx, verts[v]);
                    }
                    sb.Append($"[{bn}: any={any} full={full} partial={partial} bboxMin={mn} bboxMax={mx}] ");
                }
                UnityEngine.Debug.Log(sb.ToString());
            }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogError(Tag + " Diag failed: " + ex);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    [MenuItem("VR Ravanhatta/Render Bella Ciao Video")]
    public static void RunFromMenu()
    {
        ExecuteRender();
    }

    // ------------------------------------------------------------------ scene state

    private sealed class Scene
    {
        public RavanhattaVRSceneBuilder Builder;
        public RavanhattaInstrument Inst;
        public GajBowController Bow;
        public RajasthaniAvatarController Avatar;
        public Camera EyeCam;          // drives avatar head/body (never rendered)
        public Vector3 SeatedEye;
        public bool Standing;
        public PerformerRig Rig;
        public GameObject BowHandVisuals;
    }

    private static void ExecuteRender()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        int width = Mathf.Max(160, GetEnvInt("BELLA_CIAO_WIDTH", 1920));
        int height = Mathf.Max(120, GetEnvInt("BELLA_CIAO_HEIGHT", 1080));
        int fps = Mathf.Clamp(GetEnvInt("BELLA_CIAO_FPS", 30), 1, 120);
        string angle = GetEnv("BELLA_CIAO_ANGLE", "auto").Trim().ToLowerInvariant();
        string outName = angle == "auto" ? "bella_ciao_performance.mp4" : $"bella_ciao_{angle}.mp4";
        if (angle == "front") angle = "frontfixed";   // single-camera front video: locked, no drift
        string encoder = GetEnv("BELLA_CIAO_ENCODER", "libx264").Trim().ToLowerInvariant();
        string audioWav = GetEnv("BELLA_CIAO_AUDIO_WAV", Path.Combine(repoRoot, "bella_ciao_audio.wav"));
        string timelineTsv = GetEnv("BELLA_CIAO_TIMELINE_TSV", Path.Combine(repoRoot, "bella_ciao_timeline.tsv"));
        string outDir = GetEnv("BELLA_CIAO_OUT_DIR", repoRoot);
        string qaDir = GetEnv("BELLA_CIAO_QA_DIR", "").Trim();
        string qaTimes = GetEnv("BELLA_CIAO_QA_TIMES", "").Trim();
        string qaAngles = GetEnv("BELLA_CIAO_QA_ANGLES", "front,close,side,handL,handR").Trim();
        bool qaOnly = !string.IsNullOrEmpty(qaTimes);

        if (!File.Exists(audioWav)) throw new FileNotFoundException("Missing audio WAV: " + audioWav);
        float requestedDur = GetEnvFloat("BELLA_CIAO_DURATION", -1f);
        float durationSec = requestedDur > 0f ? requestedDur : ReadWavDurationSeconds(audioWav);
        int totalFrames = Mathf.Max(1, Mathf.RoundToInt(durationSec * fps));

        // Synchronous shader compilation: otherwise the first frames render with placeholder (broken) materials
        EditorSettings.asyncShaderCompilation = false;
        Scene s = SetupScene(timelineTsv);

        // Render camera (third person)
        var camGo = new GameObject("BellaCiaoCam");
        Camera cam = camGo.AddComponent<Camera>();
        cam.enabled = false;
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        cam.allowHDR = true;
        cam.allowMSAA = true;
        cam.clearFlags = s.EyeCam.clearFlags;
        cam.backgroundColor = s.EyeCam.backgroundColor;
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = 40f;
        cam.cullingMask = ~((1 << AvatarCameraRecorder.OverlayLayer) | (1 << AvatarCameraRecorder.CamRigLayer));
        ConfigureUrpCameraData(cam);

        RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        rt.Create();
        Texture2D readTex = new Texture2D(width, height, TextureFormat.RGB24, false);

        // Warm-up: render every shot type once (discarded) so all shaders/textures are resident
        PoseFrame(s, 0f);
        foreach (string warm in new[] { "front", "close", "threeq", "side", "handL", "handR", "frontfixed", "pov" })
        {
            PositionCamera(cam, s, warm, 0f, durationSec);
            RenderToTexture(cam, rt, readTex, width, height);
        }

        try
        {
            if (qaOnly)
            {
                string dir = string.IsNullOrEmpty(qaDir) ? Path.Combine(repoRoot, "qa_bella_ciao") : qaDir;
                Directory.CreateDirectory(dir);
                string[] angles = qaAngles.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string ts in qaTimes.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    float t = float.Parse(ts.Trim(), CultureInfo.InvariantCulture);
                    // Warm-up pass for temporal smoothing state
                    for (float w = Mathf.Max(0f, t - 0.5f); w < t; w += 1f / fps) PoseFrame(s, w);
                    PoseFrame(s, t);
                    s.Rig.LogDiagnostics(t);
                    foreach (string a in angles)
                    {
                        string mode = a.Trim();
                        PositionCamera(cam, s, mode, t, durationSec);
                        RenderToTexture(cam, rt, readTex, width, height);
                        string file = Path.Combine(dir, $"qa_{t:000.0}s_{mode}.png");
                        File.WriteAllBytes(file, readTex.EncodeToPNG());
                    }
                }
                UnityEngine.Debug.Log($"{Tag} QA stills written -> {dir}");
                return;
            }

            Directory.CreateDirectory(outDir);
            string outMp4 = Path.Combine(outDir, outName);
            string ffmpegBin = ResolveFfmpegBinary();
            UnityEngine.Debug.Log($"{Tag} Starting res={width}x{height}@{fps}fps, dur={durationSec:F2}s ({totalFrames} frames), " +
                                  $"angle={angle}, encoder={encoder}, ffmpeg={ffmpegBin}");

            FfmpegPipe ff = StartFfmpegPipe(ffmpegBin, width, height, fps, durationSec, BuildVideoCodecArgs(encoder), audioWav, outMp4);
            var qaTargets = BuildQaFrameMap(fps, totalFrames);
            int logStep = Mathf.Max(1, fps * 5);
            float maxResidual = 0f;
            try
            {
                for (int f = 0; f < totalFrames; f++)
                {
                    float t = f / (float)fps;
                    PoseFrame(s, t);
                    maxResidual = Mathf.Max(maxResidual, s.Rig.LastMaxResidual);
                    PositionCamera(cam, s, angle, t, durationSec);
                    RenderToTexture(cam, rt, readTex, width, height);
                    byte[] raw = readTex.GetRawTextureData();
                    ff.Stdin.Write(raw, 0, raw.Length);

                    if (!string.IsNullOrEmpty(qaDir) && qaTargets.TryGetValue(f, out string qaTag))
                    {
                        Directory.CreateDirectory(qaDir);
                        File.WriteAllBytes(Path.Combine(qaDir, $"qa_{qaTag}.png"), readTex.EncodeToPNG());
                    }
                    if (f % logStep == 0 || f == totalFrames - 1)
                    {
                        UnityEngine.Debug.Log($"{Tag} Frame {f + 1}/{totalFrames} ({t:F1}s / {durationSec:F1}s, {100f * (f + 1) / totalFrames:F1}%)");
                    }
                }
                FinishFfmpegPipe(ff);
            }
            finally
            {
                ff.Dispose();
            }
            UnityEngine.Debug.Log($"{Tag} Max fingertip residual after wrist mounting: {maxResidual * 1000f:F1} mm");
            UnityEngine.Debug.Log($"{Tag} Finished -> {outMp4}");
        }
        finally
        {
            cam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(readTex);
            UnityEngine.Object.DestroyImmediate(camGo);
        }
    }

    private static Scene SetupScene(string timelineTsv)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var builder = UnityEngine.Object.FindAnyObjectByType<RavanhattaVRSceneBuilder>();
        if (builder == null) builder = new GameObject("RavanhattaVRScene").AddComponent<RavanhattaVRSceneBuilder>();
        builder.BuildSceneNow();

        var s = new Scene { Builder = builder };
        s.Inst = builder.instrument != null ? builder.instrument : UnityEngine.Object.FindAnyObjectByType<RavanhattaInstrument>();
        s.Bow = builder.bowController != null ? builder.bowController : UnityEngine.Object.FindAnyObjectByType<GajBowController>();
        s.Avatar = builder.PlayerAvatar;
        var learn = builder.learnController != null ? builder.learnController : UnityEngine.Object.FindAnyObjectByType<RavanhattaLearnController>();
        var camRec = builder.cameraRecorder != null ? builder.cameraRecorder : UnityEngine.Object.FindAnyObjectByType<AvatarCameraRecorder>();
        if (s.Inst == null || s.Bow == null || s.Avatar == null)
        {
            throw new InvalidOperationException("Missing RavanhattaInstrument, GajBowController or player avatar in SampleScene.");
        }

        // Standing Bhopa performance by default (rest-pose legs = zero mesh deformation); "sit" = cross-legged
        s.Standing = GetEnv("BELLA_CIAO_POSTURE", "stand").Trim().ToLowerInvariant() != "sit";
        s.SeatedEye = s.Standing
            ? new Vector3(0f, RavanhattaVRSceneBuilder.StageFloorY + 1.60f, -0.02f)
            : new Vector3(0f, RavanhattaVRSceneBuilder.StageFloorY + 0.86f, -0.02f);
        s.Avatar.forceFloorCrossLeggedSit = !s.Standing;

        s.Inst.EnsureInitializedForRender();
        s.Inst.shoulderLocalOffset = new Vector3(-0.06f, -0.40f, 0.12f);
        s.Inst.SetShoulderRestMode(true);
        s.Inst.RecenterSeatedAnchor(s.SeatedEye, Quaternion.identity);
        s.Inst.ApplyPoseForHoldMode(true, s.SeatedEye, Quaternion.identity, 0f);
        s.Inst.quantizeToSwara = false;

        s.Bow.EnsureInitializedForRender();
        int idx = RavanhattaSongLibrary.FindIndexById(SongId);
        var def = RavanhattaSongLibrary.GetMelody(idx);
        if (def == null || def.id != SongId) throw new InvalidOperationException($"Song '{SongId}' not found in RavanhattaSongLibrary.");
        if (!string.IsNullOrEmpty(timelineTsv) && File.Exists(timelineTsv))
        {
            var notes = LoadTimelineNotes(timelineTsv);
            if (notes.Length > 0)
            {
                def.notes = notes;
                UnityEngine.Debug.Log($"{Tag} Loaded {notes.Length} synced notes from {timelineTsv}");
            }
        }
        s.Bow.SelectMelody(idx);
        s.Bow.desktopBowSweepAmplitude = 0.115f;
        s.Bow.SyncBowBaseToInstrument();
        s.Bow.SetOfflineBareHandSimulation(true);

        // ---- Strip every piece of app UI / helper geometry (clean performance video)
        DestroyIfFound(GameObject.Find("SandstoneStand"));
        DestroyIfFound(GameObject.Find("VelvetCushion"));
        DestroyIfFound(GameObject.Find("BhopaGuruAvatar"));
        DestroyChild(s.Inst.transform, "ShoulderRestPad");
        DestroyChild(s.Inst.transform, "MoveHandleRoot");
        if (learn != null) learn.SetLearnModeEnabled(false);
        foreach (var hw in Resources.FindObjectsOfTypeAll<RavanhattaRhythmHighway>())
        {
            if (hw != null && hw.gameObject.scene.IsValid()) hw.gameObject.SetActive(false);
        }
        if (builder.HudCanvas != null) builder.HudCanvas.gameObject.SetActive(false);
        foreach (string n in new[] { "ControlsPanel", "LearnCoachPanel", "VRHandControlConsole", "LearnTouchConsole",
                                     "RavanhattaHUD", "LearnGuidesRoot", "StageCameraProp", "AvatarCamMonitor" })
        {
            GameObject go = GameObject.Find(n);
            if (go != null) go.SetActive(false);
        }
        foreach (Canvas c in Resources.FindObjectsOfTypeAll<Canvas>())
        {
            if (c != null && c.gameObject.scene.IsValid()) c.gameObject.SetActive(false);
        }
        if (camRec != null)
        {
            camRec.SetCameraAngle(AvatarCamAngle.Off);
            camRec.enabled = false;
        }
        DestroyChild(s.Inst.transform, "SwaraMarkers");
        DestroyChild(s.Inst.transform, "LeftHandFingerGuide");
        DestroyChild(s.Inst.transform, "FingerContactRing");
        if (s.Inst.fingerIndicator != null) UnityEngine.Object.DestroyImmediate(s.Inst.fingerIndicator.gameObject);

        s.EyeCam = Camera.main;
        if (s.EyeCam == null) throw new InvalidOperationException("Main Camera missing.");
        s.EyeCam.stereoTargetEye = StereoTargetEyeMask.None; // drives avatar head/body only; never rendered

        s.BowHandVisuals = GameObject.Find("VRHandVisuals");

        ConfigureLightingAndPost(s.SeatedEye);

        Material skin = null;
        GameObject appHand = GameObject.Find("RealisticLeftHand");
        if (appHand != null && appHand.GetComponent<MeshRenderer>() != null) skin = appHand.GetComponent<MeshRenderer>().sharedMaterial;
        if (skin == null)
        {
            skin = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            skin.color = new Color(0.62f, 0.42f, 0.30f);
        }
        // Offline renders call Camera.Render() repeatedly without a player-loop tick: without this the skinned
        // meshes (sleeves, bangles, face) are drawn with stale bone matrices and drift away from the real joints.
        foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            smr.forceMatrixRecalculationPerRender = true;
            smr.updateWhenOffscreen = true;
        }
        if (GetEnv("BELLA_CIAO_DEBUG_AVATAR_HANDS", "0") != "1") RemoveAvatarHandSkin(s.Avatar);
        if (GetEnv("BELLA_CIAO_FITTED_SLEEVES", "1") == "1") { FitSleevesToWrists(s.Avatar); TuckArmSkin(s.Avatar); }
        TrimMooch(s.Avatar);
        s.Rig = new PerformerRig(s.Avatar, s.Inst, s.Bow, skin) { PoseSeatedLegs = !s.Standing };
        // Evaluate once looking straight ahead to learn the face-forward axis of the head bone
        s.EyeCam.transform.SetPositionAndRotation(s.SeatedEye, Quaternion.identity);
        s.Avatar.EvaluatePoseAtTime(0f);
        s.Rig.CalibrateFace();
        return s;
    }

    /// <summary>
    /// The avatar's own (finger-less) hands are skinned 100% to Hand_L / Hand_R. Instead of collapsing the
    /// hand bone (which crushes the cuff trim and wrist skin), delete only those hand triangles from a
    /// render-time copy of the mesh; the real procedural hands attach at the wrist opening.
    /// </summary>
    private static void RemoveAvatarHandSkin(RajasthaniAvatarController avatar)
    {
        foreach (var smr in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh src = smr.sharedMesh;
            if (src == null) continue;
            Transform[] bones = smr.bones;
            int hl = Array.FindIndex(bones, b => b != null && b.name == "Hand_L");
            int hr = Array.FindIndex(bones, b => b != null && b.name == "Hand_R");
            if (hl < 0 && hr < 0) continue;
            BoneWeight[] bw = src.boneWeights;
            if (bw == null || bw.Length != src.vertexCount) continue;
            var handW = new float[bw.Length];
            for (int v = 0; v < bw.Length; v++)
            {
                BoneWeight w = bw[v];
                float x = 0f;
                if (w.boneIndex0 == hl || w.boneIndex0 == hr) x += w.weight0;
                if (w.boneIndex1 == hl || w.boneIndex1 == hr) x += w.weight1;
                if (w.boneIndex2 == hl || w.boneIndex2 == hr) x += w.weight2;
                if (w.boneIndex3 == hl || w.boneIndex3 == hr) x += w.weight3;
                handW[v] = x;
            }
            // Only meshes that actually contain a skin hand (cuff trim is partial-weighted and stays)
            int fullCount = 0;
            for (int v = 0; v < handW.Length; v++) if (handW[v] > 0.99f) fullCount++;
            if (fullCount < 50) continue;

            Mesh copy = UnityEngine.Object.Instantiate(src);
            copy.name = src.name + "_NoHands";
            int removed = 0;
            for (int sub = 0; sub < copy.subMeshCount; sub++)
            {
                int[] tris = copy.GetTriangles(sub);
                var kept = new List<int>(tris.Length);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    float m = Mathf.Max(handW[tris[i]], Mathf.Max(handW[tris[i + 1]], handW[tris[i + 2]]));
                    if (m > 0.5f) { removed++; continue; }
                    kept.Add(tris[i]); kept.Add(tris[i + 1]); kept.Add(tris[i + 2]);
                }
                copy.SetTriangles(kept, sub);
            }
            smr.sharedMesh = copy;
            UnityEngine.Debug.Log($"{Tag} Removed {removed} avatar hand-skin triangles from '{smr.name}'");
        }
    }

    /// <summary>
    /// Traditional Angarkha sleeves are gathered tight at the wrist. The avatar's sleeves stay 8.6 cm wide
    /// down to the wrist, so a hand appears to poke out of a pipe. Taper sleeve + cuff trim (and cap the
    /// forearm skin underneath) towards a fitted wrist, measured along each bind-pose forearm.
    /// </summary>
    private static void FitSleevesToWrists(RajasthaniAvatarController avatar)
    {
        const float wristScale = 0.52f;   // sleeve radius at the cuff: 0.043 -> ~0.022 m (fitted, gathered cuff)
        const float skinCap = 0.0175f;    // forearm skin radius cap near the wrist
        const float bangleScale = 0.56f;  // kada / rudraksha bangles resting on a real wrist
        foreach (var smr in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh mesh = smr.sharedMesh;
            if (mesh == null) continue;
            string n = smr.name;
            bool isSleeve = n.StartsWith("Avatar_Angarkha") && !n.Contains("Trim");
            bool isTrim = n.StartsWith("Avatar_AngarkhaTrim");
            bool isSkin = n.StartsWith("BodyGeo");
            bool isBangle = n.StartsWith("Avatar_WristBangles");
            if (!isSleeve && !isTrim && !isSkin && !isBangle) continue;

            Transform[] bones = smr.bones;
            Matrix4x4[] bind = mesh.bindposes;
            BoneWeight[] bw = mesh.boneWeights;
            if (bw == null || bw.Length != mesh.vertexCount) continue;
            if (!mesh.name.EndsWith("_NoHands") && !mesh.name.EndsWith("_Fitted"))
            {
                mesh = UnityEngine.Object.Instantiate(mesh);
                mesh.name = smr.sharedMesh.name + "_Fitted";
            }
            Vector3[] verts = mesh.vertices;
            int changed = 0;
            foreach (string side in new[] { "L", "R" })
            {
                int fi = Array.FindIndex(bones, b => b != null && b.name == "Forearm_" + side);
                int hi = Array.FindIndex(bones, b => b != null && b.name == "Hand_" + side);
                if (fi < 0 || hi < 0) continue;
                Vector3 e = bind[fi].inverse.MultiplyPoint3x4(Vector3.zero);
                Vector3 w = bind[hi].inverse.MultiplyPoint3x4(Vector3.zero);
                Vector3 d = w - e;
                float len2 = d.sqrMagnitude;
                if (len2 < 1e-6f) continue;
                for (int v = 0; v < verts.Length; v++)
                {
                    BoneWeight bwv = bw[v];
                    float armW = 0f;
                    if (bwv.boneIndex0 == fi || bwv.boneIndex0 == hi) armW += bwv.weight0;
                    if (bwv.boneIndex1 == fi || bwv.boneIndex1 == hi) armW += bwv.weight1;
                    if (bwv.boneIndex2 == fi || bwv.boneIndex2 == hi) armW += bwv.weight2;
                    if (bwv.boneIndex3 == fi || bwv.boneIndex3 == hi) armW += bwv.weight3;
                    if (armW < 0.3f) continue;
                    float t = Vector3.Dot(verts[v] - e, d) / len2;
                    if (t < 0.10f || t > (isBangle ? 1.40f : 1.10f)) continue;
                    Vector3 axisPt = e + d * Mathf.Clamp01(t);
                    Vector3 radial = verts[v] - axisPt;
                    float r = radial.magnitude;
                    if (r < 1e-5f) continue;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 1.0f, t));
                    float newR;
                    if (isSkin) newR = Mathf.Min(r, Mathf.Lerp(r, skinCap, Mathf.InverseLerp(0.45f, 1.0f, t)));
                    else if (isBangle) newR = r * bangleScale;
                    else newR = r * Mathf.Lerp(1f, wristScale, k);
                    if (Mathf.Abs(newR - r) < 1e-6f) continue;
                    verts[v] = axisPt + radial * (newR / r);
                    changed++;
                }
            }
            mesh.vertices = verts;
            mesh.RecalculateBounds();
            smr.sharedMesh = mesh;
            UnityEngine.Debug.Log($"{Tag} Fitted {changed} sleeve/wrist vertices on '{n}'");
        }
    }

    private static Transform FindDeepStatic(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform c in root)
        {
            Transform f = FindDeepStatic(c, name);
            if (f != null) return f;
        }
        return null;
    }

    /// <summary>Arm skin sits fully inside the Angarkha sleeves (no elbow skin poking through the cloth).</summary>
    private static void TuckArmSkin(RajasthaniAvatarController avatar)
    {
        foreach (var smr in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!smr.name.StartsWith("BodyGeo") || smr.sharedMesh == null) continue;
            Mesh mesh = smr.sharedMesh;
            Transform[] bones = smr.bones;
            Matrix4x4[] bind = mesh.bindposes;
            BoneWeight[] bw = mesh.boneWeights;
            Vector3[] verts = mesh.vertices;
            int changed = 0;
            foreach (string side in new[] { "L", "R" })
            {
                int ui = Array.FindIndex(bones, b => b != null && b.name == "UpperArm_" + side);
                int fi = Array.FindIndex(bones, b => b != null && b.name == "Forearm_" + side);
                int hi = Array.FindIndex(bones, b => b != null && b.name == "Hand_" + side);
                if (ui < 0 || fi < 0 || hi < 0) continue;
                Vector3 sh = bind[ui].inverse.MultiplyPoint3x4(Vector3.zero);
                Vector3 el = bind[fi].inverse.MultiplyPoint3x4(Vector3.zero);
                Vector3 wr = bind[hi].inverse.MultiplyPoint3x4(Vector3.zero);
                for (int v = 0; v < verts.Length; v++)
                {
                    BoneWeight w = bw[v];
                    float aw = 0f;
                    if (w.boneIndex0 == ui || w.boneIndex0 == fi) aw += w.weight0;
                    if (w.boneIndex1 == ui || w.boneIndex1 == fi) aw += w.weight1;
                    if (w.boneIndex2 == ui || w.boneIndex2 == fi) aw += w.weight2;
                    if (w.boneIndex3 == ui || w.boneIndex3 == fi) aw += w.weight3;
                    if (aw < 0.5f) continue;
                    // nearest point on the shoulder-elbow-wrist polyline
                    Vector3 p = verts[v];
                    Vector3 a1 = ClosestOnSeg(p, sh, el), a2 = ClosestOnSeg(p, el, wr);
                    Vector3 axisPt = (p - a1).sqrMagnitude < (p - a2).sqrMagnitude ? a1 : a2;
                    float fromShoulder = (axisPt - sh).magnitude;
                    if (fromShoulder < 0.08f) continue;   // keep the shoulder / chest join untouched
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.16f, fromShoulder));
                    verts[v] = axisPt + (p - axisPt) * Mathf.Lerp(1f, 0.78f, k * aw);
                    changed++;
                }
            }
            if (changed == 0) continue;
            if (!mesh.name.EndsWith("_Fitted") && !mesh.name.EndsWith("_NoHands")) { mesh = UnityEngine.Object.Instantiate(mesh); }
            mesh.vertices = verts;
            mesh.RecalculateBounds();
            smr.sharedMesh = mesh;
            UnityEngine.Debug.Log($"{Tag} Tucked {changed} arm-skin vertices on '{smr.name}'");
        }
    }

    private static Vector3 ClosestOnSeg(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, d) / Mathf.Max(1e-8f, d.sqrMagnitude));
        return a + d * t;
    }

    /// <summary>Tightens the handlebar mooch so its curls rest on the cheeks instead of floating beside the face.</summary>
    private static void TrimMooch(RajasthaniAvatarController avatar)
    {
        float lateral = float.Parse(GetEnv("BELLA_CIAO_MOOCH_WIDTH", "0.78"), System.Globalization.CultureInfo.InvariantCulture);
        foreach (var smr in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!smr.name.StartsWith("Avatar_MoochCurls") || smr.sharedMesh == null) continue;
            Mesh mesh = UnityEngine.Object.Instantiate(smr.sharedMesh);
            Vector3[] verts = mesh.vertices;
            Vector3 c = Vector3.zero;
            foreach (Vector3 v in verts) c += v;
            c /= Mathf.Max(1, verts.Length);
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 d = verts[i] - c;
                verts[i] = new Vector3(c.x + d.x * lateral, verts[i].y, verts[i].z);   // mesh space: x = lateral
            }
            mesh.vertices = verts;
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            smr.sharedMesh = mesh;
            UnityEngine.Debug.Log($"{Tag} Trimmed mooch '{smr.name}' (width x{lateral})");
        }
    }

    /// <summary>Evaluates the whole performance deterministically at song time t.</summary>
    private static void PoseFrame(Scene s, float t)
    {
        // Seated musician's head: gentle breathing, gaze on the instrument
        float breathY = Mathf.Sin(t * 1.35f) * 0.004f;
        Vector3 eye = s.SeatedEye + new Vector3(Mathf.Sin(t * 0.40f) * 0.006f, breathY, 0f);
        s.EyeCam.transform.position = eye;
        s.EyeCam.transform.rotation = Quaternion.Euler(24f + Mathf.Sin(t * 0.85f) * 1.6f, -6f + Mathf.Sin(t * 0.45f) * 4f, Mathf.Sin(t * 0.7f) * 1.2f);

        s.Inst.ApplyPoseForHoldMode(true, s.SeatedEye + new Vector3(0f, breathY * 0.5f, 0f), Quaternion.identity, t);
        s.Bow.EvaluateSongAtTime(t, out _);
        s.Avatar.EvaluatePoseAtTime(t);

        // Hide the app's runtime hand visuals (markers, finger lines, synthetic hands); the rig draws real hands
        if (s.BowHandVisuals != null)
        {
            foreach (Renderer r in s.BowHandVisuals.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }
        s.Builder.EvaluateAtmosphereAtTime(t);

        s.Rig.Solve(t);
    }

    // ================================================================== performer rig

    /// <summary>
    /// Anatomical hand + arm solver. Hand frame convention (local):
    ///   +Z distal (wrist -> knuckles), +Y dorsal (back of hand), +X = localRight;
    ///   the thumb (radial) side is +X for the left hand and -X for the right hand.
    /// </summary>
    private sealed class PerformerRig
    {
        private readonly RajasthaniAvatarController _avatar;
        private readonly RavanhattaInstrument _inst;
        private readonly GajBowController _bow;
        private readonly ProceduralHandMesh _leftMesh;
        private readonly ProceduralHandMesh _rightMesh;
        private readonly FieldInfo _bowHandleOffsetField;

        private readonly Arm _armL;
        private readonly Arm _armR;
        private readonly Transform _head;
        private readonly Transform _neck;
        private Quaternion _headRest = Quaternion.identity;
        private readonly Transform _upperLegL, _lowerLegL, _footL, _upperLegR, _lowerLegR, _footR;
        private Vector3 _faceLocal = Vector3.forward;
        private bool _hasFaceLocal;
        private Vector3 _gazeSmoothed;
        private bool _hasGaze;

        private readonly Vector3[] _bonesL = new Vector3[24];
        private readonly Vector3[] _bonesR = new Vector3[24];

        // Smoothed finger targets (avoid snapping between notes)
        private float _leftAlongSmoothed;
        private bool _hasLeftAlong;
        private float _lastT = -1f;
        private float _wrapSmoothed;
        private bool _hasWrap;
        private float _poleLSmoothed, _poleRSmoothed, _rollRSmoothed;
        private bool _hasRightSearch;

        public float LastMaxResidual { get; private set; }
        private float _lastResidualL, _lastResidualR, _lastBendL, _lastBendR;

        // ---- Tunables (metres / degrees)
        public float NeckCoreRadius = 0.016f;
        public float StringStandoff = 0.015f;        // string sits this far in front of the neck core (towards player)
        public float LeftWrapDeg = 150f;             // palm position measured back from the string around the neck
        public float BowHandleRadius = 0.012f;
        public bool PoseSeatedLegs;

        // Finger layout (local, metres)
        private static readonly float[] McpX = { 0.024f, 0.006f, -0.011f, -0.026f };   // index, middle, ring, pinky (radial +)
        private static readonly float[] McpY = { 0.004f, 0.007f, 0.005f, 0.000f };
        private static readonly float[] McpZ = { 0.086f, 0.089f, 0.084f, 0.075f };
        private static readonly float[][] PhalanxLen =
        {
            new[] { 0.042f, 0.025f, 0.021f },
            new[] { 0.047f, 0.029f, 0.022f },
            new[] { 0.044f, 0.027f, 0.021f },
            new[] { 0.034f, 0.020f, 0.019f }
        };
        private static readonly float[] ThumbLen = { 0.040f, 0.031f, 0.026f };

        private sealed class Arm
        {
            public Transform Upper, Fore, Hand;
            public float LenUpper, LenFore;
            public Vector3 HandRestLocal;
            public Quaternion UpperRest, ForeRest, HandRest;
            public Vector3 HandAxisLocal;   // hand bone's own "towards fingers" axis (bind pose)
        }

        public PerformerRig(RajasthaniAvatarController avatar, RavanhattaInstrument inst, GajBowController bow, Material skin)
        {
            _avatar = avatar;
            _inst = inst;
            _bow = bow;
            _bowHandleOffsetField = typeof(GajBowController).GetField("_bowHandleMetricOffset", BindingFlags.Instance | BindingFlags.NonPublic);

            _armL = BuildArm("UpperArm_L", "Forearm_L", "Hand_L");
            _armR = BuildArm("UpperArm_R", "Forearm_R", "Hand_R");
            _head = FindDeep(_avatar.transform, "Head");
            _neck = FindDeep(_avatar.transform, "Neck");
            var rr = typeof(RajasthaniAvatarController)
                .GetField("_restLocalRots", BindingFlags.Instance | BindingFlags.NonPublic)?
                .GetValue(_avatar) as Dictionary<Transform, Quaternion>;
            if (_head != null) _headRest = rr != null && rr.TryGetValue(_head, out Quaternion hr) ? hr : _head.localRotation;
            _upperLegL = FindDeep(_avatar.transform, "UpperLeg_L");
            _lowerLegL = FindDeep(_avatar.transform, "LowerLeg_L");
            _footL = FindDeep(_avatar.transform, "Foot_L");
            _upperLegR = FindDeep(_avatar.transform, "UpperLeg_R");
            _lowerLegR = FindDeep(_avatar.transform, "LowerLeg_R");
            _footR = FindDeep(_avatar.transform, "Foot_R");

            var root = new GameObject("BellaCiaoPerformerHands").transform;
            _leftMesh = new ProceduralHandMesh(root, "PerformerLeftHand", skin);
            _rightMesh = new ProceduralHandMesh(root, "PerformerRightHand", skin);
        }

        private Arm BuildArm(string upper, string fore, string hand)
        {
            var a = new Arm
            {
                Upper = FindDeep(_avatar.transform, upper),
                Fore = FindDeep(_avatar.transform, fore),
                Hand = FindDeep(_avatar.transform, hand)
            };
            if (a.Upper == null || a.Fore == null || a.Hand == null)
            {
                throw new InvalidOperationException($"Avatar arm bones not found ({upper}/{fore}/{hand}).");
            }
            // True bind-pose values from the avatar controller (captured before any posing)
            var restRots = typeof(RajasthaniAvatarController)
                .GetField("_restLocalRots", BindingFlags.Instance | BindingFlags.NonPublic)?
                .GetValue(_avatar) as Dictionary<Transform, Quaternion>;
            a.UpperRest = restRots != null && restRots.TryGetValue(a.Upper, out Quaternion r0) ? r0 : a.Upper.localRotation;
            a.ForeRest = restRots != null && restRots.TryGetValue(a.Fore, out Quaternion r1) ? r1 : a.Fore.localRotation;
            a.HandRest = restRots != null && restRots.TryGetValue(a.Hand, out Quaternion r2) ? r2 : a.Hand.localRotation;
            string side = hand.EndsWith("_L") ? "L" : "R";
            object restPos = typeof(RajasthaniAvatarController)
                .GetField(side == "L" ? "_handLRestLocalPos" : "_handRRestLocalPos", BindingFlags.Instance | BindingFlags.NonPublic)?
                .GetValue(_avatar);
            a.HandRestLocal = restPos is Vector3 v ? v : a.Hand.localPosition;

            // Measure lengths / hand axis in bind pose
            Quaternion u0 = a.Upper.localRotation, f0 = a.Fore.localRotation, h0 = a.Hand.localRotation;
            Vector3 hp0 = a.Hand.localPosition;
            a.Upper.localRotation = a.UpperRest; a.Fore.localRotation = a.ForeRest; a.Hand.localRotation = a.HandRest;
            a.Hand.localPosition = a.HandRestLocal;
            a.LenUpper = Vector3.Distance(a.Upper.position, a.Fore.position);
            a.LenFore = Vector3.Distance(a.Fore.position, a.Hand.position);
            a.HandAxisLocal = (Quaternion.Inverse(a.Hand.rotation) * (a.Hand.position - a.Fore.position)).normalized;
            a.Upper.localRotation = u0; a.Fore.localRotation = f0; a.Hand.localRotation = h0; a.Hand.localPosition = hp0;
            return a;
        }

        /// <summary>Records which head-local axis is the face's forward (avatar evaluated looking straight ahead).</summary>
        public void CalibrateFace()
        {
            if (_head == null) return;
            _faceLocal = (Quaternion.Inverse(_head.rotation) * _avatar.transform.forward).normalized;
            _hasFaceLocal = true;
        }

        private void PoseLegsAndHead(float t, Vector3 gazeTarget, float dt)
        {
            // Relaxed Sukhasana (easy cross-legged) with moderate angles so the dhoti skin never tears
            Transform root = _avatar.transform;
            if (PoseSeatedLegs)
            {
            AimDir(_upperLegL, _lowerLegL, root.TransformDirection(new Vector3(-0.46f, -0.10f, 0.88f)));
            AimDir(_upperLegR, _lowerLegR, root.TransformDirection(new Vector3(0.46f, -0.10f, 0.88f)));
            AimDir(_lowerLegL, _footL, root.TransformDirection(new Vector3(0.70f, -0.32f, 0.30f)));
            AimDir(_lowerLegR, _footR, root.TransformDirection(new Vector3(-0.70f, -0.36f, 0.34f)));
            }

            if (_head == null || !_hasFaceLocal) return;
            if (!_hasGaze || dt <= 0f) { _gazeSmoothed = gazeTarget; _hasGaze = true; }
            else _gazeSmoothed = Vector3.Lerp(_gazeSmoothed, gazeTarget, 1f - Mathf.Exp(-dt * 3f));
            // Head stays in its bind pose relative to the neck (keeps face, beard and mooch rigidly together);
            // the whole neck+head turns towards the hands.
            _head.localRotation = _headRest;
            Transform pivot = _neck != null ? _neck : _head;
            Vector3 face = _head.rotation * _faceLocal;
            Vector3 neutral = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
            pivot.rotation = Quaternion.FromToRotation(face, neutral) * pivot.rotation;
            Vector3 desired = (_gazeSmoothed - _head.position).normalized;
            Vector3 limited = Vector3.RotateTowards(neutral, desired, 30f * Mathf.Deg2Rad, 0f);
            limited = Vector3.Slerp(neutral, limited, 0.65f);
            limited = Quaternion.AngleAxis(Mathf.Sin(t * 0.9f) * 2.0f, Vector3.up) * limited;
            pivot.rotation = Quaternion.FromToRotation(neutral, limited) * pivot.rotation;
        }

        private static void AimDir(Transform bone, Transform child, Vector3 dir)
        {
            if (bone == null || child == null) return;
            Aim(bone, child, dir);
        }

        public void Solve(float t)
        {
            float dt = _lastT >= 0f ? Mathf.Clamp(t - _lastT, 0f, 0.2f) : 0f;
            _lastT = t;

            // ---------------- instrument geometry
            Vector3 nut = _inst.GetFingerboardWorldPos(0f);
            Vector3 bridgeDir = _inst.GetFingerboardWorldPos(1f) - nut;
            Vector3 A = bridgeDir.sqrMagnitude > 1e-6f ? bridgeDir.normalized : -_inst.transform.up; // down the neck
            Vector3 N = Vector3.ProjectOnPlane(_inst.transform.forward, A).normalized;              // string face normal
            Vector3 eye = Camera.main != null ? Camera.main.transform.position : _avatar.transform.position + Vector3.up;
            if (Vector3.Dot(N, eye - _inst.transform.position) < 0f) N = -N;

            // ---------------- LEFT HAND (stopping fingers on the neck)
            string active = _inst.ActiveLeftFingerName;
            int k = active == "Ring" ? 2 : (active == "Middle" ? 1 : 0);
            Vector3 contact = _inst.GetFingerboardWorldPos(_inst.CurrentFinger01);
            float along = Vector3.Dot(contact - nut, A);
            // Hand glides smoothly along the neck between notes (like a real shift), fingertip lands exactly
            if (!_hasLeftAlong || dt <= 0f) { _leftAlongSmoothed = along; _hasLeftAlong = true; }
            else _leftAlongSmoothed = Mathf.Lerp(_leftAlongSmoothed, along, 1f - Mathf.Exp(-dt * 28f));
            Vector3 stringPt = nut + A * _leftAlongSmoothed;
            Vector3 coreAtActive = stringPt - N * StringStandoff;

            // Wrap direction around the neck consistent with left-hand anatomy (index finger towards the nut).
            // The palm's position around the neck (wrap angle) is searched every frame so the wrist stays
            // as straight as possible while the arm can fully reach (no stretching, no gap).
            Vector3 radialL = -A;
            Vector3 axisL = WrapAxis(radialL, true);
            Vector3 chestL = _avatar.TorsoWorldCenter;
            Vector3 fwdL = _avatar.transform.forward;
            Vector3 rightL = _avatar.transform.right;
            Vector3 poleLGuess = _armL.Upper.position - rightL * 0.30f - Vector3.up * 0.30f - fwdL * 0.05f;
            float bestWrap = LeftWrapDeg, bestPole = 0f, bestCost = float.MaxValue;
            for (float w = 30f; w <= 230f; w += 5f)
            {
                Quaternion r = LeftFrame(N, axisL, w, out _);
                Vector3 wr = coreAtActive - r * new Vector3(McpX[k], -(NeckCoreRadius + 0.012f), 0.094f);
                for (float pa = -75f; pa <= 75f; pa += 15f)
                {
                    Vector3 pole = SwingPole(poleLGuess, _armL.Upper.position, wr, pa);
                    Vector3 m = SolveArm(_armL, wr, pole, chestL);
                    float res = (m - wr).magnitude;
                    float bend = Vector3.Angle(m - _armL.Fore.position, r * Vector3.forward);
                    float cost = res * 2500f + bend * 1.5f + Mathf.Abs(pa) * 0.05f
                               + (_hasWrap ? Mathf.Abs(Mathf.DeltaAngle(w, _wrapSmoothed)) * 0.15f + Mathf.Abs(pa - _poleLSmoothed) * 0.10f : 0f);
                    if (cost < bestCost) { bestCost = cost; bestWrap = w; bestPole = pa; }
                }
            }
            if (!_hasWrap || dt <= 0f) { _wrapSmoothed = bestWrap; _poleLSmoothed = bestPole; _hasWrap = true; }
            else
            {
                float a = 1f - Mathf.Exp(-dt * 6f);
                _wrapSmoothed = Mathf.LerpAngle(_wrapSmoothed, bestWrap, a);
                _poleLSmoothed = Mathf.Lerp(_poleLSmoothed, bestPole, a);
            }
            float wrapDeg = _wrapSmoothed;
            Quaternion rotL = LeftFrame(N, axisL, wrapDeg, out Vector3 palmDir);

            // Cylinder (neck core) sits palmar to the proximal phalanges; active finger's MCP line over the contact
            Vector3 cylLocal = new Vector3(McpX[k], -(NeckCoreRadius + 0.012f), 0.094f);
            Vector3 wristL = coreAtActive - rotL * cylLocal;

            var tipsL = new Vector3[5];
            for (int j = 0; j < 4; j++)
            {
                Vector3 coreJ = coreAtActive + radialL * (McpX[j] - McpX[k]);
                if (j == k)
                {
                    // fingertip pad presses the string from the player's side
                    tipsL[j + 1] = coreJ + N * (StringStandoff + 0.0045f);
                }
                else
                {
                    float lift = j == 3 ? 0.026f : 0.020f;
                    float phi = wrapDeg - (j == 3 ? 50f : 28f);
                    Vector3 dir = Quaternion.AngleAxis(phi, axisL) * palmDir;
                    tipsL[j + 1] = coreJ + dir * (NeckCoreRadius + lift);
                }
            }
            {
                // Thumb rests on the neck opposite the fingers
                Vector3 coreT = coreAtActive + radialL * (0.030f - McpX[k]) - A * 0.004f;
                Vector3 dirT = Quaternion.AngleAxis(-40f, axisL) * palmDir;
                tipsL[0] = coreT + dirT * (NeckCoreRadius + 0.008f);
            }

            // ---------------- RIGHT HAND (power grip on the Gaj handle)
            Vector3 handleOffset = _bowHandleOffsetField != null ? (Vector3)_bowHandleOffsetField.GetValue(_bow) : new Vector3(0f, 0.025f, 0f);
            Vector3 handle = _bow.transform.position + _bow.transform.rotation * handleOffset;
            Vector3 B = (_bow.bowHairTip != null && _bow.bowHairFrog != null)
                ? (_bow.bowHairTip.position - _bow.bowHairFrog.position).normalized
                : _bow.transform.up;
            Vector3 radialR = B;                                        // index finger towards the bow tip
            Vector3 axisR = WrapAxis(radialR, false);
            Vector3 bodyRight = _avatar.transform.right;
            Vector3 rawDorsal = Vector3.up * 0.80f + bodyRight * 0.45f - _avatar.transform.forward * 0.15f;
            Vector3 dorsalBase = Vector3.ProjectOnPlane(rawDorsal, B).normalized;
            float gripMidX = -(McpX[1] + McpX[2]) * 0.5f;              // right hand: radial = -X
            Vector3 cylLocalR = new Vector3(gripMidX, -(BowHandleRadius + 0.012f), 0.094f);
            Vector3 poleRGuess = _armR.Upper.position + _avatar.transform.right * 0.32f - Vector3.up * 0.34f - _avatar.transform.forward * 0.10f;
            float bestRoll = 0f, bestPoleR = 0f, bestCostR = float.MaxValue;
            for (float roll = -70f; roll <= 70f; roll += 10f)
            {
                Vector3 dR = Quaternion.AngleAxis(roll, B) * dorsalBase;
                Quaternion rR = Quaternion.LookRotation(Quaternion.AngleAxis(90f, axisR) * dR, dR);
                Vector3 wr = handle - rR * cylLocalR;
                for (float pa = -60f; pa <= 60f; pa += 15f)
                {
                    Vector3 pole = SwingPole(poleRGuess, _armR.Upper.position, wr, pa);
                    Vector3 m = SolveArm(_armR, wr, pole, _avatar.TorsoWorldCenter);
                    float res = (m - wr).magnitude;
                    float bend = Vector3.Angle(m - _armR.Fore.position, rR * Vector3.forward);
                    float cost = res * 2500f + bend * 1.5f + Mathf.Abs(roll) * 0.08f + Mathf.Abs(pa) * 0.05f
                               + (_hasRightSearch ? Mathf.Abs(roll - _rollRSmoothed) * 0.12f + Mathf.Abs(pa - _poleRSmoothed) * 0.10f : 0f);
                    if (cost < bestCostR) { bestCostR = cost; bestRoll = roll; bestPoleR = pa; }
                }
            }
            if (!_hasRightSearch || dt <= 0f) { _rollRSmoothed = bestRoll; _poleRSmoothed = bestPoleR; _hasRightSearch = true; }
            else
            {
                float a = 1f - Mathf.Exp(-dt * 6f);
                _rollRSmoothed = Mathf.Lerp(_rollRSmoothed, bestRoll, a);
                _poleRSmoothed = Mathf.Lerp(_poleRSmoothed, bestPoleR, a);
            }
            Vector3 dorsalR = Quaternion.AngleAxis(_rollRSmoothed, B) * dorsalBase;
            Vector3 tangentR = Quaternion.AngleAxis(90f, axisR) * dorsalR;
            Quaternion rotR = Quaternion.LookRotation(tangentR, dorsalR);
            Vector3 wristR = handle - rotR * cylLocalR;

            var tipsR = new Vector3[5];
            for (int j = 0; j < 4; j++)
            {
                Vector3 coreJ = handle + radialR * (McpX[j] - (McpX[1] + McpX[2]) * 0.5f);
                Vector3 dir = Quaternion.AngleAxis(205f - j * 8f, axisR) * dorsalR;
                tipsR[j + 1] = coreJ + dir * (BowHandleRadius + 0.008f);
            }
            {
                // Thumb lies along the top of the handle beside the index finger (classic Gaj grip)
                Vector3 coreT = handle + radialR * (0.040f - (McpX[1] + McpX[2]) * 0.5f);
                Vector3 dirT = Quaternion.AngleAxis(20f, axisR) * dorsalR;
                tipsR[0] = coreT + dirT * (BowHandleRadius + 0.008f);
            }

            // ---------------- arms reach the wrists, then hands are mounted on the real arm ends
            Vector3 chest = _avatar.TorsoWorldCenter;
            Vector3 fwd = _avatar.transform.forward;
            Vector3 right = _avatar.transform.right;
            Vector3 poleL = SwingPole(poleLGuess, _armL.Upper.position, wristL, _poleLSmoothed);
            Vector3 poleR = SwingPole(poleRGuess, _armR.Upper.position, wristR, _poleRSmoothed);
            Vector3 mountL = SolveArm(_armL, wristL, poleL, chest);
            Vector3 mountR = SolveArm(_armR, wristR, poleR, chest);

            Vector3 shiftL = mountL - wristL;
            Vector3 shiftR = mountR - wristR;
            _lastResidualL = shiftL.magnitude;
            _lastResidualR = shiftR.magnitude;
            LastMaxResidual = Mathf.Max(_lastResidualL, _lastResidualR);

            BuildHand(_bonesL, mountL, rotL, true, Shift(tipsL, shiftL));
            BuildHand(_bonesR, mountR, rotR, false, Shift(tipsR, shiftR));

            OrientAvatarHand(_armL, rotL);
            OrientAvatarHand(_armR, rotR);

            _lastBendL = Vector3.Angle(mountL - _armL.Fore.position, rotL * Vector3.forward);
            _lastBendR = Vector3.Angle(mountR - _armR.Fore.position, rotR * Vector3.forward);

            Vector3 gaze = Vector3.Lerp(mountL, handle, 0.35f);
            PoseLegsAndHead(t, gaze, dt);

            bool hideRigHands = GetEnv("BELLA_CIAO_DEBUG_HIDE_RIG", "0") == "1";
            if (GetEnv("BELLA_CIAO_DEBUG_MARKERS", "0") == "1")
            {
                DebugMarker("dbg_mountL", mountL, Color.red);
                DebugMarker("dbg_handBoneL", _armL.Hand.position, Color.green);
                DebugMarker("dbg_elbowL", _armL.Fore.position, Color.blue);
                DebugMarker("dbg_mountR", mountR, Color.red);
                DebugMarker("dbg_handBoneR", _armR.Hand.position, Color.green);
                DebugMarker("dbg_elbowR", _armR.Fore.position, Color.blue);
                foreach (var smr in _avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!(smr.name == "Avatar_WristBangles_L" || smr.name == "Avatar_Angarkha" || smr.name == "BodyGeo" || smr.name == "Avatar_AngarkhaTrim")) continue;
                    var baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    Vector3 e = _armL.Fore.position, h = _armL.Hand.position, d = h - e;
                    float tMax = -9f; Vector3 cen = Vector3.zero; int n = 0;
                    foreach (Vector3 lv in baked.vertices)
                    {
                        Vector3 wv = smr.transform.TransformPoint(lv);
                        if ((wv - e).magnitude > 0.45f || Vector3.Dot(wv - e, d) < 0f) continue;
                        if ((wv - _armR.Hand.position).magnitude < (wv - h).magnitude) continue;
                        float tt = Vector3.Dot(wv - e, d) / d.sqrMagnitude;
                        if (tt > tMax) tMax = tt;
                        cen += wv; n++;
                    }
                    UnityEngine.Debug.Log($"{Tag} DBG mesh '{smr.name}' left-forearm verts={n} maxT={tMax:F3} (1.0 = hand bone) centroid={(n > 0 ? cen / n : Vector3.zero):F3}");
                    UnityEngine.Object.DestroyImmediate(baked);
                }
                UnityEngine.Debug.Log($"{Tag} DBG mountL={mountL:F3} handBoneL={_armL.Hand.position:F3} elbowL={_armL.Fore.position:F3} " +
                                      $"lossyScale={_armL.Hand.lossyScale:F3} foreLen={Vector3.Distance(_armL.Fore.position, _armL.Hand.position):F3}");
            }
            _leftMesh.UpdateMesh(_bonesL, !hideRigHands, _armL.Fore.position, mountL);
            _rightMesh.UpdateMesh(_bonesR, !hideRigHands, _armR.Fore.position, mountR);
        }

        private static Quaternion LeftFrame(Vector3 stringNormal, Vector3 axis, float wrapDeg, out Vector3 palmDir)
        {
            palmDir = Quaternion.AngleAxis(-wrapDeg, axis) * stringNormal;   // dorsal direction at the palm
            Vector3 distal = Quaternion.AngleAxis(90f, axis) * palmDir;     // wrapping towards the string
            return Quaternion.LookRotation(distal, palmDir);
        }

        /// <summary>Axis (+/- radial) whose positive rotation wraps fingers palmar-wards for the given hand.</summary>
        private static Vector3 WrapAxis(Vector3 radial, bool isLeft)
        {
            // localRight = Cross(dorsal, distal). Radial = +localRight (left) / -localRight (right).
            // Fingers wrap from dorsal (Y) towards distal (Z) then palmar (-Y): rotation axis maps Y -> Z.
            Vector3 localRight = isLeft ? radial : -radial;
            // For an orthonormal Unity frame, rotating Y towards Z is a rotation about +X (localRight).
            return localRight.normalized;
        }

        /// <summary>Wrist joint follows the real hand so the cuff trim / wrist skin bend with it.</summary>
        private static void OrientAvatarHand(Arm arm, Quaternion handRot)
        {
            arm.Hand.localScale = Vector3.one;
            Vector3 cur = arm.Hand.rotation * arm.HandAxisLocal;
            Vector3 want = handRot * Vector3.forward;
            arm.Hand.rotation = Quaternion.FromToRotation(cur, want) * arm.Hand.rotation;
        }

        /// <summary>Swings the elbow hint around the shoulder->wrist axis by deg.</summary>
        private static Vector3 SwingPole(Vector3 pole, Vector3 shoulder, Vector3 wrist, float deg)
        {
            Vector3 axis = wrist - shoulder;
            if (axis.sqrMagnitude < 1e-6f || Mathf.Abs(deg) < 1e-3f) return pole;
            return shoulder + Quaternion.AngleAxis(deg, axis.normalized) * (pole - shoulder);
        }

        private static void DebugMarker(string name, Vector3 pos, Color c)
        {
            GameObject go = GameObject.Find(name);
            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = name;
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                m.color = c;
                go.GetComponent<Renderer>().sharedMaterial = m;
                go.transform.localScale = Vector3.one * 0.03f;
            }
            go.transform.position = pos;
        }

        private static Vector3[] Shift(Vector3[] pts, Vector3 d)
        {
            var o = new Vector3[pts.Length];
            for (int i = 0; i < pts.Length; i++) o[i] = pts[i] + d;
            return o;
        }

        private static Vector3 SolveArm(Arm arm, Vector3 target, Vector3 pole, Vector3 chest)
        {
            arm.Upper.localRotation = arm.UpperRest;
            arm.Fore.localRotation = arm.ForeRest;
            arm.Hand.localRotation = arm.HandRest;
            arm.Hand.localPosition = arm.HandRestLocal;
            arm.Hand.localScale = Vector3.one;
            Vector3 root = arm.Upper.position;
            Vector3 toT = target - root;
            float dist = toT.magnitude;
            // live bone lengths (avatar scale changes with posture)
            float lu = Vector3.Distance(arm.Upper.position, arm.Fore.position);
            float lf = Vector3.Distance(arm.Fore.position, arm.Hand.position);
            float maxReach = (lu + lf) * 0.995f;
            float minReach = Mathf.Abs(lu - lf) + 0.03f;
            float d = Mathf.Clamp(dist, minReach, maxReach);
            Vector3 dir = dist > 1e-5f ? toT / dist : Vector3.forward;

            // keep the elbow outside the torso
            Vector3 flat = Vector3.ProjectOnPlane(pole - chest, Vector3.up);
            if (flat.magnitude < 0.24f && flat.sqrMagnitude > 1e-6f) pole += flat.normalized * (0.24f - flat.magnitude);

            float cosS = Mathf.Clamp((lu * lu + d * d - lf * lf) / (2f * lu * d), -1f, 1f);
            float sinS = Mathf.Sqrt(Mathf.Max(0f, 1f - cosS * cosS));
            Vector3 poleVec = Vector3.ProjectOnPlane(pole - root, dir);
            if (poleVec.sqrMagnitude < 1e-6f) poleVec = Vector3.ProjectOnPlane(Vector3.down, dir);
            poleVec.Normalize();
            Vector3 elbow = root + (dir * cosS + poleVec * sinS) * lu;
            Vector3 wrist = root + dir * d;

            Aim(arm.Upper, arm.Fore, elbow - root);
            Aim(arm.Fore, arm.Hand, wrist - arm.Fore.position);
            // Rigid bones: the real arm end is where the hand gets mounted
            return arm.Hand.position;
        }

        private static void Aim(Transform bone, Transform child, Vector3 desired)
        {
            Vector3 cur = child.position - bone.position;
            if (cur.sqrMagnitude < 1e-8f || desired.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(cur, desired) * bone.rotation;
        }

        private static void BuildHand(Vector3[] b, Vector3 wrist, Quaternion rot, bool isLeft, Vector3[] tipTargets)
        {
            float rs = isLeft ? 1f : -1f; // radial sign on local X
            Vector3 L(float x, float y, float z) => wrist + rot * new Vector3(x * rs, y, z);
            Vector3 dorsal = rot * Vector3.up;

            b[0] = wrist;
            b[1] = L(0f, 0f, 0.015f);

            // Four fingers (index, middle, ring, pinky)
            int[][] chains = { new[] { 6, 7, 8, 20 }, new[] { 9, 10, 11, 21 }, new[] { 12, 13, 14, 22 }, new[] { 16, 17, 18, 23 } };
            for (int f = 0; f < 4; f++)
            {
                Vector3 mcp = L(McpX[f], McpY[f], McpZ[f]);
                Vector3 straight = rot * new Vector3(rs * McpX[f] * 0.18f, 0.06f, 1f).normalized;
                SolveFinger(mcp, straight, -dorsal, PhalanxLen[f], tipTargets[f + 1], 0.75f,
                    out Vector3 pip, out Vector3 dip, out Vector3 tip);
                int[] c = chains[f];
                b[c[0]] = mcp; b[c[1]] = pip; b[c[2]] = dip; b[c[3]] = tip;
            }
            b[15] = L(-0.018f, -0.002f, 0.030f); // pinky metacarpal base

            // Thumb: trapezium -> metacarpal -> proximal -> distal -> tip
            Vector3 th0 = L(0.020f, -0.010f, 0.018f);
            Vector3 th1 = L(0.030f, -0.016f, 0.036f);
            Vector3 thumbStraight = rot * new Vector3(rs * 0.55f, -0.30f, 0.78f).normalized;
            Vector3 thumbPalmar = rot * new Vector3(-rs * 0.70f, -0.55f, 0.20f).normalized;
            SolveFinger(th1, thumbStraight, thumbPalmar, ThumbLen, tipTargets[0], 0.85f,
                out Vector3 th2, out Vector3 th3, out Vector3 thTip);
            b[2] = th0; b[3] = th1; b[4] = th2; b[5] = th3; b[19] = thTip;
        }

        /// <summary>
        /// Planar 3-joint finger IK with anatomical coupling (DIP = coupling * PIP).
        /// The finger bends in the plane spanned by its straight direction and the palmar hint.
        /// </summary>
        private static void SolveFinger(Vector3 mcp, Vector3 straight, Vector3 palmarHint, float[] len, Vector3 target, float coupling,
            out Vector3 j1, out Vector3 j2, out Vector3 tip)
        {
            Vector3 v = target - mcp;
            // Abduction: swing the finger plane towards the target (limited)
            Vector3 flexAxisDir = Vector3.ProjectOnPlane(palmarHint, straight).normalized;
            Vector3 vLat = Vector3.ProjectOnPlane(v, flexAxisDir);
            float abd = vLat.sqrMagnitude > 1e-8f
                ? Mathf.Clamp(Vector3.SignedAngle(straight, vLat, flexAxisDir), -16f, 16f)
                : 0f;
            Vector3 dx = (Quaternion.AngleAxis(abd, flexAxisDir) * straight).normalized;
            Vector3 dy = Vector3.ProjectOnPlane(flexAxisDir, dx).normalized;

            float x = Vector3.Dot(v, dx), y = Vector3.Dot(v, dy);
            float r = Mathf.Sqrt(x * x + y * y);

            // distance for a given PIP flex b (a = 0) -> monotonically decreasing in [0, 1.75]
            float bLo = 0f, bHi = 1.75f, b = 0f;
            float rMax = ChainReach(len, 0f, coupling, out _, out _);
            float rMin = ChainReach(len, bHi, coupling, out _, out _);
            if (r >= rMax) b = 0f;
            else if (r <= rMin) b = bHi;
            else
            {
                for (int it = 0; it < 24; it++)
                {
                    b = 0.5f * (bLo + bHi);
                    if (ChainReach(len, b, coupling, out _, out _) > r) bLo = b; else bHi = b;
                }
            }
            ChainReach(len, b, coupling, out float qx, out float qy);
            float a = Mathf.Atan2(y, x) - Mathf.Atan2(qy, qx);
            a = Mathf.Clamp(a, -0.45f, 1.65f); // MCP hyper-extension .. full flexion

            float t1 = a, t2 = a + b, t3 = a + b * (1f + coupling);
            j1 = mcp + (dx * Mathf.Cos(t1) + dy * Mathf.Sin(t1)) * len[0];
            j2 = j1 + (dx * Mathf.Cos(t2) + dy * Mathf.Sin(t2)) * len[1];
            tip = j2 + (dx * Mathf.Cos(t3) + dy * Mathf.Sin(t3)) * len[2];
        }

        private static float ChainReach(float[] len, float b, float coupling, out float qx, out float qy)
        {
            float t2 = b, t3 = b * (1f + coupling);
            qx = len[0] + len[1] * Mathf.Cos(t2) + len[2] * Mathf.Cos(t3);
            qy = len[1] * Mathf.Sin(t2) + len[2] * Mathf.Sin(t3);
            return Mathf.Sqrt(qx * qx + qy * qy);
        }

        public void LogDiagnostics(float t)
        {
            var sb = new StringBuilder();
            sb.Append($"{Tag} DIAG t={t:F2}s ");
            sb.Append($"residual L={_lastResidualL * 1000f:F1}mm R={_lastResidualR * 1000f:F1}mm | ");
            sb.Append($"wristBend L={_lastBendL:F0}deg R={_lastBendR:F0}deg | ");
            sb.Append($"armLen L={_armL.LenUpper:F3}+{_armL.LenFore:F3} R={_armR.LenUpper:F3}+{_armR.LenFore:F3} | ");
            sb.Append($"shoulderL={_armL.Upper.position} shoulderR={_armR.Upper.position} | ");
            sb.Append($"handL={_bonesL[0]} handR={_bonesR[0]} | finger={_inst.ActiveLeftFingerName} f01={_inst.CurrentFinger01:F3} | ");
            sb.Append($"inst pos={_inst.transform.position} fwd={_inst.transform.forward} up={_inst.transform.up} right={_inst.transform.right}");
            UnityEngine.Debug.Log(sb.ToString());
        }

        public Vector3 LeftHandCenter => (_bonesL[0] + _bonesL[9]) * 0.5f;
        public Vector3 RightHandCenter => (_bonesR[0] + _bonesR[9]) * 0.5f;
    }

    // ================================================================== cameras

    private static void PositionCamera(Camera cam, Scene s, string mode, float t, float dur)
    {
        Vector3 torso = s.Avatar.TorsoWorldCenter;
        Quaternion body = s.Avatar.TorsoWorldRotation;
        if (mode == "pov")
        {
            // First-person VR view: exactly the player's eye camera (head split hides the avatar's own head)
            cam.transform.SetPositionAndRotation(s.EyeCam.transform.position, s.EyeCam.transform.rotation);
            cam.fieldOfView = 72f;
            cam.nearClipPlane = 0.04f;
            cam.cullingMask = ~((1 << AvatarCameraRecorder.OverlayLayer) | (1 << AvatarCameraRecorder.CamRigLayer)
                                | (1 << RajasthaniAvatarController.ThirdPersonOnlyLayer));
            return;
        }
        cam.nearClipPlane = 0.03f;
        cam.cullingMask = ~((1 << AvatarCameraRecorder.OverlayLayer) | (1 << AvatarCameraRecorder.CamRigLayer));
        Vector3 pos, look;
        float fov;
        float blend = 0f;
        string next = mode;
        if (mode == "auto") mode = AutoMode(t, dur, out blend, out next);

        EvaluatePose(s, mode, torso, body, t, out pos, out look, out fov);
        if (blend > 0f && next != mode)
        {
            EvaluatePose(s, next, torso, body, t, out Vector3 p2, out Vector3 l2, out float f2);
            float sm = blend * blend * (3f - 2f * blend);
            pos = Vector3.Lerp(pos, p2, sm);
            look = Vector3.Lerp(look, l2, sm);
            fov = Mathf.Lerp(fov, f2, sm);
        }

        pos.y = Mathf.Max(pos.y, RavanhattaVRSceneBuilder.StageFloorY + 0.25f);
        cam.transform.position = pos;
        cam.transform.LookAt(look, Vector3.up);
        cam.fieldOfView = fov;
    }

    // Performance sections (3 verses): wide -> hands close-up -> three-quarter -> side -> wide
    private static readonly (float u, string mode)[] Shots =
    {
        (0.00f, "front"),
        (0.16f, "close"),
        (0.34f, "threeq"),
        (0.52f, "handL"),
        (0.62f, "side"),
        (0.78f, "close"),
        (0.90f, "front")
    };

    private static string AutoMode(float t, float dur, out float blend, out string next)
    {
        float u = Mathf.Clamp01(t / Mathf.Max(1f, dur));
        int i = 0;
        while (i + 1 < Shots.Length && u >= Shots[i + 1].u) i++;
        next = i + 1 < Shots.Length ? Shots[i + 1].mode : Shots[i].mode;
        float endSec = i + 1 < Shots.Length ? Shots[i + 1].u * dur : dur + 10f;
        const float blendSec = 1.6f;
        blend = Mathf.Clamp01((t - (endSec - blendSec)) / blendSec);
        return Shots[i].mode;
    }

    private static void EvaluatePose(Scene s, string mode, Vector3 torso, Quaternion body, float t,
        out Vector3 pos, out Vector3 look, out float fov)
    {
        Vector3 handsMid = (s.Rig.LeftHandCenter + s.Rig.RightHandCenter) * 0.5f;
        switch (mode)
        {
            case "close":
                pos = handsMid + body * new Vector3(0.30f + Mathf.Sin(t * 0.30f) * 0.03f, 0.10f, 0.72f);
                look = Vector3.Lerp(handsMid, torso, 0.25f);
                fov = 40f;
                break;
            case "threeq":
                pos = torso + body * new Vector3(0.80f + Mathf.Sin(t * 0.22f) * 0.05f, 0.12f, 1.20f);
                look = torso + Vector3.up * 0.06f;
                fov = 42f;
                break;
            case "side":
                pos = torso + body * new Vector3(1.30f, 0.20f + Mathf.Sin(t * 0.35f) * 0.02f, 0.75f);
                look = torso + Vector3.up * 0.02f + body * new Vector3(0f, 0f, 0.10f);
                fov = 40f;
                break;
            case "handL":
                pos = s.Rig.LeftHandCenter + body * new Vector3(-0.10f, 0.08f, 0.48f);
                look = s.Rig.LeftHandCenter;
                fov = 38f;
                break;
            case "handR":
                pos = s.Rig.RightHandCenter + body * new Vector3(0.20f, 0.10f, 0.45f);
                look = s.Rig.RightHandCenter;
                fov = 38f;
                break;
            case "face":
            {
                Vector3 hp = torso + Vector3.up * 0.45f;
                foreach (Renderer er in s.Avatar.GetComponentsInChildren<Renderer>())
                    if (er.enabled && er.name == "LEyeGeo") { hp = er.bounds.center + Vector3.up * -0.035f - s.Avatar.transform.right * 0.03f; break; }
                pos = hp + body * new Vector3(0.10f, 0.02f, 0.55f);
                look = hp;
                fov = 34f;
                break;
            }
            case "frontfixed":
                // Audience seat straight in front of the performer, chest height, camera locked
                pos = torso + body * new Vector3(0f, 0.14f, 1.55f);
                look = torso + Vector3.up * 0.14f;
                fov = 50f;
                break;
            case "back":
                pos = torso + body * new Vector3(0.35f, 0.45f, -0.90f);
                look = handsMid;
                fov = 45f;
                break;
            default: // front
                pos = torso + body * new Vector3(0.40f + Mathf.Sin(t * 0.25f) * 0.04f, 0.18f, 1.60f);
                look = torso + Vector3.up * 0.04f;
                fov = 46f;
                break;
        }
    }

    // ================================================================== rendering helpers

    private sealed class FfmpegPipe : IDisposable
    {
        public Process Process;
        public Stream Stdin;
        public readonly StringBuilder Stderr = new StringBuilder();
        public string OutputPath;

        public void Dispose()
        {
            if (Stdin != null) { try { Stdin.Dispose(); } catch { } Stdin = null; }
            if (Process != null) { try { Process.Dispose(); } catch { } Process = null; }
        }
    }

    private static void RenderToTexture(Camera cam, RenderTexture rt, Texture2D readTex, int width, int height)
    {
        RenderTexture prev = RenderTexture.active;
        cam.targetTexture = rt;
        RenderTexture.active = rt;
        cam.Render();
        readTex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        readTex.Apply(false, false);
        cam.targetTexture = null;
        RenderTexture.active = prev;
    }

    private static FfmpegPipe StartFfmpegPipe(string ffmpegBin, int width, int height, int fps, float durationSec,
        string videoCodecArgs, string audioWav, string outMp4)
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
        var pipe = new FfmpegPipe { OutputPath = outMp4, Process = new Process { StartInfo = psi } };
        pipe.Process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data == null) return;
            lock (pipe.Stderr) { if (pipe.Stderr.Length < 16384) pipe.Stderr.AppendLine(e.Data); }
        };
        if (!pipe.Process.Start()) throw new InvalidOperationException($"Failed to start ffmpeg ({ffmpegBin})");
        pipe.Process.BeginErrorReadLine();
        pipe.Stdin = pipe.Process.StandardInput.BaseStream;
        return pipe;
    }

    private static void FinishFfmpegPipe(FfmpegPipe pipe)
    {
        if (pipe.Stdin != null) { pipe.Stdin.Flush(); pipe.Stdin.Close(); pipe.Stdin = null; }
        pipe.Process.WaitForExit();
        if (pipe.Process.ExitCode != 0)
        {
            string err;
            lock (pipe.Stderr) err = pipe.Stderr.ToString();
            throw new InvalidOperationException($"ffmpeg exited with code {pipe.Process.ExitCode} for '{pipe.OutputPath}':\n{err}");
        }
    }

    private static string BuildVideoCodecArgs(string encoder)
    {
        switch (encoder)
        {
            case "nvenc": return "-c:v h264_nvenc -preset p5 -cq 18 -b:v 0";
            case "videotoolbox": return "-c:v h264_videotoolbox -b:v 10M";
            case "libx264": return "-c:v libx264 -preset medium -crf 17";
            default: throw new ArgumentException($"Unsupported BELLA_CIAO_ENCODER '{encoder}'. Use libx264, nvenc, or videotoolbox.");
        }
    }

    private static string ResolveFfmpegBinary()
    {
        string envPath = GetEnv("BELLA_CIAO_FFMPEG", "").Trim();
        if (!string.IsNullOrEmpty(envPath))
        {
            if (File.Exists(envPath)) return envPath;
            throw new FileNotFoundException($"BELLA_CIAO_FFMPEG points to missing file: {envPath}");
        }
        bool isWin = Application.platform == RuntimePlatform.WindowsEditor;
        string exe = isWin ? "ffmpeg.exe" : "ffmpeg";
        foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(dir)) continue;
            string c = Path.Combine(dir.Trim(), exe);
            if (File.Exists(c)) return c;
        }
        string home = Environment.GetEnvironmentVariable(isWin ? "USERPROFILE" : "HOME") ?? "";
        foreach (string fb in new[] { Path.Combine(home, ".local/bin/ffmpeg"), "/opt/homebrew/bin/ffmpeg", "/usr/local/bin/ffmpeg", "/usr/bin/ffmpeg" })
        {
            if (File.Exists(fb)) return fb;
        }
        throw new FileNotFoundException("Could not find ffmpeg in PATH. Set BELLA_CIAO_FFMPEG.");
    }

    private static Dictionary<int, string> BuildQaFrameMap(int fps, int totalFrames)
    {
        var map = new Dictionary<int, string>();
        foreach (float fr in new[] { 0.05f, 0.25f, 0.55f, 0.85f })
        {
            int frame = Mathf.Clamp(Mathf.RoundToInt(fr * (totalFrames - 1)), 0, totalFrames - 1);
            if (!map.ContainsKey(frame)) map[frame] = $"{Mathf.RoundToInt(frame / (float)fps):000}s";
        }
        return map;
    }

    private static GajBowController.SongNote[] LoadTimelineNotes(string tsvPath)
    {
        var notes = new List<GajBowController.SongNote>(200);
        foreach (string line in File.ReadAllLines(tsvPath))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            string[] c = line.Split('\t');
            if (c.Length < 5) continue;
            if (!float.TryParse(c[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float dur)) continue;
            if (!float.TryParse(c[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float hz)) continue;
            int bd = int.TryParse(c[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 1;
            notes.Add(new GajBowController.SongNote
            {
                duration = dur,
                hz = hz,
                bowDir = bd >= 0 ? 1 : -1,
                finger = string.IsNullOrEmpty(c[3]) ? "Index" : c[3],
                phraseEndGhungroo = c[4] == "1",
                lyric = c.Length >= 6 ? c[5] : "Bella Ciao"
            });
        }
        return notes.ToArray();
    }

    private static float ReadWavDurationSeconds(string wavPath)
    {
        using (var fs = new FileStream(wavPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var br = new BinaryReader(fs))
        {
            fs.Seek(12, SeekOrigin.Begin);
            int byteRate = 0, dataSize = 0;
            while (fs.Position + 8 <= fs.Length)
            {
                string id = Encoding.ASCII.GetString(br.ReadBytes(4));
                int size = br.ReadInt32();
                if (id == "fmt " && size >= 16)
                {
                    br.ReadInt16(); br.ReadInt16(); br.ReadInt32();
                    byteRate = br.ReadInt32();
                    fs.Seek(size - 12, SeekOrigin.Current);
                }
                else if (id == "data") { dataSize = size; break; }
                else fs.Seek(size + (size % 2), SeekOrigin.Current);
            }
            if (byteRate <= 0 || dataSize <= 0) throw new InvalidDataException("Could not parse WAV: " + wavPath);
            return (float)dataSize / byteRate;
        }
    }

    private static void ConfigureLightingAndPost(Vector3 eye)
    {
        GameObject coolFill = GameObject.Find("CoolFillLight");
        if (coolFill != null && coolFill.GetComponent<Light>() != null) coolFill.GetComponent<Light>().intensity = 0.06f;
        CreatePointLight("CinemaFrontFill", eye + new Vector3(0.42f, 0.55f, 1.35f), new Color(1.0f, 0.90f, 0.76f), 1.45f, 7.5f);
        CreatePointLight("CinemaFaceKey", eye + new Vector3(0.10f, 0.25f, 0.75f), new Color(1.0f, 0.86f, 0.70f), 0.55f, 2.5f);
        CreatePointLight("CinemaLeftFill", eye + new Vector3(-0.65f, 0.35f, 1.15f), new Color(0.95f, 0.86f, 0.78f), 0.65f, 6.5f);

        var vol = new GameObject("BellaCiaoCinemaVolume").AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 100f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.92f);
        bloom.intensity.Override(0.22f);
        var ca = profile.Add<ColorAdjustments>(true);
        ca.postExposure.Override(0.32f);
        ca.contrast.Override(10f);
        ca.saturation.Override(6f);
        var vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.20f);
        vig.smoothness.Override(0.40f);
        vol.sharedProfile = profile;
    }

    private static void CreatePointLight(string name, Vector3 pos, Color color, float intensity, float range)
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

    private static void ConfigureUrpCameraData(Camera cam)
    {
        var d = cam.GetComponent<UniversalAdditionalCameraData>();
        if (d == null) d = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        d.renderPostProcessing = true;
        d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        d.antialiasingQuality = AntialiasingQuality.High;
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        if (parent == null) return null;
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform f = FindDeep(parent.GetChild(i), name);
            if (f != null) return f;
        }
        return null;
    }

    private static void DestroyIfFound(GameObject go)
    {
        if (go != null) UnityEngine.Object.DestroyImmediate(go);
    }

    private static void DestroyChild(Transform parent, string name)
    {
        Transform c = parent != null ? parent.Find(name) : null;
        if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
    }

    private static string GetEnv(string key, string fallback)
    {
        string v = Environment.GetEnvironmentVariable(key);
        return string.IsNullOrEmpty(v) ? fallback : v;
    }

    private static int GetEnvInt(string key, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

    private static float GetEnvFloat(string key, float fallback) =>
        float.TryParse(Environment.GetEnvironmentVariable(key), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
}
