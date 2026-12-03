using System.Collections.Generic;
using UnityEngine;

namespace VRRavanhatta
{
    /// <summary>
    /// Builds a smooth, skin-shaded 3D hand (palm, tapered fingers with rounded tips, thumb, wrist cuff)
    /// every frame from the 24 tracked Meta Quest hand-skeleton bone positions (OVR bone ids).
    /// </summary>
    public sealed class ProceduralHandMesh
    {
        private const int RingSides = 12;
        private const int ForearmPointIdx = 24;
        private const int PalmMidPointIdx = 25;
        private const int WristSocketPointIdx = 26;
        private const int PointCount = 27;

        private sealed class Tube
        {
            public int[] pts;
            public float[] radii;
            public float[] flat;
            public int vertexBase;
            public Vector3[] pos;
            public Vector3[] dirs;
            public Vector3[] ups;
        }

        private readonly List<Tube> _tubes = new List<Tube>();
        private readonly Vector3[] _points = new Vector3[PointCount];
        private readonly float[] _cos = new float[RingSides];
        private readonly float[] _sin = new float[RingSides];
        private readonly GameObject _go;
        private readonly Mesh _mesh;
        private Vector3[] _verts;
        private Vector3[] _normals;

        public ProceduralHandMesh(Transform parent, string name, Material skinMaterial)
        {
            for (int k = 0; k < RingSides; k++)
            {
                float a = (2f * Mathf.PI * k) / RingSides;
                _cos[k] = Mathf.Cos(a);
                _sin[k] = Mathf.Sin(a);
            }

            // Fingers: wrist -> MCP -> PIP -> DIP -> tip
            AddTube(new[] { 0, 6, 7, 8, 20 },
                new[] { 0.0165f, 0.0108f, 0.0090f, 0.0078f, 0.0062f },
                new[] { 0.70f, 0.85f, 1f, 1f, 1f });
            AddTube(new[] { 0, 9, 10, 11, 21 },
                new[] { 0.0165f, 0.0110f, 0.0092f, 0.0080f, 0.0063f },
                new[] { 0.70f, 0.85f, 1f, 1f, 1f });
            AddTube(new[] { 0, 12, 13, 14, 22 },
                new[] { 0.0160f, 0.0104f, 0.0086f, 0.0075f, 0.0058f },
                new[] { 0.70f, 0.85f, 1f, 1f, 1f });
            AddTube(new[] { 0, 15, 16, 17, 18, 23 },
                new[] { 0.0150f, 0.0112f, 0.0092f, 0.0078f, 0.0070f, 0.0054f },
                new[] { 0.70f, 0.80f, 0.95f, 1f, 1f, 1f });
            // Thumb
            AddTube(new[] { 0, 2, 3, 4, 5, 19 },
                new[] { 0.0150f, 0.0135f, 0.0122f, 0.0108f, 0.0096f, 0.0072f },
                new[] { 0.80f, 0.90f, 1f, 1f, 1f, 1f });
            // Knuckle bar across the four MCP joints (fills webbing between fingers)
            AddTube(new[] { 6, 9, 12, 16 },
                new[] { 0.0112f, 0.0114f, 0.0108f, 0.0108f },
                new[] { 0.78f, 0.78f, 0.78f, 0.78f });
            // Fat palm core: wrist -> palm middle -> middle-finger MCP
            AddTube(new[] { 0, PalmMidPointIdx, 9 },
                new[] { 0.0158f, 0.0200f, 0.0112f },
                new[] { 0.62f, 0.60f, 0.80f });
            // Continuous 3-point wrist-through-bangle sleeve bridge (tucked cleanly inside sleeve radius)
            AddTube(new[] { ForearmPointIdx, WristSocketPointIdx, 0 },
                new[] { 0.0195f, 0.0180f, 0.0165f },
                new[] { 0.85f, 0.85f, 0.80f });

            int vertCount = 0;
            var tris = new List<int>(4096);
            foreach (Tube t in _tubes)
            {
                t.vertexBase = vertCount;
                int rings = t.pts.Length + 4;
                int apexStart = t.vertexBase;
                int apexEnd = t.vertexBase + 1 + rings * RingSides;
                for (int r = 0; r < rings - 1; r++)
                {
                    int a0 = t.vertexBase + 1 + r * RingSides;
                    int b0 = t.vertexBase + 1 + (r + 1) * RingSides;
                    for (int k = 0; k < RingSides; k++)
                    {
                        int k1 = (k + 1) % RingSides;
                        tris.Add(a0 + k); tris.Add(a0 + k1); tris.Add(b0 + k);
                        tris.Add(a0 + k1); tris.Add(b0 + k1); tris.Add(b0 + k);
                    }
                }
                int s0 = t.vertexBase + 1;
                int e0 = t.vertexBase + 1 + (rings - 1) * RingSides;
                for (int k = 0; k < RingSides; k++)
                {
                    int k1 = (k + 1) % RingSides;
                    tris.Add(apexStart); tris.Add(s0 + k1); tris.Add(s0 + k);
                    tris.Add(e0 + k); tris.Add(e0 + k1); tris.Add(apexEnd);
                }
                vertCount += 2 + rings * RingSides;
            }

            _verts = new Vector3[vertCount];
            _normals = new Vector3[vertCount];
            _mesh = new Mesh { name = name + "_Mesh" };
            _mesh.MarkDynamic();
            _mesh.SetVertices(_verts);
            _mesh.SetNormals(_normals);
            _mesh.SetTriangles(tris, 0);

            _go = new GameObject(name);
            _go.transform.SetParent(parent, false);
            var mf = _go.AddComponent<MeshFilter>();
            mf.sharedMesh = _mesh;
            var mr = _go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = skinMaterial;
            mr.shadowCastingMode = Application.platform == RuntimePlatform.Android
                ? UnityEngine.Rendering.ShadowCastingMode.Off
                : UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            _go.SetActive(false);
        }

