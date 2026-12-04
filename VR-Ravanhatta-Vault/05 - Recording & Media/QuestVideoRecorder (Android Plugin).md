---
type: component
layer: recording
color: "#F72585"
source_files:
  - VRRavanhatta/Assets/Plugins/Android/QuestVideoRecorder.java
language: Java
tags:
  - layer/recording
  - component/android-native
up: "[[MOC - Recording & Media]]"
---

# QuestVideoRecorder (Android Plugin)

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Plugins/Android/QuestVideoRecorder.java` (370 lines, package `com.ravanhattavr.recorder`) is an Android native plugin that encodes RGBA frames from Unity into hardware-accelerated H.264 MP4 videos (`video/avc`) saved directly into the Meta Quest Gallery (`DCIM/Camera`).

## Native Architecture

- **Zero-GC Ring Pool**: Allocates `SLOT_COUNT = 3` direct `ByteBuffer` slots (`mSlotBuffers`) synchronized via `ArrayBlockingQueue` (`mFreeSlots`, `mPendingSlots`). Unity writes pixel data directly to native memory (`IntPtr`) with zero `byte[]` or JNI array marshalling.
- **Hardware Surface Encoding**: Uses `MediaCodec` (`960x544 @ 24fps`, `COLOR_FormatSurface`) fed via `Surface.lockHardwareCanvas()` from a reusable `Bitmap` (`mFrameBitmap`).
- **Gallery Output**: Streams encoded NAL units through `MediaMuxer` into Android `MediaStore` (`DCIM/Camera`) with fallback file output and `MediaScannerConnection` indexing.

## Graph Connections

- **Domain MOC**: [[MOC - Recording & Media]]
- **Used By**: [[AvatarCameraRecorder]]
- **Related Flows**: [[Network & IPC Protocols]], [[End-to-End Content & Release Pipeline]]
