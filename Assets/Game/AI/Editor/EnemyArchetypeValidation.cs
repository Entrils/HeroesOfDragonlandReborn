using System;
using System.Collections.Generic;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Stats;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace HeroesOfDragonland.AI.Editor
{
    public static class EnemyArchetypeValidation
    {
        private static int checks;
        public static int PassedChecks => checks;
        private static void Check(bool value, string message)
        { if (!value) throw new InvalidOperationException("[Archetypes] FAIL " + message); checks++; }
        private static EnemyDefinition Load(string path) => AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
        [MenuItem("Heroes of Dragonland/Enemies/Validate In Play Mode")]
        public static void Run()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Play Mode required.");
            checks = 0;
            var objects = new List<GameObject>();
            Vector3 origin = new Vector3(1000, 0, 1000);
            var sources = new List<NavMeshBuildSource> { new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box,
                size = new Vector3(60, 1, 60), transform = Matrix4x4.TRS(origin - Vector3.up * .5f, Quaternion.identity, Vector3.one), area = 0 } };
            var mesh = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), sources, new Bounds(origin, new Vector3(64, 8, 64)), Vector3.zero, Quaternion.identity);
            var instance = NavMesh.AddNavMeshData(mesh);
            try
            {
                var targetObject = new GameObject("M46 target"); objects.Add(targetObject);
                targetObject.transform.position = origin + Vector3.forward * 8;
                targetObject.AddComponent<CharacterStats>(); targetObject.AddComponent<EnemyThreatTarget>();
                var collider = targetObject.AddComponent<CapsuleCollider>(); collider.center = Vector3.up; collider.height = 2;
                var target = targetObject.GetComponent<EnemyThreatTarget>(); var health = targetObject.GetComponent<CharacterStats>();
                var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Data/Battlefield/BattlefieldPlayer.prefab");
                var playerTarget = player.GetComponent<EnemyThreatTarget>();
                Check(playerTarget != null && playerTarget.AimPosition == player.transform.TransformPoint(player.GetComponent<CapsuleCollider>().center),
                    "center-rooted player and feet-rooted target both aim at torso height");
                Check(target.AimPosition == target.transform.TransformPoint(collider.center), "local torso height");
                var wolf = Spawn(Load("Assets/Game/Data/Enemies/Wolf.asset"), origin, objects);
                var bear = Spawn(Load("Assets/Game/Data/Enemies/Bear.asset"), origin + Vector3.right * 5, objects);
                var knight = Spawn(Load("Assets/Game/Data/MultiplayerPve/Knight.asset"), origin + Vector3.left * 5, objects);
                var archer = Spawn(Load("Assets/Game/Data/EnemyArchetypes/Archer.asset"), origin, objects);
                var mage = Spawn(Load("Assets/Game/Data/EnemyArchetypes/Mage.asset"), origin, objects);
                // Keep inactive fixtures out of perception and raycasts while exercising one actor.
                wolf.gameObject.SetActive(false); bear.gameObject.SetActive(false); knight.gameObject.SetActive(false); mage.gameObject.SetActive(false);
                Check(wolf.Definition.ChaseSpeed > bear.Definition.ChaseSpeed * 2, "wolf speed");
                Check(bear.Definition.Stats.MaxHealth > wolf.Definition.Stats.MaxHealth, "bear health");
                Check(bear.Definition.AttackWindup > 1 && bear.Definition.StaggerPower >= 75, "bear telegraph and stagger");
                Physics.SyncTransforms(); var attack = archer.GetComponent<EnemyMeleeAttack>();
                Check(attack.TryStart(target), "archer starts at range");
                float before = health.CurrentHealth;
                attack.Tick(.3f); Check(health.CurrentHealth == before, "no damage before release");
                attack.Tick(.36f); Check(health.CurrentHealth == before, "projectile has travel time");
                attack.Tick(.6f); Check(health.CurrentHealth < before, "swept ranged impact");
                float after = health.CurrentHealth; attack.Tick(3); Check(health.CurrentHealth == after, "single impact");
                health.ResetToFull(); Check(attack.TryStart(target), "second shot accepted");
                targetObject.transform.position += Vector3.right * 3; Physics.SyncTransforms(); attack.Tick(2);
                Check(health.CurrentHealth == health.MaxHealth, "committed aim can be dodged");
                attack.Tick(3); targetObject.transform.position = origin + Vector3.forward * 8;
                var wall = new GameObject("M46 wall"); objects.Add(wall); wall.transform.position = origin + Vector3.forward * 4 + Vector3.up;
                wall.AddComponent<BoxCollider>().size = new Vector3(3, 3, .4f); Physics.SyncTransforms();
                Check(!attack.TryStart(target), "obstructed target cannot start"); wall.SetActive(false); Physics.SyncTransforms();
                Check(attack.TryStart(target), "clear line accepts shot"); wall.SetActive(true); Physics.SyncTransforms(); attack.Tick(2);
                Check(health.CurrentHealth == health.MaxHealth, "geometry intercepts projectile"); wall.SetActive(false);
                archer.gameObject.SetActive(false); mage.gameObject.SetActive(true); Physics.SyncTransforms();
                attack = mage.GetComponent<EnemyMeleeAttack>(); var mp = mage.GetComponent<CharacterStats>();
                float mana = mp.CurrentMana; Check(attack.TryStart(target), "mage spell accepted");
                Check(mp.CurrentMana == mana - mage.Definition.SpellManaCost, "spell spends mana");
                attack.Cancel(); attack.Tick(4); mp.TrySpendMana(mp.CurrentMana);
                Check(!attack.TryStart(target), "empty mana rejects spell");
                mp.TickRegeneration(12); Check(attack.TryStart(target), "regeneration restores casting");
                attack.Cancel(); mage.gameObject.SetActive(false);
                knight.gameObject.SetActive(true); knight.GetComponent<NavMeshAgent>().Warp(origin);
                targetObject.transform.position = origin + Vector3.forward; Physics.SyncTransforms();
                knight.GetComponent<DamageReceiver>().TakeDamage(1, targetObject); knight.Tick(.5f);
                Check(knight.GetComponent<CombatDefense>().IsBlocking, "knight guards close target state=" + knight.State + " target=" + knight.AggroTarget + " pos=" + knight.transform.position + " stamina=" + knight.GetComponent<CharacterStats>().CurrentStamina + " visible=" + knight.GetComponent<EnemyPerception>().CanSee(target));
                float knightHp = knight.GetComponent<CharacterStats>().CurrentHealth;
                knight.GetComponent<DamageReceiver>().TakeDamage(10, targetObject);
                Check(knightHp - knight.GetComponent<CharacterStats>().CurrentHealth < 10, "guard mitigates damage");
                knight.Tick(1); Check(!knight.GetComponent<CombatDefense>().IsBlocking && knight.GetComponent<EnemyMeleeAttack>().IsBusy, "knight releases guard to attack");
                Check(knight.GetComponent<EnemyMeleeAttack>().AttackIndex == 1, "successful block answers with a thrust");
                knight.gameObject.SetActive(false); archer.gameObject.SetActive(true); archer.transform.position = origin;
                archer.GetComponent<DamageReceiver>().TakeDamage(1, targetObject); archer.Tick(.5f);
                var agent = archer.GetComponent<NavMeshAgent>();
                Check(agent.hasPath && Vector3.Distance(agent.destination, target.NavigationPosition) > 5, "pressured archer repositions away");
                archer.Tick(1.7f);
                Check(archer.GetComponent<EnemyMeleeAttack>().IsBusy, "cornered archer stops retreating and fires");
                archer.SetAuthority(false); Check(!archer.GetComponent<EnemyMeleeAttack>().TryStart(target), "authority rejects attacks");
                archer.SetAuthority(true); archer.gameObject.SetActive(false);
                targetObject.transform.position = origin + Vector3.forward; health.ResetToFull();
                wolf.gameObject.SetActive(true); wolf.GetComponent<NavMeshAgent>().Warp(origin); Physics.SyncTransforms();
                wolf.GetComponent<DamageReceiver>().TakeDamage(1, targetObject); wolf.Tick(.11f);
                Check(wolf.GetComponent<EnemyMeleeAttack>().IsBusy, "wolf aggressively commits short bite");
                wolf.Tick(.2f);
                Check(health.CurrentHealth < health.MaxHealth && wolf.GetComponent<NavMeshAgent>().hasPath, "wolf bites then circles during recovery");
                wolf.gameObject.SetActive(false); health.ResetToFull();
                bear.gameObject.SetActive(true); bear.GetComponent<NavMeshAgent>().Warp(origin); Physics.SyncTransforms();
                attack = bear.GetComponent<EnemyMeleeAttack>(); Check(attack.TryStart(target), "bear commits heavy attack");
                attack.Tick(.5f); Check(health.CurrentHealth == health.MaxHealth, "bear telegraph leaves dodge window");
                attack.Tick(.7f); Check(health.CurrentHealth < health.MaxHealth && targetObject.GetComponent<CombatDefense>().IsStaggered, "bear impact breaks default poise");
                bear.gameObject.SetActive(false); targetObject.GetComponent<CombatDefense>().Tick(3);
                targetObject.transform.position = origin + Vector3.forward * 8; mage.gameObject.SetActive(true); Physics.SyncTransforms();
                mp.TrySpendMana(mp.CurrentMana); mage.GetComponent<DamageReceiver>().TakeDamage(1, targetObject); mage.Tick(.5f);
                Check(!mage.GetComponent<EnemyMeleeAttack>().IsBusy && mage.GetComponent<NavMeshAgent>().hasPath, "exhausted mage repositions instead of casting");
                mp.TickRegeneration(12); mage.Tick(3);
                Check(mage.GetComponent<EnemyMeleeAttack>().IsBusy, "mage resumes aggression after mana recovery");
                mage.GetComponent<CombatDefense>().ApplyPoiseDamage(1000);
                Check(!mage.GetComponent<EnemyMeleeAttack>().IsBusy, "stagger interrupts spell windup");
                mage.gameObject.SetActive(false);
                CheckApproaches(origin, target, objects);
                Debug.Log("[Archetypes] PASS " + checks + " gameplay assertions.");
            }
            finally
            {
                foreach (var go in objects) if (go != null) UnityEngine.Object.DestroyImmediate(go);
                instance.Remove(); UnityEngine.Object.DestroyImmediate(mesh);
            }
        }
        private static void CheckApproaches(Vector3 origin, EnemyThreatTarget target, List<GameObject> objects)
        {
            var health = target.GetComponent<CharacterStats>();
            health.ResetToFull();
            target.transform.position = origin + Vector3.forward * 5;
            var wolf = Load("Assets/Game/Data/Enemies/Wolf.asset");
            var left = Spawn(wolf, origin + Vector3.left * .6f, objects);
            var right = Spawn(wolf, origin + Vector3.right * .6f, objects);
            Physics.SyncTransforms();
            void Engage(EnemyBrain enemy)
            {
                enemy.GetComponent<DamageReceiver>().TakeDamage(1, target.gameObject);
                enemy.Tick(.5f);
            }
            Engage(left);
            Engage(right);
            var a = left.GetComponent<NavMeshAgent>();
            var b = right.GetComponent<NavMeshAgent>();
            Check(a.hasPath && b.hasPath && (a.destination.x - origin.x) * (b.destination.x - origin.x) < 0,
                "two wolves approach opposite flanks");
            left.Tick(.7f);
            Check(a.speed > wolf.ChaseSpeed && !left.GetComponent<EnemyMeleeAttack>().IsBusy, "closing sprint without early damage");
            left.gameObject.SetActive(false);
            right.gameObject.SetActive(false);

            var bear = Spawn(Load("Assets/Game/Data/Enemies/Bear.asset"), origin, objects);
            Physics.SyncTransforms();
            Engage(bear);
            var agent = bear.GetComponent<NavMeshAgent>();
            var endpoint = bear.transform.position + bear.RushOffset;
            Check(bear.RushOffset.magnitude > 2 && agent.isStopped, "bear warns before moving");
            target.transform.position += Vector3.right * 2;
            Physics.SyncTransforms();
            bear.Tick(.3f);
            Check(agent.isStopped && bear.RushOffset != Vector3.zero, "warning gives time to sidestep");
            bear.Tick(.31f);
            Check(bear.RushOffset == Vector3.zero && agent.hasPath && agent.speed > bear.Definition.ChaseSpeed
                && Vector3.Distance(agent.destination, endpoint) < .25f && health.CurrentHealth == health.MaxHealth,
                "charge follows committed endpoint and needs a separate attack to damage");
            target.transform.position = origin + Vector3.forward * 20;
            Physics.SyncTransforms();
            bear.Tick(.1f);
            Check(!agent.hasPath && bear.AggroTarget == null && bear.RushOffset == Vector3.zero, "leash cancels rush");
            bear.gameObject.SetActive(false);
            target.transform.position = origin + Vector3.forward * 5;
            var interrupted = Spawn(bear.Definition, origin, objects);
            Physics.SyncTransforms();
            Engage(interrupted);
            Check(interrupted.RushOffset != Vector3.zero, "second bear commits a rush");
            interrupted.GetComponent<CombatDefense>().ApplyPoiseDamage(1000);
            Check(interrupted.RushOffset == Vector3.zero, "stagger clears the charge before the next simulation tick");
            interrupted.Tick(.1f);
            Check(interrupted.RushOffset == Vector3.zero && !interrupted.GetComponent<NavMeshAgent>().hasPath,
                "stagger cancels the telegraph and movement");
            interrupted.gameObject.SetActive(false);

            target.transform.position = origin + Vector3.forward;
            var knight = Spawn(Load("Assets/Game/Data/MultiplayerPve/Knight.asset"), origin, objects);
            Physics.SyncTransforms();
            Engage(knight);
            knight.Tick(.81f);
            var attack = knight.GetComponent<EnemyMeleeAttack>();
            Check(attack.IsBusy && attack.AttackIndex == 0, "uncontested guard opens with cleave");
            float first = attack.CooldownRemaining;
            knight.Tick(first + .01f);
            Check(attack.IsBusy && attack.AttackIndex == 1 && first < knight.Definition.AttackCooldown
                && Mathf.Approximately(first + attack.CooldownRemaining, 2 * knight.Definition.AttackCooldown),
                "cleave and thrust preserve total recovery budget");
            knight.gameObject.SetActive(false);

            target.transform.position = origin + Vector3.forward * 8;
            var mage = Spawn(Load("Assets/Game/Data/EnemyArchetypes/Mage.asset"), origin, objects);
            var obstacle = new GameObject("M107 corner");
            objects.Add(obstacle);
            obstacle.transform.position = origin + Vector3.forward * 4 + Vector3.up;
            obstacle.AddComponent<BoxCollider>().size = new Vector3(2, 3, .4f);
            Physics.SyncTransforms();
            Engage(mage);
            agent = mage.GetComponent<NavMeshAgent>();
            Check(agent.hasPath && Mathf.Abs(agent.destination.x - origin.x) > 1
                && !mage.GetComponent<EnemyMeleeAttack>().IsBusy, "mage seeks a clear angle around cover");
            mage.GetComponent<NavMeshAgent>().Warp(agent.destination);
            Physics.SyncTransforms();
            mage.Tick(.5f);
            Check(mage.GetComponent<EnemyMeleeAttack>().IsBusy, "mage casts after clearing cover");
            obstacle.SetActive(false);
            var mageHealth = mage.GetComponent<CharacterStats>();
            void Reflect(float amount, GameObject source)
            {
                if (source == mage.gameObject) mageHealth.ApplyDamage(10000);
            }
            target.Receiver.DamageTaken += Reflect;
            try
            {
                Physics.SyncTransforms();
                mage.Tick(mage.Definition.AttackWindup + mage.Definition.AttackRange / mage.Definition.ProjectileSpeed);
                Check(mageHealth.IsDead && mage.State == EnemyState.Dead && mage.AggroTarget == null,
                    "lethal reflection ends the decision during projectile resolution");
            }
            finally { target.Receiver.DamageTaken -= Reflect; }
        }

        private static EnemyBrain Spawn(EnemyDefinition definition, Vector3 position, List<GameObject> objects)
        {
            var go = new GameObject("M46 " + definition.name); go.SetActive(false); objects.Add(go); go.transform.position = position;
            go.AddComponent<CharacterStats>(); var agent = go.AddComponent<NavMeshAgent>(); agent.enabled = false;
            var brain = go.AddComponent<EnemyBrain>();
            Check(brain.TryConfigureSpawn(definition, true), "configure " + definition.name);
            go.SetActive(true); agent.enabled = true; return brain;
        }
    }
}
