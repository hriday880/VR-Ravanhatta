---
type: moc
layer: recording
color: "#F72585"
tags:
  - layer/recording
  - moc/domain
up: "[[VR Ravanhatta Architecture]]"
---

# MOC - Recording & Media

> [!abstract] Domain Overview
> The **Recording & Media** layer provides a zero-GC 3rd-person studio camera inside VR ("Record Yourself" mode), a live spatial preview monitor, and hardware-accelerated H.264 MP4 recording directly to Meta Quest's `DCIM/Camera` gallery.

## Components in This Cluster

- [[AvatarCameraRecorder]] — `[DefaultExecutionOrder(500)]` studio camera supporting 5 camera angles (`Off`, `FrontThreeQuarter`, `CloseUp`, `SideStage`, `Orbit`), layer-30 overlay culling, 15fps VR preview monitor, and 960x544 @ 24fps async GPU capture.
- [[QuestVideoRecorder (Android Plugin)]] — Native Java Android plugin (`com.ravanhattavr.recorder.QuestVideoRecorder`) bridging Unity's `IntPtr` pixel buffers via a 3-slot `DirectByteBuffer` ring pool into Android `MediaCodec` + `MediaMuxer`.

## Cluster Interactions

```mermaid
flowchart LR
    AV["[[RajasthaniAvatarController]]"] --> ACR["[[AvatarCameraRecorder]]"]
    LC["[[RavanhattaLearnController]]"] --> ACR
    ACR -- "JNI IntPtr 3-slot DirectByteBuffer" --> QVR["[[QuestVideoRecorder (Android Plugin)]]"]
```

## Graph Connections

- **Hub**: [[VR Ravanhatta Architecture]]
- **Related Flows**: [[VR Runtime Frame Loop]], [[Network & IPC Protocols]]
