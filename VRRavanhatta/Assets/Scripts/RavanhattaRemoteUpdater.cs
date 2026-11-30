using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace VRRavanhatta
{
    public class RavanhattaRemoteUpdater : MonoBehaviour
    {
        [Serializable]
        public class RemoteManifest
        {
            public string version = "1.3.0";
            public float madhyaSaHz = 294.24f;
            public float mandraSaHz = 147.12f;
            public float droneLevel = 0.28f;
            public float tarabLevel = 0.24f;
            public bool useViolinSound = true;
            public bool shoulderRestMode = false;
            public float shoulderPitch = -12f;
            public float shoulderYaw = 166f;
            public float shoulderRoll = 10f;
            public bool learnModeEnabled = true;
            public int defaultStage = 1;
            public int defaultMelodyIndex = 0;
            public string apkUrl = "";
        }

        [Header("OTA Configuration")]
        public RavanhattaInstrument instrument;
        public string manifestUrl = "http://127.0.0.1:8090/manifest.json";
        public int discoveryUdpPort = 5006;
        public bool autoCheckOnStart = true;

        public string OtaStatusLabel { get; private set; } = "OTA Ready (Port 8090)";
        public string ActiveVersion { get; private set; } = "1.3.0";

        private UdpClient _discoveryUdp;
        private bool _checking;

        private void Awake()
        {
            if (instrument == null) instrument = FindAnyObjectByType<RavanhattaInstrument>();
            StartDiscoveryListener();
        }

        private void Start()
        {
            if (autoCheckOnStart)
            {
                Invoke(nameof(TriggerRemoteUpdateCheck), 2.0f);
            }
        }

        private void OnDisable()
        {
            CloseDiscoveryListener();
        }

        private void OnDestroy()
        {
            CloseDiscoveryListener();
        }

        private void Update()
        {
            PollDiscoveryBeacon();
        }

        public void TriggerRemoteUpdateCheck()
        {
            if (!_checking && gameObject.activeInHierarchy)
            {
                StartCoroutine(CheckManifestCoroutine());
            }
        }

        private void StartDiscoveryListener()
        {
            if (!Application.isPlaying || _discoveryUdp != null) return;
            try
            {
                _discoveryUdp = new UdpClient(discoveryUdpPort);
                _discoveryUdp.Client.Blocking = false;
            }
            catch
            {
                _discoveryUdp = null;
            }
        }

        private void CloseDiscoveryListener()
        {
            if (_discoveryUdp != null)
            {
                try { _discoveryUdp.Close(); } catch { }
                _discoveryUdp = null;
            }
        }

        private void PollDiscoveryBeacon()
        {
            if (_discoveryUdp == null) return;
            try
            {
                while (_discoveryUdp.Available > 0)
                {
                    IPEndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _discoveryUdp.Receive(ref ep);
                    string msg = Encoding.UTF8.GetString(data).Trim();
                    // Beacon payload format: "RAVANHATTA_OTA:http://<lan-ip>:8090/manifest.json"
                    if (msg.StartsWith("RAVANHATTA_OTA:", StringComparison.OrdinalIgnoreCase))
                    {
                        string discovered = msg.Substring("RAVANHATTA_OTA:".Length).Trim();
                        if (!string.IsNullOrEmpty(discovered))
                        {
                            manifestUrl = discovered;
                            OtaStatusLabel = $"OTA Found ({ep.Address})";
                        }
                    }
                }
            }
            catch
            {
                // Non-fatal socket polling
            }
        }

        private IEnumerator CheckManifestCoroutine()
        {
            _checking = true;
            OtaStatusLabel = "OTA Checking...";
            using (UnityWebRequest req = UnityWebRequest.Get(manifestUrl))
            {
                req.timeout = 3;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    ApplyManifestJson(req.downloadHandler.text);
                }
                else
                {
                    OtaStatusLabel = "OTA Local (Server Offline)";
                }
            }
            _checking = false;
        }

        private void ApplyManifestJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                RemoteManifest m = JsonUtility.FromJson<RemoteManifest>(json);
                if (m == null) return;

                if (instrument == null) instrument = FindAnyObjectByType<RavanhattaInstrument>();
                if (instrument != null)
                {
                    bool soundChanged = instrument.useViolinSound != m.useViolinSound;
                    instrument.madhyaSaHz = Mathf.Clamp(m.madhyaSaHz, 200f, 440f);
                    instrument.mandraSaHz = Mathf.Clamp(m.mandraSaHz, 100f, 220f);
                    instrument.droneLevel = Mathf.Clamp01(m.droneLevel);
                    instrument.tarabLevel = Mathf.Clamp01(m.tarabLevel);
                    instrument.shoulderBaseEuler = new Vector3(m.shoulderPitch, m.shoulderYaw, m.shoulderRoll);
                    if (soundChanged)
                    {
                        instrument.ToggleSoundBank();
                    }
                    if (instrument.shoulderRestMode != m.shoulderRestMode)
                    {
                        instrument.SetShoulderRestMode(m.shoulderRestMode);
                    }
                }

                var learn = FindAnyObjectByType<RavanhattaLearnController>();
                if (learn != null)
                {
                    learn.SetLearnModeEnabled(m.learnModeEnabled);
                    int clampedStage = Mathf.Clamp(m.defaultStage, 1, 4);
                    learn.SetStage((LearnStage)clampedStage);
                    if (m.defaultMelodyIndex >= 0)
                    {
                        var bow = FindAnyObjectByType<GajBowController>();
                        if (bow != null) bow.SelectMelody(m.defaultMelodyIndex);
                    }
                }

                bool newApkAvailable = !string.IsNullOrEmpty(m.apkUrl) && m.version != ActiveVersion;
                ActiveVersion = m.version;
                OtaStatusLabel = newApkAvailable ? $"OTA v{m.version} APK Ready" : $"OTA Synced v{m.version}";

                if (newApkAvailable && Application.platform == RuntimePlatform.Android)
                {
                    StartCoroutine(DownloadAndInstallQuestApk(m.apkUrl));
                }
            }
            catch
            {
                OtaStatusLabel = "OTA Parse Error";
            }
        }

        public IEnumerator DownloadAndInstallQuestApk(string apkUrl)
        {
            if (string.IsNullOrEmpty(apkUrl)) yield break;
            OtaStatusLabel = "OTA Downloading APK...";
            string dstPath = Path.Combine(Application.persistentDataPath, "VRRavanhatta-Update.apk");
            using (UnityWebRequest req = UnityWebRequest.Get(apkUrl))
            {
                req.downloadHandler = new DownloadHandlerFile(dstPath);
                req.timeout = 60;
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    OtaStatusLabel = "OTA APK Download Failed";
                    yield break;
                }
            }

            OtaStatusLabel = "OTA APK Downloaded";
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var fileObj = new AndroidJavaObject("java.io.File", dstPath))
                using (var uriClass = new AndroidJavaClass("android.net.Uri"))
                using (var uri = uriClass.CallStatic<AndroidJavaObject>("fromFile", fileObj))
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.content.Intent.ACTION_VIEW"))
                {
                    intent.Call<AndroidJavaObject>("setDataAndType", uri, "application/vnd.android.package-archive");
                    intent.Call<AndroidJavaObject>("addFlags", 0x10000000 | 0x00000001);
                    activity.Call("startActivity", intent);
                }
            }
            catch
            {
                OtaStatusLabel = "OTA Install Prompt Skipped";
            }
#endif
        }
    }
}
