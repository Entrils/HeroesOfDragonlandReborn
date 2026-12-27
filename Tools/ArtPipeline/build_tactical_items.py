"""Build the M112 ScriptableObjects from existing native templates, keeping their asset IDs stable."""
from decimal import Decimal
import re
from build_arsenal_data import DATA, UI, meta, read, write

ITEMS = DATA / 'Items'
TACTICS = DATA / 'Deployables/Resources/Tactics'
# First six match ConsumableEffect 5..10. Remaining eight match TacticalKind 1..8.
# key, tier, title, description, amount/duration/cooldown or radius/lifetime
ITEM_DATA = [
    ('Bandage', 0, 'Field Bandage', 'Restore 40 health over 5 s. Damage interrupts healing.', 40, 5, 10),
    ('Cleanse', 1, 'Cleansing Elixir', 'Remove burning, bleeding and movement slows.', 1, 0, 15),
    ('Haste', 0, 'Fleetfoot Potion', 'Move 20% faster for 6 s.', .2, 6, 18),
    ('Fury', 1, 'Elixir of Fury', 'Gain 20% attack speed for 8 s.', .2, 8, 24),
    ('StoneSkin', 2, 'Stone Skin', 'Reduce poise damage and stun duration by 50% for 8 s.', .5, 8, 24),
    ('Regeneration', 2, 'Regeneration Draught', 'Restore 30 health, stamina and mana over 6 s.', 30, 6, 20),
    ('FireBomb', 1, 'Fire Bomb', 'Burn enemies for 9 damage per second for 5 s.', 3, 5.55),
    ('FrostBomb', 1, 'Frost Bomb', 'Slow enemies by 45% for 4 s. Bosses are immune.', 3.5, 1.3),
    ('SmokeBomb', 0, 'Smoke Bomb', 'Block detection and target lock through smoke for 7 s.', 4, 7.55),
    ('FlashBomb', 2, 'Flash Bomb', 'Blind nearby enemies for 2 s. Bosses are immune.', 4, 1.3),
    ('ScoutTotem', 1, 'Scout Totem', 'Reveal enemy players within 12 m on the team map for 20 s.', 12, 20.25),
    ('HealingTotem', 3, 'Healing Totem', 'Heal nearby allies for 5 health per second for 10 s.', 5, 10.25),
    ('Barricade', 2, 'Barricade', 'Block a passage for 20 s. Enemies can destroy the wall.', 1.35, 20),
    ('WarBanner', 3, 'War Banner', 'Nearby allies deal 12% more damage for 12 s.', 6, 12.25),
]


def native(path, template, key, fields):
    guid = meta(path, 'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n')
    text = read(template)
    for field, value in dict(m_Name=key, **fields).items():
        pattern = rf'^  {field}: .*$'
        line = f'  {field}: {value}'
        if re.search(pattern, text, re.M):
            text = re.sub(pattern, line, text, flags=re.M)
        else:
            text = text.rstrip() + '\n' + line + '\n'
    write(path, text)
    return guid


def reference(guid):
    return '{fileID: 11400000, guid: ' + guid + ', type: 2}'


def build():
    for folder in (TACTICS.parent, TACTICS):
        folder.mkdir(exist_ok=True)
        meta(folder, 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n')
    new = {}
    for tile, (key, rarity, title, description, *values) in enumerate(ITEM_DATA):
        if tile < 6:
            amount, duration, cooldown = values
            effect = native(ITEMS / (key+'Effect.asset'), ITEMS/'HealthPotionEffect.asset', key+'Effect',
                            dict(effect=tile+5, amount=amount, duration=duration, cooldown=cooldown))
            template, link = 'HealthPotion', 'consumable'
        else:
            radius, lifetime = values
            thrown = tile < 10
            effect = native(TACTICS / (key+'.asset'), DATA/'Deployables/MagicMine.asset', key,
                            dict(kind=tile-5, placementRange=14 if thrown else 6,
                                 footprintRadius=1.35 if key == 'Barricade' else .35,
                                 clearanceHeight=1.7 if key == 'Barricade' else .9,
                                 effectRadius=radius, armingSeconds=.55 if thrown else .25, lifetime=lifetime,
                                 damage=9 if key == 'FireBomb' else 0,
                                 movementSeconds=4 if key == 'FrostBomb' else 0,
                                 movementMultiplier=.55 if key == 'FrostBomb' else 1))
            template, link = 'MagicMine', 'deployable'
        path = ITEMS / (key+'.asset')
        guid = meta(path, 'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n')
        native(path, ITEMS / (template+'.asset'), key,
               dict(id=guid, displayName=title, description=description, rarity=rarity, maximumStackSize=5 if tile < 6 else 3,
                    value=30+25*rarity, **{link: reference(effect)}))
        new[guid] = rarity

    catalog = ITEMS/'TestItemCatalog.asset'
    lines = [line for line in read(catalog).splitlines() if not any(g in line for g in new)]
    index = next(i for i, line in enumerate(lines) if 'globalPotionCooldown:' in line)
    lines[index:index] = ['  - '+reference(g) for g in new]
    write(catalog, '\n'.join(lines)+'\n')

    tiers = {}
    for folder in (ITEMS, DATA/'Arsenal'):
        for file in folder.glob('*.asset'):
            data = read(file)
            if '::HeroesOfDragonland.Items.ItemDefinition' in data:
                tiers[re.search(r'^  id: (\w+)', data, re.M)[1]] = int(re.search(r'^  rarity: (\d+)', data, re.M)[1])
    # Each active tier gains the same relative weight. One sixth of each pool is tactical.
    for floor, camp in enumerate(('Low','Medium','High')):
        path = DATA / 'Battlefield' / (camp+'Loot.asset')
        header, entries = read(path).split('  entries:\n')
        rows = [r for r in entries.split('  - item: ')[1:] if re.search(r'guid: (\w+)', r)[1] not in new]
        for tier in (floor, floor+1):
            ids = [g for g, t in new.items() if t == tier]
            base = sum(Decimal(re.search(r'weight: ([\d.]+)', r)[1]) for r in rows
                       if tiers[re.search(r'guid: (\w+)', r)[1]] == tier)
            weight = round(base / 5 / len(ids), 6)
            for guid in ids:
                rows.append(reference(guid) + f'\n    weight: {weight}\n    minimumQuantity: 1\n    maximumQuantity: 1\n')
        write(path, header+'  entries:\n'+''.join('  - item: '+r for r in rows))


if __name__ == '__main__':
    build()
