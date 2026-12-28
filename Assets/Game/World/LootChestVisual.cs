using UnityEngine;

namespace HeroesOfDragonland.World
{
    [DisallowMultipleComponent, RequireComponent(typeof(LootChest))]
    public sealed class LootChestVisual : MonoBehaviour
    {
        [SerializeField] private Transform lidPivot;
        [SerializeField] private float lidOpenAngle = 105f;
        [SerializeField] private Transform label;
        private LootChest chest;
        private HeroesOfDragonland.Multiplayer.NetworkLootChest network;
        private bool raised;
        private Quaternion closedLidRotation;
        private void Awake()
        {
            chest = GetComponent<LootChest>();
            network = GetComponent<HeroesOfDragonland.Multiplayer.NetworkLootChest>();
            if (lidPivot != null) closedLidRotation = lidPivot.localRotation;
        }
        private void OnEnable() { chest.Changed += Refresh; chest.LootRevealed += Beacon; Refresh(); }
        private void OnDisable() { chest.Changed -= Refresh; chest.LootRevealed -= Beacon; }
        private void Beacon(HeroesOfDragonland.Items.ItemRarity rarity)
            => HeroesOfDragonland.Presentation.RelicFeedback.Beacon(chest.InteractionPoint,
                HeroesOfDragonland.UI.InventoryEquipmentView.RarityColor(rarity), (int)rarity);
        private void Refresh()
        {
            raised = chest.IsOpen;
            if (network != null && network.Object != null && network.Object.IsValid && network.Personal)
                raised = !network.AvailableLocally;
            if (lidPivot != null)
                lidPivot.localRotation = Quaternion.Euler(raised ? lidOpenAngle : 0, 0, 0) * closedLidRotation;
        }
        private void LateUpdate()
        {
            if (network != null && network.Object != null && network.Object.IsValid && network.Personal
                && raised == network.AvailableLocally) Refresh();
            if (label != null && Camera.main != null) label.rotation = Camera.main.transform.rotation;
        }
    }
}
