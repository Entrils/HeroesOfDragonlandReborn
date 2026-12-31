using System;
using System.Collections.Generic;
using HeroesOfDragonland.AI;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Teams;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HeroesOfDragonland.InventorySystem
{
    // One offline owner. Never spawn the Fusion object or modify a network avatar.
    internal sealed class LocalTactics
    {
        private sealed class Placement
        {
            internal Transform Root;
            internal DeployableDefinition Item;
            internal DeployableVisual Visual;
            internal Vector3 Origin;
            internal float Arm, Expiry, Pulse;
            internal void Dispose()
            {
                Visual?.Dispose();
                if (Root) Object.Destroy(Root.gameObject);
            }
        }

        private readonly Inventory bag;
        private readonly CharacterStats stats;
        private readonly List<Placement> active = new();
        private float ready, banner;
        internal float Banner => Time.time < banner ? .12f : 0;
        internal float Remaining(TacticalKind kind) => kind == TacticalKind.Trap ? 0 : Mathf.Max(0, ready - Time.time);
        internal LocalTactics(Inventory bag, CharacterStats stats) { this.bag = bag; this.stats = stats; }

        internal void Aim(int slot, DeployableDefinition item, Action<string> show)
        {
            var camera = Camera.main;
            if (!camera) return;
            var ray = camera.ViewportPointToRay(new Vector3(.5f, .5f));
            var reach = item.PlacementRange + Vector3.Distance(ray.origin, bag.transform.position);
            RaycastHit nearest = default;
            foreach (var hit in Physics.RaycastAll(ray, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(bag.transform) && (!nearest.collider || hit.distance < nearest.distance))
                    nearest = hit;
            if (!nearest.collider) { show("Aim at nearby ground."); return; }
            Vector3 point = nearest.point;
            if (TacticalRules.Thrown(item.Kind) && nearest.collider.GetComponentInParent<EnemyBrain>() is { } enemy)
                point = enemy.transform.position;
            if (!Place(slot, item, point, out string reason)) show(reason);
        }

        internal bool Place(int slot, DeployableDefinition item, Vector3 requested, out string reason)
        {
            reason = "Cannot use this item here.";
            if (!bag.HasAuthority || stats.IsDead || !bag.TryResolveItem(bag.GetSlot(slot).ItemId, out var source)
                || source.Deployable != item || !item.IsValid) return false;
            if (Remaining(item.Kind) > 0) { reason = "Item is on cooldown."; return false; }
            if (active.Count >= DeployablePlacement.ActiveLimit) { reason = "Three items are already active."; return false; }
            if (!DeployablePlacement.TryGround(bag.transform, item, requested, out var point, out reason)) return false;
            if (!TacticalRules.Thrown(item.Kind))
                foreach (var other in active)
                {
                    if (TacticalRules.Thrown(other.Item.Kind)) continue;
                    if (Vector3.Distance(point, other.Root.position) < Mathf.Max(item.MinimumSpacing, other.Item.MinimumSpacing))
                    { reason = "Place farther from other objects."; return false; }
                }

            var root = new GameObject(item.name).transform;
            root.position = point;
            var instance = new Placement { Root = root, Item = item, Origin = bag.transform.position,
                Arm = Time.time + item.ArmingSeconds, Expiry = Time.time + item.Lifetime };
            bool placed = false;
            try
            {
                if (item.Kind == TacticalKind.Barricade)
                {
                    root.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(point - instance.Origin, Vector3.up));
                    var wall = root.gameObject.AddComponent<BoxCollider>();
                    wall.size = new Vector3(2.6f, 1.65f, .34f);
                    wall.center = Vector3.up * .825f;
                    var obstacle = root.gameObject.AddComponent<NavMeshObstacle>();
                    obstacle.shape = NavMeshObstacleShape.Box;
                    obstacle.size = wall.size;
                    obstacle.center = wall.center;
                    obstacle.carving = true;
                }
                if (!Application.isBatchMode)
                {
                    foreach (Transform child in item.Prefab.transform)
                        Object.Instantiate(child, root, false).name = child.name;
                    var marker = root.Find("Team marker").GetComponent<Renderer>();
                    if (item.Kind != TacticalKind.Trap)
                        instance.Visual = new DeployableVisual(root, item, TeamId.TeamA, marker);
                    var props = new MaterialPropertyBlock();
                    props.SetColor("_BaseColor", new Color(.12f, .48f, 1));
                    marker.SetPropertyBlock(props);
                }
                return bag.TryConsumeAt(slot, () =>
                {
                    placed = true;
                    if (item.Kind != TacticalKind.Trap) ready = Time.time + TacticalRules.Cooldown(item.Kind);
                    active.Add(instance);
                });
            }
            finally { if (!placed) instance.Dispose(); }
        }

        internal void Clear()
        {
            foreach (var placed in active) placed.Dispose();
            active.Clear();
        }

        internal bool Obscured(Vector3 from, Vector3 to)
        {
            foreach (var p in active)
            {
                if (p.Item.Kind != TacticalKind.SmokeBomb || Time.time < p.Arm) continue;
                var a = from - p.Root.position;
                var b = to - p.Root.position;
                if (TacticalRules.Obscured(a.x, a.z, b.x, b.z, p.Item.EffectRadius)) return true;
            }
            return false;
        }

        internal void Tick()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var p = active[i];
                if (Time.time >= p.Expiry || (Time.time >= p.Arm && Time.time >= p.Pulse && Pulse(p)))
                {
                    p.Dispose();
                    active.RemoveAt(i);
                }
                else p.Visual?.Draw(p.Origin, p.Root.position, Mathf.Max(0, p.Arm - Time.time));
            }
        }

        private bool Pulse(Placement p)
        {
            var kind = p.Item.Kind;
            var point = p.Root.position;
            float radius = p.Item.EffectRadius;
            p.Pulse = Time.time + 1;
            if (kind is TacticalKind.Barricade or TacticalKind.SmokeBomb or TacticalKind.ScoutTotem)
            { p.Pulse = p.Expiry; return false; }
            var scene = bag.gameObject.scene.GetPhysicsScene();
            if (kind is TacticalKind.HealingTotem or TacticalKind.WarBanner)
            {
                if (Vector3.Distance(point, bag.transform.position) <= radius &&
                    !scene.LinecastToActor(point + Vector3.up * .12f, bag.transform.position, bag.transform))
                {
                    if (kind == TacticalKind.HealingTotem) stats.Heal(5);
                    else banner = Time.time + 1.1f;
                }
                return false;
            }
            bool trap = kind == TacticalKind.Trap;
            if (trap) p.Pulse = Time.time + .05f;
            if (kind is TacticalKind.FlashBomb or TacticalKind.FrostBomb) p.Pulse = p.Expiry;
            var targets = new HashSet<EnemyBrain>();
            bool triggered = !trap;
            foreach (var collider in Physics.OverlapSphere(point, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var enemy = collider.GetComponentInParent<EnemyBrain>();
                if (!enemy || !enemy.isActiveAndEnabled || enemy.GetComponent<CharacterStats>().IsDead ||
                    scene.LinecastToActor(point + Vector3.up * .25f, enemy.transform.position + Vector3.up * .6f, enemy.transform)) continue;
                targets.Add(enemy);
                if (Vector3.Distance(enemy.transform.position, point) <= p.Item.TriggerRadius) triggered = true;
            }
            if (!triggered) return false;
            foreach (var enemy in targets)
            {
                if (p.Item.Damage > 0) enemy.GetComponent<DamageReceiver>()?.TakeDamage(p.Item.Damage, bag.gameObject, p.Item.name);
                if (kind == TacticalKind.FlashBomb || p.Item.MovementSeconds > 0)
                    bag.StartCoroutine(Control(enemy, p.Item));
            }
            return trap;
        }

        private static System.Collections.IEnumerator Control(EnemyBrain enemy, DeployableDefinition item)
        {
            if (item.Kind == TacticalKind.FlashBomb)
            {
                var sight = enemy.GetComponent<EnemyPerception>();
                sight.Blinded = true;
                yield return new WaitForSeconds(2);
                if (sight) sight.Blinded = false;
            }
            else
            {
                var movement = enemy.GetComponent<EnemyNavigation>();
                movement.SetSpeedScale(item.MovementMultiplier);
                yield return new WaitForSeconds(item.MovementSeconds);
                if (movement) movement.SetSpeedScale(1);
            }
        }
    }
}
