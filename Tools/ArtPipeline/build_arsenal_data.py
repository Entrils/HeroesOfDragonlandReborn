"""Rebuild Dragonland's native arsenal assets without a Unity installation.
Uses the project's serialized templates. Do not run while Unity is importing.
"""
from pathlib import Path
import re
import uuid

ROOT = Path(__file__).resolve().parents[2]
DATA = ROOT/'Assets/Game/Data'
OUT = DATA/'Arsenal'
UI = ROOT/'Assets/Art/UI/Resources/Dragonland'
ORDERS = ('Vigil', 'Rime', 'Briar')
TIERS = 'Common Uncommon Rare Mythic Legendary Arcane'.split()
# Model, slot, mass (kg), damage or armour, name and inscription.
GEAR = [
    ('Sword',1,2.4,32,'Shortsword','Меч','A narrow fuller runs down the blade like a vein.','Вдоль клинка тонкой жилой тянется дол.'),
    ('Shield',2,5.5,9,'Ward','Щит','A buried oath lies beneath the central boss.','Под умбоном запечатана клятва первого владельца.'),
    ('Spear',1,3.8,29,'Pike','Копьё','Each barb bears the mark of a fallen rider.','На каждом зубце стоит знак павшего всадника.'),
    ('Greatsword',1,7.2,41,'Greatsword','Двуручник','The hooked lugs once caught the blades of royal guards.','Боковые упоры ловили клинки королевской стражи.'),
    ('Greataxe',1,8.4,45,'Greataxe','Секира','A headsman ground the edge on the steps of the old keep.','Палач точил лезвие о ступени старой крепости.'),
    ('Bow',1,2.1,26,'Longbow','Длинный лук','The string hums a second time after the arrow is gone.','Тетива поёт дважды, когда стрела уже в полёте.'),
    ('Staff',1,3.3,22,'Crozier','Посох','The focus turns cold when the dead are near.','Кристалл холодеет в присутствии мёртвых.'),
    ('Helm',3,2.6,4,'Helm','Шлем','A prayer for silence is carved inside the visor.','Изнутри на забрале вырезана молитва о тишине.'),
    ('Mantle',7,2.2,3,'Pauldrons','Наплечники','Overlapping plates turn a descending blade aside.','Пластины внахлёст отводят рубящий удар.'),
    ('Cuirass',4,7.6,8,'Cuirass','Кираса','The ribs hide a second breastplate over the heart.','Под рёбрами над сердцем скрыта вторая пластина.'),
    ('Gauntlet',5,1.4,2,'Gauntlets','Перчатки','The knuckles still bear the dents of a locked gate.','На костяшках остались вмятины от запертых ворот.'),
    ('Greave',6,3.8,5,'Greaves','Поножи','The knee guards are scarred from kneeling on salt.','На коленях остались следы покаяния на соли.'),
    ('Boot',8,2,3,'Sabatons','Сабатоны','Iron scales cover the toes like the back of a wyrm.','Стопы покрыты железной чешуёй, словно спина дракона.'),
    ('Ring',9,.1,0,'Signet','Перстень','The seal belongs to a house struck from the rolls.','Печать принадлежит дому, вычеркнутому из летописей.'),
    ('Quiver',2,1.3,4,'Quiver','Колчан','The fletching is bound in waxed silk to silence the draw.','Оперение стянуто вощёным шёлком, чтобы стрелы не шуршали.'),
]
LORE = [
    ('of the Last Vigil','Последнего дозора','Cast from a chapel bell.','Отлито из колокола часовни.'),
    ('of White Ash','Белого пепла','Tempered in glacial water.','Закалено в ледниковой воде.'),
    ('of the Thorn King','Тернового короля','Black thorns pierce the metal.','Металл пронзают чёрные шипы.'),
]


def read(path):
    return path.read_text(encoding='utf-8')


def write(path,text):
    if not path.exists() or read(path)!=text:
        path.write_text(text,encoding='utf-8',newline='\n')


def meta(path,fmt=''):
    file=Path(str(path)+'.meta')
    if not file.exists():
        guid=uuid.uuid5(uuid.NAMESPACE_URL,'dragonland/'+path.relative_to(ROOT).as_posix()).hex
        write(file,'fileFormatVersion: 2\nguid: '+guid+'\n'+fmt)
    return re.search(r'guid: (\w+)',read(file))[1]


def asset(name):
    path=OUT/(name+'.asset')
    return path,meta(path,'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n')


def weapon(model,name,s,t,damage):
    path,guid=asset(name+'Weapon')
    text=read(DATA/'Weapons'/({'Bow':'HuntingBow','Greataxe':'Greatsword'}.get(model,model)+'.asset'))
    fields={'m_Name':name+'Weapon','baseDamage':round((damage+[0,-2,2][s])*[1,1.1,1.23,1.37,1.54,1.72][t])}
    if model=='Greataxe':
        fields['archetype']=5
    for field,v in fields.items():
        text=re.sub('  '+field+r': [^\n]+','  '+field+': '+str(v),text)
    write(path,text)
    return '{fileID: 11400000, guid: '+guid+', type: 2}'


