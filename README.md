# Deep-Git-Practice

Учебный репозиторий для отработки практических навыков работы с системой контроля версий Git и платформой GitHub на примере совместного 2D-проекта Unity **Deep** (`Deep_Game`).

## Структура проекта `Deep_Game`

- `Deep_Game/Assets/` — игровые ресурсы, скрипты, префабы, спрайты и сцены (с видимыми `.meta`-файлами).
- `Deep_Game/Assets/Scenes/SampleScene.unity` — основная игровая сцена (GUID `8c9cfa26abfee488c85f1582747f6a02`).
- `Deep_Game/Packages/` — манифест и зависимости пакетов Unity (URP 2D, Input System и др.).
- `Deep_Game/ProjectSettings/` — настройки проекта, включая текстовую сериализацию (`m_SerializationMode: 2`, режим Force Text) и `Visible Meta Files`.

## Настройки Git

- `.gitattributes` задаёт `* text=auto`.
- `.gitignore` исключает кэш и служебные каталоги Unity (`Library/`, `Temp/`, `Obj/`, `Build/`, `Builds/`, `Logs/`, `UserSettings/`, `Assets/_Recovery/`) и файлы IDE.

## Порядок проверки сцены `SampleScene.unity`

1. Открыть каталог `Deep_Game` в Unity 6 (`6000.3.10f1`).
2. Открыть сцену `Deep_Game/Assets/Scenes/SampleScene.unity`.
3. В окне **Hierarchy** найти объект фонового освещения `Ocean Ambient Light 2D` (`fileID: 619394800`).
4. В окне **Inspector** проверить наличие компонента **Light 2D** (`fileID: 619394801`, тип `Global`, интенсивность `0.4`).
