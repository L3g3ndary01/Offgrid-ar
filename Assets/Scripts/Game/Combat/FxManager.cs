using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>
    /// Pooled visual effects. Tracers, muzzle flashes, impacts and explosions are simple translucent shapes
    /// animated in code, which keeps draw calls and GC pressure low on phones.
    /// </summary>
    public sealed class FxManager : MonoBehaviour
    {
        private sealed class TracerFx
        {
            public GameObject Go;
            public LineRenderer Line;
            public Material Mat;
            public float Life;
            public float Duration;
            public float Width;
            public Color Color;
            public bool Active;
        }

        private sealed class BurstFx
        {
            public GameObject Go;
            public Transform T;
            public Material Mat;
            public float Life;
            public float Duration;
            public float StartSize;
            public float EndSize;
            public Color Color;
            public bool Active;
        }

        private TracerFx[] _tracers;
        private BurstFx[] _bursts;
        private int _nextTracer;
        private int _nextBurst;
        private Light _flashLight;
        private float _flashLife;

        public void Init()
        {
            _tracers = new TracerFx[20];
            for (int i = 0; i < _tracers.Length; i++)
            {
                var go = new GameObject("Tracer" + i);
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.numCapVertices = 2;
                line.startWidth = 0.03f;
                line.endWidth = 0.03f;
                line.loop = false;
                Material mat = MaterialFactory.UnlitInstance(Color.white, true);
                line.sharedMaterial = mat;
                line.enabled = false;
                go.SetActive(false);
                _tracers[i] = new TracerFx { Go = go, Line = line, Mat = mat };
            }

            _bursts = new BurstFx[36];
            for (int i = 0; i < _bursts.Length; i++)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "Burst" + i;
                Collider col = go.GetComponent<Collider>();
                if (col != null) col.enabled = false;
                go.transform.SetParent(transform, false);
                Material mat = MaterialFactory.UnlitInstance(Color.white, true);
                Renderer r = go.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = mat;
                go.SetActive(false);
                _bursts[i] = new BurstFx { Go = go, T = go.transform, Mat = mat };
            }

            var lightGo = new GameObject("FlashLight");
            lightGo.transform.SetParent(transform, false);
            _flashLight = lightGo.AddComponent<Light>();
            _flashLight.type = LightType.Point;
            _flashLight.range = 9f;
            _flashLight.intensity = 0f;
            _flashLight.enabled = false;
        }

        public void Tracer(Vector3 from, Vector3 to, Color color, float width = 0.035f, float life = 0.08f)
        {
            if (_tracers == null) return;
            TracerFx t = _tracers[_nextTracer];
            _nextTracer = (_nextTracer + 1) % _tracers.Length;
            t.Active = true;
            t.Life = life;
            t.Duration = life;
            t.Width = width;
            t.Color = color;
            t.Line.SetPosition(0, from);
            t.Line.SetPosition(1, to);
            t.Line.startWidth = width;
            t.Line.endWidth = width * 0.6f;
            t.Line.startColor = color;
            t.Line.endColor = color;
            if (t.Mat != null) t.Mat.color = color;
            t.Go.SetActive(true);
            t.Line.enabled = true;
        }

        public void Burst(Vector3 position, Color color, float startSize, float endSize, float life)
        {
            if (_bursts == null) return;
            BurstFx b = _bursts[_nextBurst];
            _nextBurst = (_nextBurst + 1) % _bursts.Length;
            b.Active = true;
            b.Life = life;
            b.Duration = life;
            b.StartSize = startSize;
            b.EndSize = endSize;
            b.Color = color;
            b.T.position = position;
            b.T.localScale = Vector3.one * startSize;
            if (b.Mat != null) b.Mat.color = color;
            b.Go.SetActive(true);
        }

        public void MuzzleFlash(Vector3 position, Color color, float size, float life = 0.06f)
        {
            Burst(position, MaterialFactory.WithAlpha(color, 0.9f), size, size * 1.8f, life);
            if (_flashLight != null)
            {
                _flashLight.transform.position = position;
                _flashLight.color = color;
                _flashLight.enabled = true;
                _flashLight.intensity = 2.2f;
                _flashLife = 0.05f;
            }
        }

        public void Impact(Vector3 position, Color color)
        {
            Burst(position, MaterialFactory.WithAlpha(color, 0.95f), 0.08f, 0.45f, 0.16f);
        }

        public void Explosion(Vector3 position, float radius, Color color)
        {
            Burst(position, MaterialFactory.WithAlpha(color, 0.85f), radius * 0.3f, radius * 2f, 0.32f);
            Burst(position + Vector3.up * 0.2f, MaterialFactory.WithAlpha(new Color(1f, 0.9f, 0.6f, 1f), 0.8f), radius * 0.15f, radius * 1.2f, 0.2f);
            Burst(position + Vector3.up * 0.4f, MaterialFactory.WithAlpha(new Color(0.25f, 0.25f, 0.28f, 1f), 0.5f), radius * 0.5f, radius * 1.6f, 0.55f);
            if (_flashLight != null)
            {
                _flashLight.transform.position = position;
                _flashLight.color = color;
                _flashLight.range = radius * 3f;
                _flashLight.enabled = true;
                _flashLight.intensity = 4f;
                _flashLife = 0.14f;
            }
        }

        public void ElectricPulse(Vector3 position, float radius, Color color)
        {
            Burst(position, MaterialFactory.WithAlpha(color, 0.6f), 0.4f, radius * 2.1f, 0.38f);
            Burst(position, MaterialFactory.WithAlpha(new Color(0.8f, 0.95f, 1f, 1f), 0.6f), 0.2f, radius * 1.4f, 0.5f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_tracers != null)
            {
                for (int i = 0; i < _tracers.Length; i++)
                {
                    TracerFx t = _tracers[i];
                    if (!t.Active) continue;
                    t.Life -= dt;
                    if (t.Life <= 0f)
                    {
                        t.Active = false;
                        t.Line.enabled = false;
                        t.Go.SetActive(false);
                        continue;
                    }
                    float k = t.Life / t.Duration;
                    t.Line.startWidth = t.Width * k;
                    t.Line.endWidth = t.Width * 0.6f * k;
                    t.Line.startColor = new Color(t.Color.r, t.Color.g, t.Color.b, t.Color.a * k);
                }
            }
            if (_bursts != null)
            {
                for (int i = 0; i < _bursts.Length; i++)
                {
                    BurstFx b = _bursts[i];
                    if (!b.Active) continue;
                    b.Life -= dt;
                    if (b.Life <= 0f)
                    {
                        b.Active = false;
                        b.Go.SetActive(false);
                        continue;
                    }
                    float k = 1f - b.Life / b.Duration;
                    float size = Mathf.Lerp(b.StartSize, b.EndSize, k);
                    b.T.localScale = new Vector3(size, size, size);
                    if (b.Mat != null) b.Mat.color = new Color(b.Color.r, b.Color.g, b.Color.b, b.Color.a * (1f - k));
                }
            }
            if (_flashLight != null && _flashLight.enabled)
            {
                _flashLife -= dt;
                _flashLight.intensity = Mathf.Max(0f, _flashLight.intensity - dt * 30f);
                if (_flashLife <= 0f)
                {
                    _flashLight.enabled = false;
                    _flashLight.intensity = 0f;
                }
            }
        }
    }
}
