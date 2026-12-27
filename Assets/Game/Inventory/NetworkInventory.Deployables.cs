using Fusion;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Teams;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.Multiplayer
{
    public sealed partial class NetworkInventory
    {
        public event System.Action<bool, string> DeployableResolved;
        private bool placingDeployable;

        private bool RequestPlaceSelectedDeployable(int index, ItemDefinition item)
        {
            var camera = Camera.main;
            if (camera == null) return false;
            var ray = camera.ViewportPointToRay(new Vector3(.5f, .5f));
            float reach = item.Deployable.PlacementRange + Vector3.Distance(ray.origin, transform.position);
            RaycastHit nearest = default;
            foreach (var hit in Physics.RaycastAll(ray, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(transform) && (nearest.collider == null || hit.distance < nearest.distance))
                    nearest = hit;
            if (nearest.collider != null)
            {
                if (TacticalRules.Thrown(item.Deployable.Kind) &&
                    nearest.collider.GetComponentInParent<NetworkTestPlayer>() is { } player &&
                    GroundNear(player.transform.position, out var floor)) return RequestPlaceDeployable(index, floor);
                return RequestPlaceDeployable(index, nearest.point);
            }
            DeployableResolved?.Invoke(false, "Aim at nearby ground.");
            return false;
        }

        private bool GroundNear(Vector3 center, out Vector3 floor)
        {
            floor = default;
            float distance = float.PositiveInfinity;
            var hits = new RaycastHit[16];
            int count = gameObject.scene.GetPhysicsScene().Raycast(center + Vector3.up * 2, Vector3.down,
                hits, 5, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= distance || hit.collider.GetComponentInParent<NetworkObject>() != null) continue;
                distance = hit.distance;
                floor = hit.point;
            }
            return float.IsFinite(distance);
        }

#if UNITY_EDITOR || DEBUG
        internal bool TryBotTactic(NetworkObject visibleEnemy, bool retreat)
        {
            if (!CanMutateInventory || !GetComponent<NetworkTestPlayer>().IsBot
                || !TacticalCooldown.ExpiredOrNotRunning(Runner) || !visibleEnemy || !visibleEnemy.IsValid
                || (!visibleEnemy.TryGetComponent<NetworkTestPlayer>(out _) && !visibleEnemy.TryGetComponent<NetworkEnemy>(out _))
                || !TeamIdentity.CanDamage(gameObject, visibleEnemy.gameObject)) return false;
            var toward = Vector3.ProjectOnPlane(visibleEnemy.transform.position - transform.position, Vector3.up);
            for (int i = 0; i < inventory.SlotCount; ++i)
            {
                if (!inventory.TryResolveItem(inventory.GetSlot(i).ItemId, out var item) || !item.Deployable) continue;
                var kind = item.Deployable.Kind;
                if (kind == TacticalKind.Trap || (!retreat && kind is TacticalKind.Barricade or TacticalKind.SmokeBomb)
                    || (kind == TacticalKind.HealingTotem && stats.CurrentHealth >= stats.MaxHealth * .8f)) continue;
                var center = TacticalRules.Thrown(kind) && kind != TacticalKind.SmokeBomb
                    ? visibleEnemy.transform.position : transform.position + toward.normalized * 2.8f;
                if (GroundNear(center, out var floor) && TryPlaceDeployable(i, SnapshotRevision, floor, out _)) return true;
            }
            return false;
        }
#endif

        public bool RequestPlaceDeployable(int index, Vector3 point)
        {
            if (!CanRequest || index < 0 || index >= inventory.SlotCount
                || !inventory.TryResolveItem(inventory.GetSlot(index).ItemId, out var item)
                || item.Category != ItemCategory.Deployable) return false;
            RPC_PlaceDeployable(index, HasStateAuthority ? SnapshotRevision : inventory.Revision, point);
            return true;
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        private void RPC_PlaceDeployable(int index, long revision, Vector3 point, RpcInfo info = default)
        {
            if (!AdmitRequest(info.Source)) return;
            if (!ValidInventoryIndex(index))
            {
                ServerActionAudit.Record(Runner, info.Source, ServerRejection.InventorySlot);
                RPC_DeployableResult(info.Source, false, "Invalid trap inventory slot.");
                return;
            }
            if (!float.IsFinite(point.sqrMagnitude))
            {
                ServerActionAudit.Record(Runner, info.Source, ServerRejection.TrapPoint);
                RPC_DeployableResult(info.Source, false, "Invalid trap placement point.");
                return;
            }
            bool placed = TryPlaceDeployable(index, revision, point, out var reason);
            RPC_DeployableResult(info.Source, placed, reason ?? "Trap placed.");
        }

        internal bool TryPlaceDeployable(int index, long revision, Vector3 point, out string reason)
        {
            reason = "Cannot use this item here.";
            if (!CanMutateInventory || !stats.CanMutate || placingDeployable || revision != SnapshotRevision
                || index < 0 || index >= inventory.SlotCount
                || !inventory.TryResolveItem(inventory.GetSlot(index).ItemId, out var item)
                || item.Category != ItemCategory.Deployable || item.Deployable is not { IsValid: true } definition
                || GetComponent<NetworkTestPlayer>() is not { } player || player.Team == TeamId.Unassigned) return false;

            bool tactical = definition.Kind != TacticalKind.Trap;
            if (tactical && Resources.Load<DeployableDefinition>("Tactics/" + definition.Kind) != definition) return false;
            if (tactical && !TacticalCooldown.ExpiredOrNotRunning(Runner))
            { reason = "Item is on cooldown."; return false; }
            Physics.SyncTransforms();
            if (!DeployablePlacement.TryFind(Runner, Object, definition, point, out var location, out reason)) return false;
            placingDeployable = true;
            NetworkDeployable trap = null;
            bool committed = false;
            try
            {
                trap = Runner.Spawn(definition.Prefab, location, Quaternion.identity, PlayerRef.None,
                    (_, instance) => instance.GetComponent<NetworkDeployable>().Initialize(Object.Id, player.Team, location,
                        definition.Kind, transform.position));
                if (trap != null) trap.Arm();
                if (trap == null || !inventory.TryConsumeAt(index, () =>
                    {
                        committed = true;
                        if (tactical) TacticalCooldown = PotionTimer(TacticalRules.Cooldown(definition.Kind));
                    }))
                { reason = "Cannot use this item here."; return false; }
                reason = tactical ? item.DisplayName : null;
                if (tactical) NetworkMatch.TrackFrequency(this, TelemetryFrequency.ConsumableUsed, item.Id);
                return true;
            }
            catch (System.Exception error)
            {
                Debug.LogException(error, this);
                if (committed) return true; // A post-commit inventory observer failed.
                reason = "Cannot use this item here.";
                return false;
            }
            finally
            {
                if (!committed && trap != null && trap.Object != null && trap.Object.IsValid) Runner.Despawn(trap.Object);
                placingDeployable = false;
            }
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_DeployableResult([RpcTarget] PlayerRef recipient, bool placed, string reason)
            => DeployableResolved?.Invoke(placed, reason);
    }
}
