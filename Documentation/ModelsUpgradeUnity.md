# Как получить модели и эффекты на машине с Unity

Если домашняя копия ещё на версии до `models upgrade` (`f292f17`), один `git pull` из `main` получит и модели, и следующий коммит `new effects and particless`. Оба обновления уже подключены к **DragonlandBattlefield**. Unity импортирует готовые FBX, карты свечения, материалы и скрипты из `Assets`. Исходники Blender в `ArtSource` нужны для редактирования моделей.

## 1. Скачать проект и большие файлы

Если проект уже есть на домашнем ПК, закрой Unity и выполни в PowerShell из корня репозитория:

```powershell
git status --short --branch
git lfs install
git switch main
git pull --ff-only origin main
git lfs pull
git log --oneline -2 --grep="^models upgrade$" --grep="^new effects and particless$"
```

Если первая команда показывает незавершённые изменения, сохрани их перед переключением ветки. Последняя команда должна показать оба названия, даже если в `main` уже появились более свежие коммиты.

Для первого клонирования выполни из папки, где будет лежать проект:

```powershell
git lfs install
git clone --branch main https://github.com/Entrils/HeroesOfDragonlandReborn.git
cd HeroesOfDragonlandReborn
git lfs pull
```

Дождись успешного завершения LFS. Быстрая проверка — `(Get-Item Assets/Art/Textures/Environment/T_BorderwoodNight.exr).Length` должна показать несколько миллионов байт. Файл порядка 130 байт с первой строкой `version https://git-lfs.github.com/spec/v1` означает, что скачался только указатель. В этом случае проверь ошибку `git lfs pull` и доступ к репозиторию.

## 2. Открыть карту

1. В Unity Hub выбери **Add** и укажи корень с папками `Assets`, `Packages` и `ProjectSettings`. Открой проект в **Unity 6000.6.0f1**. Версия URP **17.6.0** уже указана в проекте. [Версия Editor](../ProjectSettings/ProjectVersion.txt) · [Пакеты](../Packages/manifest.json)
2. Дождись окончания импорта и компиляции. Открой **Window → General → Console** и проверь красные ошибки. В окне Project дважды щёлкни [DragonlandBattlefield.unity](../Assets/Scenes/DragonlandBattlefield.unity).
3. Крепость и лес можно осмотреть сразу в Scene. Для осмотра из игровой камеры нажми **Play**, перейди в Game и запусти матч. Для локальной проверки доступна панель **Developer bots (server controlled)** с кнопками **Fill 3v3** и **Start local match (no server connection)**.

## 3. Что должно быть видно

| Что проверить | Где смотреть и как понять, что подключение сработало |
| --- | --- |
| Герой и экипировка | У игрока видны горжет, асимметричные наплечники и пластины корпуса. Проверь бег, перекат и перенос оружия между рукой и спиной. Цепочка ссылок — [BattlefieldPlayer](../Assets/Game/Data/Battlefield/BattlefieldPlayer.prefab) → [PV_BorderScout](../Assets/Art/Characters/Prefabs/PV_BorderScout.prefab) → [SK_BorderScout](../Assets/Art/Characters/Models/SK_BorderScout.fbx). [Референс и проверка брони](BorderScoutHomeImport.md) |
| Stone Warden | В центральном лагере найди босса с расколотой базальтовой короной и бронзовой цепью. Для быстрой проверки внешности можно открыть [BossKnight.prefab](../Assets/Game/Data/Battlefield/BossKnight.prefab) в Prefab Mode. Материал — [M_StoneWarden](../Assets/Art/Materials/ModelPack/M_StoneWarden.mat). [Референс и атаки](NeutralBoss.md) |
| Крепость, руины и лес | Осмотри кладку и кованые створки у входа, корни и ветви в лесу, переход брусчатки в грунт. Для размещения дополнительных модулей бери готовые префабы с LOD и настроенной коллизией из [Environment/Prefabs](../Assets/Art/Environment/Prefabs). |
| Ночное небо | Из игровой камеры посмотри на восток и немного вверх. Луна находится левее и выше большой красной планеты. Звёзды имеют яркую сердцевину и небольшой ореол даже при выключенном Bloom. [Рендер для сравнения](ArtDirection/BorderwoodApproach.png) |

## 4. Как проверить свечение и частицы

Свечение поверхности можно осмотреть в Inspector или Prefab Mode. Чтобы увидеть искры и шлейфы, нажми **Play**, открой вкладку **Game** и экипируй оружие или дождись атаки противника. Для сетевой проверки повтори действия на хосте и посмотри на того же персонажа со второго клиента.

