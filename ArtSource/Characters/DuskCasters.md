# Dusk · Лучник и маг

[Галерея сравнения](../../Documentation/ArtDirection/DuskCasters.html) · [Рост рядом с Border Scout и рыцарем](SK_NeutralMage/Dusk/DuskCasters_Scale.png)

Клавиши 1–4 показывают лучника, 5–8 переключают ракурсы мага. Клавиша 9 открывает общий кадр. В каждой паре совпадают камера, свет и поза. Варианты сохранены отдельно от исходников. Все рендеры сделаны в Blender Cycles.

| Модель | Высота в стойке с экипировкой | Исходный BLEND | Новый BLEND | Новый FBX |
|---|---:|---:|---:|---:|
| Лучник | 1,90 м | 111 732 | [1 173 352](SK_NeutralArcher/Dusk/SK_NeutralArcher_Dusk.blend) | [322 966](SK_NeutralArcher/Dusk/SK_NeutralArcher_Dusk.fbx) |
| Маг | 2,15 м | 46 406 | [1 223 548](SK_NeutralMage/Dusk/SK_NeutralMage_Dusk.blend) | [282 698](SK_NeutralMage/Dusk/SK_NeutralMage_Dusk.fbx) |

В таблице указано число треугольников без пола и временной стрелы. В Blender учитываются модификаторы. Для FBX число проверено после обратного импорта. Рост мага измерен до верхушки посоха. Исходный масштаб и длины костей обоих персонажей сохранены.

## Лучник

[Стойка](SK_NeutralArcher/Dusk/NeutralArcher_Dusk_Body.png) · [Капюшон](SK_NeutralArcher/Dusk/NeutralArcher_Dusk_Detail.png) · [Натяжение](SK_NeutralArcher/Dusk/NeutralArcher_Dusk_Draw.png) · [Колчан](SK_NeutralArcher/Dusk/NeutralArcher_Dusk_Back.png)

В позах Ready и Full draw на кадрах 1 и 21 ключ формы `BowDraw` управляет тетивой и изгибом лука вместе с инкрустацией. Ключ `DrawClearance` на сетке `Dusk_Leatherwork` подбирает край капюшона над правым предплечьем. Оба ключа анимированы синхронно в BLEND и присутствуют в FBX. В Unity при интеграции следует передавать обоим один вес от 0 до 100 при натяжении и сбрасывать его при выпуске стрелы. Стрела в кадре натяжения служит для демонстрации, в модель она не входит.

## Маг

[Стойка](SK_NeutralMage/Dusk/NeutralMage_Dusk_Body.png) · [Маска](SK_NeutralMage/Dusk/NeutralMage_Dusk_Detail.png) · [Заклинание](SK_NeutralMage/Dusk/NeutralMage_Dusk_Cast.png) · [Мантия](SK_NeutralMage/Dusk/NeutralMage_Dusk_Back.png)

Сохранены позы Ready и Cast на кадрах 1 и 31. Посох и подвижные вместе с ним украшения привязаны к правой кисти. Накидка и венец следуют за корпусом, нижние слои одежды распределены между тазом и бёдрами. Симуляции ткани нет. Аметисты светятся за счёт материалов Blender.

## Проверки и перенос в игру

У обеих моделей по 22 кости. Скрипт проверяет иерархию и исходные матрицы, сохранность действий, веса, геометрию, пять кадров каждой демонстрационной анимации, совмещение кисти с тетивой, положение посоха и оба ключа формы после импорта FBX.

FBX содержит скелет и сетки без дополнительного подразделения. Анимации остаются в BLEND. Для новых деталей применены локальные UV с перекрытиями. Перед интеграцией потребуются игровая развёртка, запекание материалов, настройка свечения и двусторонних поверхностей, упрощение меха и уровни детализации. Для префабов Archer и Mage следует проверить боевые позы, выпуск снарядов и пересечения ткани в движении. Игровые префабы не изменялись.

## Пересборка

Из корня проекта в Blender 5.3 выполните следующие команды. Для общего кадра дополнительно нужны SK_BorderScout_Ashwing.blend и SK_NeutralKnight_Dusk.blend.

```sh
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P Tools/ArtPipeline/create_dusk_casters.py -- . --before
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P Tools/ArtPipeline/create_dusk_casters.py -- . --export
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P Tools/ArtPipeline/review_dusk_casters.py -- .
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P Tools/ArtPipeline/validate_dusk_casters.py -- . --renders
```

Сборка и проверка поддерживают флаги `--archer` и `--mage`. Для пробных рендеров без сохранения моделей укажите `--draft`.
