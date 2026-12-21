using System;
using System.Collections.Generic;
using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>Sensor-blocking smoke: drones cannot see through an active cloud.</summary>
    public static class SmokeClouds
    {
        public sealed class Cloud
        {
            public Vector3 Center;
            public float Radius;
            public float ExpiresAt;
            public GameObject Visual;
        }

        private static readonly List<Cloud> Active = new List<Cloud>();
        public static int Count { get { return Active.Count; } }

        public static Cloud Add(Vector3 center, float radius, float duration, GameObject visual)
        {
            var cloud = new Cloud { Center = center, Radius = radius, ExpiresAt = Time.time + duration, Visual = visual };
            Active.Add(cloud);
            return cloud;
        }

        public static void Remove(Cloud cloud)
        {
            if (cloud == null) return;
            Active.Remove(cloud);
        }

        public static void Clear()
        {
            Active.Clear();
        }

        /// <summary>True when the 2D segment between two points passes through any active cloud.</summary>
        public static bool BlocksSegment(Vector3 from, Vector3 to)
        {
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                Cloud cloud = Active[i];
                if (Time.time >= cloud.ExpiresAt) { Active.RemoveAt(i); continue; }
                float ax = from.x, az = from.z, bx = to.x, bz = to.z, cx = cloud.Center.x, cz = cloud.Center.z;
                float dx = bx - ax, dz = bz - az;
                float lengthSq = dx * dx + dz * dz;
                float t = lengthSq > 0.0001f ? Mathf.Clamp01(((cx - ax) * dx + (cz - az) * dz) / lengthSq) : 0f;
                float px = ax + dx * t, pz = az + dz * t;
                float distSq = (cx - px) * (cx - px) + (cz - pz) * (cz - pz);
                if (distSq <= cloud.Radius * cloud.Radius) return true;
            }
            return false;
        }

        public static bool PointInside(Vector3 point)
        {
            for (int i = 0; i < Active.Count; i++)
            {
                Cloud cloud = Active[i];
                if (Time.time >= cloud.ExpiresAt) continue;
                float dx = point.x - cloud.Center.x, dz = point.z - cloud.Center.z;
                if (dx * dx + dz * dz <= cloud.Radius * cloud.Radius) return true;
            }
            return false;
        }
    }

    /// <summary>Deployable energy shield. Blocks projectiles and weapon fire until its health or timer runs out.</summary>
    public sealed class ShieldBarrier : MonoBehaviour
    {
        public static readonly List<ShieldBarrier> All = new List<ShieldBarrier>();

        public float Health { get; private set; }
        public float MaxHealth { get; private set; }
        public float ExpiresAt { get; private set; }
        public float Radius { get; private set; }
        public bool BlocksPlayerShots { get; private set; }
        public bool IsBroken { get; private set; }
        public string OwnerKey { get; private set; }
        public event Action<ShieldBarrier> Broken;

        public void Setup(float health, float duration, float radius, bool blocksPlayerShots, string ownerKey)
        {
            MaxHealth = Mathf.Max(1f, health);
            Health = MaxHealth;
            ExpiresAt = Time.time + Mathf.Max(0.5f, duration);
            Radius = Mathf.Max(0.4f, radius);
            BlocksPlayerShots = blocksPlayerShots;
            OwnerKey = ownerKey ?? "";
            IsBroken = false;
            var sphere = gameObject.AddComponent<SphereCollider>();
            sphere.radius = Radius;
            sphere.isTrigger = true;
            if (!All.Contains(this)) All.Add(this);
        }

        public void Absorb(float damage)
        {
            if (IsBroken || damage <= 0f) return;
            Health -= damage;
            if (Health <= 0f)
            {
                Health = 0f;
                Break();
            }
        }

        public void Break()
        {
            if (IsBroken) return;
            IsBroken = true;
            if (Broken != null) Broken(this);
        }

        public bool IsExpired { get { return Time.time >= ExpiresAt; } }

        private void OnDestroy()
        {
            All.Remove(this);
        }

        public static void ClearAll()
        {
            All.Clear();
        }
    }

    /// <summary>
    /// The four equipment slots on the combat HUD. Each activation consumes one charge from the local inventory,
    /// starts the item cooldown and spawns a virtual, code-driven device on the battlefield.
    /// </summary>
    public sealed class EquipmentController : MonoBehaviour
    {
        public const int SlotCount = 4;

        private GameApp _app;
        private readonly string[] _slots = new string[SlotCount];
        private readonly float[] _cooldownEnd = new float[SlotCount];
        private readonly List<DeployedEquipment> _deployed = new List<DeployedEquipment>();

        public event Action Changed;

        public void Init(GameApp app)
        {
            _app = app;
            RefreshLoadout();
        }

        public void RefreshLoadout()
        {
            string[] active = MarketplaceService.GetActiveEquipmentSlots(_app != null ? _app.Save : null);
            for (int i = 0; i < SlotCount; i++) _slots[i] = i < active.Length ? active[i] : "";
        }

        public string SlotId(int slot)
        {
            if (slot < 0 || slot >= SlotCount) return "";
            return _slots[slot] ?? "";
        }

        public EquipmentDef SlotDef(int slot)
        {
            string id = SlotId(slot);
            return string.IsNullOrEmpty(id) || _app == null ? null : _app.Catalog.FindEquipment(id);
        }

        public int CountForSlot(int slot)
        {
            string id = SlotId(slot);
            return string.IsNullOrEmpty(id) || _app == null ? 0 : MarketplaceService.GetEquipmentCount(_app.Save, id);
        }

        public float CooldownRemaining(int slot)
        {
            if (slot < 0 || slot >= SlotCount) return 0f;
            return Mathf.Max(0f, _cooldownEnd[slot] - Time.time);
        }

        public float CooldownFraction(int slot)
        {
            EquipmentDef def = SlotDef(slot);
            if (def == null || def.Cooldown <= 0.01f) return 0f;
            return Mathf.Clamp01(CooldownRemaining(slot) / def.Cooldown);
        }

        public void ResetCooldownsForMatch()
        {
            for (int i = 0; i < SlotCount; i++) _cooldownEnd[i] = 0f;
        }

        public bool TryUse(int slot)
        {
            if (_app == null || slot < 0 || slot >= SlotCount) return false;
            EquipmentDef def = SlotDef(slot);
            if (def == null)
            {
                _app.Audio.Play(SoundId.Empty, 0.5f);
                if (_app.UI != null) _app.UI.Toast("No equipment in this slot.");
                return false;
            }
            if (CooldownRemaining(slot) > 0f)
            {
                _app.Audio.Play(SoundId.Empty, 0.4f);
                return false;
            }
            int count = MarketplaceService.GetEquipmentCount(_app.Save, def.Id);
            if (count <= 0)
            {
                _app.Audio.Play(SoundId.Error, 0.5f);
                if (_app.UI != null) _app.UI.Toast("No " + def.DisplayName + " charges left. Restock in INVENTORY.");
                return false;
            }

            var consume = MarketplaceService.ConsumeEquipment(_app.Save, def.Id, 1);
            if (!consume.Success) return false;
            _cooldownEnd[slot] = Time.time + def.Cooldown;

            Vector3 target;
            if (def.Type == EquipmentType.HealingDevice) target = _app.Rig.GroundPosition;
            else target = ComputeLandingPoint(def);

            Vector3 start = def.Type == EquipmentType.FragGrenade || def.Type == EquipmentType.EmpGrenade || def.Type == EquipmentType.SmokeGrenade
                ? _app.Rig.AimOrigin + _app.Rig.AimDirection * 0.4f - Vector3.up * 0.15f
                : target;
            DeployedEquipment device = DeployedEquipment.Spawn(_app, def, start, target);
            _deployed.Add(device);

            _app.NotifySaveChanged();
            _app.SaveNow();
            if (_app.Mp != null) _app.Mp.ReportLocalEquipmentUsed(def.Id, target);
            if (Changed != null) Changed();
            return true;
        }

        private Vector3 ComputeLandingPoint(EquipmentDef def)
        {
            if (_app == null || _app.Rig == null || _app.Field == null) return Vector3.zero;
            Vector3 origin = _app.Rig.AimOrigin;
            Vector3 dir = _app.Rig.AimDirection;
            float groundY = _app.Field.IsPlaced ? _app.Field.GroundY : 0f;
            Vector3 point;
            if (dir.y < -0.08f)
            {
                float t = (groundY - origin.y) / dir.y;
                point = origin + dir * Mathf.Clamp(t, 0.5f, 12f);
            }
            else
            {
                point = _app.Rig.GroundPosition + _app.Rig.FlatForward * 4f;
            }
            Vector3 playerGround = _app.Rig.GroundPosition;
            Vector3 flat = new Vector3(point.x - playerGround.x, 0f, point.z - playerGround.z);
            float dist = flat.magnitude;
            if (dist < 0.8f) flat = _app.Rig.FlatForward * 1.5f;
            else if (dist > 9f) flat = flat / dist * 9f;
            point = playerGround + flat;
            point.y = groundY;
            if (_app.Field.IsPlaced) point = _app.Field.ClampToBounds(point, -1.0f); // allow a little overshoot outside the boundary
            point.y = groundY;
            return point;
        }

        /// <summary>Spawns a device for a remote player's equipment use (multiplayer visual sync).</summary>
        public void SpawnRemote(string equipmentId, Vector3 target)
        {
            if (_app == null) return;
            EquipmentDef def = _app.Catalog.FindEquipment(equipmentId);
            if (def == null) return;
            Vector3 ground = target;
            ground.y = _app.Field != null && _app.Field.IsPlaced ? _app.Field.GroundY : 0f;
            DeployedEquipment device = DeployedEquipment.Spawn(_app, def, ground + Vector3.up * 1.2f, ground);
            device.IsRemoteOnly = true;
            _deployed.Add(device);
        }

        public void ClearDeployed()
        {
            for (int i = 0; i < _deployed.Count; i++)
            {
                if (_deployed[i] != null) _deployed[i].Dispose();
            }
            _deployed.Clear();
            SmokeClouds.Clear();
        }

        private void Update()
        {
            if (_deployed.Count == 0) return;
            float dt = Time.deltaTime;
            for (int i = _deployed.Count - 1; i >= 0; i--)
            {
                DeployedEquipment device = _deployed[i];
                if (device == null || device.Tick(dt) || device.Finished)
                {
                    if (device != null) device.Dispose();
                    _deployed.RemoveAt(i);
                }
            }
        }
    }
}
