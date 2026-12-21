using System.Collections.Generic;
using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>
    /// The playable rectangle inside the real room. Field-local coordinates: origin at the centre,
    /// X = right, Z = forward, Y = up, distances in metres.
    /// </summary>
    public sealed class Battlefield : MonoBehaviour
    {
        public const float MinSize = 2f;
        public const float MaxSize = 10f;
        public const float DefaultSoloSize = 3f;
        public const float DefaultSmallMpSize = 5f;
        public const float DefaultLargeMpSize = 8f;

        public Transform Root { get; private set; }
        public float Width { get; private set; }
        public float Depth { get; private set; }
        public bool IsPlaced { get; private set; }
        public float HalfWidth { get { return Width * 0.5f; } }
        public float HalfDepth { get { return Depth * 0.5f; } }
        public Vector3 Center { get { return Root != null ? Root.position : Vector3.zero; } }

        private GameObject _visualRoot;
        private LineRenderer _outline;
        private LineRenderer _midlineA;
        private LineRenderer _midlineB;
        private Material _lineMat;
        private Material _floorMat;
        private Color _currentColor;
        private float _pulse;

        private static readonly Color IdleColor = new Color(0.18f, 0.55f, 1f, 0.95f);
        private static readonly Color WarnColor = new Color(1f, 0.48f, 0.1f, 0.95f);
        private static readonly Color DangerColor = new Color(1f, 0.23f, 0.3f, 0.95f);

        public static Battlefield Create(Transform parent)
        {
            var go = new GameObject("Battlefield");
            go.transform.SetParent(parent, false);
            var field = go.AddComponent<Battlefield>();
            field.Init();
            return field;
        }

        public void Init()
        {
            var rootGo = new GameObject("FieldRoot");
            rootGo.transform.SetParent(transform, false);
            Root = rootGo.transform;
            _visualRoot = new GameObject("Visuals");
            _visualRoot.transform.SetParent(Root, false);

            _lineMat = MaterialFactory.UnlitInstance(IdleColor, true);
            _floorMat = MaterialFactory.Unlit(new Color(0.18f, 0.55f, 1f, 0.06f), true);

            _outline = CreateLine("Boundary", 4, true, 0.06f);
            _midlineA = CreateLine("MidlineX", 2, false, 0.025f);
            _midlineB = CreateLine("MidlineZ", 2, false, 0.025f);

            // Corner posts make the volume easier to read in AR.
            for (int i = 0; i < 4; i++)
            {
                Transform post = ProceduralModels.CreatePart(PrimitiveType.Cylinder, "Post" + i, _visualRoot.transform, Vector3.zero, new Vector3(0.035f, 0.3f, 0.035f), Vector3.zero, MaterialFactory.Lit(new Color(0.18f, 0.55f, 1f, 1f), 2.2f));
                post.name = "Post" + i;
            }

            _currentColor = IdleColor;
            IsPlaced = false;
            Root.gameObject.SetActive(false);
        }

        private LineRenderer CreateLine(string name, int points, bool loop, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_visualRoot.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = points;
            line.loop = loop;
            line.startWidth = width;
            line.endWidth = width;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.sharedMaterial = _lineMat;
            line.startColor = IdleColor;
            line.endColor = IdleColor;
            return line;
        }

        /// <summary>Places the field with its centre at worldPos, rotated yawDegrees around the vertical axis.</summary>
        public void Place(Vector3 worldPos, float yawDegrees, float width, float depth)
        {
            Width = Mathf.Clamp(width, MinSize, MaxSize);
            Depth = Mathf.Clamp(depth, MinSize, MaxSize);
            Root.position = worldPos;
            Root.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            IsPlaced = true;
            Root.gameObject.SetActive(true);
            RebuildVisuals();
        }

        public void Clear()
        {
            IsPlaced = false;
            if (Root != null) Root.gameObject.SetActive(false);
        }

        public void SetVisualsVisible(bool visible)
        {
            if (_visualRoot != null) _visualRoot.SetActive(visible);
        }

        private void RebuildVisuals()
        {
            float hw = HalfWidth;
            float hd = HalfDepth;
            float h = 0.03f;
            _outline.SetPosition(0, new Vector3(-hw, h, -hd));
            _outline.SetPosition(1, new Vector3(hw, h, -hd));
            _outline.SetPosition(2, new Vector3(hw, h, hd));
            _outline.SetPosition(3, new Vector3(-hw, h, hd));
            _midlineA.SetPosition(0, new Vector3(0f, h * 0.6f, -hd));
            _midlineA.SetPosition(1, new Vector3(0f, h * 0.6f, hd));
            _midlineB.SetPosition(0, new Vector3(-hw, h * 0.6f, 0f));
            _midlineB.SetPosition(1, new Vector3(hw, h * 0.6f, 0f));
            _midlineA.startWidth = 0.02f; _midlineA.endWidth = 0.02f;
            _midlineB.startWidth = 0.02f; _midlineB.endWidth = 0.02f;

            // Corner posts
            int index = 0;
            Vector3[] corners =
            {
                new Vector3(-hw, 0.3f, -hd), new Vector3(hw, 0.3f, -hd),
                new Vector3(hw, 0.3f, hd), new Vector3(-hw, 0.3f, hd)
            };
            for (int c = 0; c < _visualRoot.transform.childCount && index < corners.Length; c++)
            {
                Transform child = _visualRoot.transform.GetChild(c);
                if (child.name.StartsWith("Post"))
                {
                    child.localPosition = corners[index];
                    index++;
                }
            }

            // Floor pad
            Transform floor = _visualRoot.transform.Find("FloorPad");
            if (floor == null)
            {
                floor = ProceduralModels.CreatePart(PrimitiveType.Cube, "FloorPad", _visualRoot.transform, Vector3.zero, new Vector3(Width, 0.01f, Depth), Vector3.zero, _floorMat);
            }
            floor.localPosition = new Vector3(0f, -0.006f, 0f);
            floor.localScale = new Vector3(Width, 0.01f, Depth);
        }

        // ---------------------------------------------------------------- geometry helpers

        public Vector3 WorldToLocal(Vector3 worldPos)
        {
            return Root.InverseTransformPoint(worldPos);
        }

        public Vector3 LocalToWorld(Vector3 localPos)
        {
            return Root.TransformPoint(localPos);
        }

        public float GroundY { get { return Root != null ? Root.position.y : 0f; } }

        public bool IsInside(Vector3 worldPos, float margin = 0f)
        {
            if (!IsPlaced) return false;
            Vector3 local = WorldToLocal(worldPos);
            return Mathf.Abs(local.x) <= HalfWidth - margin && Mathf.Abs(local.z) <= HalfDepth - margin;
        }

        /// <summary>Positive inside the field (distance to nearest edge), negative outside.</summary>
        public float SignedDistanceToBoundary(Vector3 worldPos)
        {
            if (!IsPlaced) return 99f;
            Vector3 local = WorldToLocal(worldPos);
            float dx = HalfWidth - Mathf.Abs(local.x);
            float dz = HalfDepth - Mathf.Abs(local.z);
            return Mathf.Min(dx, dz);
        }

        /// <summary>Clamps a world position into the field (with margin) and keeps its height.</summary>
        public Vector3 ClampToBounds(Vector3 worldPos, float margin = 0.3f)
        {
            if (!IsPlaced) return worldPos;
            Vector3 local = WorldToLocal(worldPos);
            float limitX = Mathf.Max(0.05f, HalfWidth - margin);
            float limitZ = Mathf.Max(0.05f, HalfDepth - margin);
            local.x = Mathf.Clamp(local.x, -limitX, limitX);
            local.z = Mathf.Clamp(local.z, -limitZ, limitZ);
            return LocalToWorld(local);
        }

        /// <summary>Projects a world position onto the field ground plane.</summary>
        public Vector3 GroundPoint(Vector3 worldPos)
        {
            Vector3 local = WorldToLocal(worldPos);
            local.y = 0f;
            return LocalToWorld(local);
        }

        /// <summary>Random ground-level point inside the field, at least minDistance from avoidWorld when possible.</summary>
        public Vector3 RandomPointInside(float margin, IRandomSource rng, Vector3 avoidWorld, float minDistanceFromAvoid)
        {
            float limitX = Mathf.Max(0.1f, HalfWidth - margin);
            float limitZ = Mathf.Max(0.1f, HalfDepth - margin);
            Vector3 best = Center;
            float bestDistance = -1f;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float x = rng.Range(-limitX, limitX);
                float z = rng.Range(-limitZ, limitZ);
                Vector3 candidate = LocalToWorld(new Vector3(x, 0f, z));
                float dist = Vector3.Distance(new Vector3(candidate.x, 0f, candidate.z), new Vector3(avoidWorld.x, 0f, avoidWorld.z));
                if (dist >= minDistanceFromAvoid) return candidate;
                if (dist > bestDistance) { bestDistance = dist; best = candidate; }
            }
            return best;
        }

        /// <summary>Sets the boundary colour feedback: 0 = safe, 1 = approaching edge, 2 = outside.</summary>
        public void SetWarningLevel(int level)
        {
            if (_lineMat == null || _outline == null) return;
            Color target = level >= 2 ? DangerColor : (level == 1 ? WarnColor : IdleColor);
            _currentColor = Color.Lerp(_currentColor, target, 0.25f);
            _pulse += Time.deltaTime * (level >= 1 ? 9f : 3f);
            float pulse = level >= 1 ? 0.75f + 0.25f * Mathf.Sin(_pulse) : 1f;
            Color c = new Color(_currentColor.r, _currentColor.g, _currentColor.b, _currentColor.a * pulse);
            _lineMat.color = c;
            _outline.startColor = c;
            _outline.endColor = c;
        }
    }
}