| Что проверить | Действие и ожидаемый результат |
| --- | --- |
| Dragonblade | Экипируй именно Dragonblade на персонажа с силой 20. В покое видны раскалённые прожилки. Во время лёгкого взмаха с клинка слетают 6 искр, при тяжёлом — 10. Убери меч за спину и проверь, что остались только прожилки. |
| Посох игрока | Экипируй Staff на тестовом персонаже с интеллектом 12 и изученным заклинанием. Кристалл слегка мерцает. Начни каст — искры потянутся к навершию. Дай касту завершиться и посмотри на вспышку. Повтори с прерыванием до выпуска — искры должны погаснуть без вспышки. Условия экипировки приведены в [описании оружия](WeaponDefinitions.md). |
| Stone Warden и реликварий | В центральном лагере проверь бирюзовые глаза, дракона на груди и трещины вокруг него. После победы сравни знак на сундуке, вставку застёжки и ромб на крышке. При открытии ромб должен двигаться вместе с крышкой. Для быстрой сверки есть [префаб реликвария](../Assets/Game/Data/Battlefield/WardenReliquary.prefab) и [рендер обеих моделей](../ArtSource/Characters/SK_StoneWarden/StoneWardenSeals.png). |
| Нейтральные лучник и маг | Вступи в бой с лагерем дальнего боя и посмотри на выстрел сбоку. За оперением стрелы тянется узкий янтарный след. У аметистового заряда мага видны более широкий фиолетовый след и искры. При следующем выстреле шлейф начинается заново. |

## 5. Если в редакторе результат другой

- **Старый силуэт героя.** Выбери [SK_BorderScout.fbx](../Assets/Art/Characters/Models/SK_BorderScout.fbx) и нажми **Reimport**. Обработчик импорта обновит четыре производных меша внешности. Если префаб по-прежнему показывает старый вариант, выйди из Play Mode и выполни **Heroes of Dragonland → Art → Install Border Scout Cosmetics**.
- **Пропала модель или текстура.** Проверь загрузку LFS, затем выполни **Reimport** для конкретного FBX или текстуры из `Assets/Art`. Для босса проверь [SK_StoneWarden.fbx](../Assets/Art/Characters/Models/SK_StoneWarden.fbx) и [папку карт Stone Warden](../Assets/Art/Textures/Characters/StoneWarden). Существующие префабы находят ассеты по GUID из парных файлов `.meta`.
- **Глаза или печати остаются тёмными.** Открой материалы [Stone Warden](../Assets/Art/Materials/ModelPack/M_StoneWarden.mat) и [реликвария](../Assets/Art/Materials/ModelPack/M_WardenReliquary.mat). В Inspector у каждого должно быть включено **Emission** и назначена собственная карта `T_…_Emission`. Если в Project отсутствует миниатюра PNG, проверь вывод `git lfs pull` и повтори **Reimport** этой текстуры.
- **Оружие светится, но частиц не видно.** После компиляции проверь Console и открой [EV_Dragonblade](../Assets/Art/Equipment/Definitions/EV_Dragonblade.asset) или [EV_Staff](../Assets/Art/Equipment/Definitions/EV_Staff.asset). Поле **Swing Ember Material** у меча и **Cast Mote Material** у посоха должны ссылаться на `M_VfxParticles`. Источники частиц создаются на экземпляре оружия во время игры.
- **Серый фон или отсутствуют звёзды.** На открытой сцене Battlefield проверь **Window → Rendering → Lighting → Environment → Skybox Material**. Там должен стоять [AshenBorderwoodSky](../Assets/Art/Materials/Environment/AshenBorderwoodSky.mat). В Inspector этого материала проверь поле **Night sky radiance** — в нём должна быть [T_BorderwoodNight.exr](../Assets/Art/Textures/Environment/T_BorderwoodNight.exr). У Main Camera режим фона должен быть **Skybox**. Если проблема видна только в Scene, проверь отображение Skybox в настройках вида и сравни с Game.
- **Сомнения в LOD, коллизии или слотах материалов окружения.** В Edit Mode открой **Heroes of Dragonland → Art Pipeline** и запусти **Validate Fortress Ruins Kit (M55)**, **Validate Ancient Forest Assets (M56)** и **Validate Shared Biome Set (M57)**. Результаты появятся в Console. Команды Build и Apply предназначены для пересборки наборов и изменения сцены. Для обычного импорта достаточно Validate.

На машине подготовки проверены экспорты Blender и ссылки на ассеты. Проверку Console, анимаций в Play Mode, читаемости ночного боя и частоты кадров выполняй в Unity на игровом ПК.
