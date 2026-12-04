---
type: component
layer: instrument
color: "#FF595E"
source_files:
  - VRRavanhatta/Assets/Scripts/RavanhattaInstrument.cs
language: C#
tags:
  - layer/instrument
  - component/unity-runtime
up: "[[MOC - Core Instrument & Physics]]"
---

# RavanhattaInstrument

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Scripts/RavanhattaInstrument.cs` (~2,005 lines) models the physical Ravanhatta instrument: geometry anchors (`bridgePoint`, `nutPoint`, `baajStringTransform`, `jodaStringTransform`), a 13-swara shruti/navarasa scale anchored at `Sa = 147.12 Hz` (Mandra) / `294.24 Hz` (Madhya), audio synthesis/sample playback, sympathetic *tarab* wave ribbons, seated/shoulder/pedestal positioning, and optional UDP gyroscope streaming.

## Key Types & Configuration

- `SwaraEntry` (`swara`, `shruti`, `navarasa`, `frequencyHz`, `normalizedPos`): Maps 13 chromatic positions (`Sa` `147.12 Hz` through `Sa'` `294.24 Hz`) with traditional *shruti* and *navarasa* metadata.
- `SampleBankEntry` (`displayName`, `resourceName`, `baseHz`, `loopClip`): Loaded from `Resources/BhopaRavanhattaAudio/` (default `"Bhopa Ravanhatta"`, initial clip `"Bhopa_Fs3_Ga_184Hz"`) or `Resources/RavanhattaAudio/` (`"Ravanahatha Raw"`).
- `TarabRibbonData`: Stores `LineRenderer` (`TarabWaveStrand_{i}`) geometry for sympathetic resonance strings (`String_Tarab_{i}`).
- **Audio Calibration**: `useViolinSound` (default `true`, selecting `BhopaRavanhattaAudio`), `masterVolume` (`0.9f`), `droneLevel` (`0.24f`), `tarabLevel` (`0.28f`), `_baajFilter` (`3200f` Hz, `Q = 1.05f`), and soft Option 1 Bhopa horsehair micro-grain.
- **Hold Modes & External Gyro**: `shoulderRestMode`, `DefaultShoulderLocalOffset` (`(-0.08, -0.35, 0.38)`), `shoulderBaseEuler` (`(-12, 166, 10)`), `gyroUdpPort = 5005` via `System.Net.Sockets.UdpClient`.

## Responsibilities

1. **Swara & Shruti Resolution**: `BuildSwaraScale()` populates the 13-swara chromatic table (`AddSwara(...)`), computing `CurrentFinger01` (`0.32f` initial) and optional swara quantization (`quantizeToSwara`).
2. **Audio Playback & Sympathetic Resonance**: Loads `Bhopa_Drone_SaPa_147Hz` (`_droneSource`) and `Bhopa_Tarab_Shimmer_294Hz` (`_tarabSource`, with `Bhopa_D3_Sa_147Hz` / `Bhopa_D4_Sa_294Hz` fallbacks), driving the *baaj* bowed voice, touch pluck envelope (`_touchPluckEnvelope`), and visual *tarab* ribbon oscillations.
3. **Interactive Ergonomics & Gizmos**: Manages seated anchor (`SeatedAnchorEye`, `SeatedAnchorYaw`), direct shoulder-rest placement (`viewerEyePos + viewerYawRot * shoulderLocalOffset`) vs pedestal pose (`ToggleShoulderRestMode()`, `SetShoulderRestMode()`, `RecenterSeatedAnchor()`), finger contact ring, rosin sparkle glow, and 3D move-handle orb/axis rods.
4. **External Gyroscope Bridge**: Listens on UDP port `5005` (`_gyroUdp`) for external orientation packets when `useExternalGyroscope` is enabled.

## Graph Connections

- **Domain MOC**: [[MOC - Core Instrument & Physics]]
- **Depends On**: [[RavanhattaPhysicsSolver]], [[Violin & Ravanhatta Audio Banks]], [[3D Models, Prefabs & Stage Art]]
- **Used By**: [[GajBowController]], [[RavanhattaVRSceneBuilder]], [[RavanhattaLearnController]], [[RavanhattaRhythmHighway]], [[RajasthaniAvatarController]], [[AvatarCameraRecorder]], [[RavanhattaRemoteUpdater]]
- **Related Flows**: [[Audio Synthesis & Swara Architecture]], [[VR Runtime Frame Loop]], [[Network & IPC Protocols]]
