# Border Scout · 60 FPS

Откройте Preview.html локально в браузере с WebGL 2. Мышь поворачивает модель, колесо меняет масштаб, пробел ставит просмотр на паузу, стрелки переключают кадры. Скорости 1×, ½× и ¼×. Для просмотра одноразового действия после последнего кадра добавлена пауза 0,4 с. В FBX её нет.

В просмотре используются упрощённые материалы исходной модели и до четырёх весов на вершину. Оружие, игровой мотор и смешивание слоёв отсутствуют. Все движения на месте. Во время шага опорная стопа уходит назад относительно героя, так как в игре его перемещает мотор.

## Бег, прыжок и попадание

В [беге](Preview.html#Run) плечи и таз разворачиваются навстречу друг другу. Для проверки прыжка смотрите подряд [отталкивание](Preview.html#Jump), [полёт](Preview.html#Fall) и [приземление](Preview.html#Land). В [реакции на удар](Preview.html#HitReaction) грудная клетка отклоняется назад, затем герой возвращает вес на опорную ногу.

Чтобы пересобрать только эти пять клипов в Blender, после `-P Tools/ArtPipeline/border_scout_motion.py` добавьте `-- --only Run Jump Fall Land HitReaction`. Проверьте обратный импорт через `verify_scout_motion.py`, обновите просмотр через `preview_scout_motion.py` и скопируйте пять FBX в `Assets/Art/Animations/BorderScout60/`, сохранив файлы метаданных. В Unity проверьте постановку стоп на разных скоростях, переход в падение, касание земли и попадание на бегу.

## Перекат

В [просмотре переката](Preview.html#Dodge) герой уходит на правое плечо, поджимает ноги и встаёт с опорой на левую стопу. Клип Dodge занимает 36 интервалов при 60 кадрах в секунду. В игре скорость подстраивается под длительность уклонения с учётом экипировки. В обучении и сетевом бою поворачивается только визуальная модель. Направление движения задаёт игровой код.

Для отдельной пересборки добавьте `-- --dodge-only` после `-P Tools/ArtPipeline/border_scout_motion.py`. После проверки скопируйте `FBX/AN_BorderScout60_Dodge.fbx` в `Assets/Art/Animations/BorderScout60/` с сохранением существующего файла метаданных. В Unity проверьте перекат вперёд, назад и в сторону с захватом цели, а также положение меча и щита при контакте с землёй.

## Состав

- FBX содержит 16 самостоятельных клипов для 22 костей исходного скелета. Один отсчёт на кадр, диапазон начинается с кадра 1. В циклах последняя поза повторяет первую.
- BorderScout60.blend хранит библиотеку Actions без копии модели. В исходнике ArtSource/Characters/SK_BorderScout/SK_BorderScout.blend используйте File → Append → BorderScout60.blend → Action. Назначьте нужное действие объекту SK_PrototypeHumanoid при 60 FPS.
- В проекте версия 60 FPS подключена к `PV_BorderScout` в бою и обучении. Исходная библиотека M100 сохранена.

## Подключение в Unity 6

Скопируйте только FBX в новую папку Assets/Art/Animations/BorderScout60. Укажите Humanoid и Copy From Other Avatar с аватаром SK_BorderScout. Сохраните иерархию и настройки осей исходного персонажа. Для первого просмотра отключите сжатие анимаций. Для Root Transform Rotation, Position Y и XZ включите Bake Into Pose и Based Upon Original. Оставьте Apply Root Motion выключенным.

Названия после AN_BorderScout60_ соответствуют CharacterMotion. В папке импорта находятся `AC_BorderScout60.controller` и `BorderScout60AnimationLibrary.asset`. Оба используют все 16 клипов. В `SwordMoveset` и `SwordAnimations` обновлены ссылки на LightAttack и HeavyAttack. Второй удар серии сохраняет отдельный клип Attack. Слой Combat оставляет ноги в локомоции.

В Play Mode на DragonlandBattlefield запустите **Heroes of Dragonland → Characters → Run Border Scout 60 Play Validation**. Проверка охватывает переходы Animator, поздний вход в атаку, повтор удара, смерть и возрождение.

| Клип | Цикл | Настройки |
| --- | --- | --- |
| Idle, Block, Fall | Да | Дыхание и удержание позы |
| Walk, Run | Да | Скорости 1,8 и 5 м/с |
| Backward, StrafeLeft, StrafeRight | Да | 2 м/с |
| Jump, Land, Dodge | Нет | DodgeWhoosh на 0,15 |
| LightAttack, HeavyAttack | Нет | WeaponTrailOn на 0,28, Impact на 0,40, WeaponTrailOff на 0,70 |
| HitReaction, Stagger, Death | Нет | Удержание последней позы Death до возрождения |

Добавьте события в настройках импорта. В таблице указана нормализованная доля длительности. Для пяти циклов перемещения поставьте Footstep на 0,04 и 0,54. Проверьте в Play Mode переходы с места, диагонали с захватом цели, контакт оружия и положение щита. На скелете нет отдельных костей пальцев, хват задаётся геометрией кисти и положением сокета.

## Воспроизведение сборки

Запустите из корня проекта в PowerShell с Blender 5.3.1 в PATH.

```powershell
$source = 'ArtSource/Characters/SK_BorderScout/SK_BorderScout.blend'
foreach ($task in 'border_scout_motion','verify_scout_motion','preview_scout_motion') {
    blender -b --factory-startup --disable-autoexec $source --python-exit-code 1 -P "Tools/ArtPipeline/$task.py"
    if ($LASTEXITCODE -ne 0) { throw $task }
}
```

Первый скрипт пересоздаёт библиотеку и FBX. Второй импортирует FBX обратно и сверяет трансформации костей на каждом кадре. Третий проверяет высоту вершин обзорной модели над плоскостью пола и собирает автономный HTML из scout_review.html.
