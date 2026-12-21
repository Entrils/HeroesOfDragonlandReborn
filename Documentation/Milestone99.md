# M99 huge visual changes · установка на компьютере с Unity

**Быстрый старт.** Перенесите архив `HeroesOfDragonlandReborn-M99.zip` на второй ПК, распакуйте в пустую папку, запустите проверку из раздела 2 и откройте проект в Unity Hub. Архив содержит снимок коммита с развёрнутыми файлами Git LFS. Для продолжения работы с историей Git используйте вариант Б после публикации коммита.

| Что входит | Что будет видно после открытия |
|---|---|
| 14 обновлённых FBX окружения, 33 текстуры леса и биомов, панорама, шейдеры, освещение, частицы и ветер | Файлы в Assets. Атмосфера включается во время игры на DragonlandBattlefield |
| Изменения редактора внешности и профиля | Проверяются через главное меню на текущем игровом Scout |
| Два Scout, 11 пар BLEND и FBX серии Dusk, дорога и крепость Borderwood | Отдельные варианты в ArtSource. Включение в игровые префабы требует отдельного этапа в Unity, см. раздел 4 |

## 1. Получить все файлы

Понадобятся Unity Hub и **Unity 6000.6.0f1** из [ProjectVersion.txt](../ProjectSettings/ProjectVersion.txt). Для первой загрузки пакетов нужен доступ к их источникам. Версия URP в [manifest.json](../Packages/manifest.json) — 17.6.0. Для просмотра и пересборки исходников использовался Blender 5.3. Для запуска текущих сцен достаточно Unity и готовых ассетов. Закройте Editor перед обновлением.

### Вариант А. Архив с этого ПК

1. Скопируйте ZIP и соседний файл `.sha256`. В PowerShell из папки с архивом выполните команды ниже. Папка назначения должна быть новой. При необходимости измените путь.
2. Если контрольная сумма не совпала, повторно скопируйте архив. Открывайте только полностью распакованный проект.

```powershell
$zip = 'HeroesOfDragonlandReborn-M99.zip'
$target = 'C:\Dev\Dragonland-M99'
if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne (Get-Content "$zip.sha256" -Raw).Trim()) {
    throw 'Archive checksum mismatch'
}
if (Test-Path $target) { throw 'Choose an empty new path' }
Expand-Archive -LiteralPath $zip -DestinationPath $target -ErrorAction Stop
Set-Location $target
```

В архиве отсутствуют история Git и локальные кеши. При первом импорте Unity заново создаст папку Library. Не распаковывайте снимок поверх другого клона. При переносе копируйте весь проект, включая ArtSource, Assets со всеми .meta, Packages, ProjectSettings, Tools, Tests, Documentation и reference.

### Вариант Б. Git и Git LFS после публикации M99

Локальный коммит доступен на другом ПК через GitHub только после отправки ветки и объектов LFS. На исходном ПК команда публикации — `git push origin main` с установленным Git LFS. Перед этим убедитесь, что публикуете нужные коммиты. На втором ПК установите Git с Git LFS и войдите в GitHub под учётной записью с доступом к проекту.

Новый клон из родительской папки в PowerShell

```powershell
git lfs install
git clone --branch main https://github.com/Entrils/HeroesOfDragonlandReborn.git Dragonland-M99
Set-Location Dragonland-M99
```

Для существующего клона сначала выполните `git status --short --branch`. Сохраните местные изменения отдельно. В чистой рабочей копии выполните команды ниже.

```powershell
git lfs install
git switch main
git pull --ff-only origin main
```

Если ветки разошлись, остановитесь и используйте новый клон. Чтобы установить именно M99, даже если на main уже есть более свежие обновления, используйте следующие команды в клоне.

```powershell
$commit = git log origin/main -1 --format=%H --fixed-strings --grep='M99 huge visual changes'
if (!$commit) { throw 'M99 is unavailable on origin/main' }
git switch --detach $commit
if ($LASTEXITCODE) { throw 'Checkout failed' }
git lfs pull origin
if ($LASTEXITCODE) { throw 'LFS download failed' }
git lfs fsck
if ($LASTEXITCODE) { throw 'LFS validation failed' }
git log -1 --oneline
```

Перед дальнейшими изменениями из этого состояния создайте ветку командой `git switch -c m99-unity`. Для возврата на основную ветку после сохранения работы используйте `git switch main`.

## 2. Проверить комплект до открытия Unity

