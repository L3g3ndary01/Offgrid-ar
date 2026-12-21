using System;
using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    public enum Faction
    {
        Enemy = 0,
        Player = 1
    }

    public struct DamageInfo
    {
        public float Amount;
        public bool FromPlayer;
        public string SourceId;
        public Vector3 Point;
        public Vector3 Direction;
        public bool IsArea;
        public bool IsMelee;
    }

    /// <summary>Health container for enemies. Weapon, equipment and enemy code talk to this through ApplyDamage.</summary>
    public sealed class Damageable : MonoBehaviour
    {
        public Faction Faction = Faction.Enemy;
        public float MaxHealth = 100f;
        public float Health = 100f;
        public bool Targetable = true;
        public string OwnerKey = "";
        public string Kind = "";

        /// <summary>Fired after damage is applied. The bool is true when this hit killed the target.</summary>
        public event Action<Damageable, DamageInfo, bool> Damaged;
        public event Action<Damageable> Died;

        public bool IsAlive { get { return Health > 0f; } }
        public float HealthFraction { get { return MaxHealth > 0f ? Mathf.Clamp01(Health / MaxHealth) : 0f; } }

        public void Setup(Faction faction, float maxHealth, string ownerKey = "", string kind = "")
        {
            Faction = faction;
            MaxHealth = Mathf.Max(1f, maxHealth);
            Health = MaxHealth;
            OwnerKey = ownerKey ?? "";
            Kind = kind ?? "";
            Targetable = true;
        }

        public void ResetHealth(float newMax)
        {
            MaxHealth = Mathf.Max(1f, newMax);
            Health = MaxHealth;
            Targetable = true;
        }

        public float ApplyDamage(float amount, DamageInfo info)
        {
            if (!IsAlive || amount <= 0f) return 0f;
            float applied = Mathf.Min(Health, amount);
            Health -= applied;
            bool killed = Health <= 0.001f;
            if (killed)
            {
                Health = 0f;
                Targetable = false;
            }
            if (Damaged != null) Damaged(this, info, killed);
            if (killed && Died != null) Died(this);
            return applied;
        }

        public void Heal(float amount)
        {
            if (amount <= 0f || !IsAlive) return;
            Health = Mathf.Min(MaxHealth, Health + amount);
        }
    }
}
