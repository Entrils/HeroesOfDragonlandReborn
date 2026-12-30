"""Check the battlefield skill tree, including the offline Russian preview. Does not launch Unity."""
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "Assets/Game/Data"
UI = ROOT / "Assets/Art/UI/Resources/Dragonland"
ORDER = ("PowerStrike Guard MeleeTraining FireProjectileSkill HealingSpellSkill MagicShieldSkill "
         "GuardEfficiency Poise Stamina DodgeEfficiency AttackSpeed Mana SpellEfficiency SpellCooldown "
         "Health PotionEfficiency Defense Ironwall Windrunner Arcanist Lifebloom").split()


def read(path):
    return path.read_text(encoding="utf-8-sig")


def field(data, key, default=""):
    match = re.search(rf"^  {key}: *(.*)$", data, re.M)
    return match[1] if match else default


def guid(path):
    return re.search(r"^guid: (\w+)$", read(Path(str(path) + ".meta")), re.M)[1]


def collect():
    player = read(DATA / "Battlefield/BattlefieldPlayer.prefab")
    tree = DATA / "Skills/SessionSkillTree.asset"
    curve = DATA / "Progression/DefaultLevelProgression.asset"
    assert guid(tree) in field(player, "tree") and guid(curve) in player
    assert read(curve).count("requiredXP:") + 1 == 6
    refs = re.findall(r"^  - \{fileID: 11400000, guid: (\w+)", read(tree), re.M)
    paths = [asset for folder in ("Skills", "Abilities") for asset in (DATA / folder).glob("*.asset")]
    files = {guid(path): path for path in paths}
    assert len(files) == len(paths) and [files[g].stem for g in refs] == ORDER
    assert len(refs) <= int(re.search(r"const int Capacity = (\d+)", read(ROOT / "Assets/Game/Skills/SessionSkills.cs"))[1])
    translations = {line.split("\t")[0]: line.split("\t")[1:] for line in read(UI / "Localization.txt").splitlines()}
    result = []
    for i, ref in enumerate(refs):
        data = read(files[ref])
        title, description = (translations[field(data, k)] for k in ("displayName", "description"))
        assert len(title) == len(description) == 6 and all(title + description)
        assert int(field(data, "pointCost")) == 1
        node = dict(title=title[0], text=description[0], branch=int(field(data, "branch", "0")),
                    level=int(field(data, "requiredLevel")), ranks=int(field(data, "maxRank", "1")),
                    effect=int(field(data, "effect")), amount=float(field(data, "magnitude")))
        dep = re.search(r"- skill: .*guid: (\w+).*\n    rank: (\d+)", data)
        if dep:
            node.update(parent=refs.index(dep[1]), need=int(dep[2]))
            parent = result[node["parent"]]
            assert parent["branch"] == node["branch"] and 0 < node["need"] <= parent["ranks"]
        stat = re.search(r"- stat: (\d+)\n    minimumValue: (\d+)", data)
        if stat:
            node.update(stat=int(stat[1]), minimum=int(stat[2]))
        if node["effect"] in (0, 1, 3):
            spell = re.search(r"guid: (\w+)", field(data, "ability"))
            source = read(files[spell[1]]) if spell else data
            node.update(mana=float(field(source, "manaCost")), cooldown=float(field(source, "cooldown")))
            if spell:
                node.update(cast=float(field(source, "castTime")), distance=float(field(source, "range")))
        if i >= 17:
            assert field(data, "exclusiveGroup") == "specialization"
            node.update(points=int(field(data, "requiredBranchPoints")),
                        secondary=int(field(data, "secondaryEffect")), bonus=float(field(data, "secondaryMagnitude")))
            assert (node["branch"], node["level"], node["points"], node["ranks"]) == (i - 17, 4, 2, 1)
        result.append(node)
    return result


def check(nodes):
    assert [i for i, n in enumerate(nodes) if "mana" in n] == [0, 1, 3, 4, 5]
    assert [(n["effect"], n["amount"], n["secondary"], n["bonus"]) for n in nodes[17:]] == [
        (5, 14, 4, .10), (8, .08, 6, .12), (11, .10, 10, .12), (14, .05, 13, .15)]
    for branch in range(4):
        assert len([n for n in nodes[:17] if n["branch"] == branch and "mana" not in n]) == 3
    # Enumerate reachable builds, assuming sufficient base attributes, including unspent points.
    builds = {()}
    for level in range(1, 7):
        for size in range(level):
            for build in [b for b in builds if len(b) == size]:
                for i, n in enumerate(nodes):
                    if level < n["level"] or build.count(i) >= n["ranks"]:
                        continue
                    if "parent" in n and build.count(n["parent"]) < n["need"]:
                        continue
                    if "points" in n and (any(j >= 17 for j in build)
                            or sum(nodes[j]["branch"] == n["branch"] for j in build) < n["points"]):
                        continue
                    builds.add(tuple(sorted((*build, i))))
        unlocked = {i for b in builds for i in b if i >= 17}
        assert unlocked == (set() if level < 4 else set(range(17, 21)))
    assert (0, 1, 2, 8, 8, 17) in builds and (0, 1, 2, 8, 8, 18) in builds
    assert (8, 10) not in builds and (8, 8, 10) in builds
    assert all(sum(i >= 17 for i in b) <= 1 for b in builds)
    preview = read(ROOT / "Documentation/M129.html")
    assert json.loads(re.search(r"const skills = (\[.*\]);", preview)[1]) == nodes
    print(f"M129 PASS: 21 nodes, 5 hotkeys, 4 specializations, {len(builds)} rank combinations, localization and preview")


if __name__ == "__main__":
    check(collect())
