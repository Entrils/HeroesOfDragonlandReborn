using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Player;

namespace HeroesOfDragonland.UI
{
    internal static class WeaponArtText
    {
        internal static string Description(WeaponArtRules art)
        {
            string name = art.Art switch
            {
                WeaponArt.BladeDance => L.Tr("Blade Dance · Three swift cuts"),
                WeaponArt.Bastion => L.Tr("Bastion · Stun with a shield bash"),
                WeaponArt.Impale => L.Tr("Impale · Lunge through a line of enemies"),
                WeaponArt.Earthsplitter => L.Tr("Earthsplitter · Unleash a shock wave"),
                WeaponArt.Whirlwind => L.Tr("Blood Whirlwind · Spin and inflict bleeding"),
                WeaponArt.ArrowRain => L.Tr("Arrow Rain · Four volleys at the target"),
                WeaponArt.Abyss => L.Tr("Abyssal Rift · Pull enemies into a vortex"),
                _ => ""
            };
            var key = art.Art == WeaponArt.Bastion ? PlayerControl.ShieldArt : PlayerControl.WeaponArt;
            string bonus = art.Rank > 0 ? L.Format(" · +{0}% damage · +{1}% radius", art.Rank * 15, art.Rank * 8) : "";
            return $"[{PlayerBindings.Hint(key)}] {name}\n{art.Cost} {(art.Mana ? L.Tr("Mana") : L.Tr("Stamina"))} · " +
                L.Format("{0} s", art.Cooldown) + bonus;
        }
    }
}
