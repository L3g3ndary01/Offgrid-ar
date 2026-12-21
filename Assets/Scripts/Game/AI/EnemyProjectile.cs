using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>Slow, visible drone shot. It can be dodged, blocked by an energy shield or absorbed by cover.</summary>
    public sealed class EnemyProjectile : MonoBehaviour
    {
        public bool Finished;
        public float Damage;

        private GameApp _app;
        private Vector3 _direction;
        private float _speed;
        private float _life;
        private float _age;
        private Vector3 _scale;
        private Material _material;
        private Color _color;

        public static EnemyProjectile Launch(GameApp app, Vector3 origin, Vector3 direction, float speed, float damage, Color color, float radius = 0.16f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "EnemyShot";
            Collider col = go.GetComponent<Collider>();
            if (col != null) col.enabled = false;
            go.transform.position = origin;
            Vector3 size = new Vector3(radius * 2f, radius * 2f, radius * 2f);
            go.transform.localScale = size;
            Material mat = MaterialFactory.UnlitInstance(color, true);
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = mat;

            var projectile = go.AddComponent<EnemyProjectile>();
            projectile._scale = size;
            projectile._app = app;
            projectile._direction = direction.normalized;
            projectile._speed = speed;
            projectile.Damage = damage;
            projectile._life = 5f;
            projectile._material = mat;
            projectile._color = color;
            return projectile;
        }

        public void Tick(float dt)
        {
            if (Finished) return;
            _age += dt;
            _life -= dt;
            Vector3 pos = transform.position + _direction * _speed * dt;
            transform.position = pos;
            float pulse = 1f + 0.18f * Mathf.Sin(_age * 26f);
            transform.localScale = _scale * pulse;

            float groundY = _app != null && _app.Field != null && _app.Field.IsPlaced ? _app.Field.GroundY : 0f;
            if (pos.y <= groundY + 0.04f)
            {
                if (_app != null && _app.Fx != null) _app.Fx.Impact(pos, _color);
                Finish();
                return;
            }

            for (int i = 0; i < ShieldBarrier.All.Count; i++)
            {
                ShieldBarrier barrier = ShieldBarrier.All[i];
                if (barrier == null || barrier.IsBroken) continue;
                if (Vector3.Distance(pos, barrier.transform.position) <= barrier.Radius + 0.1f)
                {
                    barrier.Absorb(Damage);
                    if (_app != null && _app.Fx != null) _app.Fx.Impact(pos, new Color(0.35f, 0.72f, 1f, 1f));
                    if (_app != null && _app.Audio != null) _app.Audio.PlayAt(SoundId.Hit, pos, 0.4f, 1.2f);
                    Finish();
                    return;
                }
            }

            if (_app != null && _app.PlayerCombat != null && _app.PlayerCombat.IsAlive && _app.Rig != null)
            {
                Vector3 playerCenter = _app.Rig.Position;
                if (!_app.Rig.IsAr) playerCenter = _app.Rig.GroundPosition + Vector3.up * 1.15f;
                float hitRadius = 0.5f;
                if (Vector3.Distance(pos, playerCenter) <= hitRadius)
                {
                    var info = new DamageInfo
                    {
                        Amount = Damage, FromPlayer = false, SourceId = "drone", Point = pos, Direction = _direction
                    };
                    _app.PlayerCombat.ApplyDamage(Damage, info);
                    if (_app.Fx != null) _app.Fx.Impact(pos, new Color(1f, 0.35f, 0.35f, 1f));
                    Finish();
                    return;
                }
            }

            if (_life <= 0f) Finish();
        }

        private void Finish()
        {
            if (Finished) return;
            Finished = true;
            Destroy(gameObject);
        }
    }
}
