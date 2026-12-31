using System.Collections.Generic;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.Cosmetics;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    [RequireComponent(typeof(NetworkTestPlayer))]
    public sealed class NetworkPlayerPresentation : MonoBehaviour
    {
        [SerializeField] private Renderer body;
        [SerializeField] private TextMesh label;
        private NetworkTestPlayer player;
        private MaterialPropertyBlock properties;
        private TeamId shownTeam;
        private bool initialized;
        private WardenAura aura;
        private readonly List<Renderer> parts = new();
        private readonly List<Renderer> hidden = new();

        private void Update() => RestoreParts();
        private void OnDisable() => RestoreParts();
        private void RestoreParts()
        {
            foreach (var part in hidden) if (part) part.forceRenderingOff = false;
            hidden.Clear();
        }

        private void ApplyBrush()
        {
            if (player.HasInputAuthority || !BattlefieldSight.InBrush(gameObject.scene, transform.position)) return;
            var runner = player.Runner;
            if (!runner.TryGetPlayerObject(runner.LocalPlayer, out var local) || !local || !local.IsValid ||
                !local.TryGetComponent<NetworkTestPlayer>(out var observer) || !WatchtowerRules.Enemy(observer.Team, player.Team) ||
                !BattlefieldSight.Hidden(local.transform, transform.position)) return;
            GetComponentsInChildren<Renderer>(true, parts);
            foreach (var part in parts)
            {
                if (part.forceRenderingOff) continue;
                hidden.Add(part);
                part.forceRenderingOff = true;
            }
        }

        private void Awake()
        {
            player = GetComponent<NetworkTestPlayer>();
            properties = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            if (Application.isBatchMode || player.Object == null || !player.Object.IsValid) return;
            var match = NetworkMatchPacing.MatchFor(player.Runner);
            bool blessed = match && match.Object && match.Object.IsValid && !player.IsSuspended &&
                match.BlessingLeft(player.Team) > 0 && !GetComponent<NetworkCharacterStats>().Dead;
            if (blessed && !aura) aura = gameObject.AddComponent<WardenAura>();
            if (aura) aura.enabled = blessed;
            ApplyBrush();
            if (!initialized || shownTeam != player.Team)
            {
                initialized = true;
                shownTeam = player.Team;
                Color color = shownTeam == TeamId.TeamA ? new Color(0.15f, 0.45f, 1f) : new Color(1f, 0.25f, 0.2f);
                properties.SetColor("_BaseColor", color);
                properties.SetColor("_Color", color);
                if (body != null) body.SetPropertyBlock(properties);
                if (label != null && !HeroesOfDragonland.UI.BattlefieldLabelVisibility.HideDebugLabel(label)) label.text = "P" + player.ParticipantNumber + " / " + shownTeam
                    + (player.HasInputAuthority ? " (you)" : "");
            }
            if (HeroesOfDragonland.UI.BattlefieldLabelVisibility.HideDebugLabel(label)) return;
            if (label != null && label.TryGetComponent<Renderer>(out var labelRenderer))
                labelRenderer.enabled = !(player.HasInputAuthority && Camera.main != null
                    && Camera.main.GetComponent<HeroesOfDragonland.World.BattlefieldCamera>() != null);
            if (label != null && Camera.main != null) label.transform.rotation = Camera.main.transform.rotation;
            var state = GetComponent<NetworkCharacterStats>();
            if (state != null && label != null)
                label.text = (player.IsBot ? "BOT " : "P") + player.ParticipantNumber + " / " + shownTeam
                    + (player.HasInputAuthority ? " (you)" : "")
                    + (state.Dead ? " / DEAD" : " / HP " + Mathf.CeilToInt(state.Health));
            if (label != null)
            {
                var emblem = player.Cosmetics.Get(CosmeticCategory.Emblem);
                if (emblem != null) label.text += " / " + emblem.Name;
                else if (player.Appearance.Get(HeroesOfDragonland.Presentation.AppearanceSlot.Emblem) != 0)
                    label.text += " / " + player.Appearance.Label(HeroesOfDragonland.Presentation.AppearanceSlot.Emblem);
            }
            var combat = GetComponent<NetworkPlayerCombat>();
            if (label != null && combat != null) label.text += combat.Staggered ? " / STAGGERED" : combat.Blocking ? " / BLOCK" : "";
        }
    }
}
