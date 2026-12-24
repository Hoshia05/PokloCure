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

        // -1 if the enemy whose HP changed did not lose exactly the reported damage.
        public float HpBeforeHit(float dealt)
        {
            foreach (var pair in _hp)
            {
                float now = Read(pair.Key);
                if (now == pair.Value) continue;
                Component enemy = pair.Key;
                float before = pair.Value;
                _hp[enemy] = now;
                return Mathf.Abs(before - Mathf.Max(0f, now) - dealt) < 0.01f ? before : -1f;
            }
            return -1f;
        }
    }

    // What hit the player. onTakeDamage is raised inside the attacker's own call, so the call stack says
    // whether it was a touch or a shot. A touch comes from one of the enemies that have just restarted their
    // contact timer; a shot from one of the projectiles overlapping the player. No extra game event is used,
    // so a source is certain only when the candidates leave one possibility.
    public class HitSource : IDisposable
    {
        readonly Component _player;
        readonly UnityEvent _event;
        readonly UnityAction _handler;
        readonly Dictionary<string, List<string>> _shooters = new();
        (string source, bool certain) _last;

        public HitSource(Component player)
        {
            _player = player;
            foreach (Object enemy in (IEnumerable)Get(Manager, "EnemyList"))
            {
                if (Get(enemy, "EnemyType").ToString() != "RANGED") continue;
                var prefab = Get<GameObject>(enemy, "RangedAttackProjectilePrefab");
                if (!_shooters.TryGetValue(prefab.name, out var names)) _shooters[prefab.name] = names = new List<string>();
                names.Add(enemy.name);
            }
            _event = (UnityEvent)Get(player, "onTakeDamage");
            _handler = OnHit;
            _event.AddListener(_handler);
        }

        void OnHit()
        {
            bool shot = new StackTrace().GetFrames().Any(f => f.GetMethod()?.DeclaringType?.Name == "EnemyProjectileScript");
            if (!shot)
            {
                float restarted = Time.time + 0.5f;
                _last = LabLogic.SourceLabel(Object.FindObjectsByType(T("EnemyScript")).Cast<Component>()
                    .Where(e => Mathf.Abs(Get<float>(e, "_nextContactHitTime") - restarted) < 0.001f)
                    .Select(e => Get<Object>(e, "_enemyData").name), false, true);
                return;
            }
            Collider2D body = _player.GetComponent<Collider2D>();
            var all = Object.FindObjectsByType(T("EnemyProjectileScript")).Cast<Component>().ToList();
            var touching = all.Where(p => p.TryGetComponent(out Collider2D c) && body.Distance(c).distance <= 0.05f).ToList();
            var candidates = touching.Count > 0 ? touching
                : all.Where(p => Vector2.Distance(p.transform.position, _player.transform.position) < 5f).ToList();
            _last = LabLogic.SourceLabel(candidates.SelectMany(p =>
                _shooters.TryGetValue(p.name.Replace("(Clone)", "").Trim(), out var names) ? names : new List<string> { "unknown" }),
                true, touching.Count > 0);
        }

        // The source of the last hit since the previous call, or (null, false).
        public (string source, bool certain) Take()
        {
            var last = _last;
            _last = default;
            return last;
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
