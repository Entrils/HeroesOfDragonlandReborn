# Heroes of Dragonland Reborn · Художественное направление

**Ориентир на M117 — мрачное средневековое фэнтези с реалистичной пластикой и выразительными силуэтами.** В сумерках Ashen Borderwood тёмную сталь обводит тонкий тёплый блик, ткань смягчает края лат, а из тумана выступают зубцы крепости. Игрок должен увидеть поднятый клинок раньше, чем заметит гравировку на нём.

[Герой](#border-scout) · [Персонажи и существа](#dusk) · [Проверка в игре](#review) · [Окружение](#battlefield-environment-art-update) · [Палитра](#8-color-hierarchy) · [Критерии приёмки](#acceptance-gates)

![Исследование сумеречного освещения на подходе к крепости в Ashen Borderwood](ArtDirection/BorderwoodDusk.png)

*Borderwood Dusk, постановочный кадр из Blender. При оценке материалов в игре используем освещение DragonlandBattlefield в Play Mode.*

<a id="border-scout"></a>
## Border Scout · Игровой герой

| Базовый костюм | Вид со спины на бегу | Съёмная экипировка |
| --- | --- | --- |
| ![Border Scout в полный рост](../ArtSource/Characters/SK_BorderScout/Review/Champion.png) | ![Пластины спины и боковые полы в движении](../ArtSource/Characters/SK_BorderScout/Review/ChampionRear.png) | ![Посадка шлема, кирасы и поножей](../ArtSource/Characters/SK_BorderScout/Review/ChampionEquipped.png) |

Игровая цепочка — [BattlefieldPlayer](../Assets/Game/Data/Battlefield/BattlefieldPlayer.prefab) → [PV_BorderScout](../Assets/Art/Characters/Prefabs/PV_BorderScout.prefab) → [SK_BorderScout](../Assets/Art/Characters/Models/SK_BorderScout.fbx). Кадры выше сделаны в Blender. Для проверки конкретного экспорта откройте [вид после обратного импорта FBX](../ArtSource/Characters/SK_BorderScout/Review/ChampionFBX.png) и [заметки по посадке брони](BorderScoutHomeImport.md).

- **Силуэт.** Рост героя на сравнительных кадрах — 1,84 м. Ширину верха задают округлые асимметричные наплечники. Ступенчатый горжет обрамляет лицо. Узкий пояс, разрезы боковых пол и просвет между локтем и корпусом сохраняют движение фигуры.
- **Материалы.** Воронёная сталь ловит широкий холодный блик. Узкий латунный кант повторяет границы пластин. Красно-коричневая кожа и матовая ткань успокаивают середину фигуры. Тёплая кожа костюма сама по себе не обозначает красную команду.
- **Вид игрока.** Сначала проектируйте спину и ракурс в три четверти. На беге должны читаться лопатки, пояс и направление шага. В перекате нижняя кромка кирасы проходит над пряжкой. Проверьте зазор у горжета, хват обеими руками и перенос оружия за спину.
- **Лицо.** Сохраните естественные пропорции, крупные пряди, выраженную линию челюсти и надбровий. Щетина, шрамы и потёртости работают в портрете. В бою характер передают поза, шлем и плечи.

<a id="dusk"></a>
## Dusk · Персонажи и существа

**Статус моделей.** Серия Dusk в `ArtSource/` задаёт направление следующего уровня детализации. Её FBX отличаются от одноимённых семейств в `Assets/Art/Characters/Models/` и `Assets/Art/Creatures/Models/`. Галереи показывают варианты из Blender. Конкретную модель в матче определяют ссылки префаба и импорт Unity. Размеры ниже измерены на сравнительных кадрах и не задают размеры коллайдеров.

![Стражи обеих команд в центре и короли по краям](../ArtSource/Characters/SK_CastleGuard/Dusk/DuskCourt_Scale.png)

### Двор крепости

У стражей общий силуэт и одинаковый объём брони. Плюмаж, полы и вставки на груди повторяют цвета знамени. У команды A синий фон и шеврон, у B красный фон и три полосы. В чёрно-белом кадре сохраняйте различимость гербов.

Королей отличает линия головы и плеч. У синего короля корона тянется вверх светлыми зубцами, по плечам расходятся светлые пластины. У красного короля тёмные дуги широко расходятся в стороны, в центре груди виден тёплый акцент. При сравнении с двух подходов проверьте, что обе цели одинаково легко заметить. Высоты в исследовании — 2,04 м у стражи и 2,14–2,16 м у королей.

[Галерея двора](ArtDirection/DuskCourt.html) · [Стража и короли с пяти метров](../ArtSource/Characters/SK_CastleGuard/Dusk/DuskCourt_Distance.png) · [Экспорт и ограничения](../ArtSource/Characters/DuskCourt.md)

![Слева направо — герой, рыцарь, лучник и маг в одном масштабе](../ArtSource/Characters/SK_NeutralMage/Dusk/DuskCasters_Scale.png)

### Противники в лагерях

| Модель Dusk | Что узнаётся на расстоянии | Что проверить в движении |
| --- | --- | --- |
| Рыцарь · 2,13 м | Высокие гребни шлема, тяжёлый щит, чеканные пластины и рваная нижняя кромка плаща | В блоке виден край щита. На замахе силуэт оружия отделяется от гребней и плаща. |
| Лучник · 1,90 м | Капюшон, диагональная перевязь, колчан над плечом, открытая дуга лука, приглушённый зелёный | В полном натяжении тетива доходит до лица, предплечье проходит мимо капюшона. В варианте Dusk синхронизируйте `BowDraw` и `DrawClearance` при натяжении и отпускании. |
| Маг · 2,15 м | Светлая маска в тени, зубчатый венец, длинная сливовая мантия и высокий посох с аметистом | Кисть и навершие отделяются от венца. Камень в покое светит слабее подготовки заклинания. Складки сохраняют направление шага. |

[Рыцарь и Страж](ArtDirection/DuskSentinels.html) · [Лучник и маг](ArtDirection/DuskCasters.html) · [Деформации и позы](../ArtSource/Characters/DuskCasters.md)

![Рост героя, нейтрального рыцаря и Каменного Стража](../ArtSource/Characters/SK_StoneWarden/Dusk/DuskSentinels_Scale.png)

### Каменный Страж

В центре карты стоит древний каменный великан. Его силуэт образуют расколотая базальтовая корона, две высокие массы камня над плечами и тяжёлые раздельные предплечья. Бронзовые обручи и круглый нагрудный узел задают масштаб. Узкие бирюзовые трещины ведут взгляд к маске и рукам. Усиление трещин во второй фазе должно оставлять границы атаки самым заметным сигналом на земле.

Вариант Dusk достигает 4,70 м до верха короны. Для игры сверяйтесь с [BossKnight](../Assets/Game/Data/Battlefield/BossKnight.prefab) и [описанием босса](NeutralBoss.md). Проверьте Cleave, Sweep и Stomp из ближней позиции у ног, сбоку и у стены. [Заметки Dusk о скелете и свечении](../ArtSource/Characters/DuskSentinels.md).

### Звери

| Бурый медведь · Dusk Large | Лесной волк · Dusk Large |
| --- | --- |
| ![Медведь рядом с героем](../ArtSource/Creatures/SK_BrownBear/Dusk/BrownBear_DuskLarge_Scale.png) | ![Волк рядом с героем](../ArtSource/Creatures/SK_TimberWolf/Dusk/TimberWolf_DuskLarge_Scale.png) |
| Высота 2,32 м. Мощный загривок, низ живота, округлые уши и широкие опорные лапы. Перед ударом виден перенос веса на задние лапы. | Высота 1,56 м. Узкая грудь, клиновидная морда, острые уши, длинная линия хвоста. Перед броском видны приседание и направление головы. |

Шерсть группируйте по анатомии. Длинные пучки на загривке и хвосте формируют внешний край, короткий ворс оставляет читаемыми глаза, пасть и лапы. Для дальних LOD удерживайте контур спины и зазоры между лапами. [Сравнить варианты](ArtDirection/DuskBeasts.html) · [Размеры и подготовка экспорта](../ArtSource/Creatures/Dusk.md).

<a id="review"></a>
## Проверка нового ассета

1. **Масштаб.** Поставьте рядом Border Scout. Сделайте передний, задний и игровой ракурсы с одинаковыми светом и позой для старого и нового варианта. Сначала сравните силуэты без текстур, затем материалы под сумеречным светом с обеих сторон карты.
2. **Движение.** Проверьте опору стоп, хват, привязки и пересечения в начале, середине и конце ключевого действия. Сверьте фактическую зону поражения с видимым движением. Изменение боевых дистанций, коллизий или таймингов требует отдельного игрового решения.
3. **Импорт.** Сохраните исходники и GUID. Сверьте Avatar, кости, сокеты, порядок материалов, маски URP и LOD. Уточните по заметкам конкретной модели, какие UV, запекание, анимации и эффекты ещё требуют переноса из Blender.
4. **Матч.** Проверьте с камеры игрока и наблюдателя при 1280×720 и 1920×1080. Сравните время кадра до и после в бою 3×3 с эффектами. Запишите сцену, качество, дистанцию и результат. Студийный рендер подтверждает художественный замысел. Для приёмки нужны кадры и замеры в Unity.

Далее сохранены технические ориентиры окружения, материалов и визуальных проверок. Исторический стенд M54 полезен для проверки различимости. Эталоном формы героя служит Border Scout.

## Battlefield environment art update

### Western keep and oak grove

Use the [five-view comparison](ArtDirection/BorderwoodKeep.html) to inspect the same approach before and after replacing the trees and gatehouse. The wide shot shows the two spires and the eclipse through the canopy. The portal and oak views show the carved stone, standards and close bark detail. The [scene and rebuild notes](../ArtSource/Environment/BorderwoodRoad/README.md) include the mesh counts and camera markers. The playable map is unchanged.

### Forest road material study

Review the [game camera](ArtDirection/BorderwoodRoad_Game.png), [verge detail](ArtDirection/BorderwoodRoad_Detail.png) and [fortress approach](ArtDirection/BorderwoodRoad_Vista.png) together. The track is worn into two shallow ruts, with standing water in four depressions. Sedge gives way to ferns and folded leaves at the shoulders. The [Blender source and rebuild notes](../ArtSource/Environment/BorderwoodRoad/README.md) include texture credits and camera settings. This study is separate from the playable map.

### Battlefield at dusk

The [dusk approach](ArtDirection/BorderwoodDusk.png) is a staged Blender lighting study using the map's modular assets and HDR panorama. The runtime view uses Unity's linear fog and a separate particle shader. Blender approximates these with volume scattering and still flecks.

On DragonlandBattlefield, `BattlefieldCamera` applies `BattlefieldAtmosphere` in Play Mode. A cloned sky material uses `Assets/Art/Environment/Resources/BorderwoodDusk.exr`. The golden corona sits at 73° azimuth and 22° elevation, aligned with the key. Cool skylight fills the shadows. Fog starts at 24 m and reaches the horizon colour at 97 m. [M121](Milestone121.md) places two shadowless amber lights on each face of each gate. They fade out from 16 to 22 m. The authored night setup remains available in Edit Mode.

`BattlefieldParticles` submits one static mesh to the gameplay camera. The shader animates 1,988 quads across both halves, fading nearby particles before they cross the lens. Leaves and pollen follow eight groves, dust blows over the highlands and courtyards, ash rises at six spires and sparks drift past the ruin pillars and gates. Wisps mark the eight gate sconces and eight pillar beacons. No networking or collision is involved. Keep the patch coordinates paired if the map layout changes.

Rebuild with Blender using `--background --python Tools/ArtPipeline/create_borderwood_dusk.py -- .` from the project root, followed by `--background --python Tools/ArtPipeline/review_borderwood.py -- . --dusk` for the study. Both gate approaches were reviewed in Unity in M121. Check telegraphs against mist, the spectator transition, returning to the menu and GPU time during a full combat playtest.

### Wind through the forest and ramparts

The [five-second Blender study](ArtDirection/BorderwoodWind.mp4) shows the grass verge, a crown and a team standard. It uses the project meshes and a Python version of the deformation equations. Lighting, camera placement and shading are specific to this preview.

On DragonlandBattlefield, `BattlefieldWind` binds shared runtime material variants before the spectator captures public scenery. `BorderwoodWind.hlsl` drives vegetation, cloth and airborne particles from the same world-space gust. Roots, posts and stone stay fixed. Only the cloth slot moves on a standard, including the red and blue team versions. The close and distant meshes contain 808 and 120 triangles respectively, including the pole and base.

Use Blender with `-b -P Tools/ArtPipeline/review_borderwood_wind.py -- .` for the preview. To regenerate only the standard from the procedural source, use `-b -P Tools/ArtPipeline/create_biome_set.py -- . --standard-only` and then `-b -P Tools/ArtPipeline/validate_biome_set.py -- .`. In Unity, inspect both sides of each team's flag, shadow alignment, LOD transitions and spectator mode. Compare GPU time with wind on and off.

### Authored night environment

The approach to the two strongholds uses weathered ashlar, blackened timber and subdued foliage under a starry night sky. Look east to see a cratered moon at 24° elevation and a banded red planet spanning almost 18° of sky. The brightest stars have compact HDR cores and a faint surrounding glow baked into the panorama. Cold moonlight picks out stone edges, and blue-grey fog fades from 24 m to 112 m. Both teams retain their established gate heraldry. The lighting and sky are saved on DragonlandBattlefield itself.

The sky material samples the 4096 × 2048 scene-linear panorama at `Assets/Art/Textures/Environment/T_BorderwoodNight.exr`. Run Blender with `--background --python Tools/ArtPipeline/create_borderwood_night.py -- PROJECT_ROOT` to regenerate it. The Blender review and Unity share this texture.

| Existing environment kit | FBX files | Previous LOD0 triangles across unique modules | Revised LOD0 triangles across unique modules |
| --- | ---: | ---: | ---: |
| Fortress and ruins | 21 | 6,288 | 72,220 |
| Ancient forest | 19 | 11,344 | 112,850 |
| Biome extensions | 5 | 2,118 | 10,200 |

These counts describe one copy of each module. The tower uses 9,116 triangles close up and 204 at distance. Forest trunks have flared roots and forked branches, bushes use folded leaf silhouettes, and the distant treeline uses tiered crowns. Terrain keeps its tile edges, with detail concentrated in the stone, broken paving, gravel and ash. The shattered standard has folds and a torn trailing edge.

The other eight exports cover both working gate variants and their breached state, the camp chest, reliquary, crate, training dummy and lever. Weathering and metalwork are part of those meshes and their existing atlases. The 45 modular exports retain their imported node names, parents, transforms, material-slot ordering and collision triangles compared with the previous FBXs. The eight props retain their node hierarchy, material slots and pivots.

**Changed assets.** Editable sources, manifests and round-trip reports live under `ArtSource/Environment`. Unity exports are under `Assets/Art/Environment/Models`. Materials and maps are under `Assets/Art/Materials/Environment` and `Assets/Art/Textures/Environment`. The fortress adds three 1024² tileable surface sets for stone, timber and iron. Each contains base colour, tangent normal and a linear mask with metallic in red, occlusion in green and smoothness in alpha. The existing fortress material builder can recreate those bindings. The sky shader is `Assets/Art/Environment/AshenBorderwoodSky.shader`, its material is `Assets/Art/Materials/Environment/AshenBorderwoodSky.mat`, and the map settings are in `Assets/Scenes/DragonlandBattlefield.unity`. Existing prefab and FBX import metadata are retained.

**Rebuild.** In `Tools/ArtPipeline`, run the Blender scripts `create_fortress_kit.py`, `create_ancient_forest.py`, then `create_biome_set.py` with the project root after `--`. Each kit has a matching `validate_*.py` command. The specific prop generators are `create_fortress_gates.py`, `create_camp_chest.py`, `create_warden_reliquary.py`, `create_training_dummy.py`, `create_training_lever.py` and `create_test_crate.py`. Only the crate takes the project root after `--` among these six. The fortress surface generator is `fortress_surfaces.py`. The three kit generators preserve the published Unity subasset names listed in `environment_mesh_names.py`. Run `review_borderwood.py` with the project root after building the kits and gate to reproduce the first image below.

**Visual review.** The first image is a staged Blender render of the exported designs. The other views show the modular kits. [Forest road and gate](ArtDirection/BorderwoodApproach.png) · [Fortress module assembly](FortressRuins/TestSection.png) · [Forest at walking height](AncientForest/PathView.png) · [Biome transitions](Biomes/Transitions.png)

**Engine acceptance pending.** Check the URP sky, fog and shadows from the player camera after Unity reimports the assets. Review gate colours and distant player silhouettes from both approaches, check the forest LOD transitions while moving, and measure GPU cost in the densest grove and at a fortress entrance.

## Scope and status

Use the current hero and Dusk studies above for form, costume and construction. The following technical targets retain the readability and fairness goals of M54. Reference [ArtPipeline](ArtPipeline.md), [CharacterVisual](CharacterVisual.md), [ThirdPersonCamera](ThirdPersonCamera.md), [CampDifficulty](CampDifficulty.md) and [NeutralBoss](NeutralBoss.md). Track actual integration evidence in [HomeIntegrationValidation](HomeIntegrationValidation.md).

## 1. Overall art style

Use realistic construction with simplified, deliberate shapes and restrained surface detail. Broad planes, readable bevels and clear material boundaries take priority over micro-scratches. Souls-like weight and age, with competitive clarity at the existing third-person camera. Avoid photoreal clutter, tiny decorative spikes, cartoon outlines and all-black silhouettes. Dragon motifs appear as structural arches, crests and occasional fossil-like forms, rather than covering every object.

The first production biome is **Ashen Borderwood**: a desaturated temperate forest surrounding a ruined border fortress, with pale limestone, dark timber and a limited corrupted-stone accent. This is a visual kit for the existing map, not a replacement layout or new biome mechanic. Highlands, ruins and corrupted pockets reuse this palette and construction language.

## 2. Character proportions

Use Border Scout as the human proportion and rig reference. A readable face, layered torso, articulated shoulder plates and tapered lower legs establish the player silhouette. Preserve the existing avatar, sockets, capsule and reach. Allow enough space for removable gear through a full roll and two-handed attack.

Reserve oversized crowns, swept horns and elaborate mantles for identifiable NPC roles. Keep player armor coverage and visual mass equivalent across teams. Use heraldic panels to carry team identity. Equipment defines the build through the current item system.

## 3. Environment style

Pale trunks, sparse low vegetation, broken stone and compact rock masses. Travel surfaces are broad, muted and low frequency; decorative noise increases toward route edges. Roots, grass and rubble cannot visually conceal feet or ground warnings on fighting surfaces. Canopies frame the sky above combat and camera space.

Art replacements must respect existing cover, route widths, visibility barriers and collision footprints. Do not remove intentional ambush cover or add new hiding spots. Compare foliage and silhouettes from both approaches to every mirrored encounter; equal collision does not guarantee equal visibility.

## 4. Fortress style

Both teams share the same weathered limestone and iron-reinforced timber kit. Square towers, deep gate frames, broad battlements and restrained dragon crests. Team identity comes from matched-size banners, shields and gate plaques: A uses a split upward chevron; B uses a three-bar crest. Crests must remain legible in monochrome.

Use equal banner area, height, luminance and placement on each side. Preserve existing gate openings, flank exits, king locations and spawn boundaries. Decorative portcullises must not imply blocked routes where gameplay allows passage.

## 5. Weapon style

Check sword, greatsword, spear, staff, bow, greataxe, shield and quiver profiles at the gameplay camera. Keep the guard, blade edge, bow tips and hand placement distinct from the torso. Test equipped, stowed and drawn poses. Preserve the visual family across the mesh, inventory art and small Tab icon. Use the existing Vigil, Rime and Briar families in [Arsenal](../Assets/Art/Arsenal/Resources/Arsenal) for comparisons. Keep rarity accents localized to an edge, inlay or gem.

## 6. Creature style

Use the Dusk Large studies for the wolf’s lean horizontal profile and the bear’s heavy forequarters. Preserve those differences under flat grey materials and through the LOD transition. Check apparent body size against actual attack and collision space before changing a runtime mesh.

## 7. Material language

Follow the established URP Lit metallic pipeline; Blender previews do not establish Unity shader parity. Values below are starting ranges for authoring, not measured acceptance results.

| Material | Appearance | Metallic | Roughness |
| --- | --- | --- | --- |
| Limestone | Cool medium-light planes, darker sparse joints | 0 | 0.75–0.95 |
| Iron/steel | Dark body, broad light edge highlights | 0.85–1 | 0.35–0.65 |
| Timber | Brown-gray, large grain, limited knots | 0 | 0.7–0.9 |
| Leather | Warm dark brown, broad wear zones | 0 | 0.55–0.8 |
| Team cloth | Matte, clean heraldic fields, modest edge wear | 0 | 0.8–0.95 |
| Corrupted stone | Charcoal-gray with sparse ivory cracks | 0 | 0.65–0.9 |

Keep deep black to small joints. Avoid mirror armor and baked highlights in base color. Unity smoothness is 1 minus roughness. Prefer shared materials and trim sheets; no production texture sets are required for this milestone.

## 8. Color hierarchy

Hex colors are sRGB design swatches, not direct linear shader values. Maintain approximate perceived brightness across team treatments and test under the same lighting.

| Role | Starting swatch | Non-color cue |
| --- | --- | --- |
| Team A | Azure #478DD9 | Split upward chevron, A label |
| Team B | Vermilion #D96B52 | Three-bar crest, B label |
| Environment | Slate #626B70, limestone #97988B, timber #65594B | Construction and surface shape |
| Neutral actors/camps | Bone #C8B994 | Beast silhouette; stone cairn and tier marks |
| Interactable | Pale brass #D6B66F | Chest lid/lock profile and interaction glyph |
| Hostile warning | Orange #FF913D with ivory rim #FFE5BC | Jagged perimeter, danger glyph, directional shape |
| Corruption accent | Muted violet #776580 | Cracked stone and sparse angular growth |

Priority: imminent danger > actor identity/target state > interaction/objective > environment detail. Team identity and hostility are separate channels: a blue attack can still threaten the local player. Rarity colors are restricted to item presentation and cannot masquerade as ground danger. Saturated color and emission occupy small areas, never entire scenery surfaces.

## 9. VFX readability rules

Hostile areas use a continuous bright perimeter with dark backing, outward teeth and a danger glyph. Shape must represent the actual committed sector, circle or sweep. Keep centers mostly transparent so feet, weapons and overlapping warnings remain visible. The perimeter stays at the true danger boundary; decorative particles cannot imply additional reach.

Warn, commit and impact phases follow accepted gameplay state and timing. No new anticipation delay, hit window or damage area is introduced. Size pulses may occur inside the boundary only. Friendly effects use smooth segmented borders and a different glyph; team hue is secondary. Neutral boss warnings are hostile to both teams. If overlapping effects cannot all be legible, preserve every hostile boundary and suppress cosmetic particles first. Persistent dust, bloom and camera shake must not obscure warnings. Avoid strobe effects.

These are implementation requirements for later presentation work, not claims that current VFX already supply them. Test real remote replicas and the Stone Warden's cleave, sweep and stomp before accepting final effects.

## 10. Team readability rules

Always combine color with the crest and an explicit A/B identity marker on remote player UI. Repeat the crest on chest/tabard and back so front and rear approaches work. At distances where cloth details disappear, retain a legible overhead shape/letter. Do not rely on an equipment item that can be unequipped. Do not introduce through-wall markers or reveal hidden actors; use existing visibility policies.

Both teams need equally visible fields, equivalent armor coverage and the same marker screen area. Distinguish target lock, ally status and team identity by shape. Verify both teams from behind with helmets and shields equipped, including a grayscale pass.

## 11. Neutral enemy and camp readability

Neutral means unaffiliated, not harmless. Use bone/iron materials, beast or neutral-knight silhouettes, and a neutral diamond marker distinct from either team crest. Hostile action warnings still use the common danger language.

Camp landmarks use a recognizable broken stone cairn with one, two or three broad notches for existing tiers, plus a separate crown/warden glyph for the contested center. Tier may also appear as text/icon in the current label system. Distinguish inactive, occupied and cleared states using symbol/fill changes only when driven by existing authoritative lifecycle state. No permanent glow or geometry should falsely imply available rewards.

Landmarks must be recognizable from a clear approach at 25–35m, without revealing camps through existing cover. No decorative camp enclosure or camp-safe implication. Chests use a domed lid, large front lock and brass corner brackets; avoid similarly shaped decorative crates. Available interaction adds a glyph/prompt within the existing interaction rules. Use personal eligibility and remaining loot for the local prompt. Another participant taking their own roll must not visually empty a chest that still holds the viewer’s rewards. See [M114](Milestone114.md).

## 12. Boss readability

Use the Stone Warden silhouette shown above. Separate dark basalt from fortress stone with angular planes, bronze restraints, the broken crown and sparse fissure light. Keep the hands and feet visible. Reserve team banners for the fortresses.

The arena uses low-noise ground and no decorative circular marks resembling attacks. Keep warning outlines legible beneath the body, around walls and during all three existing attacks. Boss health bar includes name and a crown glyph. Do not alter attack parameters, HP, timers or arena access for visual reasons.

## 13. UI visual direction

Dark opaque or nearly opaque slate panels, warm ivory text, restrained brass framing, simple readable type and geometric icons. Medieval character comes from framing and icon silhouettes; avoid ornate body fonts, parchment noise and heavy filigree. Follow existing HUD locations and gameplay information architecture.

Health, stamina, equipment, interaction and danger each have consistent icons/text in addition to hue. Team glyphs accompany names. Boss and camp tier markers use the same symbols as world presentation. Check at 1280×720 and 1920×1080; target at least 4.5:1 contrast for ordinary text and 3:1 for large symbols against their panel. Measure UI separately from shaded world materials. Keep the ten equipment icons distinct in the [scoreboard](Milestone115.md). Reserve the inner yellow ring for level progress and use a coin plus a numeric balance for [match gold](Milestone116.md). The [base shop](Milestone117.md) shares inventory art and comparison panels. Its service area is the team spawn. Avoid anvils, crafting prompts or set dressing suggesting extra services.

## 14. Lighting rules

Use Borderwood Dusk for gameplay comparisons. Check the same materials under neutral daylight to diagnose albedo and roughness, then return to the warm eclipse key and cool sky fill. Warm local lights identify architecture rather than outlining hidden players. Characters need visible head/torso/limb separation in shadow as well as sunlight. Keep exposure fixed for comparisons; no automatic adaptation that makes entering shade tactically unreadable. No team-dependent rim lights.

Fog may soften the far background, never the current encounter range or camp approach landmark. Avoid crushed blacks, heavy vignette, depth of field, strong motion blur, lens dirt and bloom halos on combat views. Weather and decorative torches cannot erase attack boundaries. Review both fortress orientations under identical settings; do not solve one team's readability with different lighting. Establish performance cost in Unity before approving extra real-time lights or transparent layers.

## Small visual benchmark

Offline fixture: `ArtSource/Benchmarks/VisualDirection/VisualDirectionBenchmark.blend`, generated by `Tools/ArtPipeline/create_visual_benchmark.py`. It appends existing prototype humanoid and test-crate meshes without overwriting their sources, uses only flat placeholder materials and primitives, and includes matched A/B figures and gate samples, a neutral, Stone Warden stand-in, chest silhouette, camp cairns and hostile sector/circle examples. It is a look-development board, not production art or a playable arena.

Named views: `Overview`, `Combat`, `Distance`. Combat uses perspective 60° horizontal framing at approximately the existing 5m follow distance. Overview is a presentation view, not a gameplay-camera proposal. Distance tests landmarks from approximately 30m. Save color and grayscale review images beside this document under `ArtDirection/`. Grayscale checks remove the primary color cue but do not replace color-vision-deficiency review.

Regenerate from the project root (adjust the executable path for the machine):

```powershell
& 'C:/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe' --background --factory-startup --python-exit-code 1 --python Tools/ArtPipeline/create_visual_benchmark.py -- .
```

The local tool is Blender 5.3.0 from Steam, which differs from the production export pipeline's pinned 4.5 LTS. This fixture performs no FBX export and does not upgrade that pipeline. Compatibility with the older Blender version is not yet verified.

Offline verification: the generator completed in Blender 5.3.0 with exit code 0, saved the approximately 214KB `.blend`, and produced the three named color/grayscale view pairs. Visual inspection of the overview and combat renders confirms source-mesh reuse, matched team plaques and distinct warning geometry. Initial distance inspection exposed a gate occluding the camp samples; those samples were moved to a separate clear sightline for the final fixture. This board intentionally retains T-pose mannequins and crude architectural blocks. It does not demonstrate finished character poses, environmental art, live hostile-state presentation or a passed distance-recognition test. Blender printed API deprecation notices and a denied user-extension-cache write; the benchmark and renders were saved inside the workspace.

### Unity benchmark status

The [Unity benchmark scene](../Assets/Art/Environment/Scenes/VisualDirectionBenchmark.unity) already exists outside the playable scene list. The [integration record](HomeIntegrationValidation.md) covers the initial overview and label corrections. Keep the original fixture for repeatable comparisons. Use the live battlefield for rig deformation, moving attacks, personal loot, fog and team readability. Timed recognition, grayscale, color-vision simulations and moving threats still require evidence.

### Acceptance gates

| Check | Target | Current status |
| --- | --- | --- |
| Team identity | A/B identified by crest or marker within one second at 5/15/25m, including grayscale and rear view | Pending human/Unity review |
| Hostile effect | Boundary and direction recognizable within half a second amid overlapping friendly VFX | Pending gameplay review |
| Chest | Distinct from ordinary crate at 10m; availability clear within interaction range | Pending Unity review |
| Camp | Tier/crown recognizable at 25–35m on clear approach | Pending Unity review |
| Actor visibility | Head/torso/feet separable against ground, gates and foliage in light and shade | Pending Unity review |
| Boss | Unique silhouette at approach; all three warning shapes visible at combat camera | Pending Unity review |
| Fairness | Both mirrored approaches comparable in landmark/actor visibility | Pending map review |

Targets are review criteria, not measured user-study results. Test local/remote players, death poses, equipment swaps and camera-wall cases before declaring a production look accepted.

## Risks and decisions

- Blender lighting and color management differ from URP. Approve materials only after the Unity handoff.
- Red team cloth and orange danger may compete. Glyphs, dark-backed boundaries and restricted cloth coverage are mandatory.
- Team crests and neutral/camp markers need later presentation integration; current tint alone does not meet this direction.
- Pale stone can swallow pale armor; separate through local value, roughness and silhouette before increasing saturation.
- Foliage, rubble, capes and decorative collision can change competitive visibility or imply false hitboxes. Review against existing footprints.
- Static benchmarks cannot validate latency, motion, effect density or six-player performance. Do not authorize a large asset batch from these renders alone.

## Historical M54 first-biome plan

This table records the original M54 scope. Check current models, prefabs and the reference galleries before planning new assets. The table is not a production backlog.

| Priority | Asset set | Initial inventory / acceptance purpose |
| --- | --- | --- |
| P0 | Hero visual | One compatible humanoid body/armor set, A/B cloth variants and two crest decals; silhouette and rig proof |
| P0 | Identity/interaction | A/B world/UI glyphs, neutral diamond, three tier glyphs, boss crown, danger glyph, interaction glyph; one chest with open/closed states |
| P0 | Combat weapon sample | One sword and shield, then one mesh per remaining equipped weapon family in the current catalog; grip/reach proof |
| P0 | Ground and lighting | One low-noise soil/stone surface set and shared look-development lighting preset |
| P1 | Fortress modules | Straight wall, corner, tower section, battlement, main gate frame/door, flank arch; shared A/B banner/crest variants |
| P1 | Neutral creatures | Wolf, bear and knight visuals compatible with current behaviors; no new enemy types |
| P1 | Boss | One Stone Warden visual, existing-action animation set and warning/impact VFX for cleave, sweep, stomp |
| P1 | Forest/rock kit | Two tree silhouettes, one stump, three rock masses, one sparse grass clump and one fern; camera/cover review |
| P1 | Ruins/camps | Broken wall, broken arch, column fragment; one modular cairn with tier treatments and contested crown variant |
| P2 | Accent kit | Corrupted stone variant, restrained crystal/root accent, torch/brazier, crate/barrel; decoration only after clarity passes |
| P2 | Shared surfaces/UI | Stone/wood/metal trim sheet, cloth/leather set, crest atlas, panel/button frames and existing HUD icon set |

All source models belong in `ArtSource/`; reviewed runtime exports go in `Assets/Art/` with Unity-generated metadata and follow ArtPipeline.md. Preserve current sources and GUIDs.
