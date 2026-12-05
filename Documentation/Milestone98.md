# M98 — Interface language

Open **Settings → Language** from the main menu or the match pause menu. The **Display language** dropdown lists English, Russian, German, French, Simplified Chinese, Italian and Korean under their own names. Selection updates open UI and is stored in the local profile. The **Voice language** dropdown independently saves English or Russian for future voice-over. Both settings default to English for existing profiles.

The initial catalog covers the title menu, settings and key bindings, common lobby actions, skills and inventory controls, parts of the profile and match results, and training prompts. Content definitions such as item descriptions and skill descriptions, player-generated text, and some older game messages are outside the translated catalog. The UI uses installed CJK fonts on Windows. The game also checks named CJK fonts on other desktop platforms.

## Adding text

- Use `L.Tr("English source")` for text read when drawing, `L.Label("English source")` for a UI Toolkit label, or `L.Source("English source")` for labels held in menus and definitions. Bind visible controls with `L.Bind` or `L.Watch` so they refresh on language changes.
- Use `L.Format("Room {0} is full.", roomName)` for messages containing changing values. Keep the placeholder indices in every translation. Player names, room codes and other player input go in arguments.
- Run `python Tools/sync_localization.py --pending`. It discovers the marked English strings, adds missing rows, preserves existing translations and lists rows that still need translation. Fill the language columns in `Assets/Art/UI/Resources/Dragonland/Localization.txt`.
- Run `python Tools/sync_localization.py --check` to validate table structure, placeholders and source coverage. Empty cells use the English source until a translation is added.

The catalog and language switch work offline.

The initial catalog contains 201 entries in all supported languages. The Windows language acceptance check switched between every language, verified the Chinese and Korean fonts, and read Korean from the same isolated profile on a second launch. Logs are in `Builds/LanguageAcceptance-e2092fcf/`.
