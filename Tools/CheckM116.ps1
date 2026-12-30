$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Assets/Game'
function Read-MatchGoldSource([string]$path) {
    Get-Content -Raw -Encoding UTF8 (Join-Path $root $path)
}

# Compile the actual reward table, camp eligibility and HUD delta logic without a Unity player.
$sources = @(
    (Read-MatchGoldSource 'Core/MatchGoldRules.cs')
    (Read-MatchGoldSource 'Core/TeamId.cs')
    (Read-MatchGoldSource 'World/Camps/CampDifficulty.cs')
    (Read-MatchGoldSource 'World/Camps/CampLootRights.cs')
)
$hud = Read-MatchGoldSource 'UI/HudGold.cs'
$update = [regex]::Match($hud, '(?ms)^        internal void SetBalance\(int value\).*?^        \}').Value
$checks = @"
using System;
using System.Collections.Generic;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.World.Camps;
using UnityEngine;
namespace UnityEngine
{
    class SerializeField : Attribute {}
    class MinAttribute : Attribute { public MinAttribute(int min) {} }
}
namespace HeroesOfDragonland.Multiplayer
{
    public static class GoldChecks
    {
        private sealed class Hud
        {
            public enum DisplayStyle { Flex, None }
            public class Slot { public string text = ""; public DisplayStyle display; }
            public static class Time { public static float unscaledTime; }
            public Slot amount = new Slot(), gain = new Slot(), style = new Slot();
            private float hideAt;
            private int pending;
            private int Balance = -1;
$update
        }
        private static void Check(bool success, string label)
        {
            if (!success) throw new Exception(label);
        }
        public static void Run()
        {
            var rules = new MatchGoldRules();
            Check(rules.IsValid && rules.Starting == 100, "round start");
            Check(rules.PlayerKill == 100 && rules.PlayerAssist == 40, "individual PvP awards");
            int[] amounts = { 50, 80, 120, 180 };
            foreach (CampDifficulty tier in Enum.GetValues(typeof(CampDifficulty)))
            {
                var rights = new CampLootRights<int>();
                rights.Hit(0, 0, TeamId.TeamA);
                rights.Hit(0, 1, TeamId.TeamB);
                rights.Death(0, 1, TeamId.TeamB);
                rights.Hit(1, 3, TeamId.TeamA);
                rights.ResetEnemy(1);
                rights.Hit(1, 2, TeamId.TeamA);
                rights.Death(1, 2, TeamId.TeamA);
                int[] balances = { rules.Starting, rules.Starting, rules.Starting, rules.Starting, rules.Starting };
                foreach (int i in rights.Winners()) balances[i] = MatchGoldRules.Credit(balances[i], rules.Camp(tier));
                for (int i = 0; i < balances.Length; i++)
                    Check(balances[i] == 100 + (i == 0 || i == 2 ? amounts[(int)tier] : 0), "winning team participants only " + tier);
            }
            Check(rules.Camp((CampDifficulty)99) == 0, "unknown tier");
            Check(MatchGoldRules.Credit(100, -1) == 100 && MatchGoldRules.Credit(100, 0) == 100, "positive only");
            Check(MatchGoldRules.Credit(int.MaxValue - 1, 300) == int.MaxValue, "no overflow");
            var hud = new Hud();
            hud.SetBalance(100);
            Check(hud.amount.text == "100" && hud.gain.text == "", "no starting toast");
            hud.SetBalance(180);
            hud.SetBalance(180);
            Check(hud.gain.text == "+80", "no replay on unchanged snapshot");
            Hud.Time.unscaledTime = 1;
            hud.SetBalance(255);
            Check(hud.gain.text == "+155", "merge quick rewards");
            Hud.Time.unscaledTime = 3.1f;
            hud.SetBalance(255);
            Check(hud.gain.text == "" && hud.amount.text == "255", "toast expires, balance stays");
            hud.SetBalance(455);
            hud.SetBalance(-1);
            Check(hud.style.display == Hud.DisplayStyle.None, "hide outside match");
            hud.SetBalance(455);
            Check(hud.gain.text == "" && hud.amount.text == "455", "reconnect baseline");
        }
    }
}
"@
$body = ($sources -join [Environment]::NewLine) -replace '(?m)^using [^;]+;', ''
Add-Type -TypeDefinition ($checks + [Environment]::NewLine + $body)
[HeroesOfDragonland.Multiplayer.GoldChecks]::Run()
Write-Output 'M116 PASS: rewards, camp and boss recipients, overflow, HUD gains, expiry and reconnect baseline.'
