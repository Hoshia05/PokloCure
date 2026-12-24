using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

// What the damage events do not say, read through reflection without changing the game.
public partial class BalanceLab
{
    // Which tracked enemy was just hit, and how much HP it had before. Ask once, inside each damage event.
    public class HpTracker
    {
        readonly Dictionary<Component, float> _hp = new();
        readonly FieldInfo _current = T("EnemyScript").GetField("_currentHP", BindingFlags.NonPublic | BindingFlags.Instance);

        float Read(Component enemy) => (float)_current.GetValue(enemy);
        public void Track(Component enemy) => _hp[enemy] = Read(enemy);

        public float HpBeforeHit()
        {
            foreach (var pair in _hp)
            {
                float now = Read(pair.Key);
                if (now == pair.Value) continue;
                Component enemy = pair.Key;
                float before = pair.Value;
                _hp[enemy] = now;
                return before;
            }
            return -1f;
        }
    }

    // What hit the player. onTakeDamage is raised inside the attacker's own call, so the call stack says
    // whether it was a touch or a shot. A touch belongs to the enemy that has just restarted its contact timer;
    // a shot is the projectile that disappears with the hit, and each kind of projectile has one kind of shooter.
    public class HitSource : IDisposable
    {
        readonly Component _player;
        readonly UnityEvent _event;
        readonly UnityAction _handler;
        readonly Dictionary<string, string> _shooters = new();
        string _touch;
        List<(Component shot, string shooter)> _shots;

        public HitSource(Component player)
        {
            _player = player;
            foreach (Object enemy in (IEnumerable)Get(Manager, "EnemyList"))
            {
                if (Get(enemy, "EnemyType").ToString() != "RANGED") continue;
                var prefab = Get<GameObject>(enemy, "RangedAttackProjectilePrefab");
                _shooters[prefab.name] = _shooters.TryGetValue(prefab.name, out string other) ? other + " or " + enemy.name : enemy.name;
            }
            _event = (UnityEvent)Get(player, "onTakeDamage");
            _handler = OnHit;
            _event.AddListener(_handler);
        }

        static string Join(IEnumerable<string> names, string none)
        {
            string joined = string.Join(" or ", names.Distinct().OrderBy(n => n));
            return joined == "" ? none : joined;
        }

        void OnHit()
        {
            bool shot = new StackTrace().GetFrames().Any(f => f.GetMethod()?.DeclaringType?.Name == "EnemyProjectileScript");
            if (!shot)
            {
                float restarted = Time.time + 0.5f;
                _touch = Join(Object.FindObjectsByType(T("EnemyScript")).Cast<Component>()
                    .Where(e => Mathf.Abs(Get<float>(e, "_nextContactHitTime") - restarted) < 0.001f)
                    .Select(e => Get<Object>(e, "_enemyData").name), "unknown touch");
                return;
            }
            Vector2 at = _player.transform.position;
            _shots = Object.FindObjectsByType(T("EnemyProjectileScript")).Cast<Component>()
                .Where(p => ((Vector2)p.transform.position - at).magnitude < 5f)
                .Select(p => (p, _shooters.TryGetValue(p.name.Replace("(Clone)", "").Trim(), out string s) ? s : "unknown"))
                .ToList();
        }

        // The source of the last hit since the previous call, or null. Call after the frame of the hit.
        public string Take()
        {
            string source = _touch;
            if (_shots != null)
            {
                var gone = _shots.Where(s => !s.shot.gameObject.activeInHierarchy).ToList();
                source = Join((gone.Count > 0 ? gone : _shots).Select(s => s.shooter), "unknown") + " (projectile)";
            }
            _touch = null;
            _shots = null;
            return source;
        }

        public void Dispose() => _event.RemoveListener(_handler);
    }

    // Starts every job from the same point of the physics clock and the same random state, however long
    // loading took, so that a run does not depend on the machine's timing or on the jobs before it.
    IEnumerator Settle(int seed)
    {
        for (int i = 0; i < 600 && Time.timeAsDouble - Time.fixedTimeAsDouble >= 0.0033; i++)
            yield return null;
        UnityEngine.Random.InitState(seed);
        Set(Manager, "Rand", new System.Random(seed));
    }
}
