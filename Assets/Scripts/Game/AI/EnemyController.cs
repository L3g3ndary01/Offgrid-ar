using System;
using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>
    /// AI for the four drone archetypes: Scout (fast, weaving), Combat (burst fire), Heavy (slow, tanky) and
    /// Elite (fast bursts plus high health). In Drone Survival, Scouts become low-flying rushers that ram the player.
    /// Zombies (solo and co-op Zombie Horde): walkers, runners and brutes are ground-level melee rushers; spitters
    /// keep their range and fire projectiles. Zombie models stand at torso height and stay on the floor when stunned.
    /// </summary>
    public sealed class EnemyController : MonoBehaviour
    {
        public EnemyDef Def { get; private set; }
        public EnemyType Type { get { return Def != null ? Def.Type : EnemyType.ScoutDrone; } }
        /// <summary>True for the Zombie Horde types (walker, runner, brute, spitter).</summary>
        public bool IsZombie { get { return Def != null && CombatMath.IsZombieType(Def.Type); } }
        public Damageable Damageable { get; private set; }
        public bool IsRusher { get; private set; }
        public bool Passive { get; private set; }
        public int Wave { get; private set; }
        public float AttackDamage { get; private set; }
        public float MoveSpeed { get; private set; }
        public bool IsAlive { get { return !_dead && Damageable != null && Damageable.IsAlive; } }
        public bool IsStunned { get { return Time.time < _stunUntil; } }
        public float BodyRadius { get { return Def != null ? Def.Radius * Mathf.Max(0.75f, Def.ModelScale) : 0.3f; } }
        /// <summary>Radius of the hit sphere used by player shots and the crosshair target label.</summary>
        public float AimRadius { get { return Def != null ? Mathf.Max(0.34f, CombatMath.EnemyHitRadius(Def)) : 0.34f; } }

        public event Action<EnemyController, DamageInfo> Killed;

        /// <summary>Removes all listeners before the enemy returns to the pool (called by EnemyRegistry).</summary>
        public void ClearKilledHandlers()
        {
            Killed = null;
        }

        private EnemyRegistry _registry;
        private GameApp _app;
        private PlayerRig _rig;
        private Battlefield _field;
        private FxManager _fx;
        private AudioService _audio;
        private Color _accent;
        private GameObject _model;
        private Transform _healthBg;
        private Transform _healthFill;
        private float _barWidth;

        private bool _dead;
        private float _stunUntil;
        private float _nextAttackTime;
        private float _nextBurstTime;
        private int _burstLeft;
        private float _orbitDir = 1f;
        private float _orbitPhase;
        private float _age;
        private float _retreatUntil;
        private float _sparkTimer;
        private float _nextThinkTime;

        /// <summary>Called by EnemyRegistry when a pooled instance is first created.</summary>
        public void BuildVisual(GameApp app, EnemyDef def, GameObject model, Damageable damageable)
        {
            Def = def;
            _model = model;
            Damageable = damageable;
            _accent = MaterialFactory.ParseHex(def.ColorHex, new Color(0.2f, 0.8f, 1f, 1f));
            _healthBg = ProceduralModels.FindChild(model.transform, "HealthBg");
            _healthFill = ProceduralModels.FindChild(model.transform, "HealthFill");
            if (_healthFill != null) _barWidth = _healthFill.localScale.x;
            Bind(app);
        }

        private void Bind(GameApp app)
        {
            _app = app;
            _registry = app.Enemies;
            _rig = app.Rig;
            _field = app.Field;
            _fx = app.Fx;
            _audio = app.Audio;
        }

        public void Activate(GameApp app, Vector3 worldPos, int wave, float maxHealth, float attackDamage, float moveSpeed, bool rusher, bool passive, float orbitDir, float orbitPhase)
        {
            Bind(app);
            transform.position = worldPos;
            Wave = wave;
            AttackDamage = attackDamage;
            MoveSpeed = Mathf.Max(0.2f, moveSpeed);
            IsRusher = rusher;
            Passive = passive;
            _orbitDir = orbitDir >= 0f ? 1f : -1f;
            _orbitPhase = orbitPhase;
            _dead = false;
            _stunUntil = 0f;
            _age = 0f;
            _burstLeft = 0;
            _retreatUntil = 0f;
            _nextAttackTime = Time.time + 0.8f + orbitPhase * 0.35f;
            _nextBurstTime = 0f;
            _sparkTimer = 0f;
            _nextThinkTime = 0f;
            if (Damageable != null)
            {
                Damageable.Setup(Faction.Enemy, maxHealth, "enemy", Def.Id);
            }
            UpdateHealthBar();
            if (_model != null)
            {
                _model.transform.localPosition = Vector3.zero;
                _model.transform.localScale = Vector3.one;
            }
        }

        public float TakeDamage(float amount, DamageInfo info)
        {
            if (_dead || Damageable == null || !Damageable.IsAlive) return 0f;
            float applied = Damageable.ApplyDamage(amount, info);
            UpdateHealthBar();
            if (!Damageable.IsAlive) Die(info);
            return applied;
        }

        public void ApplyStun(float seconds)
        {
            if (_dead || seconds <= 0f) return;
            _stunUntil = Mathf.Max(_stunUntil, Time.time + seconds);
            _burstLeft = 0;
        }

        public void Kill(bool byPlayer)
        {
            if (_dead) return;
            var info = new DamageInfo { FromPlayer = byPlayer, IsArea = true, SourceId = byPlayer ? "local" : "system" };
            Damageable.ApplyDamage(Damageable.Health + 1f, info);
            Die(info);
        }

        /// <summary>Removes the enemy without kill rewards (match end, cleanup).</summary>
        public void Despawn()
        {
            if (_dead) return;
            _dead = true;
            if (_registry != null) _registry.Release(this);
        }

        private void Die(DamageInfo info)
        {
            if (_dead) return;
            _dead = true;
            if (_fx != null) _fx.Explosion(transform.position, 0.45f + BodyRadius, _accent);
            if (_audio != null) _audio.PlayAt(SoundId.Explosion, transform.position, 0.5f, 1.15f);
            if (Killed != null) Killed(this, info);
            if (_registry != null) _registry.Release(this);
        }

        private void UpdateHealthBar()
        {
            if (_healthFill == null || Damageable == null) return;
            float frac = Damageable.HealthFraction;
            bool show = frac < 0.999f && frac > 0f && _barWidth > 0f;
            if (_healthBg != null && _healthBg.gameObject.activeSelf != show) _healthBg.gameObject.SetActive(show);
            if (_healthFill.gameObject.activeSelf != show) _healthFill.gameObject.SetActive(show);
            if (!show) return;
            float w = Mathf.Max(0.001f, _barWidth * frac);
            _healthFill.localScale = new Vector3(w, _healthFill.localScale.y, _healthFill.localScale.z);
            Vector3 p = _healthFill.localPosition;
            _healthFill.localPosition = new Vector3(-(_barWidth - w) * 0.5f, p.y, p.z);
        }

        private void Update()
        {
            if (_dead || Def == null || _app == null || _rig == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _age += dt;

            Vector3 playerCenter = _rig.IsAr ? _rig.Position : _rig.GroundPosition + Vector3.up * 1.1f;
            Vector3 playerGround = _rig.GroundPosition;

            if (IsStunned)
            {
                // Stunned enemies jitter and spark but do not move or shoot. Drones sink low; zombies stay upright on the floor.
                Vector3 pos = transform.position;
                float groundY = GroundY;
                float stunHeight = IsZombie ? Def.HoverHeight : 0.55f;
                float sinkY = groundY + stunHeight + Mathf.Sin(_age * 30f) * 0.03f;
                pos.y = Mathf.MoveTowards(pos.y, sinkY, dt * 2.5f);
                transform.position = pos;
                _sparkTimer -= dt;
                if (_sparkTimer <= 0f && _fx != null)
                {
                    _sparkTimer = 0.22f;
                    _fx.Burst(pos + UnityEngine.Random.insideUnitSphere * 0.25f, new Color(0.4f, 0.8f, 1f, 0.9f), 0.07f, 0.3f, 0.2f);
                }
                return;
            }

            Vector3 flatToPlayer = new Vector3(playerGround.x - transform.position.x, 0f, playerGround.z - transform.position.z);
            float flatDistance = flatToPlayer.magnitude;
            Vector3 dirToPlayer = flatDistance > 0.01f ? flatToPlayer / flatDistance : Vector3.forward;

            // Smoke blinds drones: they hold position and cannot fire while the player is behind a cloud.
            bool blind = SmokeClouds.PointInside(transform.position) || SmokeClouds.BlocksSegment(transform.position, playerCenter);
            if (blind)
            {
                Hover(dt, transform.position.x, transform.position.z);
                return;
            }

            // ----- movement
            float speed = MoveSpeed * (IsRusher ? 1.15f : 1f);
            if (IsRusher)
            {
                float stopDistance = Mathf.Max(0.9f, Def.MeleeRange * 0.8f);
                if (Time.time < _retreatUntil)
                {
                    MoveFlat(-dirToPlayer * speed * 0.8f * dt);
                }
                else if (flatDistance > stopDistance)
                {
                    Vector3 weave = new Vector3(-dirToPlayer.z, 0f, dirToPlayer.x) * Mathf.Sin(_age * 3.2f + _orbitPhase) * 0.45f;
                    MoveFlat((dirToPlayer + weave).normalized * speed * dt);
                }
            }
            else
            {
                _orbitPhase += dt * _orbitDir * 0.75f;
                float preferred = Mathf.Max(2.2f, Def.PreferredRange);
                float weave = Mathf.Sin(_age * 1.3f + _orbitPhase * 0.4f) * 0.12f;
                float desired = preferred * (1f + weave);
                float radial;
                if (flatDistance > desired + 0.8f) radial = 1f;
                else if (flatDistance < desired - 0.8f) radial = -1f;
                else radial = 0f;
                Vector3 tangential = new Vector3(-dirToPlayer.z, 0f, dirToPlayer.x) * _orbitDir;
                float strafeAmount = Def.Strafes ? 0.85f : 0f;
                // When too close, always back off; when far away, close in directly.
                Vector3 moveDir = dirToPlayer * radial + tangential * strafeAmount;
                if (moveDir.sqrMagnitude > 0.001f) MoveFlat(moveDir.normalized * speed * dt);
            }

            // Keep the enemy inside the field boundary when one is placed.
            Vector3 clamped = _field != null && _field.IsPlaced ? _field.ClampToBounds(transform.position, 0.45f) : transform.position;
            // Zombies stand on the floor at torso height; rusher drones fly low.
            float hoverBase = IsZombie ? Def.HoverHeight : (IsRusher ? Def.HoverHeight * 0.55f : Def.HoverHeight);
            float bobAmp = IsZombie ? 0.03f : 0.12f;
            float targetY = GroundY + hoverBase + Mathf.Sin(_age * 2.1f + _orbitPhase) * bobAmp;
            Hover(dt, clamped.x, clamped.z, targetY);

            // Face the player.
            if (flatDistance > 0.01f)
            {
                Quaternion look = Quaternion.LookRotation(dirToPlayer, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, Mathf.Clamp01(dt * 5f));
            }

            if (Passive) return;

            // ----- attack
            if (IsRusher)
            {
                if (flatDistance <= Def.MeleeRange && Time.time >= _nextAttackTime)
                {
                    _nextAttackTime = Time.time + Def.AttackInterval;
                    _retreatUntil = Time.time + 0.55f;
                    var info = new DamageInfo { Amount = AttackDamage, FromPlayer = false, SourceId = "rusher", Point = playerCenter, IsMelee = true };
                    if (_app.PlayerCombat != null) _app.PlayerCombat.ApplyDamage(AttackDamage, info);
                    if (_fx != null) _fx.Burst(playerCenter, new Color(1f, 0.4f, 0.25f, 0.85f), 0.25f, 0.9f, 0.22f);
                    if (_audio != null) _audio.Play(SoundId.PlayerHurt, 0.6f);
                }
                return;
            }

            if (flatDistance <= Def.AttackRange)
            {
                if (_burstLeft <= 0 && Time.time >= _nextAttackTime)
                {
                    _burstLeft = Mathf.Max(1, Def.BurstCount);
                    _nextAttackTime = Time.time + Def.AttackInterval;
                    _nextBurstTime = Time.time;
                }
                if (_burstLeft > 0 && Time.time >= _nextBurstTime)
                {
                    FireProjectile(playerCenter);
                    _burstLeft--;
                    _nextBurstTime = Time.time + 0.14f;
                }
            }
        }

        private void MoveFlat(Vector3 delta)
        {
            Vector3 p = transform.position + delta;
            if (_field != null && _field.IsPlaced)
            {
                Vector3 clamped = _field.ClampToBounds(p, 0.45f);
                p.x = clamped.x;
                p.z = clamped.z;
            }
            transform.position = p;
        }

        private void Hover(float dt, float x, float z, float targetY = float.NaN)
        {
            Vector3 pos = transform.position;
            if (float.IsNaN(targetY)) targetY = pos.y;
            float groundY = GroundY;
            float bob = IsStunned ? 0f : Mathf.Sin(_age * 2.1f + _orbitPhase) * 0.08f;
            pos.x = Mathf.MoveTowards(pos.x, x, Mathf.Abs(x - pos.x) > 0.0001f ? 6f * dt + Mathf.Abs(x - pos.x) * 0.35f : 0f);
            pos.z = Mathf.MoveTowards(pos.z, z, Mathf.Abs(z - pos.z) > 0.0001f ? 6f * dt + Mathf.Abs(z - pos.z) * 0.35f : 0f);
            pos.y = Mathf.MoveTowards(pos.y, targetY + groundY + bob, dt * 4f);
            transform.position = pos;
        }

        private float GroundY { get { return _field != null && _field.IsPlaced ? _field.GroundY : 0f; } }

        private void FireProjectile(Vector3 playerCenter)
        {
            Vector3 origin = transform.position + (playerCenter - transform.position).normalized * (BodyRadius + 0.2f);
            Vector3 dir = (playerCenter - origin).normalized;
            // Slight inaccuracy so fast strafing is rewarded.
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            dir = (dir + right * UnityEngine.Random.Range(-0.035f, 0.035f) + Vector3.up * UnityEngine.Random.Range(-0.025f, 0.025f)).normalized;
            if (_registry != null)
            {
                _registry.LaunchProjectile(origin, dir, Def.ProjectileSpeed, AttackDamage, _accent);
            }
            if (_fx != null) _fx.Burst(origin, _accent, 0.12f, 0.42f, 0.12f);
            if (_audio != null) _audio.PlayAt(SoundId.EnemyShot, origin, 0.45f, UnityEngine.Random.Range(0.92f, 1.08f));
        }
    }
}
