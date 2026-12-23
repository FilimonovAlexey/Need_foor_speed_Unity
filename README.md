# Need_foor_speed_Unity

3D-гонка в стиле Need for Speed Underground: ночной город, выбор машин, одна кольцевая трасса и соперники под управлением ИИ.

Проект самостоятельный: без названий, логотипов, машин, музыки и любых других материалов Need for Speed. Название репозитория сохранено так, как оно было указано в запросе.

## Что уже настроено

- **Unity 6000.7.1f1** (Unity 6.7), шаблон **URP** (Universal Render Pipeline 17.7.0), линейное цветовое пространство.
- **Пакеты:** Input System 6.7.0, Cinemachine 6.7.0 и Test Framework 1.9.0 (встроены в Unity 6.7), Splines 2.9.2, Unity Pipeline 1.2.0 (управление редактором из командной строки и через MCP).
- **Структура папок** `Assets/_Project/` для игрового контента.
- **Бесплатные ассеты (CC0)** в `Assets/_Project/`: город, дороги, машины, фонарь, ограждение, HDRI ночного города, текстура асфальта, звуки и музыка.
- **Git + Git LFS**, публичный репозиторий на GitHub, служебные папки Unity исключены из коммитов.
- **MCP-сервер `unity`** в MiniMax Code (запускает `unity mcp`).

## Состояние разработки

- Этап 1 сделан: трасса из примитивов, контроллер машины на WheelCollider, ввод, камера погони, чекпоинты и круги.
- Этап 2 сделан: главное меню, менеджер гонки (отсчёт, старт, финиш, позиции, пауза, рестарт), HUD и экран результатов.
- Сцены: `Assets/_Project/Scenes/Menu.unity` и `Race.unity`. Тесты: `Assets/_Project/Tests`.
- Скриншоты этапов: `docs/screenshots/`.

## Требования

- Windows 10/11 x64.
- Unity 6000.7.1f1, установленный через Unity Hub.
- Unity CLI 1.4 или новее: `%LOCALAPPDATA%\Unity\bin\unity.exe`.
- Git 2.x и Git LFS 3.x.

## Как открыть проект

```powershell
unity open X:\UnityProjects\Need_foor_speed_Unity
```

Либо через Unity Hub: Projects → Add → выбрать папку проекта.

После открытия редактора пакет Pipeline поднимает локальный сервер, и MCP-инструменты Unity становятся доступны агенту. Без запущенного редактора работают только справочные инструменты CLI.

## Структура проекта

```
Assets/
  _Project/
    Art/        модели, текстуры, материалы
    Audio/      звуки и музыка
    Config/     ScriptableObject-конфиги (машины, трасса, сложность)
    Prefabs/    готовые префабы
    Scenes/     сцены игры (загрузка, гараж, гонка)
    Scripts/    код игры
    UI/         интерфейс
    VFX/        эффекты
  Scenes/       SampleScene из шаблона
  Settings/     настройки URP
  InputSystem_Actions.inputactions
Packages/       manifest.json и lock-файл пакетов
ProjectSettings/ настройки проекта
docs/           документация
```

## Полезные команды

```powershell
unity open <путь>            # открыть проект в редакторе
unity status                 # подключённые редакторы
unity pipeline editors       # статус пакета Pipeline
unity command                # список команд подключённого редактора
unity mcp                    # MCP-сервер (stdio)
unity test <путь>            # тесты EditMode и PlayMode
unity build <путь>           # сборка
unity doctor                 # диагностика окружения
```

## Git и большие файлы

Бинарные ассеты (модели, текстуры, звук, видео) хранятся в Git LFS. Бесплатный план GitHub даёт 10 ГиБ хранилища и 10 ГиБ трафика в месяц на аккаунт. Папки `Library`, `Temp`, `Logs`, `UserSettings` и файлы решений IDE в репозиторий не попадают.

## Документы

- [docs/PLAN.md](docs/PLAN.md) — план разработки, архитектура и выбор технологий (физика, графика, ИИ, ассеты).
- [docs/CREDITS.md](docs/CREDITS.md) — источники и лицензии сторонних ассетов.