В папке с Assets и ProjectSettings запустите проверку комплектности.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\CheckM99.ps1
```

В исходном снимке ожидаются **127 FBX и 90 BLEND** по всему репозиторию, включая базовые модели, анимации и окружение. Проверка ищет ключевые файлы, все новые варианты персонажей, слишком маленькие модели и оставшиеся текстовые указатели LFS. Ожидается `M99 OK`. При ошибках проверьте, что извлекли весь ZIP, либо повторите `git lfs pull origin` в клоне после восстановления доступа к хранилищу. Копирование отдельных FBX без .meta может нарушить ссылки.

## 3. Открыть и проверить в Unity

1. В Unity Hub выберите Add → Add project from disk и укажите папку с Assets, Packages и ProjectSettings. Выберите точную версию Editor. Дождитесь завершения импорта, восстановления пакетов и компиляции.
2. Откройте Window → General → Console. Проверьте ошибки C#, материалов, импорта FBX и шейдеров. В Build Profiles проверьте активные сцены по порядку — MainMenu, DragonlandBattlefield, TrainingGrounds. SampleScene отключена.
3. Откройте `Assets/Scenes/MainMenu.unity` и нажмите Play. В Customize character поменяйте лицо, волосы, телосложение и эмблему. Проверьте View face и View full body, сохранение после повторного открытия и отмену пробного изменения. Выбор голоса сам по себе внешность не меняет.
4. Если внешность не обновляется, остановите Play Mode. Проверьте `Assets/Art/Characters/Prefabs/PV_BorderScout.prefab`, базовый SK_BorderScout.fbx и сообщения Console. В чистой тестовой ветке при необходимости восстановите косметику через Heroes of Dragonland → Art → Install Border Scout Cosmetics. Команда изменяет ассеты, для обычного запуска её вызывать не требуется.
5. Запустите матч на `Assets/Scenes/DragonlandBattlefield.unity` через меню. Проверьте сумеречное небо, туман, ворота, частицы, колебание крон и травы. Эффекты зависят от активной сцены и графической камеры. Проверьте выход в меню, повторный вход и режим наблюдателя. При предупреждениях Borderwood проверьте три ресурса в `Assets/Art/Environment/Resources` и файл BorderwoodWind.hlsl на уровень выше. Проверьте обучение отдельно.
6. Проверьте Game View и Console после прохождения. В Profiler измерьте время CPU/GPU и память на густой растительности. Если планируется Windows-сборка, добавьте соответствующий модуль в Hub и повторите проверку в сборке.


## 4. Где находятся модели и как опробовать их в игре

Путь указан от корня проекта. Галереи открываются после распаковки в обычном браузере.

| Набор | Содержимое и ссылки |
|---|---|
| Border Scout | [Ashwing](../ArtSource/Characters/SK_BorderScout/SK_BorderScout_Ashwing.blend) и [March](../ArtSource/Characters/SK_BorderScout/SK_BorderScout_March.blend), рендеры в Review. Готовый игровой FBX остаётся базовым |
| Волк и медведь | [Модели и размеры](../ArtSource/Creatures/Dusk.md) · [Сравнение](ArtDirection/DuskBeasts.html). Для крупных версий берите DuskLarge. Обычные Dusk оставлены для сравнения |
| Рыцарь и каменный страж | [Файлы и клипы](../ArtSource/Characters/DuskSentinels.md) · [Сравнение](ArtDirection/DuskSentinels.html) |
| Лучник и маг | [Файлы и ключи формы](../ArtSource/Characters/DuskCasters.md) · [Сравнение](ArtDirection/DuskCasters.html) |
| Замковая стража, синий и красный короли | [Файлы и окраска](../ArtSource/Characters/DuskCourt.md) · [Сравнение](ArtDirection/DuskCourt.html) |
| Окружение | [Лес](AncientForest.md) · [Биомы](Biomes.md) · [Дорога](ArtDirection/BorderwoodRoad.html) · [Крепость](ArtDirection/BorderwoodKeep.html). Два последних варианта — [отдельные сцены Blender](../ArtSource/Environment/BorderwoodRoad/README.md) |

### Пробный импорт в отдельной ветке

1. Сначала убедитесь, что исходная игра запускается. Оставьте высокополигональные BLEND в ArtSource. Для одного пробного импорта скопируйте выбранный FBX с суффиксом Dusk или DuskLarge в новую подпапку `Assets/Art/Characters/Models/M99` либо `Assets/Art/Creatures/Models/M99`. Сохраните созданные Unity .meta. Повторите после проверки первого персонажа. Не заменяйте существующие игровые файлы на месте.
2. Сравните вкладку Rig с действующим оригиналом, включая Avatar, число костей, корень и масштаб. [Импортёр](../Assets/Game/Art/Editor/ArtAssetPostprocessor.cs) определяет тип рига по пути. Для каждого варианта проверьте совместимость клипов, смещения стоп и сокетов. При несовпадении позы или размеров настройте Avatar либо подготовьте отдельные клипы. У королей готовых новых анимаций нет.
3. Подготовьте материалы URP Lit для слотов. Базовые атласы берите из проекта. Для новых деталей Blender потребуются ручная настройка материалов или развёртка без перекрытий и запекание BaseColor, Normal, Mask и свечения. Для Normal выберите Normal Map, для Mask отключите sRGB. Шейдеры Blender и переключатели команды в FBX не переносятся.
4. Создайте тестовый вариант визуального префаба. Сохраните контроллер, сетевой корень, точки крепления, коллайдеры и ссылки игрового объекта. Подключите все нужные SkinnedMeshRenderer и назначьте материалы. У королей старый импортёр ожидает одновременно Surface и Field по исходному пути, а Dusk FBX содержит полевую сетку и отдельный декор. Настройте LODGroup отдельно. Перед массовым размещением подготовьте дальние LOD.
5. Проверьте общую сетку стражи с обоими командными атласами и цветом ткани. Его меч подключается отдельно. У королей оружие уже в сетке. Лучнику передавайте одинаковый вес BowDraw и DrawClearance. На увеличенных моделях проверьте NavMeshAgent, коллайдеры, дальность атак и высоту камеры. Размер DuskLarge уже применён.
6. Для вариантов Scout потребуется отдельный экспорт игрового меша из выбранной копии. Сверьте с [базовым процессом](BorderScoutHomeImport.md) имена частей Scout, кости и морфы редактора. Базовый экспортёр работает с исходным Scout. Повторите проверки внешности и экипировки после подключения новой версии.
7. Только после проверки материалов, движения, атак, экипировки, обеих фракций и нагрузки перенесите принятые варианты в игровые ссылки. Сохраните изменения через Unity Editor и проверьте Console.

**Граница проверки M99.** На машине подготовки проверены исходники и комплектность. Запуск проекта, компиляция C#, работа шейдеров, Play Mode и производительность требуют проверки на компьютере с Unity.
