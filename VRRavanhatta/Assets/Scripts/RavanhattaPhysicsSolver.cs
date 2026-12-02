using UnityEngine;

namespace VRRavanhatta
{
    /// <summary>
    /// Analytic + Unity collider physics guard that prevents interpenetration glitches between
    /// the Ravanhatta resonator/neck, Gaj bow hair/stick, player hands, avatar torso/elbows,
    /// and the Rajasthani Takht stage floor.
    /// </summary>
    public class RavanhattaPhysicsSolver : MonoBehaviour
    {
        public void ConfigureStageAndInstrumentPhysics(RavanhattaInstrument inst, GajBowController bow)
        {
            GameObject takht = GameObject.Find("ElevatedTakhtStage");
            if (takht != null && takht.GetComponent<Collider>() == null)
            {
                takht.AddComponent<BoxCollider>();
            }

            if (inst != null)
            {
                Rigidbody rb = inst.GetComponent<Rigidbody>();
                if (rb == null) rb = inst.gameObject.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;

                Transform katori = FindChildContains(inst.transform, "Katori");
                if (katori != null && katori.GetComponent<SphereCollider>() == null)
                {
                    var sc = katori.gameObject.AddComponent<SphereCollider>();
                    sc.radius = 0.082f;
                }
                Transform dandi = FindChildContains(inst.transform, "Dandi_Neck");
                if (dandi != null && dandi.GetComponent<CapsuleCollider>() == null)
                {
                    var cc = dandi.gameObject.AddComponent<CapsuleCollider>();
                    cc.radius = 0.020f;
                }
            }

            if (bow != null)
            {
                Rigidbody rb = bow.GetComponent<Rigidbody>();
                if (rb == null) rb = bow.gameObject.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;

                Transform stick = FindChildContains(bow.transform, "Gaj_Stick");
                if (stick != null && stick.GetComponent<CapsuleCollider>() == null)
                {
                    var cc = stick.gameObject.AddComponent<CapsuleCollider>();
                    cc.radius = 0.011f;
                }
            }
        }

