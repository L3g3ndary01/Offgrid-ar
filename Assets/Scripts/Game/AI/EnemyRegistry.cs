using System;
using System.Collections.Generic;
using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>
    /// Spawns, pools and tracks enemies and their projectiles. Pooling avoids instantiate/destroy spikes
    /// during waves on mobile.
    /// </summary>
    public sealed class EnemyRegistry : MonoBehaviour
    {
        public Transform Root { get; private set; }
        public int AliveCount
        {
            get
            {
                CleanPending();
                int count = 0;
                for (int i = 0; i < _active.Count; i++) if (_active[i] != null && _active[i].IsAlive) count++;
                return count;
            }
        }

        private GameApp _app;
        private readonly List<EnemyController> _active = new List<EnemyController>();
        private readonly List<EnemyController> _pendingRelease = new List<EnemyController>();
        private readonly Dictionary<string, Stack<EnemyController>> _pool = new Dictionary<string, Stack<EnemyController>>();
        private readonly List<EnemyProjectile> _projectiles = new List<EnemyProjectile>();
        private int _spawnedTotal;

        public void Init(GameApp app)
        {
            _app = app;
            var rootGo = new GameObject("Enemies");
            rootGo.transform.SetParent(app.transform, false);
            Root = rootGo.transform;
        }

        /// <summary>
        /// Spawns (or reuses from the pool) one enemy. Normal modes scale enemies per wave with the standard curve.
        /// When hordeScaling is true, the endless Zombie Horde scaling is used instead (health and damage have no cap).
        /// </summary>
        public EnemyController Spawn(EnemyDef def, Vector3 worldPos, int wave, int difficulty, bool rusher, bool passive, Action<EnemyController, DamageInfo> onKilled, bool hordeScaling = false)
        {
            if (def == null || _app == null) return null;
            var config = _app.Catalog.Config;
            float maxHealth, attackDamage, moveSpeed;
            if (hordeScaling)
            {
                maxHealth = CombatMath.HordeScaledHealth(def, wave, difficulty, config);
                attackDamage = CombatMath.HordeScaledDamage(def, wave, difficulty, config);
                moveSpeed = CombatMath.HordeScaledSpeed(def, wave);
            }
            else
            {
                maxHealth = CombatMath.ScaledEnemyHealth(def, wave, difficulty, config);
                attackDamage = CombatMath.ScaledEnemyDamage(def, wave, difficulty, config);
                moveSpeed = CombatMath.ScaledEnemySpeed(def, wave);
            }

            EnemyController enemy = null;
            Stack<EnemyController> stack;
            if (_pool.TryGetValue(def.Id, out stack))
            {
                while (stack.Count > 0 && enemy == null)
                {
                    enemy = stack.Pop();
                    if (enemy == null) continue;
                }
            }
            if (enemy == null)
            {
                var go = new GameObject("Enemy_" + def.Id);
                go.transform.SetParent(Root, false);
                var sphere = go.AddComponent<SphereCollider>();
                sphere.radius = Mathf.Max(0.34f, CombatMath.EnemyHitRadius(def));
                sphere.center = Vector3.zero;
                GameObject model = ProceduralModels.BuildEnemy(def, go.transform);
                var damageable = go.AddComponent<Damageable>();
                enemy = go.AddComponent<EnemyController>();
                enemy.BuildVisual(_app, def, model, damageable);
            }
            enemy.gameObject.SetActive(true);
            enemy.transform.position = worldPos;
            float orbitDir = (_spawnedTotal % 2 == 0) ? 1f : -1f;
            float orbitPhase = (_spawnedTotal % 7) * 0.45f;
            _spawnedTotal++;
            enemy.Activate(_app, worldPos, wave, maxHealth, attackDamage, moveSpeed, rusher, passive, orbitDir, orbitPhase);
            enemy.Killed -= onKilled;
            if (onKilled != null) enemy.Killed += onKilled;
            _active.Add(enemy);
            return enemy;
        }

        /// <summary>Returns a dead or despawned enemy to the pool. Safe to call during iteration.</summary>
        public void Release(EnemyController enemy)
        {
            if (enemy == null) return;
            _active.Remove(enemy);
            if (!_pendingRelease.Contains(enemy)) _pendingRelease.Add(enemy);
        }

        public void CleanPending()
        {
            for (int i = 0; i < _pendingRelease.Count; i++)
            {
                EnemyController enemy = _pendingRelease[i];
                if (enemy == null) continue;
                enemy.ClearKilledHandlers();
                enemy.gameObject.SetActive(false);
                string key = enemy.Def != null ? enemy.Def.Id : "unknown";
                Stack<EnemyController> stack;
                if (!_pool.TryGetValue(key, out stack))
                {
                    stack = new Stack<EnemyController>();
                    _pool[key] = stack;
                }
                if (!stack.Contains(enemy)) stack.Push(enemy);
            }
            _pendingRelease.Clear();
        }

        /// <summary>Nearest living enemy whose hit sphere is under the aim ray, or null. Uses the same sphere test as shots.</summary>
        public EnemyController FindAimedEnemy(Vector3 origin, Vector3 direction, float maxRange)
        {
            CleanPending();
            EnemyController best = null;
            float bestT = maxRange;
            for (int i = 0; i < _active.Count; i++)
            {
                EnemyController enemy = _active[i];
                if (enemy == null || !enemy.IsAlive) continue;
                Vector3 oc = enemy.transform.position - origin;
                float proj = Vector3.Dot(oc, direction);
                if (proj < 0f) continue;
                float d2 = oc.sqrMagnitude - proj * proj;
                float r = enemy.AimRadius;
                if (d2 > r * r) continue;
                float thc = Mathf.Sqrt(r * r - d2);
                float t = proj - thc;
                if (t < 0f) t = proj + thc;
                if (t < 0f || t > bestT) continue;
                bestT = t;
                best = enemy;
            }
            return best;
        }

        public EnemyController FindNearest(Vector3 pos, float maxDistance)
        {
            CleanPending();
            EnemyController best = null;
            float bestSq = maxDistance * maxDistance;
            for (int i = 0; i < _active.Count; i++)
            {
                EnemyController enemy = _active[i];
                if (enemy == null || !enemy.IsAlive) continue;
                float sq = (enemy.transform.position - pos).sqrMagnitude;
                if (sq <= bestSq) { bestSq = sq; best = enemy; }
            }
            return best;
        }

        public void ForEachInRadius(Vector3 pos, float radius, Action<EnemyController> action)
        {
            if (action == null) return;
            CleanPending();
            float radiusSq = radius * radius;
            // Iterate a snapshot because damage can kill and release enemies.
            var snapshot = _active.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                EnemyController enemy = snapshot[i];
                if (enemy == null || !enemy.IsAlive) continue;
                if ((enemy.transform.position - pos).sqrMagnitude <= radiusSq) action(enemy);
            }
        }

        public int DamageInRadius(Vector3 pos, float radius, float maxDamage, float minFactor, DamageInfo template)
        {
            int hits = 0;
            if (radius <= 0.01f) return 0;
            ForEachInRadius(pos, radius, delegate(EnemyController enemy)
            {
                float dist = Vector3.Distance(enemy.transform.position, pos);
                float t = Mathf.Clamp01(dist / radius);
                float damage = maxDamage * Mathf.Lerp(1f, minFactor, t);
                template.Amount = damage;
                enemy.TakeDamage(damage, template);
                hits++;
            });
            return hits;
        }

        public EnemyProjectile LaunchProjectile(Vector3 origin, Vector3 direction, float speed, float damage, Color color)
        {
            EnemyProjectile projectile = EnemyProjectile.Launch(_app, origin, direction, speed, damage, color);
            _projectiles.Add(projectile);
            return projectile;
        }

        /// <summary>Removes every active enemy and projectile without rewards (match end or reset).</summary>
        public void DespawnAll()
        {
            if (_app != null) _app.Equipment?.ClearDeployed();
            SmokeClouds.Clear();
            ShieldBarrier.ClearAll();
            var snapshot = _active.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                EnemyController enemy = snapshot[i];
                if (enemy != null) enemy.Despawn();
            }
            CleanPending();
            for (int i = 0; i < _projectiles.Count; i++)
            {
                if (_projectiles[i] != null) Destroy(_projectiles[i].gameObject);
            }
            _projectiles.Clear();
        }

        private void Update()
        {
            CleanPending();
            float dt = Time.deltaTime;
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                EnemyProjectile p = _projectiles[i];
                if (p == null || p.Finished)
                {
                    _projectiles.RemoveAt(i);
                    continue;
                }
                p.Tick(dt);
                if (p.Finished) _projectiles.RemoveAt(i);
            }
        }
    }
}