        private void AddTube(int[] pts, float[] radii, float[] flat)
        {
            _tubes.Add(new Tube
            {
                pts = pts,
                radii = radii,
                flat = flat,
                pos = new Vector3[pts.Length],
                dirs = new Vector3[pts.Length],
                ups = new Vector3[pts.Length]
            });
        }

        public void Destroy()
        {
            if (_go != null) Object.Destroy(_go);
            if (_mesh != null) Object.Destroy(_mesh);
        }

        public void UpdateMesh(Vector3[] bones, bool visible, Vector3? elbowWorldPos = null, Vector3? wristSocketWorldPos = null)
        {
            if (_go == null) return;
            if (!visible || bones == null || bones.Length < 24)
            {
                if (_go.activeSelf) _go.SetActive(false);
                return;
            }

            Vector3 wrist = bones[0];
            float span = Vector3.Distance(wrist, bones[9]);
            if (span < 0.02f || span > 0.30f)
            {
                if (_go.activeSelf) _go.SetActive(false);
                return;
            }
            float scale = Mathf.Clamp(span / 0.095f, 0.80f, 1.25f);

            for (int i = 0; i < 24; i++) _points[i] = bones[i];
            Vector3 mcpAvg = (bones[6] + bones[9] + bones[12] + bones[16]) * 0.25f;
            Vector3 handDir = (mcpAvg - wrist).normalized;
            if (wristSocketWorldPos.HasValue && elbowWorldPos.HasValue)
            {
                Vector3 socketPos = wristSocketWorldPos.Value;
                Vector3 socketDelta = socketPos - wrist;
                if (socketDelta.magnitude > 0.16f)
                {
                    socketPos = wrist + socketDelta.normalized * 0.16f;
                }
                Vector3 fromSocketToElbow = elbowWorldPos.Value - socketPos;
                Vector3 sleeveDir = fromSocketToElbow.sqrMagnitude > 0.0004f
                    ? fromSocketToElbow.normalized
                    : ((elbowWorldPos.Value - wrist).sqrMagnitude > 0.0004f ? (elbowWorldPos.Value - wrist).normalized : -handDir);
                _points[WristSocketPointIdx] = Vector3.Lerp(wrist, socketPos, 0.85f);
                _points[ForearmPointIdx] = socketPos + sleeveDir * (0.055f * scale);
            }
            else if (elbowWorldPos.HasValue && (elbowWorldPos.Value - wrist).sqrMagnitude > 0.0004f)
            {
                Vector3 toElbow = (elbowWorldPos.Value - wrist).normalized;
                _points[WristSocketPointIdx] = wrist + toElbow * (0.032f * scale);
                _points[ForearmPointIdx] = wrist + toElbow * (0.085f * scale);
            }
            else
            {
                _points[WristSocketPointIdx] = wrist - handDir * (0.035f * scale);
                _points[ForearmPointIdx] = wrist - handDir * (0.090f * scale);
            }
            _points[PalmMidPointIdx] = Vector3.Lerp(wrist, mcpAvg, 0.55f);

            Vector3 n = Vector3.Cross(bones[16] - bones[6], bones[9] - wrist);
            if (n.sqrMagnitude < 1e-10f) n = Vector3.up;
            n.Normalize();

            foreach (Tube t in _tubes)
            {
                FillTube(t, n, scale);
            }

            _mesh.SetVertices(_verts);
            _mesh.SetNormals(_normals);
            _mesh.RecalculateBounds();
            if (!_go.activeSelf) _go.SetActive(true);
        }

