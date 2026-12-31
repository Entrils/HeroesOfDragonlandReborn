"""Verify the offline course's authored references and lesson coverage without launching Unity."""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[1]
game = root / 'Assets/Game'


def read(path):
    return path.read_text(encoding="utf-8-sig")


def guid(path):
    return re.search(r"^guid: (\w+)$", read(Path(str(path) + ".meta")), re.M)[1]


scene = read(root / "Assets/Scenes/TrainingGrounds.unity")
blocks = scene.split("--- !u!")
for component in ("TutorialFlow", "TutorialArena", "GameAudioService", "AudioPreferences",
                  "InventoryEquipmentPresenter", "InventoryEquipmentView", "SessionSkillsPanel", "GameplayHudView",
                  "TeamSpawnArea", "SessionSkills", "PlayerController"):
    assert sum(f".{component}\n" in block for block in blocks) == 1, component
assert "MultiplayerBootstrap" not in scene
settings = guid(game / "Data/MultiplayerFortress/GameplayHudPanel.asset")
assert scene.count(f"m_PanelSettings: {{fileID: 11400000, guid: {settings}") == 3
assert f"catalog: {{fileID: 11400000, guid: {guid(game / 'Data/Items/TestItemCatalog.asset')}" in scene
assert "slotCount: 16" in scene
assert "TryIncreaseAttribute" not in read(game / "World/TutorialFlow.cs")
for old in ("BuyScroll", "AssignScroll", "EquipTrainingWeapon", "LearnPracticeSkill", "AllocatePoint", "LearnMagic"):
    assert old not in read(game / "World/TutorialView.Panels.cs")
flow = next(block for block in blocks if ".TutorialFlow\n" in block)
tree = game / "Data/Skills/SessionSkillTree.asset"
for key, asset in (("balance", "Battlefield/MatchBalance.asset"), ("scroll", "Items/TowerScroll.asset")):
    assert f"{key}: {{fileID: 11400000, guid: {guid(game / 'Data' / asset)}" in flow, key
assert f"tree: {{fileID: 11400000, guid: {guid(tree)}" in scene
assert f"guid: {guid(tree)}" in read(game / "Data/Battlefield/BattlefieldPlayer.prefab")
nodes = re.findall(r"^  - .*guid: (\w+),", read(tree), re.M)
assert len(nodes) == 21
assert nodes[3] == guid(game / "Data/Abilities/FireProjectileSkill.asset")
assert guid(game / "Data/Skills/Mana.asset") in nodes
assert guid(game / "Data/Skills/Arcanist.asset") in nodes
arena = next(block for block in blocks if ".TutorialArena\n" in block)
assert "fileID: 0}" not in arena.split("::HeroesOfDragonland.World.TutorialArena\n")[1]
assert len(re.findall(r"^  - \{fileID: [^0]", arena, re.M)) == 6
world = game / "World"
course = read(world / "TutorialFlow.cs")
steps = re.findall(r"\w+", re.search(r"enum Lesson \{([^}]*)\}", course)[1])
assert steps[-1] == "Finished" and len(steps) == 28
prompts = read(world / "TutorialView.Prompts.cs")
assert prompts.count("(L.Source(") == len(steps) - 1
probe = read(world / "TutorialAcceptanceProbe.cs")
assert set(re.findall(r"case TutorialFlow.Lesson\.(\w+):", probe)) == set(steps)
for runner in ("RunTraining.ps1", "RunMainMenu.ps1"):
    assert f"PASS all {len(steps)-1} lessons" in read(root / "Tests/Standalone" / runner)
print("PASS training scene, battlefield UI, shared tree and catalog, economy, 27 prompts and traversal coverage.")
