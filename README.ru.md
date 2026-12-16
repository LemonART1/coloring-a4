[English version](README.md)

# ColoringA4

Программа для Windows, которая делает из картинки раскраску на листе А4. Всё работает на компьютере, картинки никуда не отправляются.

![Окно программы](docs/screenshot-ru.png)

## Язык интерфейса

По умолчанию окно на английском. Переключатель `EN / RU` в шапке окна меняет язык сразу, выбор сохраняется в `%LOCALAPPDATA%\ColoringA4\language.txt`, старые настройки не требуются. Флаг `--lang ru` при запуске задает русский для этого запуска. Тексты в файлах PDF и на листе не переводятся, переводится только окно программы.

## Скачать

**[ColoringA4 для Windows 10/11, 64-бит](https://github.com/LemonART1/coloring-a4/releases/latest)**: распакуйте архив и запустите `ColoringA4.exe`. Нейросетевой режим уже внутри, ничего ставить не нужно.

Программа не подписана, поэтому Windows может предупредить о неизвестном издателе: «Подробнее», затем «Выполнить в любом случае». Если режим «Чистый лайнарт» выдаёт ошибку, установите [Microsoft Visual C++ Redistributable x64](https://aka.ms/vs/17/release/vc_redist.x64.exe).

## Что умеет

- Открывает PNG и JPG, принимает перетаскивание и вставку из буфера (Ctrl+V).
- Три режима обработки: нейросетевой лайнарт, «Мягкие тени» и «Чёткий рисунок».
- Настройка детализации и толщины линий с предпросмотром на листе.
- Книжная и альбомная ориентация, поля 10 мм.
- Сохранение в PDF или PNG (300 dpi) и печать.
- Если картинка уже нарисована контурами, не перерисовывает её.

## Сборка

Нужен только .NET Framework 4.x, он уже есть в Windows. Visual Studio не требуется.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Получится `ColoringA4.exe` с режимами «Мягкие тени» и «Чёткий рисунок».

## Нейросетевой режим

Модель и библиотеки в репозиторий не входят. Положите в папку `ModelEngine` (нужна 64-битная Windows):

| Файл | Откуда |
|---|---|
| `manga.onnx` | `manga_line.onnx` из [5atoya/asciiartme-models](https://huggingface.co/5atoya/asciiartme-models), переименовать |
| `onnxruntime.dll`, `onnxruntime_providers_shared.dll` | NuGet `Microsoft.ML.OnnxRuntime` 1.24.1, `runtimes/win-x64/native` |
| `Microsoft.ML.OnnxRuntime.dll` | NuGet `Microsoft.ML.OnnxRuntime.Managed` 1.24.1, `lib/netstandard2.0` |
| `System.Memory.dll`, `System.Buffers.dll`, `System.Numerics.Vectors.dll`, `System.Runtime.CompilerServices.Unsafe.dll` | одноимённые пакеты NuGet |

SHA-256 модели: `d486432cada895821b1153a92a64f2ffe9f21bf97e46a8c1c1bdb301de1da20f`

После этого снова запустите `build.ps1`: появится режим «Чистый лайнарт».

## Как устроено

C# и WinForms. Все пользовательские строки лежат в `Strings.cs` словарями `English` и `Russian`, третий язык позже добавляется одним словарем там же без правки логики. Нейросеть запускается отдельным процессом через ONNX Runtime, поэтому окно не зависает и обработку можно отменить. PDF собирается своим кодом, без сторонних библиотек.

## Благодарности

Модель извлечения линий: Chengze Li, Xueting Liu, Tien-Tsin Wong, *Deep Extraction of Manga Structural Lines* (SIGGRAPH 2017). Подробности и лицензии: [`ModelEngine/Notices`](ModelEngine/Notices).
