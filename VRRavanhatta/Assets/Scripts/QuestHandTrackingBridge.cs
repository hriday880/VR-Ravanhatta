using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace VRRavanhatta
{
    public enum VRInputMode
    {
        Auto = 0,
        BareHandsOnly = 1,
        TapedControllers = 2
    }

    public class TrackedBareHand
    {
        public bool IsTracked;
        public bool IsHighConfidence;
        public bool IsSystemGesture;
        public bool HasFullBonePositions;
        public float HandScale = 1f;
        public Vector3 WristPos;
        public Vector3 PalmPos;
        public Quaternion WristRot = Quaternion.identity;
        public Quaternion PalmRot = Quaternion.identity;
        public Vector3 LinearVelocity;
        public Vector3 AngularVelocity;
        public readonly Vector3[] FingerTips = new Vector3[5];
        public readonly Vector3[] BonePositions = new Vector3[24];
        public readonly float[] PinchStrength = new float[5];
        public readonly float[] FingerCurl = new float[5];
        public float PalmGrabStrength;
        public float PinchGrabStrength;
        public Vector3 AnatomicalGripAxis = Vector3.right;
        public Vector3 DorsalNormal = Vector3.up;
        public int PinchFlags;

        public bool IsFingerPinching(int fingerIndex)
        {
            if (fingerIndex < 0 || fingerIndex >= PinchStrength.Length) return false;
            return (PinchFlags & (1 << fingerIndex)) != 0 || PinchStrength[fingerIndex] >= 0.65f;
        }
    }

    /// <summary>
    /// Velocity-adaptive 1-Euro low-pass filter for smooth optical hand tracking without lag.
    /// </summary>
    internal sealed class OneEuroFilter3
    {
        private readonly float _minCutoff;
        private readonly float _beta;
        private readonly float _dCutoff;
        private bool _initialized;
        private Vector3 _xPrev;
        private Vector3 _dxPrev;

        public OneEuroFilter3(float minCutoff = 2.0f, float beta = 0.08f, float dCutoff = 1.0f)
        {
            _minCutoff = minCutoff;
            _beta = beta;
            _dCutoff = dCutoff;
        }

        public void Reset()
        {
            _initialized = false;
            _xPrev = Vector3.zero;
            _dxPrev = Vector3.zero;
        }

        public Vector3 Step(Vector3 x, float dt)
        {
            if (!_initialized)
            {
                _initialized = true;
                _xPrev = x;
                _dxPrev = Vector3.zero;
                return x;
            }
            float safeDt = Mathf.Max(dt, 0.002f);
            Vector3 dx = (x - _xPrev) / safeDt;
            float alphaD = Alpha(safeDt, _dCutoff);
            Vector3 dxHat = Vector3.Lerp(_dxPrev, dx, alphaD);
            float cutoff = _minCutoff + _beta * dxHat.magnitude;
            float alpha = Alpha(safeDt, cutoff);
            Vector3 xHat = Vector3.Lerp(_xPrev, x, alpha);
            _xPrev = xHat;
            _dxPrev = dxHat;
            return xHat;
        }

        private static float Alpha(float dt, float cutoff)
        {
            float tau = 1f / Mathf.Max(0.01f, 2f * Mathf.PI * cutoff);
            return 1f / (1f + tau / dt);
        }
    }

    internal sealed class OneEuroFilterQuat
    {
        private readonly float _minCutoff;
        private readonly float _beta;
        private readonly float _dCutoff;
        private bool _initialized;
        private Quaternion _qPrev = Quaternion.identity;
        private float _dPrev;

        public OneEuroFilterQuat(float minCutoff = 2.0f, float beta = 0.08f, float dCutoff = 1.0f)
        {
            _minCutoff = minCutoff;
            _beta = beta;
            _dCutoff = dCutoff;
        }

        public void Reset()
        {
            _initialized = false;
            _qPrev = Quaternion.identity;
            _dPrev = 0f;
        }

        public Quaternion Step(Quaternion q, float dt)
        {
            if (!_initialized)
            {
                _initialized = true;
                _qPrev = q;
                _dPrev = 0f;
                return q;
            }
            if (Quaternion.Dot(_qPrev, q) < 0f)
            {
                q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            }
            float safeDt = Mathf.Max(dt, 0.002f);
            float angDeg = Quaternion.Angle(_qPrev, q);
            float speed = (angDeg * Mathf.Deg2Rad) / safeDt;
            float alphaD = Alpha(safeDt, _dCutoff);
            float dHat = Mathf.Lerp(_dPrev, speed, alphaD);
            float cutoff = _minCutoff + _beta * dHat;
            float alpha = Alpha(safeDt, cutoff);
            Quaternion qHat = Quaternion.Slerp(_qPrev, q, alpha);
            _qPrev = qHat;
            _dPrev = dHat;
            return qHat;
        }

        private static float Alpha(float dt, float cutoff)
        {
            float tau = 1f / Mathf.Max(0.01f, 2f * Mathf.PI * cutoff);
            return 1f / (1f + tau / dt);
        }
    }

    /// <summary>
    /// Native P/Invoke bridge into Meta Quest OVRPlugin optical hand tracking (libOVRPlugin.so).
    /// Enables controller-free 24-bone bare-hand tracking without requiring the full Meta XR SDK UPM import.
    /// </summary>
    public class QuestHandTrackingBridge
    {
        public const int HandStatusTracked = 1 << 0;
        public const int HandStatusInputValid = 1 << 1;
        public const int HandStatusSystemGesture = 1 << 6;
        public const int HandStatusDominant = 1 << 7;

        public const int MaxHandBones = 24;
        public const int MaxBoneCapsules = 19;

        private const int StepRender = -1;
        private const int HandLeft = 0;
        private const int HandRight = 1;
        private const int ConfidenceHigh = 1;
        private const string HandTrackingPermission = "com.oculus.permission.HAND_TRACKING";

        [StructLayout(LayoutKind.Sequential)]
        public struct OvrVector3f
        {
            public float x;
            public float y;
            public float z;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct OvrQuatf
        {
            public float x;
            public float y;
            public float z;
            public float w;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct OvrPosef
        {
            public OvrQuatf Orientation;
            public OvrVector3f Position;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct OvrBoneRaw
        {
            public int Id;
            public short ParentBoneIndex;
            public short Pad;
            public OvrPosef Pose;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct OvrBoneCapsuleRaw
        {
            public short BoneIndex;
            public short Pad;
            public OvrVector3f StartPoint;
            public OvrVector3f EndPoint;
            public float Radius;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct OvrHandStateRaw
        {
            public int Status;
            public OvrPosef RootPose;
            public OvrQuatf BoneRotations_0;
            public OvrQuatf BoneRotations_1;
            public OvrQuatf BoneRotations_2;
            public OvrQuatf BoneRotations_3;
            public OvrQuatf BoneRotations_4;
            public OvrQuatf BoneRotations_5;
            public OvrQuatf BoneRotations_6;
            public OvrQuatf BoneRotations_7;
            public OvrQuatf BoneRotations_8;
            public OvrQuatf BoneRotations_9;
            public OvrQuatf BoneRotations_10;
            public OvrQuatf BoneRotations_11;
            public OvrQuatf BoneRotations_12;
            public OvrQuatf BoneRotations_13;
            public OvrQuatf BoneRotations_14;
            public OvrQuatf BoneRotations_15;
            public OvrQuatf BoneRotations_16;
            public OvrQuatf BoneRotations_17;
            public OvrQuatf BoneRotations_18;
            public OvrQuatf BoneRotations_19;
            public OvrQuatf BoneRotations_20;
            public OvrQuatf BoneRotations_21;
            public OvrQuatf BoneRotations_22;
            public OvrQuatf BoneRotations_23;
            public int Pinches;
            public float PinchStrength_0;
            public float PinchStrength_1;
            public float PinchStrength_2;
            public float PinchStrength_3;
            public float PinchStrength_4;
            public OvrPosef PointerPose;
            public float HandScale;
            public int HandConfidence;
            public int FingerConfidences_0;
            public int FingerConfidences_1;
            public int FingerConfidences_2;
            public int FingerConfidences_3;
            public int FingerConfidences_4;
            public double RequestedTimeStamp;
            public double SampleTimeStamp;

            public OvrQuatf GetBoneRotation(int idx)
            {
                switch (idx)
                {
                    case 0: return BoneRotations_0;
                    case 1: return BoneRotations_1;
                    case 2: return BoneRotations_2;
                    case 3: return BoneRotations_3;
                    case 4: return BoneRotations_4;
                    case 5: return BoneRotations_5;
                    case 6: return BoneRotations_6;
                    case 7: return BoneRotations_7;
                    case 8: return BoneRotations_8;
                    case 9: return BoneRotations_9;
                    case 10: return BoneRotations_10;
                    case 11: return BoneRotations_11;
                    case 12: return BoneRotations_12;
                    case 13: return BoneRotations_13;
                    case 14: return BoneRotations_14;
                    case 15: return BoneRotations_15;
                    case 16: return BoneRotations_16;
                    case 17: return BoneRotations_17;
                    case 18: return BoneRotations_18;
                    case 19: return BoneRotations_19;
                    case 20: return BoneRotations_20;
                    case 21: return BoneRotations_21;
                    case 22: return BoneRotations_22;
                    case 23: return BoneRotations_23;
                    default: return default;
                }
            }

            public float GetPinchStrength(int idx)
            {
                switch (idx)
                {
                    case 0: return PinchStrength_0;
                    case 1: return PinchStrength_1;
                    case 2: return PinchStrength_2;
                    case 3: return PinchStrength_3;
                    case 4: return PinchStrength_4;
                    default: return 0f;
                }
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct OvrSkeletonRaw
        {
            public int Type;
            public uint NumBones;
            public uint NumBoneCapsules;
            public OvrBoneRaw Bones_0;
            public OvrBoneRaw Bones_1;
            public OvrBoneRaw Bones_2;
            public OvrBoneRaw Bones_3;
            public OvrBoneRaw Bones_4;
            public OvrBoneRaw Bones_5;
            public OvrBoneRaw Bones_6;
            public OvrBoneRaw Bones_7;
            public OvrBoneRaw Bones_8;
            public OvrBoneRaw Bones_9;
            public OvrBoneRaw Bones_10;
            public OvrBoneRaw Bones_11;
            public OvrBoneRaw Bones_12;
            public OvrBoneRaw Bones_13;
            public OvrBoneRaw Bones_14;
            public OvrBoneRaw Bones_15;
            public OvrBoneRaw Bones_16;
            public OvrBoneRaw Bones_17;
            public OvrBoneRaw Bones_18;
            public OvrBoneRaw Bones_19;
            public OvrBoneRaw Bones_20;
            public OvrBoneRaw Bones_21;
            public OvrBoneRaw Bones_22;
            public OvrBoneRaw Bones_23;
            public OvrBoneCapsuleRaw BoneCapsules_0;
            public OvrBoneCapsuleRaw BoneCapsules_1;
            public OvrBoneCapsuleRaw BoneCapsules_2;
            public OvrBoneCapsuleRaw BoneCapsules_3;
            public OvrBoneCapsuleRaw BoneCapsules_4;
            public OvrBoneCapsuleRaw BoneCapsules_5;
            public OvrBoneCapsuleRaw BoneCapsules_6;
            public OvrBoneCapsuleRaw BoneCapsules_7;
            public OvrBoneCapsuleRaw BoneCapsules_8;
            public OvrBoneCapsuleRaw BoneCapsules_9;
            public OvrBoneCapsuleRaw BoneCapsules_10;
            public OvrBoneCapsuleRaw BoneCapsules_11;
            public OvrBoneCapsuleRaw BoneCapsules_12;
            public OvrBoneCapsuleRaw BoneCapsules_13;
            public OvrBoneCapsuleRaw BoneCapsules_14;
            public OvrBoneCapsuleRaw BoneCapsules_15;
            public OvrBoneCapsuleRaw BoneCapsules_16;
            public OvrBoneCapsuleRaw BoneCapsules_17;
            public OvrBoneCapsuleRaw BoneCapsules_18;

            public OvrBoneRaw GetBone(int idx)
            {
                switch (idx)
                {
                    case 0: return Bones_0;
                    case 1: return Bones_1;
                    case 2: return Bones_2;
                    case 3: return Bones_3;
                    case 4: return Bones_4;
                    case 5: return Bones_5;
                    case 6: return Bones_6;
                    case 7: return Bones_7;
                    case 8: return Bones_8;
                    case 9: return Bones_9;
                    case 10: return Bones_10;
                    case 11: return Bones_11;
                    case 12: return Bones_12;
                    case 13: return Bones_13;
                    case 14: return Bones_14;
                    case 15: return Bones_15;
                    case 16: return Bones_16;
                    case 17: return Bones_17;
                    case 18: return Bones_18;
                    case 19: return Bones_19;
                    case 20: return Bones_20;
                    case 21: return Bones_21;
                    case 22: return Bones_22;
                    case 23: return Bones_23;
                    default: return default;
                }
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        [DllImport("OVRPlugin", CallingConvention = CallingConvention.Cdecl)]
        private static extern int ovrp_GetHandTrackingEnabled(out int handTrackingEnabled);

        [DllImport("OVRPlugin", CallingConvention = CallingConvention.Cdecl)]
        private static extern int ovrp_GetHandState(int step, int hand, ref OvrHandStateRaw handState);

        [DllImport("OVRPlugin", CallingConvention = CallingConvention.Cdecl)]
        private static extern int ovrp_GetSkeleton(int skeletonType, ref OvrSkeletonRaw skeleton);

        [DllImport("OVRPlugin", CallingConvention = CallingConvention.Cdecl)]
        private static extern int ovrp_SetSimultaneousHandsAndControllersEnabled(int enabled);
#endif

        private OvrHandStateRaw _leftState;
        private OvrHandStateRaw _rightState;
        private OvrSkeletonRaw _leftSkeleton;
        private OvrSkeletonRaw _rightSkeleton;
        private bool _hasLeftSkeleton;
        private bool _hasRightSkeleton;

        private bool _nativeUnavailable;
        private bool _permissionRequested;
        private bool _simultaneousTried;

        private bool _hasPrevLeft;
        private bool _hasPrevRight;
        private Vector3 _prevLeftPalm;
        private Vector3 _prevRightPalm;
        private Quaternion _prevLeftRot = Quaternion.identity;
        private Quaternion _prevRightRot = Quaternion.identity;
        private Vector3 _smoothedLeftVel;
        private Vector3 _smoothedRightVel;
        private Vector3 _smoothedLeftAngVel;
        private Vector3 _smoothedRightAngVel;
        private readonly OneEuroFilter3 _leftPalmFilter = new OneEuroFilter3(2.2f, 0.09f, 1.0f);
        private readonly OneEuroFilter3 _rightPalmFilter = new OneEuroFilter3(2.2f, 0.09f, 1.0f);
        private readonly OneEuroFilterQuat _leftRotFilter = new OneEuroFilterQuat(2.0f, 0.08f, 1.0f);
        private readonly OneEuroFilterQuat _rightRotFilter = new OneEuroFilterQuat(2.0f, 0.08f, 1.0f);

        public bool IsNativeUnavailable => _nativeUnavailable;
        public int NativeEnabledFlag { get; private set; } = -1;
        public bool SimultaneousHandsEnabled { get; private set; }
        public int LastLeftRc { get; private set; } = -999;
        public int LastRightRc { get; private set; } = -999;
        public int LastLeftStatus { get; private set; }
        public int LastRightStatus { get; private set; }
        public string DiagnosticShortLabel =>
            $"OVR en={NativeEnabledFlag} L:{FormatDiag(LastLeftRc, LastLeftStatus)} R:{FormatDiag(LastRightRc, LastRightStatus)}";

        private static string FormatDiag(int rc, int status)
        {
            if (rc == -999) return "n/a";
            if (rc < 0) return rc.ToString();
            return (status & HandStatusTracked) != 0 ? "ok" : $"st{status}";
        }

        public void TryEnableSimultaneousHands()
        {
            if (_simultaneousTried || _nativeUnavailable) return;
            _simultaneousTried = true;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (ovrp_GetHandTrackingEnabled(out int enabled) >= 0)
                {
                    NativeEnabledFlag = enabled;
                }
                int simRc = ovrp_SetSimultaneousHandsAndControllersEnabled(1);
                SimultaneousHandsEnabled = simRc >= 0;
            }
            catch (DllNotFoundException)
            {
                _nativeUnavailable = true;
            }
            catch (EntryPointNotFoundException)
            {
                // Ignore if runtime lacks simultaneous hands entry point
            }
#endif
        }

        public void EnsureHandTrackingPermission()
        {
            if (!_permissionRequested)
            {
                _permissionRequested = true;
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(HandTrackingPermission))
                    {
                        UnityEngine.Android.Permission.RequestUserPermission(HandTrackingPermission);
                    }
                }
                catch (Exception)
                {
                    // Ignore if running on non-standard Android shim
                }
#endif
            }
            TryEnableSimultaneousHands();
        }

        public bool IsNativeHandTrackingEnabled()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_nativeUnavailable) return false;
            try
            {
                int rc = ovrp_GetHandTrackingEnabled(out int enabled);
                if (rc >= 0) NativeEnabledFlag = enabled;
                return rc >= 0 && enabled != 0;
            }
            catch (DllNotFoundException)
            {
                _nativeUnavailable = true;
                return false;
            }
            catch (EntryPointNotFoundException)
            {
                _nativeUnavailable = true;
                return false;
            }
#else
            return false;
#endif
        }

        public bool TryPollNativeHand(bool isLeft, float dt, TrackedBareHand dst)
        {
            if (dst == null) return false;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_nativeUnavailable)
            {
                ResetHandTrackingState(isLeft, dst);
                return false;
            }

            if (!_simultaneousTried) TryEnableSimultaneousHands();

            int handIdx = isLeft ? HandLeft : HandRight;
            try
            {
                if (NativeEnabledFlag < 0 && ovrp_GetHandTrackingEnabled(out int en) >= 0)
                {
                    NativeEnabledFlag = en;
                }

                if (isLeft && !_hasLeftSkeleton)
                {
                    if (ovrp_GetSkeleton(handIdx, ref _leftSkeleton) >= 0 && _leftSkeleton.NumBones > 0)
                    {
                        _hasLeftSkeleton = true;
                    }
                }
                else if (!isLeft && !_hasRightSkeleton)
                {
                    if (ovrp_GetSkeleton(handIdx, ref _rightSkeleton) >= 0 && _rightSkeleton.NumBones > 0)
                    {
                        _hasRightSkeleton = true;
                    }
                }

                OvrHandStateRaw rawState = default;
                int rc = ovrp_GetHandState(StepRender, handIdx, ref rawState);
                if (isLeft)
                {
                    LastLeftRc = rc;
                    LastLeftStatus = rawState.Status;
                }
                else
                {
                    LastRightRc = rc;
                    LastRightStatus = rawState.Status;
                }

                if (rc < 0 || (rawState.Status & HandStatusTracked) == 0)
                {
                    ResetHandTrackingState(isLeft, dst);
                    return false;
                }

                if (isLeft) _leftState = rawState;
                else _rightState = rawState;

                OvrSkeletonRaw skel = isLeft ? _leftSkeleton : _rightSkeleton;
                EvaluateHandSkeleton(skel, rawState, isLeft, dst);
                Vector3 rawPalm = dst.PalmPos;
                Vector3 filteredPalm = isLeft ? _leftPalmFilter.Step(rawPalm, dt) : _rightPalmFilter.Step(rawPalm, dt);
                Vector3 palmDelta = filteredPalm - rawPalm;
                dst.PalmPos = filteredPalm;
                dst.WristPos += palmDelta;
                for (int b = 0; b < MaxHandBones; b++) dst.BonePositions[b] += palmDelta;
                for (int f = 0; f < 5; f++) dst.FingerTips[f] += palmDelta;
                dst.PalmRot = isLeft ? _leftRotFilter.Step(dst.PalmRot, dt) : _rightRotFilter.Step(dst.PalmRot, dt);
                UpdateSmoothedVelocities(isLeft, dt, dst);
                return dst.IsTracked;
            }
            catch (DllNotFoundException)
            {
                _nativeUnavailable = true;
                ResetHandTrackingState(isLeft, dst);
                return false;
            }
            catch (EntryPointNotFoundException)
            {
                _nativeUnavailable = true;
                ResetHandTrackingState(isLeft, dst);
                return false;
            }
#else
            ResetHandTrackingState(isLeft, dst);
            return false;
#endif
        }

        private void ResetHandTrackingState(bool isLeft, TrackedBareHand dst)
        {
            dst.IsTracked = false;
            dst.IsHighConfidence = false;
            dst.IsSystemGesture = false;
            dst.HasFullBonePositions = false;
            dst.PalmGrabStrength = 0f;
            dst.PinchGrabStrength = 0f;
            dst.LinearVelocity = Vector3.zero;
            dst.AngularVelocity = Vector3.zero;
            if (isLeft)
            {
                _hasPrevLeft = false;
                _smoothedLeftVel = Vector3.zero;
                _smoothedLeftAngVel = Vector3.zero;
                _leftPalmFilter.Reset();
                _leftRotFilter.Reset();
            }
            else
            {
                _hasPrevRight = false;
                _smoothedRightVel = Vector3.zero;
                _smoothedRightAngVel = Vector3.zero;
                _rightPalmFilter.Reset();
                _rightRotFilter.Reset();
            }
        }

        private void UpdateSmoothedVelocities(bool isLeft, float dt, TrackedBareHand dst)
        {
            float safeDt = Mathf.Max(dt, 0.002f);
            float blend = 1f - Mathf.Exp(-safeDt * 18f);

            if (isLeft)
            {
                if (_hasPrevLeft)
                {
                    Vector3 rawLin = Vector3.ClampMagnitude((dst.PalmPos - _prevLeftPalm) / safeDt, 4.5f);
                    Vector3 rawAng = ComputeAngularVelocity(_prevLeftRot, dst.WristRot, safeDt);
                    _smoothedLeftVel = Vector3.Lerp(_smoothedLeftVel, rawLin, blend);
                    _smoothedLeftAngVel = Vector3.Lerp(_smoothedLeftAngVel, rawAng, blend);
                }
                else
                {
                    _hasPrevLeft = true;
                    _smoothedLeftVel = Vector3.zero;
                    _smoothedLeftAngVel = Vector3.zero;
                }
                _prevLeftPalm = dst.PalmPos;
                _prevLeftRot = dst.WristRot;
                dst.LinearVelocity = _smoothedLeftVel;
                dst.AngularVelocity = _smoothedLeftAngVel;
            }
            else
            {
                if (_hasPrevRight)
                {
                    Vector3 rawLin = Vector3.ClampMagnitude((dst.PalmPos - _prevRightPalm) / safeDt, 4.5f);
                    Vector3 rawAng = ComputeAngularVelocity(_prevRightRot, dst.WristRot, safeDt);
                    _smoothedRightVel = Vector3.Lerp(_smoothedRightVel, rawLin, blend);
                    _smoothedRightAngVel = Vector3.Lerp(_smoothedRightAngVel, rawAng, blend);
                }
                else
                {
                    _hasPrevRight = true;
                    _smoothedRightVel = Vector3.zero;
                    _smoothedRightAngVel = Vector3.zero;
                }
                _prevRightPalm = dst.PalmPos;
                _prevRightRot = dst.WristRot;
                dst.LinearVelocity = _smoothedRightVel;
                dst.AngularVelocity = _smoothedRightAngVel;
            }
        }

        private static Vector3 ComputeAngularVelocity(Quaternion prev, Quaternion curr, float dt)
        {
            Quaternion delta = curr * Quaternion.Inverse(prev);
            delta.ToAngleAxis(out float angleDeg, out Vector3 axis);
            if (angleDeg > 180f) angleDeg -= 360f;
            if (axis.sqrMagnitude < 1e-6f || float.IsNaN(axis.x)) return Vector3.zero;
            Vector3 radPerSec = axis.normalized * (angleDeg * Mathf.Deg2Rad / Mathf.Max(dt, 0.002f));
            return Vector3.ClampMagnitude(radPerSec, 18f);
        }

        public static Vector3 FromFlippedZ(OvrVector3f v) => new Vector3(v.x, v.y, -v.z);

        public static Quaternion FromFlippedZ(OvrQuatf q) => new Quaternion(-q.x, -q.y, q.z, q.w);

        public static void EvaluateHandSkeleton(
            OvrSkeletonRaw skel,
            OvrHandStateRaw state,
            bool isLeft,
            TrackedBareHand dst)
        {
            if (dst == null) return;

            bool tracked = (state.Status & HandStatusTracked) != 0;
            dst.IsTracked = tracked;
            dst.IsHighConfidence = tracked && state.HandConfidence == ConfidenceHigh;
            dst.IsSystemGesture = (state.Status & HandStatusSystemGesture) != 0;
            dst.HasFullBonePositions = tracked && skel.NumBones >= MaxHandBones;
            dst.PinchFlags = state.Pinches;
            for (int f = 0; f < 5; f++)
            {
                dst.PinchStrength[f] = Mathf.Clamp01(state.GetPinchStrength(f));
            }

            float scale = state.HandScale > 0.2f ? state.HandScale : 1f;
            dst.HandScale = scale;

            Vector3 rootPos = FromFlippedZ(state.RootPose.Position);
            Quaternion rootRot = FromFlippedZ(state.RootPose.Orientation);

            int count = (int)Mathf.Min(skel.NumBones, MaxHandBones);
            if (count <= 0)
            {
                dst.WristPos = rootPos;
                dst.WristRot = rootRot;
                dst.PalmPos = rootPos;
                dst.PalmRot = rootRot;
                for (int i = 0; i < 24; i++) dst.BonePositions[i] = rootPos;
                for (int i = 0; i < 5; i++) dst.FingerTips[i] = rootPos;
                return;
            }

            Quaternion[] boneRots = new Quaternion[MaxHandBones];
            for (int i = 0; i < count; i++)
            {
                OvrBoneRaw bone = skel.GetBone(i);
                Quaternion localRot = FromFlippedZ(state.GetBoneRotation(i));
                Vector3 localPos = FromFlippedZ(bone.Pose.Position) * scale;

                if (i == 0)
                {
                    dst.BonePositions[0] = rootPos + rootRot * localPos;
                    boneRots[0] = rootRot * localRot;
                }
                else
                {
                    int p = bone.ParentBoneIndex;
                    if (p < 0 || p >= i) p = 0;
                    dst.BonePositions[i] = dst.BonePositions[p] + boneRots[p] * localPos;
                    boneRots[i] = boneRots[p] * localRot;
                }
            }
            for (int i = count; i < MaxHandBones; i++)
            {
                dst.BonePositions[i] = dst.BonePositions[count - 1];
            }

            dst.WristPos = dst.BonePositions[0];
            dst.WristRot = boneRots[0];
            dst.PalmPos = count > 9
                ? Vector3.Lerp(dst.BonePositions[0], dst.BonePositions[9], 0.55f)
                : dst.BonePositions[0];

            Quaternion computedPalmRot = boneRots[0];
            Vector3 gripAxis = boneRots[0] * Vector3.right;
            Vector3 dorsal = boneRots[0] * Vector3.up;
            if (count > 15)
            {
                Vector3 forward = dst.BonePositions[9] - dst.BonePositions[0];
                Vector3 across = isLeft
                    ? (dst.BonePositions[6] - dst.BonePositions[15])
                    : (dst.BonePositions[15] - dst.BonePositions[6]);
                if (across.sqrMagnitude > 1e-5f)
                {
                    gripAxis = across.normalized;
                }
                if (forward.sqrMagnitude > 1e-5f && across.sqrMagnitude > 1e-5f)
                {
                    Vector3 palmNormal = Vector3.Cross(forward.normalized, across.normalized);
                    if (palmNormal.sqrMagnitude > 1e-5f)
                    {
                        dorsal = palmNormal.normalized;
                        computedPalmRot = Quaternion.LookRotation(forward.normalized, dorsal);
                    }
                }
            }
            dst.PalmRot = computedPalmRot;
            dst.AnatomicalGripAxis = gripAxis;
            dst.DorsalNormal = dorsal;

            // Meta OVR Skeleton bone indices: ThumbTip=19, IndexTip=20, MiddleTip=21, RingTip=22, PinkyTip=23
            int[] mcpIndices = { 3, 6, 9, 12, 15 };
            for (int i = 0; i < 5; i++)
            {
                int tipIdx = 19 + i;
                dst.FingerTips[i] = tipIdx < count ? dst.BonePositions[tipIdx] : dst.PalmPos;
                if (tipIdx < count && mcpIndices[i] < count)
                {
                    float tipToPalm = Vector3.Distance(dst.BonePositions[tipIdx], dst.PalmPos);
                    float tipToWrist = Vector3.Distance(dst.BonePositions[tipIdx], dst.WristPos);
                    float mcpToWrist = Mathf.Max(0.02f, Vector3.Distance(dst.BonePositions[mcpIndices[i]], dst.WristPos));
                    float curlByPalm = Mathf.InverseLerp(0.095f * scale, 0.038f * scale, tipToPalm);
                    float curlByRatio = Mathf.InverseLerp(2.05f, 1.15f, tipToWrist / mcpToWrist);
                    dst.FingerCurl[i] = Mathf.Clamp01(Mathf.Max(curlByPalm, curlByRatio));
                }
                else
                {
                    dst.FingerCurl[i] = 0f;
                }
            }
            dst.PalmGrabStrength = (dst.FingerCurl[1] + dst.FingerCurl[2] + dst.FingerCurl[3] + dst.FingerCurl[4]) * 0.25f;
            float geomPinch = Mathf.InverseLerp(0.075f * scale, 0.020f * scale, Vector3.Distance(dst.FingerTips[0], dst.FingerTips[1]));
            dst.PinchGrabStrength = Mathf.Clamp01(Mathf.Max(Mathf.Max(dst.PinchStrength[1], dst.PinchStrength[2] * 0.9f), geomPinch));
        }

        public static bool ValidateNativeStructLayout(out string report)
        {
            int handStateSize = Marshal.SizeOf<OvrHandStateRaw>();
            int skelSize = Marshal.SizeOf<OvrSkeletonRaw>();
            int boneSize = Marshal.SizeOf<OvrBoneRaw>();
            int capsuleSize = Marshal.SizeOf<OvrBoneCapsuleRaw>();

            int offRoot = (int)Marshal.OffsetOf<OvrHandStateRaw>(nameof(OvrHandStateRaw.RootPose));
            int offRot0 = (int)Marshal.OffsetOf<OvrHandStateRaw>(nameof(OvrHandStateRaw.BoneRotations_0));
            int offPinch = (int)Marshal.OffsetOf<OvrHandStateRaw>(nameof(OvrHandStateRaw.Pinches));
            int offPStr0 = (int)Marshal.OffsetOf<OvrHandStateRaw>(nameof(OvrHandStateRaw.PinchStrength_0));
            int offPtr = (int)Marshal.OffsetOf<OvrHandStateRaw>(nameof(OvrHandStateRaw.PointerPose));
            int offScale = (int)Marshal.OffsetOf<OvrHandStateRaw>(nameof(OvrHandStateRaw.HandScale));
            int offConf = (int)Marshal.OffsetOf<OvrHandStateRaw>(nameof(OvrHandStateRaw.HandConfidence));
            int offFConf0 = (int)Marshal.OffsetOf<OvrHandStateRaw>(nameof(OvrHandStateRaw.FingerConfidences_0));
            int offReqTs = (int)Marshal.OffsetOf<OvrHandStateRaw>(nameof(OvrHandStateRaw.RequestedTimeStamp));
            int offSampleTs = (int)Marshal.OffsetOf<OvrHandStateRaw>(nameof(OvrHandStateRaw.SampleTimeStamp));
            int offBones0 = (int)Marshal.OffsetOf<OvrSkeletonRaw>(nameof(OvrSkeletonRaw.Bones_0));
            int offCaps0 = (int)Marshal.OffsetOf<OvrSkeletonRaw>(nameof(OvrSkeletonRaw.BoneCapsules_0));

            bool ok = handStateSize == 512 &&
                      skelSize == 1484 &&
                      boneSize == 36 &&
                      capsuleSize == 32 &&
                      offRoot == 4 &&
                      offRot0 == 32 &&
                      offPinch == 416 &&
                      offPStr0 == 420 &&
                      offPtr == 440 &&
                      offScale == 468 &&
                      offConf == 472 &&
                      offFConf0 == 476 &&
                      offReqTs == 496 &&
                      offSampleTs == 504 &&
                      offBones0 == 12 &&
                      offCaps0 == 876;

            report = $"ok={ok} handState={handStateSize} skel={skelSize} bone={boneSize} cap={capsuleSize} " +
                     $"offsets=[root:{offRoot},rot0:{offRot0},pinch:{offPinch},pstr0:{offPStr0},ptr:{offPtr},scale:{offScale},conf:{offConf},fconf0:{offFConf0},reqTs:{offReqTs},sampleTs:{offSampleTs},bones0:{offBones0},caps0:{offCaps0}]";
            return ok;
        }
    }
}
