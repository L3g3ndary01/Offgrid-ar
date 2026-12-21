using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>
    /// A virtual device placed on the battlefield by the equipment controller: thrown grenades, the smoke cloud,
    /// the energy shield, the proximity mine or the healing device. All effects are code-driven.
    /// </summary>
    public sealed class DeployedEquipment : MonoBehaviour
    {
        public EquipmentDef Def { get; private set; }
        public bool Finished { get; private set; }
        /// <summary>True for devices spawned only to show another player's equipment use in multiplayer.</summary>
        public bool IsRemoteOnly { get; set; }

        private GameApp _app;
        private FxManager _fx;
        private AudioService _audio;
        private PlayerRig _rig;
        private Battlefield _field;

        private Vector3 _startPos;
        private Vector3 _targetPos;
        private Vector3 _ownerGround;
        private float _radius;
        private float _power;
        private float _duration;
        private float _age;
        private float _timer;
        private int _phase; // 0 = flying, 1 = active
        private float _flyTime;
        private GameObject _visual;
        private ShieldBarrier _shield;
        private SmokeClouds.Cloud _cloud;
        private float _beepTimer;
        private float _healRemaining;
        private float _healRate;
        private float _pulseTimer;
        private float _triggerTimer;
        private float _armedAt;
        private bool _mineArmed;
        private bool _empDetonated;
        private Color _accent;

        private static readonly Color FragColor = new Color(1f, 0.48f, 0.1f, 1f);
        private static readonly Color EmpColor = new Color(0.25f, 0.75f, 1f, 1f);
        private static readonly Color HeatColor = new Color(0.24f, 0.9f, 0.52f, 1f);

        public static DeployedEquipment Spawn(GameApp app, EquipmentDef def, Vector3 startPos, Vector3 targetPos)
        {
            var go = new GameObject("Deployed_" + def.Id);
            if (app.Field != null && app.Field.Root != null) go.transform.SetParent(app.Field.Root, false);
            else go.transform.SetParent(app.transform, false);
            go.transform.position = targetPos;
            var device = go.AddComponent<DeployedEquipment>();
            device.Setup(app, def, startPos, targetPos);
            return device;
        }

        private void Setup(GameApp app, EquipmentDef def, Vector3 startPos, Vector3 targetPos)
        {
            _app = app;
            Def = def;
            _fx = app.Fx;
            _audio = app.Audio;
            _rig = app.Rig;
            _field = app.Field;
            _radius = def.Radius;
            _power = def.Power;
            _duration = def.Duration;
            _startPos = startPos;
            _targetPos = targetPos;
            _ownerGround = _rig != null ? _rig.GroundPosition : targetPos;
            _age = 0f;
            _timer = 0f;
            Finished = false;

            switch (def.Type)
            {
                case EquipmentType.FragGrenade:
                    _accent = FragColor;
                    BeginFlight(0.55f, 1.0f, FragColor);
                    break;
                case EquipmentType.EmpGrenade:
                    _accent = EmpColor;
                    BeginFlight(0.55f, 1.0f, EmpColor);
                    break;
                case EquipmentType.SmokeGrenade:
                    _accent = new Color(0.65f, 0.72f, 0.82f, 1f);
                    BeginFlight(0.6f, 1.3f, _accent);
                    break;
                case EquipmentType.EnergyShield:
                    _phase = 1;
                    BeginShield();
                    break;
                case EquipmentType.ProximityMine:
                    _phase = 1;
                    BeginMine();
                    break;
                case EquipmentType.HealingDevice:
                    _phase = 1;
                    BeginHeal();
                    break;
            }
        }

        // ---------------------------------------------------------------- start phases

        private void BeginFlight(float flyTime, float arcHeight, Color color)
        {
            _phase = 0;
            _flyTime = flyTime;
            _age = 0f;
            _arcHeight = arcHeight;
            _visual = ProceduralModels.BuildGrenadeVisual(Def.Type, transform);
        }

        private float _arcHeight;

        private void BeginShield()
        {
            float r = Mathf.Max(0.9f, _radius * 0.55f);
            Vector3 center = _targetPos;
            center.y = GroundY + 1.15f;
            transform.position = center;
            Vector3 flat = new Vector3(center.x - _ownerGround.x, 0f, center.z - _ownerGround.z);
            if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            _visual = ProceduralModels.BuildShieldVisual(r, transform);
            var barrierGo = new GameObject("Barrier");
            barrierGo.transform.SetParent(transform, false);
            barrierGo.transform.position = center;
            _shield = barrierGo.AddComponent<ShieldBarrier>();
            _shield.Setup(_power, _duration, r, true, "local");
            if (!IsRemoteOnly && _audio != null) _audio.Play(SoundId.ShieldUp, 0.8f);
            if (_fx != null) _fx.ElectricPulse(center, r, EmpColor);
        }

        private void BeginMine()
        {
            transform.position = _targetPos;
            _visual = ProceduralModels.BuildMineVisual(transform);
            _armedAt = Time.time + 1.2f;
            _timer = _duration;
            _triggerTimer = 0f;
            _mineArmed = false;
            if (!IsRemoteOnly && _audio != null) _audio.PlayAt(SoundId.MineArm, _targetPos, 0.8f);
        }

        private void BeginHeal()
        {
            _healRemaining = _power;
            _healRate = _power / Mathf.Max(0.2f, _duration);
            _pulseTimer = 0f;
            _timer = _duration + 0.2f;
            if (!IsRemoteOnly && _audio != null) _audio.Play(SoundId.Heal, 0.8f);
        }

        private float GroundY { get { return _field != null && _field.IsPlaced ? _field.GroundY : 0f; } }

        // ---------------------------------------------------------------- update

        /// <summary>Returns true when the device is finished and should be removed.</summary>
        public bool Tick(float dt)
        {
            if (Finished) return true;
            switch (_phase)
            {
                case 0:
                    TickFlight(dt);
                    break;
                case 1:
                    TickActive(dt);
                    break;
            }
            return Finished;
        }

        private void TickFlight(float dt)
        {
            _age += dt;
            float k = Mathf.Clamp01(_age / _flyTime);
            Vector3 pos = Vector3.Lerp(_startPos, _targetPos, k);
            pos.y += _arcHeight * 4f * k * (1f - k);
            transform.position = pos;
            if (_visual != null) _visual.transform.Rotate(420f * dt, 260f * dt, 0f);
            if (k >= 1f)
            {
                transform.position = _targetPos;
                _phase = 1;
                OnLanded();
            }
        }

        private void OnLanded()
        {
            switch (Def.Type)
            {
                case EquipmentType.FragGrenade:
                    _timer = Mathf.Max(0.25f, _duration - _flyTime);
                    if (!IsRemoteOnly && _audio != null) _audio.PlayAt(SoundId.MineBeep, _targetPos, 0.5f);
                    break;
                case EquipmentType.EmpGrenade:
                    _timer = 0.7f;
                    break;
                case EquipmentType.SmokeGrenade:
                    if (_visual != null) Destroy(_visual);
                    _visual = ProceduralModels.BuildSmokeVisual(_radius, transform);
                    _visual.transform.localPosition = Vector3.zero;
                    _cloud = SmokeClouds.Add(_targetPos, _radius, _duration, _visual);
                    _timer = _duration;
                    if (!IsRemoteOnly && _audio != null) _audio.PlayAt(SoundId.Smoke, _targetPos, 0.9f);
                    break;
            }
        }

        private void TickActive(float dt)
        {
            switch (Def.Type)
            {
                case EquipmentType.FragGrenade:
                case EquipmentType.EmpGrenade:
                    _timer -= dt;
                    if (_timer <= 0f) Detonate();
                    break;

                case EquipmentType.SmokeGrenade:
                    _timer -= dt;
                    if (_visual != null)
                    {
                        float pulse = 1f + 0.04f * Mathf.Sin(Time.time * 2.2f);
                        _visual.transform.localScale = new Vector3(pulse, 1f + 0.03f * Mathf.Sin(Time.time * 1.7f), pulse);
                    }
                    if (_timer <= 0f)
                    {
                        SmokeClouds.Remove(_cloud);
                        _cloud = null;
                        Finished = true;
                    }
                    break;

                case EquipmentType.EnergyShield:
                    if (_shield == null || _shield.IsBroken || _shield.IsExpired)
                    {
                        if (!IsRemoteOnly && _fx != null) _fx.ElectricPulse(transform.position, Mathf.Max(0.9f, _radius * 0.55f), EmpColor);
                        if (!IsRemoteOnly && _audio != null) _audio.PlayAt(SoundId.ShieldBreak, transform.position, 0.8f);
                        Finished = true;
                    }
                    break;

                case EquipmentType.ProximityMine:
                    TickMine(dt);
                    break;

                case EquipmentType.HealingDevice:
                    TickHeal(dt);
                    break;
            }
        }

        private void Detonate()
        {
            Vector3 pos = _targetPos + Vector3.up * 0.35f;
            if (Def.Type == EquipmentType.FragGrenade)
            {
                if (_fx != null) _fx.Explosion(pos, _radius, FragColor);
                if (_audio != null) _audio.PlayAt(SoundId.Explosion, pos, 1f);
                if (!IsRemoteOnly) DamageArea(pos, _power, 0.4f);
            }
            else if (Def.Type == EquipmentType.EmpGrenade)
            {
                if (_fx != null) _fx.ElectricPulse(pos, _radius, EmpColor);
                if (_audio != null) _audio.PlayAt(SoundId.Emp, pos, 1f);
                if (!IsRemoteOnly)
                {
                    var info = new DamageInfo { FromPlayer = true, IsArea = true, SourceId = "local", Point = pos };
                    if (_app != null && _app.Enemies != null)
                    {
                        _app.Enemies.ForEachInRadius(pos, _radius, delegate(EnemyController enemy)
                        {
                            enemy.TakeDamage(_power * 0.5f, info);
                            if (enemy.IsAlive) enemy.ApplyStun(_duration);
                        });
                    }
                }
            }
            Finished = true;
        }

        private void DamageArea(Vector3 pos, float maxDamage, float minFactor)
        {
            if (_app == null || _app.Enemies == null) return;
            var info = new DamageInfo { FromPlayer = true, IsArea = true, SourceId = "local", Point = pos };
            _app.Enemies.DamageInRadius(pos, _radius, maxDamage, minFactor, info);
        }

        private void TickMine(float dt)
        {
            if (!_mineArmed && Time.time >= _armedAt) _mineArmed = true;
            _timer -= dt;
            _triggerTimer -= dt;
            _beepTimer -= dt;
            if (_beepTimer <= 0f)
            {
                _beepTimer = 0.7f;
                if (!IsRemoteOnly && _audio != null) _audio.PlayAt(SoundId.MineBeep, _targetPos, 0.45f);
                if (_fx != null) _fx.Burst(transform.position + Vector3.up * 0.15f, new Color(1f, 0.4f, 0.2f, 0.9f), 0.08f, 0.2f, 0.25f);
            }
            if (_mineArmed && _triggerTimer <= 0f)
            {
                _triggerTimer = 0.12f;
                bool triggered = false;
                if (!IsRemoteOnly && _app != null && _app.Enemies != null)
                {
                    EnemyController nearest = _app.Enemies.FindNearest(_targetPos, 1.45f);
                    if (nearest != null) triggered = true;
                }
                if (triggered)
                {
                    Vector3 pos = _targetPos + Vector3.up * 0.3f;
                    if (_fx != null) _fx.Explosion(pos, _radius, FragColor);
                    if (_audio != null) _audio.PlayAt(SoundId.Explosion, pos, 0.95f);
                    DamageArea(pos, _power, 0.45f);
                    Finished = true;
                    return;
                }
            }
            if (_timer <= 0f) Finished = true;
        }

        private void TickHeal(float dt)
        {
            _timer -= dt;
            Vector3 playerCenter = (_rig != null ? _rig.GroundPosition : transform.position) + Vector3.up * 1.1f;
            _pulseTimer -= dt;
            if (_pulseTimer <= 0f)
            {
                _pulseTimer = 0.42f;
                if (!IsRemoteOnly && _fx != null) _fx.Burst(playerCenter, new Color(HeatColor.r, HeatColor.g, HeatColor.b, 0.75f), 0.35f, 1.0f, 0.45f);
            }
            if (!IsRemoteOnly && _app != null && _app.PlayerCombat != null && _app.PlayerCombat.IsAlive && _healRemaining > 0f)
            {
                float step = Mathf.Min(_healRemaining, _healRate * dt);
                _app.PlayerCombat.Heal(step);
                _healRemaining -= step;
            }
            else
            {
                _healRemaining = 0f;
            }
            if (_healRemaining <= 0.001f || _timer <= 0f)
            {
                if (!IsRemoteOnly && _fx != null) _fx.Burst(playerCenter, new Color(HeatColor.r, HeatColor.g, HeatColor.b, 0.6f), 0.3f, 1.4f, 0.4f);
                Finished = true;
            }
        }

        public void Dispose()
        {
            if (_cloud != null)
            {
                SmokeClouds.Remove(_cloud);
                _cloud = null;
            }
            if (_shield != null)
            {
                _shield.Break();
                _shield = null;
            }
            Finished = true;
            if (this != null && gameObject != null) Destroy(gameObject);
        }
    }
}
