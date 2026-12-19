# Matrix Wallpaper

**Язык / Language:** [Русский](#русский) | [English](#english)

---

## Русский

Лёгкие аппаратно-ускоренные живые обои «Матрица» для Windows 10/11 на C# (**Direct3D 11 + DirectComposition** с автоматическим программным fallback-рендером), интерфейсом в стиле Unix/Bash-терминала, поддержкой нескольких мониторов и обтеканием ярлыков рабочего стола.

### Возможности

* **Аппаратный рендер Direct3D 11 + DirectComposition:** отрисовка всех символов за один вызов `DrawInstanced` с минимальной нагрузкой на GPU, CPU и Диспетчер окон (DWM) и расходом памяти ~25–30 МБ.
* **Гибкий лимит FPS (глобальная настройка):**
  * **Авто (Рекомендуется)** — автоматический подбор оптимальной частоты кадров под конфигурацию ПК и режим питания;
  * **Максимум — частота мониторов** — каждый дисплей работает на своей нативной герцовке независимо от остальных (например, `300 Гц` на основном и `60 Гц` на дополнительном);
  * **Фиксированные значения** (`24`, `30`, `60`, `120`, `144`, `240 FPS`) с ограничением до герцовки каждого дисплея.
* **Два режима анимации и профили настроек:**
  * *Падающие потоки* и *Мерцающее поле*;
  * 4 набора символов (стандартная катакана, отзеркаленная катакана из фильма 1999 года, двоичный код и `Hex / ASCII`);
  * встроенные защищённые пресеты (*«Классический»*, *«Матрица 1999»*) и неограниченное количество пользовательских профилей.
* **Постепенное формирование фонового слова:** введённое слово проявляется в случайном порядке при пересечении его области символами с регулировкой скорости формирования.
* **Мультимониторность и обтекание ярлыков:** индивидуальный выбор экранов, автоматическая пауза при полном перекрытии монитора развёрнутым окном и обтекание иконок рабочего стола.
* **Терминальный интерфейс и автообновление:** оформление в стиле CRT-консоли (`RU` / `EN`), плавное сворачивание в системный трей, автозапуск с Windows, цифровая подпись сборки и проверка обновлений через GitHub Releases.

### Сборка из исходников

Для сборки не требуется установка Visual Studio или .NET SDK — используется встроенный в Windows компилятор .NET Framework 4 (`csc.exe`).

1. Откройте папку проекта в **VS Code** или терминале PowerShell.
2. Запустите скрипт сборки:
   ```powershell
   .\Build.ps1
   ```
3. Скрипт сгенерирует многослойную иконку, встроит профили и лицензию, подпишет `MatrixWall.exe` сертификатом автора и запустит программу.

### Структура репозитория

* `GpuRenderer.cs` — аппаратный рендер на Direct3D 11 + DXGI + DirectComposition (инстансинг-шейдер).
* `MatrixForm.cs` — управление мониторами, симуляция сетки, постепенное проявление слова и fallback-рендер.
* `SettingsForm.cs` — терминальный интерфейс настроек, профили, системный трей, окно «О программе» и локализация (`RU` / `EN`).
* `Updater.cs` — проверка обновлений через GitHub Releases, скачивание и самообновление исполняемого файла.
* `NativeMethods.cs` — централизованные Win32 / DWM / WinEventHook обёртки и работа с координатами ярлыков.
* `WallConfig.cs` — сериализация конфигурации (`%AppData%\MatrixWallpaper\matrix_config.json`) и встроенных пресетов.
* `builtin_profiles.json` — встроенные профили, вшиваемые в `.exe` как ресурс.
* `Build.ps1` — скрипт автоматической сборки и цифровой подписи `MatrixWall.exe`.
* `LICENSE` — условия использования, авторские права и отказ от гарантий (`AS IS`).

---

## English

Lightweight hardware-accelerated Matrix live wallpaper for Windows 10/11 written in C# (**Direct3D 11 + DirectComposition** with automatic software fallback), featuring a Unix/Bash terminal-styled UI, multi-monitor support, and desktop icon avoidance.

### Features

* **Direct3D 11 + DirectComposition Hardware Renderer:** renders all glyphs in a single `DrawInstanced` draw call with minimal GPU, CPU, and DWM overhead (~25–30 MB RAM footprint).
* **Global Target FPS Selector:**
  * **Auto (Recommended)** — automatically selects optimal frame rate based on system hardware and power mode;
  * **Maximum (Monitors refresh rate)** — runs each display at its native refresh rate independently (e.g., `300 Hz` primary + `60 Hz` secondary);
  * **Fixed presets** (`24`, `30`, `60`, `120`, `144`, `240 FPS`) capped to each display's refresh rate.
* **Two Animation Modes & Settings Profiles:**
  * *Falling streams* and *Twinkling field*;
  * 4 character sets (standard Katakana, mirrored Katakana from the 1999 film, Binary, and `Hex / ASCII`);
  * read-only built-in presets (*Classic*, *Matrix 1999*) plus unlimited custom user profiles.
* **Progressive Background Word Reveal:** custom background words materialize gradually in random glyph order as active streams or flashes intersect the word mask, with adjustable formation speed.
* **Multi-Monitor & Desktop Icon Avoidance:** per-display selection, automatic pause when a monitor is fully covered by a maximized window, and desktop icon avoidance or overlay mode.
* **Terminal UI & Built-in Updater:** CRT console aesthetic (`RU` / `EN`), smooth minimize-to-tray, Windows autostart, code-signed binary, and one-click updates via GitHub Releases.

### Building from Source

No Visual Studio or .NET SDK installation is required — the script uses the built-in Windows .NET Framework 4 compiler (`csc.exe`).

1. Open the project folder in **VS Code** or a PowerShell terminal.
2. Run the build script:
   ```powershell
   .\Build.ps1
   ```
3. The script generates the multi-layer icon, embeds profiles and license resources, signs `MatrixWall.exe` with the author's certificate, and launches the app.

### Repository Structure

* `GpuRenderer.cs` — Direct3D 11 + DXGI + DirectComposition hardware renderer (instanced shader).
* `MatrixForm.cs` — multi-monitor host, grid simulation, progressive word reveal, and GDI fallback renderer.
* `SettingsForm.cs` — terminal-styled settings UI, profiles, system tray, About dialog, and localization (`RU` / `EN`).
* `Updater.cs` — GitHub Releases update checker and self-updating installer.
* `NativeMethods.cs` — centralized Win32 / DWM / WinEventHook wrappers and desktop icon coordinate reader.
* `WallConfig.cs` — configuration serialization (`%AppData%\MatrixWallpaper\matrix_config.json`) and built-in presets.
* `builtin_profiles.json` — built-in profiles embedded into the `.exe`.
* `Build.ps1` — automated build and Authenticode signing script for `MatrixWall.exe`.
* `LICENSE` — copyright notice, usage terms, and `AS IS` warranty disclaimer.