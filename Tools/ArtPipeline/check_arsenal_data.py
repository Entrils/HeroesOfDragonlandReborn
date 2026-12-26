"""Offline checks for the native catalog, 13 Blender atlases and actual camp assets."""
from collections import Counter
from pathlib import Path
import uuid
import random
import re
from PIL import Image
from build_arsenal_data import DATA, UI, OUT, ROOT, GEAR, TIERS, ORDERS, read


def field(text, key):
    return re.search(r'^  '+key+r': (.+)$', text, re.M)[1]


def guid(file):
    return re.search('guid: ([0-9a-f]{32})',read(Path(str(file)+'.meta')))[1]


catalog = read(DATA/'Items/TestItemCatalog.asset')
known = {}
for path in [*(DATA/'Items').glob('*.asset'),*OUT.glob('*.asset')]:
    text = read(path)
    if '::HeroesOfDragonland.Items.ItemDefinition' not in text:
        continue
    key = guid(path)
    assert field(text,'id') == key and key not in known
    assert catalog.count(key) == 1, path
    known[key] = int(field(text,'rarity'))
assert len(known) == len(re.findall(r'  - \{fileID: 11400000, guid:', catalog))

locale = {line.split('\t')[0]:line.split('\t')[1:] for line in read(UI/'Localization.txt').splitlines()}
arsenal = set()
for order,series in enumerate(ORDERS):
    for k,(kind,slot,*_) in enumerate(GEAR):
        name = series+kind
        previous = 0
        for t,tier in enumerate(TIERS):
            file = OUT/(name+tier+'.asset')
            key = guid(file)
            item = read(file)
            assert known[key]==t and field(item,'arsenalModel') == name
            assert field(item,'maximumStackSize')=='1'
            assert field(item,'equipmentSlot')==str(slot) and field(item,'arsenalTile')==str(order*7+k%7)
            assert all(locale[field(item,'displayName')]) and all(locale[field(item,'description')])
            assert '  statModifiers:\n  - stat:' in item and float(field(item,'weight'))>0
            assert ('  isQuiver: 1' in item) == (kind == 'Quiver')
            if kind == 'Quiver':
                assert slot == 2 and '  - stat: 13' in item and '  - stat: 6\n' not in item
            if slot==1:
                weapon = OUT/(name+tier+'Weapon.asset')
                assert guid(weapon) in field(item,'weapon')
                stats = read(weapon)
                assert float(field(stats,'baseDamage')) > previous
                previous = float(field(stats,'baseDamage'))
                assert 'guid:' in field(stats,'bow' if kind=='Bow' else 'moveset')
            arsenal.add(key)
assert len(arsenal)==270

# Mirror Guid.ToByteArray + new Guid(bytes) in RelicRules. The value in a
# Fusion slot must identify exactly one base item and one enchantment.
variant_ids = {}
for key in arsenal:
    if known[key] == 0:
        continue
    for roll in range(1, 6):
        raw = bytearray(uuid.UUID(hex=key).bytes_le)
        raw[0] ^= 0xad
        raw[1] ^= 0x73
        raw[15] ^= roll
        variant = uuid.UUID(bytes_le=bytes(raw)).hex
        assert variant not in known and variant not in variant_ids
        assert len(variant) == 32
        variant_ids[variant] = (key, roll)
assert len(variant_ids) == 1125
for series in ORDERS:
    for tier in TIERS:
        pieces = [read(OUT/(series+kind+tier+'.asset')) for kind,slot,*_ in GEAR if 3 <= slot <= 8]
        assert sorted(int(field(item, 'equipmentSlot')) for item in pieces) == list(range(3, 9))
        assert all(int(field(item, 'arsenalTile'))//7 == ORDERS.index(series) for item in pieces)
print('Relics:', len(variant_ids), 'distinct variant IDs, 3 complete 6-piece sets at every rarity.')

pairs = {}
for order,series in enumerate(ORDERS):
    quivers = [guid(OUT/(series+'Quiver'+t+'.asset')) for t in TIERS]
    bows = [OUT/(series+'Bow'+t+'.asset') for t in TIERS]
    if order == 0:
        bows.append(DATA/'Items/HuntingBow.asset')
    for bow in bows:
        choices = read(bow).split('  companionQuivers:\n')[1]
        assert re.findall(r'guid: (\w+)',choices)==quivers, bow
        pairs[guid(bow)] = quivers

for tier in TIERS:
    ground = UI/('ArsenalGround'+tier+'.png')
    assert guid(ground)
    with Image.open(ground) as im:
        assert im.size==(192,192) and im.mode=='RGB'
sheets=[('Quivers',6)]
sheets.extend((group+t,7) for t in TIERS for group in ('Arms','Mail'))
for name,cols in sheets:
    path=UI/('Arsenal'+name+'.png')
    assert guid(path)
    with Image.open(path) as im:
        assert im.size==(384*cols,1152) and im.mode=='RGB',path
        for i in range(cols*3):
            x,y=i%cols*384,i//cols*384
            rgb=im.crop((x+12,y+12,x+372,y+372)).getextrema()
            assert max(high-low for low,high in rgb)>90,(path,i)
print('Catalog:', len(known), 'items, 270 arsenal definitions, 108 weapons and 270 opaque icon cells validated.')

reachable=set()
rng=random.Random(1729)
for i,tier in enumerate(['Low','Medium','High','Boss']):
    path = DATA/'Battlefield'/(tier+'Loot.asset')
    assert guid(path) in read(path.with_name(tier+'Chest.prefab'))
    text = read(path)
    weights = list(map(float,re.findall(r'^  - ([\d.]+)$',text,re.M)))
    assert len(weights)==6
    pool={}
    for key,w in re.findall(r'  - item: \{fileID: 11400000, guid: (\w+), type: 2\}\n    weight: ([\d.]+)',text):
        assert key not in pool
        pool[key]=float(w)*weights[known[key]]
        if pool[key]>0:
            reachable.add(key)
    assert len(pool)==text.count('  - item: ')
    for bow in pairs.keys() & pool.keys():
        if pool[bow] > 0:
            reachable.update(key for key,w in zip(pairs[bow],weights) if w>0)
    assert not set(sum(pairs.values(),[])).intersection(pool)
    dropped = rng.choices(list(pool),weights=list(pool.values()),k=25000)
    extras=[(key,rng.choices(pairs[key],weights=weights,k=1)[0]) for key in dropped if key in pairs]
    assert len(extras)>0 and any(known[b]!=known[q] for b,q in extras)
    assert all(known[q] in range(i,i+(3 if i==3 else 2)) for _,q in extras)
    print(tier,len(extras),'pairs,',sum(known[b]!=known[q] for b,q in extras),'mixed rarities')
    ranks=Counter(known[key] for key in dropped)
    assert set(ranks)==({i,i+1} if i!=3 else {3,4,5})
    new = sum(v for key,v in pool.items() if key in arsenal)/sum(pool.values())
    arcane = sum(v for key,v in pool.items() if known[key]==5)/sum(pool.values())
    print(tier,'arsenal %.2f%%, arcane %.2f%% per draw'%(100*new,100*arcane),dict(sorted(ranks.items())))
assert arsenal<=reachable
print('All 270 variants reachable, 100000 offline draws passed.')
