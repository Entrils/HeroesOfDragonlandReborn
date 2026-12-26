# Существа и персонажи · 60 FPS

Откройте Preview.html в Chrome или Edge с WebGL 2. Сохраните структуру папок при переносе. Каждая карточка открывает локальный 3D-просмотр. Внутренний Preview.html можно перенести отдельно для показа одного персонажа. Мышь поворачивает модель, колесо меняет масштаб, пробел ставит воспроизведение на паузу, стрелки переключают кадры.

В каталоге 10 базовых персонажей и 4 версии с изменёнными размерами скелета. Всего 112 файлов FBX с учётом адаптаций. В каждой папке есть библиотека Blender Actions без дублирования модели. Используйте File → Append → Action в соответствующем исходнике SK_*.blend. Начало клипов на кадре 1, частота 60 кадров в секунду.

## Подбор клипов по модели

| Модель / папка | Перемещение | Основные действия | Нормализованный контакт |
| --- | --- | --- | --- |
| TimberWolf | Walk, Trot, Gallop | Threat, Bite | Bite 0,70 |
| BrownBear | Walk, Charge | Warning, Maul | Maul 0,70 |
| NeutralKnight | Walk, Run | Brace, Cleave, Thrust | 0,65 |
| CastleGuard | Walk, Run | Brace, Cleave, Thrust | 0,65 |
| SparringGuard | Walk, Run | Brace, Cleave, Thrust | 0,65 |
| FortressKing_TeamA и FortressKing_TeamB | Walk, Run | Brace, Cleave, Thrust | 0,65 |
| NeutralArcher | Walk, Run | Draw, Release | Draw 1,0 |
| NeutralMage | Walk, Run | Cast, Recover | Cast 1,0 |
| StoneWarden | Walk, Run | Cleave, Sweep, Stomp, EnragedCleave, EnragedStomp | 0,507 / 0,575 / 0,615 |

Везде также есть Idle, Hit и Death. Зацикливаются Idle, Brace и все перемещения. В просмотре одиночные действия повторяются с паузой в 0,4 с. В FBX дополнительной паузы нет.

- Для TimberWolf_DuskLarge, BrownBear_DuskLarge, NeutralKnight_Dusk и StoneWarden_Dusk используйте одноимённые папки с масштабированными движениями. Для остальных моделей Dusk проверены имена, иерархия и исходные матрицы костей. Они используют соответствующие базовые клипы.
- Учебные, сетевые и лагерные версии животных используют движения своего вида. Внешняя, фланговая и королевская стража используют CastleGuard. Для BossKnight с моделью StoneWarden в первой фазе назначьте Cleave, Sweep, Stomp. Во второй фазе — EnragedCleave дважды и EnragedStomp дважды с теми же контактами, что у базовых ударов.
- Для ботов на модели BorderScout предназначен соседний пакет BorderScout60. Статический тренировочный манекен не имеет скелета.

## Перенос в Unity

Все 112 FBX перенесены в `Assets/Art/Animations/Npc60/<модель>`. При обновлении заменяйте FBX с сохранением .meta. У четвероногих риг Generic, у остальных Humanoid. Иерархия и преобразование осей соответствуют модели, сжатие отключено. Для NeutralKnight_Dusk и StoneWarden_Dusk используйте Create From This Model на анимациях. При копировании Avatar модели Unity сообщает о расхождении длины костей ног. Остальные клипы используют Copy From Other Avatar. Движения записаны на месте, игровой корень перемещается мотором.

`EnemyModelAnimation` настроен на 22 префабах и трёх персонажах TrainingGrounds. При преследовании волк использует Gallop, медведь Charge, гуманоиды Run. В остальных состояниях походка зависит от скорости. Реакции используют Hit и Death, добивание сохраняет направленное падение M104. За Draw и Cast следуют Release и Recover. Натяжение тетивы задаёт BowDraw от 0 до 100. Для двух фаз Хранителя сохраняйте порядок атак и моменты контакта из таблицы.

Просмотр показывает по одной основной сетке на скелет с упрощёнными цветами. Он не моделирует игровое освещение, все декоративные слои Dusk, снаряжение из сокетов, столкновения, снаряды и переходы между состояниями. Длинные плащи следуют костям корпуса. При подключении проверьте жёсткость плащей, хват оружия, попадания и опору лап на склонах.

## Сборка и проверка

Из корня проекта в Blender 5.3.1 с доступным в PATH исполняемым файлом выполните команды PowerShell.

```powershell
$tools = 'Tools/ArtPipeline/NpcMotion'
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P "$tools/build.py" --
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P "$tools/catalogue.py"
blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P "$tools/verify.py" --
```

После -- можно указать имена нужных папок через пробел. Сборка использует исходные модели ArtSource, общие функции из border_scout_motion.py, export_fbx.py и шаблон scout_review.html. Скрипт verify.py проверяет библиотеки, длительности, циклы и позы всех костей после обратного импорта FBX, сравнивая их с матрицами предпросмотра. В verification.tsv записаны максимальные отклонения в градусах и миллиметрах для каждого набора.
