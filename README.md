# K-On! Clicker (C# / Avalonia, Material 3)

Работает на Windows (ARM64 / x64) и Linux (ARM64 / x64).

## Скины
Положи картинки в папки персонажей внутри `Skins/`:

    Skins/Yui/       Юи Хирасава
    Skins/Azusa/     Адзуса Накано

- Форматы: png, jpg, jpeg, bmp, webp (лучше png с прозрачным фоном, ~500x500).
- Если в папке несколько картинок, берётся `main.png`, иначе первая по алфавиту.
- Любая новая папка в `Skins/` (например `Skins/Mio`) автоматически станет новым скином,
  название кнопки будет равно имени папки. Красивое русское имя можно добавить в список
  `KnownCharacters` в `MainWindow.cs`.

## Звук клика
Положи файл в `Sounds/`: `click.wav` (лучше всего) или `click.mp3` / `click.ogg` / `click.flac`.
Звук играется на каждый клик по картинке. Кнопка «Звук» справа вверху включает и выключает его.
Если файла нет, игра работает без звука, а внизу экрана будет подсказка.

## Дизайн
Material 3: цветовые токены светлой и тёмной схем (тема следует системе), карточки с
закруглением 28/16dp, filled и tonal кнопки, filter chips для выбора персонажа.
Цвета меняются в `App.axaml` (ресурсы `M3*`).

## Запуск из исходников
Нужен .NET 8 SDK.

    dotnet run

## Сборка

Windows ARM:

    dotnet publish -c Release -r win-arm64 --self-contained -o publish/win-arm64

Linux ARM (Raspberry Pi и т.п., 64-бит):

    dotnet publish -c Release -r linux-arm64 --self-contained -o publish/linux-arm64

Папки `Skins` и `Sounds` копируются в publish автоматически. Можно докладывать файлы и после сборки,
в `publish/<платформа>/Skins/` и `publish/<платформа>/Sounds/`.

В репозитории есть GitHub Actions (`.github/workflows/build.yml`): при каждом push собирает
win-arm64, linux-arm64, win-x64, linux-x64 и выкладывает готовые сборки в Artifacts.

Linux: нужен графический стол X11 или Wayland. Если не хватает библиотек:

    sudo apt install libfontconfig1 libice6 libsm6 libx11-6

Для звука нужна рабочая звуковая система (PulseAudio / PipeWire / ALSA).
После копирования сделай файл исполняемым:

    chmod +x KOnClicker

## Сохранение
- Windows: `%APPDATA%\KOnClicker\save.json`
- Linux: `~/.config/KOnClicker/save.json`
