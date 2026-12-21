using System;
using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>Local player health for solo play (and the local view of own health in multiplayer).</summary>
    public sealed class PlayerCombatState : MonoBehaviour
    {
        public float MaxHealth = 100f;
        public float Health = 100f;
        public bool Invulnerable;
        public float RegenDelay = 6f;
        public float RegenPerSecond = 5f;
        public float TimeSinceDamage = 999f;
        public float AbsorbedByShield;

        /// <summary>Optional damage filter set by multiplayer: return true to let the host decide the real damage.</summary>
        public Func<float, DamageInfo, bool> ExternalDamageGate;

        public event Action<float, float> HealthChanged;
        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> Died;

        public bool IsAlive { get { return Health > 0.001f; } }
        public float HealthFraction { get { return MaxHealth > 0f ? Mathf.Clamp01(Health / MaxHealth) : 0f; } }

        public void ResetForMatch(float maxHealth = 100f)
        {
            MaxHealth = maxHealth;
            Health = maxHealth;
            Invulnerable = false;
            AbsorbedByShield = 0f;
            TimeSinceDamage = 999f;
            if (HealthChanged != null) HealthChanged(Health, MaxHealth);
        }

        public void SetHealthFromHost(float health, float maxHealth)
        {
            MaxHealth = Mathf.Max(1f, maxHealth);
            float before = Health;
            Health = Mathf.Clamp(health, 0f, MaxHealth);
            if (HealthChanged != null) HealthChanged(Health, MaxHealth);
            if (before > 0f && Health <= 0f && Died != null) Died(default(DamageInfo));
        }

        public void ApplyDamage(float amount, DamageInfo info)
        {
            if (amount <= 0f || !IsAlive) return;
            if (ExternalDamageGate != null && ExternalDamageGate(amount, info)) return;
            if (Invulnerable) return;
            float remaining = amount;
            if (AbsorbedByShield > 0f)
            {
                float absorbed = Mathf.Min(AbsorbedByShield, remaining);
                AbsorbedByShield -= absorbed;
                remaining -= absorbed;
            }
            TimeSinceDamage = 0f;
            if (remaining <= 0f) return;
            Health = Mathf.Max(0f, Health - remaining);
            if (HealthChanged != null) HealthChanged(Health, MaxHealth);
            if (Damaged != null) Damaged(info);
            if (Health <= 0.001f && Died != null) Died(info);
        }

        public void Heal(float amount)
        {
            if (amount <= 0f || !IsAlive) return;
            Health = Mathf.Min(MaxHealth, Health + amount);
            if (HealthChanged != null) HealthChanged(Health, MaxHealth);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            TimeSinceDamage += dt;
            if (!IsAlive || Invulnerable) return;
            if (RegenPerSecond > 0f && TimeSinceDamage > RegenDelay && Health < MaxHealth)
            {
                Health = Mathf.Min(MaxHealth, Health + RegenPerSecond * dt);
                if (HealthChanged != null) HealthChanged(Health, MaxHealth);
            }
        }
    }
}