        private static Transform FindChildContains(Transform root, string substr)
        {
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.IndexOf(substr, System.StringComparison.OrdinalIgnoreCase) >= 0) return t;
            }
            return null;
        }

        public static Vector3 ClosestPointOnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float sq = ab.sqrMagnitude;
            if (sq < 1e-6f) return a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / sq);
            return a + ab * t;
        }

        public static void ResolveBowPose(
            RavanhattaInstrument inst,
            Vector3 rawPos,
            Quaternion rawRot,
            Vector3 frogOffset,
            Vector3 tipOffset,
            out Vector3 resolvedPos)
        {
            resolvedPos = rawPos;
            if (inst == null) return;

            Vector3 faceNormal = inst.transform.forward;
            if (Camera.main != null && Vector3.Dot(faceNormal, Camera.main.transform.position - inst.transform.position) < 0f)
            {
                faceNormal = -faceNormal;
            }

            Vector3 candFrog = resolvedPos + rawRot * frogOffset;
            Vector3 candTip = resolvedPos + rawRot * tipOffset;
            Vector3 stickMid = Vector3.Lerp(candFrog, candTip, 0.5f) - (rawRot * Vector3.right) * 0.042f;

            // 1. Keep bow hair & stick outside Katori coconut body sphere (allowing clean string/bridge contact on front side)
            Vector3 bridgePos = inst.bridgePoint != null ? inst.bridgePoint.position : inst.transform.position;
            Vector3 katoriCenter = bridgePos - faceNormal * 0.068f - inst.transform.up * 0.012f;
            const float katoriRadius = 0.076f;

            Vector3 hairClosest = ClosestPointOnSegment(candFrog, candTip, katoriCenter);
            Vector3 diffK = hairClosest - katoriCenter;
            float distK = diffK.magnitude;
            if (distK < katoriRadius)
            {
                Vector3 pushDir = distK > 1e-4f ? (diffK / distK) : faceNormal;
                if (Vector3.Dot(pushDir, faceNormal) > -0.15f) pushDir = (pushDir + faceNormal * 0.65f).normalized;
                resolvedPos += pushDir * (katoriRadius - distK);
                candFrog = resolvedPos + rawRot * frogOffset;
                candTip = resolvedPos + rawRot * tipOffset;
                stickMid = Vector3.Lerp(candFrog, candTip, 0.5f) - (rawRot * Vector3.right) * 0.042f;
            }

            Vector3 diffStickK = stickMid - katoriCenter;
            float distStickK = diffStickK.magnitude;
            if (distStickK < katoriRadius)
            {
                Vector3 pushDir = distStickK > 1e-4f ? (diffStickK / distStickK) : faceNormal;
                resolvedPos += pushDir * (katoriRadius - distStickK);
                candFrog = resolvedPos + rawRot * frogOffset;
                candTip = resolvedPos + rawRot * tipOffset;
            }

            // 2. Keep bow stick/hair out of solid Dandi neck shaft
            Vector3 nutPos = inst.nutPoint != null
                ? inst.nutPoint.position
                : inst.GetFingerboardWorldPos(0f);
            Vector3 neckCoreStart = nutPos - faceNormal * 0.015f;
            Vector3 neckCoreEnd = bridgePos - faceNormal * 0.015f;
            const float neckRadius = 0.019f;

            Vector3 bowClosestOnBow = ClosestPointOnSegment(candFrog, candTip, (neckCoreStart + neckCoreEnd) * 0.5f);
            Vector3 neckClosest = ClosestPointOnSegment(neckCoreStart, neckCoreEnd, bowClosestOnBow);
            Vector3 diffN = bowClosestOnBow - neckClosest;
            float distN = diffN.magnitude;
            if (distN < neckRadius)
            {
                Vector3 pushDir = distN > 1e-4f ? (diffN / distN) : faceNormal;
                if (Vector3.Dot(pushDir, faceNormal) < 0f) pushDir = faceNormal;
                resolvedPos += pushDir * (neckRadius - distN);
                candFrog = resolvedPos + rawRot * frogOffset;
                candTip = resolvedPos + rawRot * tipOffset;
            }

            // 3. Stage floor barrier so Gaj bow never sinks into Takht rug
            float minBowY = RavanhattaVRSceneBuilder.StageFloorY + 0.025f;
            float lowestPoint = Mathf.Min(candFrog.y, candTip.y);
            if (lowestPoint < minBowY)
            {
                resolvedPos.y += (minBowY - lowestPoint);
            }
        }

        public static void ResolveInstrumentPosition(
            Vector3 rawWorldPos,
            Vector3 playerEyePos,
            Quaternion playerYaw,
            out Vector3 resolvedPos)
        {
            resolvedPos = rawWorldPos;

            // Keep instrument above the Rajasthani Takht floor
            float minInstY = RavanhattaVRSceneBuilder.StageFloorY + 0.09f;
            if (resolvedPos.y < minInstY)
            {
                resolvedPos.y = minInstY;
            }

            // Keep Katori resonator clear of player's chest cylinder
            Vector3 chestCenter = playerEyePos + playerYaw * new Vector3(0f, -0.34f, -0.14f);
            Vector2 dXZ = new Vector2(resolvedPos.x - chestCenter.x, resolvedPos.z - chestCenter.z);
            float distXZ = dXZ.magnitude;
            const float minChestDist = 0.19f;
            if (distXZ < minChestDist)
            {
                Vector3 fwd = playerYaw * Vector3.forward;
                Vector2 push = distXZ > 1e-3f ? (dXZ / distXZ) : new Vector2(fwd.x, fwd.z).normalized;
                resolvedPos.x = chestCenter.x + push.x * minChestDist;
                resolvedPos.z = chestCenter.z + push.y * minChestDist;
            }
        }

        public static Vector3 ResolveFingerAgainstDandi(RavanhattaInstrument inst, Vector3 rawPoint, float clearanceRadius)
        {
            if (inst == null || inst.nutPoint == null || inst.bridgePoint == null) return rawPoint;
            Vector3 faceNormal = inst.transform.forward;
            if (Camera.main != null && Vector3.Dot(faceNormal, Camera.main.transform.position - inst.transform.position) < 0f)
            {
                faceNormal = -faceNormal;
            }
            Vector3 a = inst.nutPoint.position - faceNormal * 0.015f;
            Vector3 b = inst.bridgePoint.position - faceNormal * 0.015f;
            Vector3 closest = ClosestPointOnSegment(a, b, rawPoint);
            Vector3 delta = rawPoint - closest;
            float d = delta.magnitude;
            float minDist = 0.015f + clearanceRadius;
            if (d < minDist)
            {
                Vector3 dir = d > 1e-4f ? (delta / d) : faceNormal;
                return closest + dir * minDist;
            }
            return rawPoint;
        }

        public static Vector3 ResolvePalmAgainstKatori(RavanhattaInstrument inst, Vector3 rawPoint, float clearanceRadius)
        {
            if (inst == null || inst.bridgePoint == null) return rawPoint;
            Vector3 faceNormal = inst.transform.forward;
            if (Camera.main != null && Vector3.Dot(faceNormal, Camera.main.transform.position - inst.transform.position) < 0f)
            {
                faceNormal = -faceNormal;
            }
            Vector3 katoriCenter = inst.bridgePoint.position - faceNormal * 0.068f - inst.transform.up * 0.012f;
            Vector3 delta = rawPoint - katoriCenter;
            float d = delta.magnitude;
            float minDist = 0.072f + clearanceRadius;
            if (d < minDist)
            {
                Vector3 dir = d > 1e-4f ? (delta / d) : faceNormal;
                return katoriCenter + dir * minDist;
            }
            return rawPoint;
        }

        public static Vector3 ResolveElbowOutsideTorso(Vector3 torsoCenter, float torsoRadius, Vector3 rawPole)
        {
            Vector2 d = new Vector2(rawPole.x - torsoCenter.x, rawPole.z - torsoCenter.z);
            float len = d.magnitude;
            if (len < torsoRadius)
            {
                Vector2 dir = len > 1e-4f ? (d / len) : Vector2.right;
                rawPole.x = torsoCenter.x + dir.x * torsoRadius;
                rawPole.z = torsoCenter.z + dir.y * torsoRadius;
            }
            return rawPole;
        }

        private static readonly int[][] HandChains =
        {
            new[] { 0, 2, 3, 4, 5, 19 },
            new[] { 0, 6, 7, 8, 20 },
            new[] { 0, 9, 10, 11, 21 },
            new[] { 0, 12, 13, 14, 22 },
            new[] { 0, 15, 16, 17, 18, 23 }
        };

        private static readonly float[] JointFleshRadii =
        {
            0.0160f, 0.0155f, // 0:Wrist, 1:Palm
            0.0125f, 0.0110f, 0.0098f, 0.0085f, // 2..5: Thumb
            0.0112f, 0.0095f, 0.0084f, // 6..8: Index
            0.0114f, 0.0096f, 0.0085f, // 9..11: Middle
            0.0108f, 0.0092f, 0.0082f, // 12..14: Ring
            0.0110f, 0.0105f, 0.0090f, 0.0080f, // 15..18: Pinky
            0.0074f, 0.0070f, 0.0072f, 0.0068f, 0.0064f // 19..23: Fingertips
        };

        private static readonly int[] PalmCoreIndices = { 0, 1, 6, 9, 12, 16 };
        private static readonly float[] ScratchSegLens = new float[6];

        private static void GetInstrumentPrimitives(
            RavanhattaInstrument inst,
            out Vector3 faceNormal,
            out Vector3 neckAxisUp,
            out Vector3 neckBot,
            out Vector3 neckTop,
            out Vector3 katoriCenter)
        {
            faceNormal = inst.transform.forward;
            if (Camera.main != null && Vector3.Dot(faceNormal, Camera.main.transform.position - inst.transform.position) < 0f)
            {
                faceNormal = -faceNormal;
            }
            faceNormal.Normalize();

            Vector3 nutPos = inst.nutPoint != null ? inst.nutPoint.position : inst.GetFingerboardWorldPos(0f);
            Vector3 bridgePos = inst.bridgePoint != null ? inst.bridgePoint.position : inst.transform.position;
            Vector3 upDelta = nutPos - bridgePos;
            neckAxisUp = upDelta.sqrMagnitude > 1e-6f ? upDelta.normalized : inst.transform.up.normalized;

            // Bamboo Dandi shaft + peghead capsule & Katori coconut body sphere
            neckBot = bridgePos - neckAxisUp * 0.05f - faceNormal * 0.017f;
            neckTop = nutPos + neckAxisUp * 0.16f - faceNormal * 0.017f;
            katoriCenter = bridgePos - faceNormal * 0.068f - neckAxisUp * 0.015f;
        }

        private static Vector3 ComputeRequiredPushOut(
            Vector3 pt,
            float ptRadius,
            Vector3 neckBot,
            Vector3 neckTop,
            Vector3 neckAxisUp,
            Vector3 katoriCenter,
            Vector3 faceNormal,
            Vector3 approachSideDir)
        {
            const float dandiRadius = 0.0195f;
            const float katoriRadius = 0.080f;

            Vector3 outPt = pt;

            // 1. Dandi neck capsule
            Vector3 closestNeck = ClosestPointOnSegment(neckBot, neckTop, outPt);
            Vector3 diffN = outPt - closestNeck;
            float distN = diffN.magnitude;
            float minDistN = dandiRadius + ptRadius;
            if (distN < minDistN)
            {
                Vector3 dirN = distN > 1e-4f ? (diffN / distN) : approachSideDir;
                if (Vector3.Dot(dirN, approachSideDir) < -0.35f)
                {
                    // Bias perpendicular to neckAxisUp along approachSideDir to avoid snapping through to far side
                    Vector3 radialApp = Vector3.ProjectOnPlane(approachSideDir, neckAxisUp);
                    if (radialApp.sqrMagnitude > 1e-4f) dirN = Vector3.Slerp(dirN, radialApp.normalized, 0.72f).normalized;
                }
                outPt = closestNeck + dirN * minDistN;
            }

            // 2. Katori coconut resonator sphere
            Vector3 diffK = outPt - katoriCenter;
            float distK = diffK.magnitude;
            float minDistK = katoriRadius + ptRadius;
            if (distK < minDistK)
            {
                Vector3 dirK = distK > 1e-4f ? (diffK / distK) : faceNormal;
                outPt = katoriCenter + dirK * minDistK;
            }

            // 3. Stage floor barrier
            float minY = RavanhattaVRSceneBuilder.StageFloorY + ptRadius;
            if (outPt.y < minY)
            {
                outPt.y = minY;
            }

            return outPt - pt;
        }

        /// <summary>
        /// Two-pass articulated hand-vs-instrument solver:
        /// 1) Rigidly pushes the wrist/palm outside the Dandi, Katori, and stage floor.
        /// 2) Iteratively wraps each finger chain while preserving anatomical bone lengths
        ///    and clamping phalanx midpoints so fingers curve around the neck cleanly.
        /// 3) Applies exponential temporal damping + outward safety clamp (zero GC).
        /// </summary>
        public static void ResolveHandSkeletonAgainstInstrument(
            RavanhattaInstrument inst,
            Vector3[] rawBones,
            Vector3[] outResolvedBones,
            Vector3[] smoothedBones,
            ref bool hasSmoothedInit,
            bool isLeftHand,
            float deltaTime)
        {
            if (rawBones == null || outResolvedBones == null || rawBones.Length < 24 || outResolvedBones.Length < 24)
            {
                return;
            }

            for (int i = 0; i < 24; i++)
            {
                outResolvedBones[i] = rawBones[i];
            }

            if (inst == null)
            {
                if (smoothedBones != null && smoothedBones.Length >= 24)
                {
                    for (int i = 0; i < 24; i++) smoothedBones[i] = rawBones[i];
                    hasSmoothedInit = true;
                }
                return;
            }

            GetInstrumentPrimitives(
                inst,
                out Vector3 faceNormal,
                out Vector3 neckAxisUp,
                out Vector3 neckBot,
                out Vector3 neckTop,
                out Vector3 katoriCenter);

            Vector3 wristPos = outResolvedBones[0];
            Vector3 neckAtWrist = ClosestPointOnSegment(neckBot, neckTop, wristPos);
            Vector3 wristRadial = Vector3.ProjectOnPlane(wristPos - neckAtWrist, neckAxisUp);
            Vector3 defaultApproach = isLeftHand
                ? (inst.transform.right + faceNormal * 0.45f).normalized
                : (-inst.transform.right + faceNormal * 0.45f).normalized;
            Vector3 approachSideDir = wristRadial.sqrMagnitude > 0.00025f ? wristRadial.normalized : defaultApproach;

            // Pass 1: Rigid palm/wrist core push-out across wrist, palm base, 4 MCP knuckles, and palm center
            Vector3 maxPush = Vector3.zero;
            float maxPushMagSq = 0f;
            for (int p = 0; p < PalmCoreIndices.Length; p++)
            {
                int idx = PalmCoreIndices[p];
                Vector3 push = ComputeRequiredPushOut(
                    outResolvedBones[idx], JointFleshRadii[idx],
                    neckBot, neckTop, neckAxisUp, katoriCenter, faceNormal, approachSideDir);
                float sq = push.sqrMagnitude;
                if (sq > maxPushMagSq)
                {
                    maxPushMagSq = sq;
                    maxPush = push;
                }
            }
            Vector3 palmMid = (outResolvedBones[0] + outResolvedBones[6] + outResolvedBones[9] + outResolvedBones[12] + outResolvedBones[16]) * 0.2f;
            Vector3 midPush = ComputeRequiredPushOut(
                palmMid, 0.0175f,
                neckBot, neckTop, neckAxisUp, katoriCenter, faceNormal, approachSideDir);
            if (midPush.sqrMagnitude > maxPushMagSq)
            {
                maxPush = midPush;
            }

            if (maxPush.sqrMagnitude > 1e-9f)
            {
                for (int i = 0; i < 24; i++)
                {
                    outResolvedBones[i] += maxPush;
                }
            }

            // Pass 2: 2-iteration articulated finger chain wrap preserving anatomical segment lengths
            for (int c = 0; c < HandChains.Length; c++)
            {
                int[] chain = HandChains[c];
                int len = chain.Length;
                for (int k = 1; k < len; k++)
                {
                    ScratchSegLens[k] = Mathf.Max(0.008f, Vector3.Distance(rawBones[chain[k - 1]], rawBones[chain[k]]));
                }

                for (int iter = 0; iter < 2; iter++)
                {
                    for (int k = 1; k < len; k++)
                    {
                        int parentIdx = chain[k - 1];
                        int jointIdx = chain[k];
                        Vector3 parentPos = outResolvedBones[parentIdx];
                        Vector3 childPos = outResolvedBones[jointIdx];
                        float segLen = ScratchSegLens[k];
                        float jRadius = JointFleshRadii[jointIdx];

                        // Enforce segment length from resolved parent
                        Vector3 segDelta = childPos - parentPos;
                        float segDist = segDelta.magnitude;
                        Vector3 dir = segDist > 1e-5f
                            ? (segDelta / segDist)
                            : (rawBones[jointIdx] - rawBones[parentIdx]).normalized;
                        if (dir.sqrMagnitude < 1e-6f) dir = approachSideDir;
                        childPos = parentPos + dir * segLen;

                        // Joint collision push-out
                        childPos += ComputeRequiredPushOut(
                            childPos, jRadius,
                            neckBot, neckTop, neckAxisUp, katoriCenter, faceNormal, approachSideDir);

                        // Phalanx midpoint anti-chord check (stops bone segment from slicing through cylinder/sphere)
                        Vector3 phalanxMid = 0.5f * (parentPos + childPos);
                        Vector3 midClear = ComputeRequiredPushOut(
                            phalanxMid, jRadius * 0.92f,
                            neckBot, neckTop, neckAxisUp, katoriCenter, faceNormal, approachSideDir);
                        if (midClear.sqrMagnitude > 1e-9f)
                        {
                            childPos += midClear * 1.35f;
                        }

                        // Project back onto bone-length sphere around parentPos, then final outward safety clamp
                        Vector3 wrappedDelta = childPos - parentPos;
                        float wrappedDist = wrappedDelta.magnitude;
                        childPos = parentPos + (wrappedDist > 1e-5f ? (wrappedDelta / wrappedDist) * segLen : dir * segLen);
                        childPos += ComputeRequiredPushOut(
                            childPos, jRadius,
                            neckBot, neckTop, neckAxisUp, katoriCenter, faceNormal, approachSideDir);

                        outResolvedBones[jointIdx] = childPos;
                    }
                }
            }

            // Pass 3: Smooth temporal animation damping + immediate post-lerp surface safety clamp
            if (smoothedBones != null && smoothedBones.Length >= 24)
            {
                bool resetSmooth = !hasSmoothedInit || Vector3.Distance(smoothedBones[0], outResolvedBones[0]) > 0.18f;
                if (resetSmooth)
                {
                    for (int i = 0; i < 24; i++) smoothedBones[i] = outResolvedBones[i];
                    hasSmoothedInit = true;
                }
                else
                {
                    float alpha = 1f - Mathf.Exp(-Mathf.Max(0.001f, deltaTime) * 32f);
                    for (int i = 0; i < 24; i++)
                    {
                        Vector3 lerped = Vector3.Lerp(smoothedBones[i], outResolvedBones[i], alpha);
                        lerped += ComputeRequiredPushOut(
                            lerped, JointFleshRadii[i],
                            neckBot, neckTop, neckAxisUp, katoriCenter, faceNormal, approachSideDir);
                        smoothedBones[i] = lerped;
                        outResolvedBones[i] = lerped;
                    }
                }
            }
        }

        public static Vector3 ResolveArmPointAgainstInstrument(RavanhattaInstrument inst, Vector3 rawPt, float clearanceRadius)
        {
            if (inst == null) return rawPt;
            GetInstrumentPrimitives(
                inst,
                out Vector3 faceNormal,
                out Vector3 neckAxisUp,
                out Vector3 neckBot,
                out Vector3 neckTop,
                out Vector3 katoriCenter);
            Vector3 push = ComputeRequiredPushOut(
                rawPt, clearanceRadius,
                neckBot, neckTop, neckAxisUp, katoriCenter, faceNormal, faceNormal);
            return rawPt + push;
        }
    }
}
