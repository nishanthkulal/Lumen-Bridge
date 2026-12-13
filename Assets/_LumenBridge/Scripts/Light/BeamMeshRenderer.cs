using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumenBridge.Light
{
    /// <summary>
    /// Rebuilds all beam quads (plus optional dotted hint ghost segments) into a single pooled Mesh
    /// using persistent NativeArray buffers for zero per-frame allocations and a single draw call.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class BeamMeshRenderer : MonoBehaviour
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct BeamVertex
        {
            public Vector3 Position;
            public Color32 Color;
            public Vector2 Uv;
        }

        private const int MaxQuads = BeamTracer.MaxSegmentsCapacity + 64; // beams + dashed hint quads
        private const int MaxVertices = MaxQuads * 4;
        private const int MaxIndices = MaxQuads * 6;

        [SerializeField] private float beamHalfWidth = 0.14f;
        [SerializeField] private float uvTilePerUnit = 1.0f;
        [SerializeField] private Material beamMaterial;
        [SerializeField] private string sortingLayerName = "Beams";
        [SerializeField] private int sortingOrder = 0;

        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _mesh;
        private NativeArray<BeamVertex> _vertices;
        private NativeArray<ushort> _indices;
        private bool _buffersAllocated;

        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
        };

        private void Awake()
        {
            EnsureInitialized();
        }

        public void Configure(Material mat, float halfWidth = 0.14f)
        {
            beamMaterial = mat;
            beamHalfWidth = halfWidth;
            EnsureInitialized();
            if (_meshRenderer != null && beamMaterial != null)
            {
                _meshRenderer.sharedMaterial = beamMaterial;
            }
        }

        private void EnsureInitialized()
        {
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();

            if (_meshRenderer != null)
            {
                if (beamMaterial != null)
                {
                    _meshRenderer.sharedMaterial = beamMaterial;
                }
                _meshRenderer.sortingLayerName = sortingLayerName;
                _meshRenderer.sortingOrder = sortingOrder;
                _meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _meshRenderer.receiveShadows = false;
            }

            if (_mesh == null)
            {
                _mesh = new Mesh { name = "PooledBeamsMesh" };
                _mesh.MarkDynamic();
                _mesh.SetVertexBufferParams(MaxVertices, Layout);
                _mesh.SetIndexBufferParams(MaxIndices, IndexFormat.UInt16);
                _meshFilter.sharedMesh = _mesh;
            }

            if (!_buffersAllocated)
            {
                _vertices = new NativeArray<BeamVertex>(MaxVertices, Allocator.Persistent);
                _indices = new NativeArray<ushort>(MaxIndices, Allocator.Persistent);

                for (int q = 0; q < MaxQuads; q++)
                {
                    int vBase = q * 4;
                    int iBase = q * 6;
                    _indices[iBase + 0] = (ushort)(vBase + 0);
                    _indices[iBase + 1] = (ushort)(vBase + 1);
                    _indices[iBase + 2] = (ushort)(vBase + 2);
                    _indices[iBase + 3] = (ushort)(vBase + 0);
                    _indices[iBase + 4] = (ushort)(vBase + 2);
                    _indices[iBase + 5] = (ushort)(vBase + 3);
                }
                _mesh.SetIndexBufferData(_indices, 0, 0, MaxIndices, MeshUpdateFlags.DontValidateIndices);
                _buffersAllocated = true;
            }
        }

        private void OnDestroy()
        {
            if (_buffersAllocated)
            {
                if (_vertices.IsCreated) _vertices.Dispose();
                if (_indices.IsCreated) _indices.Dispose();
                _buffersAllocated = false;
            }
            if (_mesh != null)
            {
                Destroy(_mesh);
                _mesh = null;
            }
        }

        public void Rebuild(
            BeamSegment[] segments,
            int segmentCount,
            bool useGoldSkin,
            bool showGhostHint,
            Vector2 ghostStart,
            Vector2 ghostDir,
            float ghostLength)
        {
            EnsureInitialized();

            int quadIndex = 0;
            Vector2 minBounds = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 maxBounds = new Vector2(float.MinValue, float.MinValue);

            for (int i = 0; i < segmentCount && quadIndex < MaxQuads; i++)
            {
                BeamSegment seg = segments[i];
                Color32 col = BeamColorPalette.ToUnityColor(seg.Color, useGoldSkin);
                AppendQuad(ref quadIndex, seg.Start, seg.End, beamHalfWidth, col, ref minBounds, ref maxBounds);
            }

            if (showGhostHint && ghostLength > 0.1f)
            {
                Color32 ghostCol = new Color32(255, 210, 122, 115);
                const float dashLen = 0.35f;
                const float gapLen = 0.25f;
                float cursor = 0f;
                Vector2 dir = ghostDir.normalized;
                while (cursor < ghostLength && quadIndex < MaxQuads)
                {
                    float endCursor = Mathf.Min(ghostLength, cursor + dashLen);
                    Vector2 a = ghostStart + dir * cursor;
                    Vector2 b = ghostStart + dir * endCursor;
                    AppendQuad(ref quadIndex, a, b, beamHalfWidth * 0.7f, ghostCol, ref minBounds, ref maxBounds);
                    cursor += dashLen + gapLen;
                }
            }

            int vertCount = quadIndex * 4;
            int idxCount = quadIndex * 6;

            if (vertCount == 0)
            {
                _mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0), MeshUpdateFlags.DontRecalculateBounds);
                _mesh.bounds = new Bounds(Vector3.zero, Vector3.zero);
                return;
            }

            _mesh.SetVertexBufferData(_vertices, 0, 0, vertCount, 0, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
            SubMeshDescriptor desc = new SubMeshDescriptor(0, idxCount)
            {
                vertexCount = vertCount
            };
            _mesh.SetSubMesh(0, desc, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);

            Vector3 center = new Vector3((minBounds.x + maxBounds.x) * 0.5f, (minBounds.y + maxBounds.y) * 0.5f, 0f);
            Vector3 size = new Vector3(Mathf.Max(1f, maxBounds.x - minBounds.x + 1f), Mathf.Max(1f, maxBounds.y - minBounds.y + 1f), 1f);
            _mesh.bounds = new Bounds(center, size);
        }

        private void AppendQuad(
            ref int quadIndex,
            Vector2 a,
            Vector2 b,
            float halfW,
            Color32 col,
            ref Vector2 minBounds,
            ref Vector2 maxBounds)
        {
            Vector2 delta = b - a;
            float len = delta.magnitude;
            if (len < 0.002f) return;

            Vector2 dir = delta / len;
            Vector2 perp = new Vector2(-dir.y, dir.x) * halfW;

            Vector2 p0 = a - perp;
            Vector2 p1 = a + perp;
            Vector2 p2 = b + perp;
            Vector2 p3 = b - perp;

            float uEnd = len * uvTilePerUnit;
            int v = quadIndex * 4;

            _vertices[v + 0] = new BeamVertex { Position = new Vector3(p0.x, p0.y, 0f), Color = col, Uv = new Vector2(0f, 0f) };
            _vertices[v + 1] = new BeamVertex { Position = new Vector3(p1.x, p1.y, 0f), Color = col, Uv = new Vector2(0f, 1f) };
            _vertices[v + 2] = new BeamVertex { Position = new Vector3(p2.x, p2.y, 0f), Color = col, Uv = new Vector2(uEnd, 1f) };
            _vertices[v + 3] = new BeamVertex { Position = new Vector3(p3.x, p3.y, 0f), Color = col, Uv = new Vector2(uEnd, 0f) };

            if (p0.x < minBounds.x) minBounds.x = p0.x;
            if (p1.x < minBounds.x) minBounds.x = p1.x;
            if (p2.x < minBounds.x) minBounds.x = p2.x;
            if (p3.x < minBounds.x) minBounds.x = p3.x;
            if (p0.y < minBounds.y) minBounds.y = p0.y;
            if (p1.y < minBounds.y) minBounds.y = p1.y;
            if (p2.y < minBounds.y) minBounds.y = p2.y;
            if (p3.y < minBounds.y) minBounds.y = p3.y;

            if (p0.x > maxBounds.x) maxBounds.x = p0.x;
            if (p1.x > maxBounds.x) maxBounds.x = p1.x;
            if (p2.x > maxBounds.x) maxBounds.x = p2.x;
            if (p3.x > maxBounds.x) maxBounds.x = p3.x;
            if (p0.y > maxBounds.y) maxBounds.y = p0.y;
            if (p1.y > maxBounds.y) maxBounds.y = p1.y;
            if (p2.y > maxBounds.y) maxBounds.y = p2.y;
            if (p3.y > maxBounds.y) maxBounds.y = p3.y;

            quadIndex++;
        }
    }
}
