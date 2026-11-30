using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using VRRavanhatta;

public static class TriggerAndVerifyPlayMode
{
    public static async Task<string> Run()
    {
        if (!EditorApplication.isPlaying)
        {
            return "{\"error\":\"Not in Play Mode\"}";
        }

        int startFrame = Time.frameCount;
        await Task.Yield();
        while (Time.frameCount < startFrame + 3)
        {
            await Task.Yield();
        }

        var inst = Object.FindAnyObjectByType<RavanhattaInstrument>();
        var bow = Object.FindAnyObjectByType<GajBowController>();
        var learn = Object.FindAnyObjectByType<RavanhattaLearnController>();
        if (inst == null || bow == null || learn == null)
        {
            return $"{{\"error\":\"Missing components: inst={inst != null}, bow={bow != null}, learn={learn != null}\"}}";
        }

        // Verify 12-song library + cycling all 4 stages & Beethoven pieces
        int songCount = RavanhattaSongLibrary.Count;
        learn.SetStage(LearnStage.Stage1_PostureAndBow);
        learn.SetStage(LearnStage.Stage2_SwaraStopping);
        learn.SetStage(LearnStage.Stage3_RajasthaniTechniques);
        learn.SelectSong(1); // Beethoven - Fur Elise
        string furEliseTitle = bow.CurrentMelody != null ? bow.CurrentMelody.title : "";
        learn.SelectSong(0); // Beethoven - Ode to Joy
        string odeToJoyTitle = bow.CurrentMelody != null ? bow.CurrentMelody.title : "";
        learn.ApplyDeterministicLearnStateForRender(LearnStage.Stage4_SongMastery, 0, SongPracticePhase.WaitForMe, 2.5f);

        // Verify wrist zero calibration, hold mode toggle & bare-hands-only mode toggle
        bow.CalibrateTapedWristZero();
        bool startHold = inst.shoulderRestMode;
        inst.ToggleShoulderRestMode();
        inst.ToggleShoulderRestMode();
        bool holdToggledClean = inst.shoulderRestMode == startHold;

        bow.SetVRInputMode(VRInputMode.BareHandsOnly);
        bool bareHandsSet = bow.vrInputMode == VRInputMode.BareHandsOnly && bow.IsBareHandsActive;
        bow.SetVRInputMode(VRInputMode.Auto);
        bool bareHandsRestored = bow.vrInputMode == VRInputMode.Auto && !bow.IsBareHandsActive;
        bool bareHandsModeOk = bareHandsSet && bareHandsRestored;

        inst.TriggerTestBowStroke(4, 25.0f);
        bow.TriggerGhungroo(0.85f);

        int afterFrame = Time.frameCount;
        while (Time.frameCount < afterFrame + 4)
        {
            await Task.Yield();
        }

        string rightPinchStr = bow.RightPinchStrength01.ToString("F2");
        return $"{{\"playing\":true,\"frame\":{Time.frameCount},\"learnEnabled\":{learn.LearnModeEnabled.ToString().ToLower()},\"touchPadCount\":{learn.TouchPadCount},\"calibrated\":{(bow.IsTapedWristCalibrated && inst.IsWristGyroCalibrated).ToString().ToLower()},\"holdToggleOk\":{holdToggledClean.ToString().ToLower()},\"bareHandsModeOk\":{bareHandsModeOk.ToString().ToLower()},\"learnStage\":\"{learn.CurrentStage}\",\"songCount\":{songCount},\"beethoven0\":\"{odeToJoyTitle}\",\"beethoven1\":\"{furEliseTitle}\",\"targetHz\":{learn.TargetFrequencyHz:F2},\"swara\":\"{inst.CurrentSwaraName}\",\"hz\":{inst.CurrentFrequencyHz:F2},\"bowSpeed\":{inst.CurrentBowSpeed:F2},\"soundBank\":\"{inst.SoundBankModeLabel}\",\"loadedSamples\":{inst.LoadedSampleCount},\"trackingMode\":\"{bow.TrackingModeLabel}\",\"rightPinch\":{rightPinchStr}}}";
    }
}
