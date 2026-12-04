---
type: component
layer: build-ota
color: "#4361EE"
source_files:
  - VRRavanhatta/Assets/Editor/QuestHandTrackingManifestPostProcessor.cs
language: C#
tags:
  - layer/build-ota
  - component/unity-editor
up: "[[MOC - Quest Build & OTA]]"
---

# QuestHandTrackingManifestPostProcessor

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Editor/QuestHandTrackingManifestPostProcessor.cs` (117 lines) implements `IPostGenerateGradleAndroidProject` (`callbackOrder = 10050`) to inject Meta Quest optical hand-tracking permissions and cap Gradle memory for 8GB Mac hosts.

## Injected AndroidManifest & Gradle Rules

- `InjectHandTrackingManifestEntries(string manifestPath)` — Upserts into `src/main/AndroidManifest.xml`:
  - `com.oculus.permission.HAND_TRACKING`
  - `oculus.software.handtracking`
  - `com.oculus.handtracking.frequency` (V2 high-frequency tracking)
  - `com.oculus.handtracking.version`
  - `com.oculus.handtracking.optimize_for_microgestures`
- `ApplyLowMemoryGradleProperties(string unityLibraryPath)` — Rewrites `gradle.properties` to `-Xmx2048M`, `org.gradle.parallel=false`, `org.gradle.workers.max=2`, and `org.gradle.daemon=false`.

## Graph Connections

- **Domain MOC**: [[MOC - Quest Build & OTA]]
- **Used By**: [[BuildQuestAPKBatch]]
- **Related Flows**: [[End-to-End Content & Release Pipeline]]