        private void FillTube(Tube t, Vector3 palmNormal, float scale)
        {
            int p = t.pts.Length;
            for (int i = 0; i < p; i++) t.pos[i] = _points[t.pts[i]];

            for (int i = 0; i < p; i++)
            {
                Vector3 a = i > 0 ? t.pos[i] - t.pos[i - 1] : Vector3.zero;
                Vector3 b = i < p - 1 ? t.pos[i + 1] - t.pos[i] : Vector3.zero;
                a = a.sqrMagnitude > 1e-10f ? a.normalized : Vector3.zero;
                b = b.sqrMagnitude > 1e-10f ? b.normalized : Vector3.zero;
                Vector3 d = a + b;
                if (d.sqrMagnitude < 1e-8f)
                {
                    d = a.sqrMagnitude > 0f ? a : (b.sqrMagnitude > 0f ? b : Vector3.forward);
                }
                t.dirs[i] = d.normalized;
            }

            Vector3 u = Vector3.ProjectOnPlane(palmNormal, t.dirs[0]);
            if (u.sqrMagnitude < 1e-6f) u = Vector3.ProjectOnPlane(Vector3.up, t.dirs[0]);
            if (u.sqrMagnitude < 1e-6f) u = Vector3.ProjectOnPlane(Vector3.right, t.dirs[0]);
            t.ups[0] = u.normalized;
            for (int i = 1; i < p; i++)
            {
                Vector3 uu = Vector3.ProjectOnPlane(t.ups[i - 1], t.dirs[i]);
                if (uu.sqrMagnitude < 1e-6f) uu = Vector3.Cross(t.dirs[i], Vector3.up);
                if (uu.sqrMagnitude < 1e-6f) uu = Vector3.Cross(t.dirs[i], Vector3.right);
                t.ups[i] = uu.normalized;
            }

            int rings = p + 4;
            float r0 = t.radii[0] * scale;
            float rL = t.radii[p - 1] * scale;
            Vector3 p0 = t.pos[0];
            Vector3 pL = t.pos[p - 1];
            Vector3 d0 = t.dirs[0];
            Vector3 dL = t.dirs[p - 1];

            int apexStart = t.vertexBase;
            _verts[apexStart] = p0 - d0 * r0;
            _normals[apexStart] = -d0;

            WriteRing(t.vertexBase + 1, p0 - d0 * (r0 * 0.88f), t.ups[0], d0, r0 * 0.55f, t.flat[0], p0, false);
            WriteRing(t.vertexBase + 1 + RingSides, p0 - d0 * (r0 * 0.50f), t.ups[0], d0, r0 * 0.87f, t.flat[0], p0, false);

            for (int i = 0; i < p; i++)
            {
                WriteRing(t.vertexBase + 1 + (i + 2) * RingSides, t.pos[i], t.ups[i], t.dirs[i],
                    t.radii[i] * scale, t.flat[i], t.pos[i], true);
            }

            WriteRing(t.vertexBase + 1 + (p + 2) * RingSides, pL + dL * (rL * 0.50f), t.ups[p - 1], dL, rL * 0.87f, t.flat[p - 1], pL, false);
            WriteRing(t.vertexBase + 1 + (p + 3) * RingSides, pL + dL * (rL * 0.88f), t.ups[p - 1], dL, rL * 0.55f, t.flat[p - 1], pL, false);

            int apexEnd = t.vertexBase + 1 + rings * RingSides;
            _verts[apexEnd] = pL + dL * rL;
            _normals[apexEnd] = dL;
        }

        private void WriteRing(int start, Vector3 center, Vector3 u, Vector3 d, float r, float flat,
            Vector3 normalCenter, bool radialNormals)
        {
            Vector3 v = Vector3.Cross(d, u);
            for (int k = 0; k < RingSides; k++)
            {
                float ca = _cos[k];
                float sa = _sin[k];
                Vector3 pos = center + u * (ca * r * flat) + v * (sa * r);
                _verts[start + k] = pos;
                Vector3 nrm = radialNormals
                    ? (u * (ca / Mathf.Max(0.3f, flat)) + v * sa)
                    : (pos - normalCenter);
                _normals[start + k] = nrm.sqrMagnitude > 1e-10f ? nrm.normalized : u;
            }
        }
    }
}
