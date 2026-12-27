"""Verify the actual Unity assets, item references, localized text and all nine phase pools."""
from pathlib import Path
import math
import re
from PIL import Image
from build_tactical_items import DATA, UI, ITEMS, TACTICS, ITEM_DATA, read


def guid(path):
    return re.search(r'guid: (\w+)', read(Path(str(path)+'.meta')))[1]


def field(text, key):
    return re.search(r'^  '+key+r': (.+)$', text, re.M)[1]


def link(text, key):
    return re.search(r'guid: (\w+)', field(text, key))[1]


locale = {r.split('\t')[0]: r.split('\t') for r in read(UI/'Localization.txt').splitlines()}
catalog = read(ITEMS/'TestItemCatalog.asset')
items = {}
bows = set()
for path in [*ITEMS.glob('*.asset'), *(DATA/'Arsenal').glob('*.asset')]:
    raw = read(path)
    if '::HeroesOfDragonland.Items.ItemDefinition' in raw:
        items[guid(path)] = int(field(raw,'rarity'))
        if 'Bow' in path.stem:
            bows.add(guid(path))

tactical = set()
icons = set()
host = DATA/'Deployables/MagicMine.prefab'
with Image.open(UI/'TacticalItems.png') as atlas:
    assert atlas.size == (1792,512) and atlas.mode == 'RGBA'
    for i, (key, tier, title, description, *values) in enumerate(ITEM_DATA):
        path = ITEMS/(key+'.asset')
        item = read(path)
        id_ = guid(path)
        assert field(item,'id') == id_ and items[id_] == tier and catalog.count(id_) == 1, key
        tactical.add(id_)
        for name, value in [('displayName',title), ('description',description)]:
            assert field(item,name) == value and len(locale[value]) == 7 and all(locale[value]), key
        x,y = i%7*256, i//7*256
        image = atlas.crop((x,y,x+256,y+256))
        assert image.getchannel('A').getextrema() == (0,255)
        icons.add(image.tobytes())
        if i < 6:
            effect = ITEMS/(key+'Effect.asset')
            assert field(item,'category') == '2' and link(item,'consumable') == guid(effect)
            assert int(field(read(effect),'effect')) == i+5
            assert [float(field(read(effect),k)) for k in ('amount','duration','cooldown')] == values
        else:
            definition = TACTICS/(key+'.asset')
            assert field(item,'category') == '4' and link(item,'deployable') == guid(definition)
            data = read(definition)
            assert field(data,'m_Name') == key and int(field(data,'kind')) == i-5
            assert link(data,'prefab') == guid(host) and '--- !u!114 &'+re.search(r'fileID: (\d+)',field(data,'prefab'))[1] in read(host)
            assert [float(field(data,k)) for k in ('effectRadius','lifetime')] == values
            assert float(field(data,'armingSeconds')) < values[1] and field(data,'friendlyFire') == '0'
assert len(icons) == len(tactical) == 14
assert all('m_Name: '+key in read(host) for key in ('Casing','Core','Team marker'))

phases = list(map(float,re.findall(r'upgradedLootWeight: ([\d.]+)', read(DATA/'Battlefield/MatchBalance.asset'))))
assert len(phases) == 3
reachable = set()
for floor, camp in enumerate(('Low','Medium','High')):
    raw = read(DATA/'Battlefield'/(camp+'Loot.asset'))
    weights = list(map(float,re.findall(r'^  - ([\d.]+)$',raw,re.M)))
    rolls = re.findall(r'  - item: \{fileID: 11400000, guid: (\w+), type: 2\}\s+weight: ([\d.]+)',raw)
    assert len(rolls) == len(dict(rolls)) == raw.count('  - item:')
    for phase in phases:
        pool = {g: float(w)*weights[items[g]]*(phase if items[g] > floor else 1) for g,w in rolls}
        active = tactical & pool.keys()
        assert all(pool[g] > 0 for g in active)
        reachable.update(active)
        fraction = sum(pool[g] for g in active)/sum(pool.values())
        assert math.isclose(fraction, 1/6, abs_tol=1e-6), (camp,phase,fraction)
        # M111 Play Mode sweeps 128 samples with a fixed quiver selection.
        selected = []
        for j in range(128):
            pick = (j+.5)*sum(pool.values())/128
            for g,w in pool.items():
                pick -= w
                if pick < 0:
                    selected.append(g)
                    break
        if phase == phases[0]:
            previous = 0
        upgrades = sum(items[g] > floor for g in selected)
        assert len(selected) == 128 and previous < upgrades < 128, (camp,phase,upgrades)
        assert bows.intersection(selected), (camp,phase,'no quiver in M111 sweep')
        if phase != phases[1]:
            assert (.72 * (1 + weights[floor+1]*phase) > 1) == (phase == phases[2])
        previous = upgrades
assert reachable == tactical
for table in ('BossLoot','WardenReliquaryLoot'):
    assert all(g not in read(DATA/'Battlefield'/(table+'.asset')) for g in tactical)
print('M112 PASS: 14 items and effects, 14 distinct icons, 7 languages, 1/6 tactical share in all 9 pools, no boss drops.')