def gear(k,s,t):
    model,slot,mass,base,en,ru,story,translation=GEAR[k]
    suffix,title,legend,line=LORE[s]
    label=en+' '+suffix
    desc=story+' '+legend
    locale[label]=ru+' '+title
    locale[desc]=translation+' '+line
    code=ORDERS[s]+model
    name=code+TIERS[t]
    path,guid=asset(name)
    ref=weapon(model,name,s,t,base) if slot==1 else '{fileID: 0}'
    # Vigil favours health, Rime stamina, Briar mana. Rings specialise further.
    stats=[(s, (10+4*t) if slot==9 else (2+t))]
    if model=='Quiver':
        stats.append((13,2+2*t))
    elif slot==9:
        stats.append(([6,7,12][s],2+t))
    elif slot!=1:
        stats.append((6,round(base*(1+t*.18))+(1 if s==0 else 0)))
        if s==2:
            stats.append((12,2+t))
    text=read(DATA/'Items/IronSword.asset').split('  m_Name:')[0]+f'''  m_Name: {name}
  m_EditorClassIdentifier: Assembly-CSharp::HeroesOfDragonland.Items.ItemDefinition
  id: {guid}
  displayName: {label}
  description: {desc}
  icon: {{fileID: 0}}
  arsenalModel: {code}
  arsenalTile: {s*7+k%7}
  category: {int(slot!=1)}
  rarity: {t}
  equipmentSlot: {slot}
  maximumStackSize: 1
  value: {([46,90,183,385,800,1590][t]+base)}
  equipmentRequirements: []
  statModifiers:
'''
    for stat,v in stats:
        text+=f'  - stat: {stat}\n    operation: 0\n    value: {v}\n'
    text+=f'  weight: {round(mass*[1,.84,1.12][s],2)}\n  weapon: {ref}\n'
    if model=='Quiver':
        text+='  isQuiver: 1\n'
    if model=='Bow':
        text+=quivers(s)
    write(path,text)
    return guid


def quivers(order):
    result='  companionQuivers:\n'
    for tier in TIERS:
        _,guid=asset(ORDERS[order]+'Quiver'+tier)
        result+='  - {fileID: 11400000, guid: '+guid+', type: 2}\n'
    return result


def register(items):
    hunting=DATA/'Items/HuntingBow.asset'
    write(hunting,read(hunting).split('  companionQuivers:')[0].rstrip()+'\n'+quivers(0))
    ids=set(sum(items,[]))
    path=DATA/'Items/TestItemCatalog.asset'
    rows=[row for row in read(path).splitlines() if not any(i in row for i in ids)]
    pos=next(i for i,row in enumerate(rows) if 'globalPotionCooldown:' in row)
    rows[pos:pos]=['  - {fileID: 11400000, guid: '+i+', type: 2}' for tier in items for i in tier]
    write(path,'\n'.join(rows)+'\n')
    # Preserve the old pool and drop counts. Arcane rolls only at contested camps.
    for tier,camp in enumerate(['Low','Medium','High','Boss']):
        path=DATA/'Battlefield'/(camp+'Loot.asset')
        header,entries=read(path).split('  entries:\n')
        header=header.split('  rarityWeights:\n')[0]+'  rarityWeights:\n'
        weights=[[1,.5,0,0,0,0],[0,1,.6,0,0,0],[0,0,1,.5,0,0],[0,0,0,1,.27,.045]][tier]
        header+=''.join(f'  - {w}\n' for w in weights)+'  entries:\n'
        chunks=entries.split('  - item: ')[1:]
        text=header+''.join('  - item: '+c for c in chunks if re.search('guid: (\\w+)',c)[1] not in ids)
        for t,weight in enumerate(weights):
            if weight:
                # A quiver is rolled with its bow, never independently.
                for i,guid in enumerate(items[t]):
                    if GEAR[i%len(GEAR)][0]=='Quiver':
                        continue
                    text+='  - item: {fileID: 11400000, guid: '+guid+', type: 2}\n'
                    text+=f'    weight: {[1.5,1,.55,.48][tier]}\n    minimumQuantity: 1\n    maximumQuantity: 1\n'
        write(path,text)


def localize():
    path=UI/'Localization.txt'
    rows=read(path).splitlines()
    table={r.split('\t')[0]:r for r in rows[1:]}
    for key,value in locale.items():
        table.setdefault(key,key+'\t'+value+'\t'*5)
    write(path,'\n'.join([rows[0]]+[table[k] for k in sorted(table)])+'\n')


if __name__=='__main__':
    OUT.mkdir(exist_ok=True)
    meta(OUT,'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n')
    locale={'Mythic':'Мифическое','Arcane':'Тайное','Shoulders':'Наплечники','Boots':'Ботинки',
            'Ring1':'Кольцо I','Ring2':'Кольцо II','Greataxe':'Двуручный топор','Quiver':'Колчан','ArrowDamage':'Урон стрел'}
    register([[gear(k,s,t) for s in range(3) for k in range(len(GEAR))] for t in range(6)])
    localize()
    art=ROOT/'Assets/Art/Arsenal/Resources/Arsenal'
    for folder in (art.parent.parent,art.parent,art,art/'Distance'):
        if not folder.exists():
            continue
        meta(folder,'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n')
    for file in art.rglob('*.fbx'):
        meta(file)
    for file in UI.glob('Arsenal*.png'):
        settings=read(UI/'ForgeItems.png.meta').split('TextureImporter:')[1]
        meta(file,'TextureImporter:'+settings.replace('2048','4096').replace('alphaIsTransparency: 0','alphaIsTransparency: 1'))
