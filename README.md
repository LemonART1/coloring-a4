[Русская версия](README.ru.md)

# ColoringA4

a Windows desktop app that turns any picture into a printable A4 coloring page. Everything runs on your computer, pictures are never sent anywhere.

![Program window](docs/screenshot.png)

## Interface language

The window defaults to English. The `EN / RU` switcher in the window header changes the language immediately, and the choice is saved in `%LOCALAPPDATA%\ColoringA4\language.txt`. The `--lang ru` launch flag selects Russian for that run. Texts inside PDF files and on the printed page are not translated, only the program window is.

## Download

**[ColoringA4 for Windows 10/11, 64-bit](https://github.com/LemonART1/coloring-a4/releases/latest)**: unzip the archive and run `ColoringA4.exe`. The neural mode is already inside, nothing else to install.

The program is unsigned, so Windows may warn about an unknown publisher: choose "More info", then "Run anyway". If the "Clean line art" mode errors, install the [Microsoft Visual C++ Redistributable x64](https://aka.ms/vs/17/release/vc_redist.x64.exe).

## What it can do

- Opens PNG and JPG, accepts drag and drop and clipboard paste (Ctrl+V).
- Three processing modes: neural line art, "Soft shadows" and "Crisp drawing".
- Detail and line thickness settings with a preview on the sheet.
- Portrait and landscape orientation, 10 mm margins.
- Save to PDF or PNG (300 dpi) and print.
- If a picture is already drawn with contours, it does not redraw it.

## Build

Only .NET Framework 4.x is needed, it is already in Windows. Visual Studio is not required.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

You get `ColoringA4.exe` with the "Soft shadows" and "Crisp drawing" modes.

## Neural mode

The model and libraries are not in the repository. Put them into the `ModelEngine` folder (64-bit Windows required):

| File | From |
|---|---|
| `manga.onnx` | `manga_line.onnx` from [5atoya/asciiartme-models](https://huggingface.co/5atoya/asciiartme-models), renamed |
| `onnxruntime.dll`, `onnxruntime_providers_shared.dll` | NuGet `Microsoft.ML.OnnxRuntime` 1.24.1, `runtimes/win-x64/native` |
| `Microsoft.ML.OnnxRuntime.dll` | NuGet `Microsoft.ML.OnnxRuntime.Managed` 1.24.1, `lib/netstandard2.0` |
| `System.Memory.dll`, `System.Buffers.dll`, `System.Numerics.Vectors.dll`, `System.Runtime.CompilerServices.Unsafe.dll` | NuGet packages of the same names |

SHA-256 of the model: `d486432cada895821b1153a92a64f2ffe9f21bf97e46a8c1c1bdb301de1da20f`

After that, run `build.ps1` again: the "Clean line art" mode appears.

## How it is built

C# and WinForms. All user-visible strings live in `Strings.cs` as `English` and `Russian` dictionaries, so a third language later is one more dictionary there without touching the logic. The neural network runs as a separate process through ONNX Runtime, so the window does not hang and processing can be cancelled. The PDF is assembled by its own code, with no third-party libraries.

## Acknowledgements

Line extraction model: Chengze Li, Xueting Liu, Tien-Tsin Wong, *Deep Extraction of Manga Structural Lines* (SIGGRAPH 2017). Details and licenses: [`ModelEngine/Notices`](ModelEngine/Notices).
