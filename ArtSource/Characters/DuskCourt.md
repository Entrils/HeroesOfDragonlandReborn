# Dusk · Замковая стража и короли

[Галерея сравнения](../../Documentation/ArtDirection/DuskCourt.html) · [Общий рост](SK_CastleGuard/Dusk/DuskCourt_Scale.png) · [Дистанция 5 м](SK_CastleGuard/Dusk/DuskCourt_Distance.png)

В галерее 11 пар с одинаковыми светом, позой и камерой. Два общих кадра показывают облегчённые сетки в Blender Cycles. Для перспективного кадра взяты дистанция 5 м и наклон 20° из ThirdPersonCamera. Угол обзора 60° по вертикали выбран для сравнения. Все три модели сохранены отдельно от исходников.

| Модель | Высота в стойке | Исходная сетка | Dusk в Blender | Dusk в FBX |
|---|---:|---:|---:|---:|
| Стража | 2,04 м | 1 085 752 | [1 207 072](SK_CastleGuard/Dusk/SK_CastleGuard_Dusk.blend) | [107 816](SK_CastleGuard/Dusk/SK_CastleGuard_Dusk.fbx) |
| Синий король | 2,14 м | 2 957 472 | [3 714 840](FortressKings/TeamA/Dusk/SK_FortressKing_TeamA_Dusk.blend) | [202 348](FortressKings/TeamA/Dusk/SK_FortressKing_TeamA_Dusk.fbx) |
| Красный король | 2,16 м | 2 937 696 | [3 747 408](FortressKings/TeamB/Dusk/SK_FortressKing_TeamB_Dusk.blend) | [212 160](FortressKings/TeamB/Dusk/SK_FortressKing_TeamB_Dusk.fbx) |

В таблице указано количество треугольников видимой модели после модификаторов. Пол, скрытая вторая сетка и отдельный меч стража исключены. Оружие королей включено. Высота учитывает плюмаж и короны. Масштаб исходных скелетов сохранён.

## Стража

[Синие](SK_CastleGuard/Dusk/CastleGuard_Dusk_Blue.png) · [Красные](SK_CastleGuard/Dusk/CastleGuard_Dusk_Red.png) · [Марш](SK_CastleGuard/Dusk/CastleGuard_Dusk_March.png) · [Удар](SK_CastleGuard/Dusk/CastleGuard_Dusk_Cleave.png)

Один скелет и одна модель для обеих фракций. В Blender откройте Scene Properties → Custom Properties → `Team B`. Значение 0 включает шевроны на синем фоне, 1 включает три полосы на красном фоне. Ткань плаща, плюмаж и вставки на броне переключаются вместе с атласом. Меч SM_IronSword привязан к RightHand только в сцене просмотра. В BLEND сохранены Idle, Brace, March и Cleave.

## Короли

[Синий двор](FortressKings/TeamA/Dusk/FortressKing_TeamA_Dusk_Portrait.png) · [Красный двор](FortressKings/TeamB/Dusk/FortressKing_TeamB_Dusk_Portrait.png)

У синего короля вытянутые зубцы короны, серебристые пластины на плечах и светлый мех. У красного изогнутые рога, медные обручи на шипах и тёмный мех. Меч и секира следуют за RightHand. На спине у каждого свой рисунок. В исходниках королей нет клипов, поэтому на парных кадрах руки опущены одинаковой постановочной позой.

## Перенос в игру

- Коллекция Atelier содержит детализированное тело и дополнительный мех королей. Для FBX скрипт выбирает EXPORT, включает полевую сетку и отключает подразделение новых деталей. FBX сохраняется в исходной позе скелета без клипов.
- Базовые атласы подключены из проекта. У новых деталей проекционная UV0 с перекрытиями. Для переноса процедурных материалов потребуется запечь карты на отдельной развёртке или собрать материалы в Unity. Переключатель команды действует в Blender. В Unity нужно менять командный атлас и цвет материала ткани вместе.
- Плащи следуют за позвоночником без симуляции ткани. Перед массовым размещением нужны проверка пересечений в движении, оценка нагрузки и дальние LOD. Префабы и сцены Unity не менялись.

## Воспроизведение из корня проекта

```powershell
blender -b --factory-startup --python-exit-code 1 -P Tools/ArtPipeline/create_dusk_court.py -- . --before
blender -b --factory-startup --python-exit-code 1 -P Tools/ArtPipeline/create_dusk_court.py -- . --export
blender -b --factory-startup --python-exit-code 1 -P Tools/ArtPipeline/review_dusk_court.py -- .
blender -b --factory-startup --python-exit-code 1 -P Tools/ArtPipeline/validate_dusk_court.py -- . --renders
```

Проверка сверяет иерархию 22 костей, матрицы привязки и позы стража на трёх кадрах каждого клипа. После обратного импорта FBX проверяются иерархия, положения костей, веса, число треугольников и наличие UV. Для BLEND дополнительно проверяются пути к изображениям и переключатель команды.
