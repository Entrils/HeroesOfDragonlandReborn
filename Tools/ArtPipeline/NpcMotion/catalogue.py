from pathlib import Path
TITLES={
 'TimberWolf':'Лесной волк','BrownBear':'Бурый медведь','NeutralArcher':'Лучник',
 'NeutralMage':'Маг','CastleGuard':'Замковый страж','SparringGuard':'Учебный страж',
 'NeutralKnight':'Рыцарь','FortressKing_TeamA':'Король · A','FortressKing_TeamB':'Король · B',
 'StoneWarden':'Каменный хранитель','NeutralKnight_Dusk':'Рыцарь · Dusk',
 'TimberWolf_DuskLarge':'Крупный волк · Dusk','BrownBear_DuskLarge':'Крупный медведь · Dusk',
 'StoneWarden_Dusk':'Хранитель · Dusk'}
LABELS={'Idle':'Ожидание','Walk':'Шаг','Run':'Бег','Trot':'Рысь','Gallop':'Галоп',
 'Charge':'Погоня','Hit':'Получение урона','Death':'Гибель','Cleave':'Рубящий удар',
 'Thrust':'Выпад','Brace':'Защита','Draw':'Натяжение лука','Release':'После выстрела',
 'Cast':'Заклинание','Recover':'Возврат в стойку','Stomp':'Топот','Sweep':'Удар по дуге',
 'EnragedCleave':'Удар · фаза II','EnragedStomp':'Топот · фаза II','Bite':'Укус',
 'Maul':'Удар лапой','Warning':'Рёв','Threat':'Угроза'}

if __name__=='__main__':
    root=Path(__file__).resolve().parents[3]/'ArtSource/Animations/Npc60'
    root.mkdir(exist_ok=True,parents=True)
    links=''
    for i,(name,title) in enumerate(TITLES.items()):
        links+=f'<a href="{name}/Preview.html"><small>{i+1:02}　 /　 {name}</small>{title}</a>'
    (root/'Preview.html').write_text("""<!doctype html><html lang="ru"><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Dragonland · Анимации</title>
<style>body{background:#15191e;color:#efe9dd;font:16px system-ui;margin:6vh auto;width:min(94%,1060px)}
main{display:grid;grid-template-columns:repeat(auto-fit,minmax(288px,1fr));gap:12px}
h1{font:40px Georgia}a{padding:21px;color:inherit;background:linear-gradient(130deg,#28323d,#1c222b);
border:1px solid #434850;border-radius:9px;font:23px Georgia;text-decoration:none}
a:hover,a:focus{border-color:#d9b786;background:#323d49}small{display:block;color:#d9b786;
font:13px monospace;letter-spacing:1px;margin-bottom:12px}p{color:#b4bec8}</style>
<small>DRAGONLAND　/　60 FPS</small><h1>Существа и персонажи</h1>
<p>Выберите модель. В окне просмотра можно сменить движение, повернуть камеру и остановить анимацию.</p>
<main>"""+links+'</main></html>',encoding='utf8')
