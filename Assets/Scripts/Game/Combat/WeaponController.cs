using System;
using System.Collections.Generic;
using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>
    /// First-person weapon logic: hit-scan firing, spread, range falloff, recoil feedback, magazine and reload,
    /// muzzle/tracer/impact effects and hit confirmation. Works for every weapon definition without code changes.
    /// </summary>
    public sealed class WeaponController : MonoBehaviour
    {
        public WeaponDef Def { get; private set; }
        public int AmmoInMag { get; private set; }
        public int AmmoReserve { get; private set; }
        public bool IsReloading { get; private set; }
        public float ReloadEndTime { get; private set; }
        public float ReloadStartTime { get; private set; }
        public float ReloadProgress
        {
            get
            {
                if (!IsReloading || Def == null) return 0f;
                float span = Mathf.Max(0.01f, ReloadEndTime - ReloadStartTime);
                return Mathf.Clamp01((Time.time - ReloadStartTime) / span);
            }
        }

        /// <summary>When set (multiplayer), the gate receives each hit instead of local damage being applied.</summary>
        public Func<Damageable, float, DamageInfo, bool> RemoteDamageGate;

        /// <summary>Multiplayer hook: receives every shot (weapon, world origin, world direction) after local effects play.</summary>
        public Action<WeaponDef, Vector3, Vector3> ShotObserver;

        public event Action<WeaponDef> WeaponChanged;
        public event Action AmmoChanged;
        /// <summary>Raised when a shot hits an enemy. True means the hit was a kill.</summary>
        public event Action<bool> HitConfirmed;
        /// <summary>Local damage was applied to a Damageable: target, applied damage, info, killed.</summary>
        public event Action<Damageable, float, DamageInfo, bool> EnemyHit;

        private Camera _cam;
        private PlayerRig _rig;
        private FxManager _fx;
        private AudioService _audio;
        private GameObject _model;
        private Transform _muzzle;
        private Transform _spin;
        private float _nextFireTime;
        private bool _triggerWasHeld;
        private float _modelKick;
        private Color _accent = Color.cyan;
        private readonly List<RaycastHit> _hitBuffer = new List<RaycastHit>(16);

        public void Init(Camera cam, PlayerRig rig, FxManager fx, AudioService audio)
        {
            _cam = cam;
            _rig = rig;
            _fx = fx;
            _audio = audio;
        }

        public void Equip(WeaponDef def, bool refill)
        {
            Def = def;
            IsReloading = false;
            _triggerWasHeld = false;
            _modelKick = 0f;
            _nextFireTime = Time.time + 0.2f;
            if (def != null)
            {
                AmmoInMag = def.MagazineSize;
                AmmoReserve = def.ReserveAmmo;
                _accent = MaterialFactory.ParseHex(def.AccentColorHex, new Color(0.18f, 0.82f, 1f, 1f));
                RebuildModel();
            }
            else
            {
                AmmoInMag = 0;
                AmmoReserve = 0;
                if (_model != null) Destroy(_model);
                _model = null;
            }
            if (WeaponChanged != null) WeaponChanged(Def);
            if (AmmoChanged != null) AmmoChanged();
        }

        public void RefillAll()
        {
            if (Def == null) return;
            IsReloading = false;
            AmmoInMag = Def.MagazineSize;
            AmmoReserve = Def.ReserveAmmo;
            if (AmmoChanged != null) AmmoChanged();
        }

        private void RebuildModel()
        {
            if (_model != null) Destroy(_model);
            if (Def == null || _cam == null) { _model = null; return; }
            _model = ProceduralModels.BuildWeapon(Def, _cam.transform);
            _muzzle = ProceduralModels.FindChild(_model.transform, "Muzzle");
            _spin = ProceduralModels.FindChild(_model.transform, "Spin");
        }

        public void StartReload()
        {
            if (Def == null || IsReloading) return;
            if (AmmoInMag >= Def.MagazineSize || AmmoReserve <= 0) return;
            IsReloading = true;
            ReloadStartTime = Time.time;
            ReloadEndTime = Time.time + Def.ReloadTime;
            if (_audio != null) _audio.Play(SoundId.Reload, 0.75f);
            if (AmmoChanged != null) AmmoChanged();
        }

        /// <summary>Call every frame with the current trigger state. Handles automatic and semi-automatic fire.</summary>
        public void HandleTrigger(bool held)
        {
            if (!held) { _triggerWasHeld = false; return; }
            if (Def == null) return;
            if (_triggerWasHeld && !Def.Automatic) return;
            _triggerWasHeld = true;
            if (IsReloading || Time.time < _nextFireTime) return;
            if (AmmoInMag <= 0)
            {
                _nextFireTime = Time.time + 0.25f;
                if (_audio != null) _audio.Play(SoundId.Empty, 0.6f);
                if (AmmoReserve > 0) StartReload();
                return;
            }
            Fire();
        }

        /// <summary>Call every frame. Finishes reloads and animates recoil / spinning barrels.</summary>
        public void Tick(float dt)
        {
            if (Def == null) return;
            if (IsReloading && Time.time >= ReloadEndTime)
            {
                int needed = Def.MagazineSize - AmmoInMag;
                int take = Mathf.Min(needed, AmmoReserve);
                AmmoInMag += take;
                AmmoReserve -= take;
                IsReloading = false;
                if (AmmoChanged != null) AmmoChanged();
            }
            _modelKick = Mathf.MoveTowards(_modelKick, 0f, dt * 7f);
            if (_model != null)
            {
                _model.transform.localPosition = new Vector3(0f, -_modelKick * 0.012f, -_modelKick * 0.045f);
            }
            if (_spin != null && _cam != null)
            {
                float speed = Time.time < _nextFireTime + 0.25f ? 1400f : 180f;
                _spin.Rotate(0f, 0f, speed * dt);
            }
        }

        private void Fire()
        {
            AmmoInMag--;
            _nextFireTime = Time.time + 1f / Mathf.Max(0.05f, Def.FireRate);
            _modelKick = 1f;

            if (_audio != null) _audio.Play(ShotSound(Def), 0.8f, UnityEngine.Random.Range(0.96f, 1.05f));

            Vector3 origin = _rig != null ? _rig.AimOrigin : (_cam != null ? _cam.transform.position : transform.position);
            Vector3 forward = _rig != null ? _rig.AimDirection : (_cam != null ? _cam.transform.forward : transform.forward);
            Vector3 camRight = _cam != null ? _cam.transform.right : Vector3.right;
            Vector3 camUp = _cam != null ? _cam.transform.up : Vector3.up;
            Vector3 muzzlePos = _muzzle != null ? _muzzle.position : origin + forward * 0.55f + camRight * 0.14f - camUp * 0.1f;

            float flashSize = Def.Category == WeaponCategory.Heavy ? 0.16f : (Def.Category == WeaponCategory.Shotgun ? 0.14f : 0.09f);
            if (_fx != null) _fx.MuzzleFlash(muzzlePos, _accent, flashSize, 0.055f);
            if (_rig != null) _rig.ApplyRecoil(Def.RecoilKick);
            _rigPitchKick();

            int pellets = Mathf.Max(1, Def.Pellets);
            bool anyHit = false;
            bool anyKill = false;

            for (int p = 0; p < pellets; p++)
            {
                Vector3 dir = SpreadDirection(forward, camRight, camUp, Def.SpreadDegrees);
                Vector3 endPoint = origin + dir * Def.Range;
                _hitBuffer.Clear();
                RaycastHit[] hits = Physics.RaycastAll(new Ray(origin, dir), Def.Range);
                for (int i = 0; i < hits.Length; i++) _hitBuffer.Add(hits[i]);
                SortHitsByDistance(_hitBuffer);

                for (int h = 0; h < _hitBuffer.Count; h++)
                {
                    RaycastHit hit = _hitBuffer[h];
                    if (hit.collider == null) continue;
                    if (hit.collider.GetComponentInParent<PlayerRig>() != null) continue;

                    ShieldBarrier barrier = hit.collider.GetComponentInParent<ShieldBarrier>();
                    if (barrier != null && barrier.BlocksPlayerShots)
                    {
                        float barrierDamage = CombatMath.EffectiveDamage(Def, hit.distance);
                        barrier.Absorb(barrierDamage);
                        if (_fx != null) _fx.Impact(hit.point, new Color(0.3f, 0.7f, 1f, 1f));
                        endPoint = hit.point;
                        break;
                    }

                    Damageable target = hit.collider.GetComponentInParent<Damageable>();
                    if (target != null && target.Targetable && target.IsAlive && (target.Faction == Faction.Enemy || RemoteDamageGate != null))
                    {
                        float damage = CombatMath.EffectiveDamage(Def, hit.distance);
                        var info = new DamageInfo
                        {
                            Amount = damage, FromPlayer = true, SourceId = "local", Point = hit.point, Direction = dir
                        };
                        bool killed = false;
                        if (RemoteDamageGate != null)
                        {
                            // Multiplayer: the host decides the real result. Still show local feedback.
                            RemoteDamageGate(target, damage, info);
                            anyHit = true;
                        }
                        else
                        {
                            bool wasAlive = target.IsAlive;
                            float applied = target.ApplyDamage(damage, info);
                            killed = wasAlive && !target.IsAlive;
                            if (killed) anyKill = true;
                            anyHit = true;
                            if (EnemyHit != null) EnemyHit(target, applied, info, killed);
                        }
                        if (_fx != null) _fx.Impact(hit.point, killed ? new Color(1f, 0.45f, 0.2f, 1f) : _accent);
                        endPoint = hit.point;
                        break;
                    }

                    // Environment collider: the pellet stops here.
                    if (target == null)
                    {
                        endPoint = hit.point;
                        if (_fx != null) _fx.Impact(hit.point, _accent);
                        break;
                    }
                }

                if (_fx != null)
                {
                    float width = Def.Category == WeaponCategory.Sniper ? 0.055f : (Def.Category == WeaponCategory.Shotgun ? 0.02f : 0.032f);
                    _fx.Tracer(muzzlePos, endPoint, _accent, width, 0.075f);
                }
            }

            if (anyHit && _audio != null) _audio.Play(anyKill ? SoundId.Kill : SoundId.Hit, anyKill ? 0.75f : 0.5f);
            if (anyHit && HitConfirmed != null) HitConfirmed(anyKill);
            if (ShotObserver != null) ShotObserver(Def, origin, forward);
            if (AmmoChanged != null) AmmoChanged();
        }

        private void _rigPitchKick() { }

        private static Vector3 SpreadDirection(Vector3 forward, Vector3 right, Vector3 up, float spreadDegrees)
        {
            if (spreadDegrees <= 0.0001f) return forward;
            float radius = Mathf.Tan(spreadDegrees * Mathf.Deg2Rad);
            Vector2 r = UnityEngine.Random.insideUnitCircle * radius;
            return (forward + right * r.x + up * r.y).normalized;
        }

        private static void SortHitsByDistance(List<RaycastHit> hits)
        {
            for (int i = 1; i < hits.Count; i++)
            {
                RaycastHit key = hits[i];
                int j = i - 1;
                while (j >= 0 && hits[j].distance > key.distance)
                {
                    hits[j + 1] = hits[j];
                    j--;
                }
                hits[j + 1] = key;
            }
        }

        public static SoundId ShotSound(WeaponDef def)
        {
            string style = def.ModelStyle ?? "";
            if (style.Contains("plasma") || style.Contains("energy")) return SoundId.ShotPlasma;
            switch (def.Category)
            {
                case WeaponCategory.Pistol: return SoundId.ShotPistol;
                case WeaponCategory.AssaultRifle: return SoundId.ShotRifle;
                case WeaponCategory.Shotgun: return SoundId.ShotShotgun;
                case WeaponCategory.Sniper: return SoundId.ShotSniper;
                case WeaponCategory.Heavy: return SoundId.ShotHeavy;
            }
            return SoundId.ShotRifle;
        }
    }
}
