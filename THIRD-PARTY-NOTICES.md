# Third-party notices

Shturmap's own code is under the MIT licence (`LICENSE`). A build of Shturmap also contains the components below,
each under its own licence. Every build carries the full licence and notice texts, this file and `LICENSE` in its
`licenses` folder (`eng\notices.ps1` gathers them from the packages), installed with the app, and the help
panel's LICENCES link opens the folder. Data and artwork that Shturmap
downloads at runtime are not part of a build; they are credited in the [README](README.md#credits).

| Component | Licence | Copyright |
| --- | --- | --- |
| .NET runtime 10.0 (self-contained) | MIT | .NET Foundation and Contributors |
| Windows App SDK 2.5 (WinUI 3, Windows App Runtime, DWriteCore) | Microsoft Software License Terms for the Windows App SDK | Microsoft Corporation |
| Microsoft.Windows.SDK.NET, WinRT.Runtime | Windows SDK licence terms (<https://aka.ms/WinSDKLicenseURL>) | Microsoft Corporation |
| Microsoft Edge WebView2 SDK 1.0.3719.77 (comes with WinUI) | BSD-3-Clause-style | Microsoft Corporation |
| CommunityToolkit.Mvvm 8.4.2 | MIT | .NET Foundation and Contributors |
| SkiaSharp and SkiaSharp.Views.WinUI 4.153.1 (Skia, ANGLE) | MIT | Xamarin, Inc.; Microsoft Corporation |
| HarfBuzzSharp 14.2.0 (HarfBuzz) | MIT | Microsoft Corporation |
| Svg.Skia, Svg.Model, Svg.Animation, Svg.SceneGraph, ShimSkiaSharp 5.2.3 | MIT | Wiesław Šoltés |
| Svg.Custom 5.2.3 (built from SVG.NET) | Microsoft Public License (MS-PL) | Wiesław Šoltés; SVG.NET contributors |
| ExCSS 4.3.1 | MIT | Tyler Brinks |
| Microsoft.Data.Sqlite 10.0.12 | MIT | Microsoft Corporation |
| SQLitePCLRaw 2.1.12 | Apache License 2.0 | SourceGear, LLC |
| SQLite (e_sqlite3) | Public domain | |
| System.Numerics.Tensors 9.0.0 | MIT | .NET Foundation and Contributors |
| Sentry 6.12.0 (only its report format; reports are sent by Shturmap's own code, see PRIVACY.md) | MIT | Sentry |
| Velopack 1.2.161 (the Setup, Update.exe and the update library) | MIT | Velopack Ltd, Caelan Sayler, Kevin Bost |
| ONNX Runtime 1.30.0 (Microsoft.ML.OnnxRuntime, its CPU build: PaddleOCR's recognition runs in it) | MIT | Microsoft Corporation |
| PaddleOCR's PP-OCRv5 latin mobile text-line recognition model and its dictionary (`ocr\`), as RapidOCR exports the model to ONNX, unmodified | Apache License 2.0 | PaddlePaddle Authors; RapidOCR Authors |
| Phosphor Icons (eight icons, the quest types' glyphs and the hand-over's arrow, as path data in the code) | MIT | Phosphor Icons |
| `wolf-howl.wav`: one long wolf howl, Denali. National Park Service, <https://www.nps.gov/subjects/sound/sounds-wolf.htm>; 0.1 to 7.6 s of it, cut, low cut at 120 Hz, faded (a longer fade-in) and levelled | Public domain (US federal work) | NPS |
| `spotted-owl.wav`: an owl's deep hoots in a quiet forest. National Park Service, <https://www.nps.gov/subjects/sound/sounds-spotted-owl.htm>; 0.05 to 5.28 s of it, cut, low cut at 220 Hz, faded and levelled | Public domain (US federal work) | NPS |
| `raven-caws.wav`: a raven croaking over a hot spring. National Park Service, Yellowstone, <https://www.nps.gov/yell/learn/photosmultimedia/sounds-raven.htm>; 3.0 to 11.6 s of it, cut, low cut at 150 Hz, faded and levelled | Public domain (US federal work) | NPS/David Restivo |
| `loon-wail.wav`: a loon wailing across dark water. U.S. Fish and Wildlife Service, by way of Wikimedia Commons, <https://commons.wikimedia.org/wiki/File:Loons.ogg>; 16.2 to 23.7 s of it, cut, low cut at 200 Hz, faded and levelled | Public domain (US federal work) | U.S. Fish and Wildlife Service |
| `elk-night.wav`: a bull elk bugling far off on a cold night. National Park Service, Yellowstone, <https://www.nps.gov/yell/learn/photosmultimedia/sounds-elk.htm>; 72.2 to 78.6 s of it, cut, low cut at 150 Hz, faded and levelled | Public domain (US federal work) | NPS/Jennifer Jerrett |
| `wind-moan.wav`: wind howling through a building. Wikimedia Commons, <https://commons.wikimedia.org/wiki/File:Howling_wind.ogg>; 53.8 to 62.3 s of it, cut, low cut at 120 Hz, faded and levelled | CC0 1.0 | Tvabutzku1234 |
| `midnight-bell.wav`: a tower bell tolling midnight across a valley, Freyburg (Unstrut). Freesound, <https://freesound.org/people/blaukreuz/sounds/240586/>; 28.4 to 36.6 s of it, cut, low cut at 120 Hz, faded and levelled | CC0 1.0 | blaukreuz |
| `omsk-bells.wav`: Orthodox cathedral bells pealing in Omsk. Wikimedia Commons, from Freesound, <https://commons.wikimedia.org/wiki/File:St._Nicholas_Cossack_Cathedral_church_bells_chiming_-_Zabuhailo.ogg>; 83.3 to 90.8 s of it, cut, low cut at 150 Hz and softened above 3.2 kHz, faded and levelled | CC0 1.0 | Zabuhailo |

The Windows App SDK runtime files in a build are licensed by Microsoft under the terms in
`licenses\Microsoft.WindowsAppSDK\license.txt`, not under Shturmap's MIT licence. Using or passing on a build means
accepting those terms for those files. They note that the runtime may send diagnostic data to Microsoft; Shturmap's
own code sends nothing unless the player sends a report or allows crash reports ([PRIVACY.md](PRIVACY.md)).

Microsoft.Windows.AI.MachineLearning 2.1.74 (ONNX Runtime and DirectML, which the Windows App SDK brings along) is
referenced by the app only to keep it out: none of its files is in a build. Its licence texts are in the `licenses`
folder all the same, since `eng\notices.ps1` gathers them from every package the app references. The ONNX Runtime a
build carries is the CPU package above (`onnxruntime.dll`), whose own licence and third-party notices are in
`licenses\Microsoft.ML.OnnxRuntime`; Shturmap switches its telemetry events off before it loads anything.

PaddleOCR's recognition model and its dictionary (owner, 2026-10-26: read where Windows' own text recognition reads
nothing; docs/DESIGN.md §2) are PaddlePaddle's PaddleOCR (<https://github.com/PaddlePaddle/PaddleOCR>, Copyright (c)
2016 PaddlePaddle Authors), the model as RapidOCR exports it to ONNX (<https://github.com/RapidAI/RapidOCR>, Copyright
(c) 2021 RapidOCR Authors), both under the Apache License 2.0 (`licenses\Apache-2.0.txt`), and are carried unmodified
in the build's `ocr` folder; where they come from and their SHA-256 are in `licenses\PaddleOCR-NOTICE.txt`. They are
not in the repository: the build fetches them (`eng\paddle-model.ps1`).

Halloween's eight sounds (`Assets\Sounds\`; docs/DESIGN.md §4, "Halloween") are real recordings, turned down only and never raised. Public domain and CC0 ask for no licence text to carry (CC0 1.0: <https://creativecommons.org/publicdomain/zero/1.0/>); the National Park Service asks for credit where appropriate, which the rows above give.

The native Skia, HarfBuzz and ANGLE libraries contain further open-source code (FreeType, libjpeg-turbo, libpng,
libwebp, zlib, expat, ICU and others), listed with their licences in
`licenses\SkiaSharp.NativeAssets.Win32\THIRD-PARTY-NOTICES.txt`. As their licences ask:

- This software is based in part on the work of the Independent JPEG Group.
- Portions of this software are copyright © The FreeType Project (www.freetype.org). All rights reserved.

## MIT notices for packages and artwork that ship no licence file

- ExCSS: Copyright (c) 2024 Tyler Brinks.
- Svg.Skia, Svg.Model, Svg.Animation, Svg.SceneGraph, ShimSkiaSharp: Copyright (c) 2020 Wiesław Šoltés.
- Microsoft.Data.Sqlite: Copyright (c) Microsoft Corporation.
- Sentry: Copyright (c) 2018 Sentry.
- Velopack: Copyright (c) Velopack Ltd. (The Setup and Update.exe are built by Velopack's `vpk` from its open-source
  code and the Rust libraries it uses, listed with their licences at <https://github.com/velopack/velopack>.)
- Phosphor Icons: Copyright (c) 2023 Phosphor Icons. (<https://github.com/phosphor-icons/core>; the icons crosshair,
  hand, push-pin, package, person-simple-run, handshake and arrow-right in the "fill" weight, and magnifying-glass in
  "bold".)

Each is licensed under these terms:

> Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated
> documentation files (the "Software"), to deal in the Software without restriction, including without limitation
> the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and
> to permit persons to whom the Software is furnished to do so, subject to the following conditions:
>
> The above copyright notice and this permission notice shall be included in all copies or substantial portions of
> the Software.
>
> THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO
> THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
> AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF
> CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS
> IN THE SOFTWARE.

Svg.Custom is under the MS-PL (`licenses\MS-PL.txt`); SQLitePCLRaw is under the Apache License 2.0
(`licenses\Apache-2.0.txt`) with the notices in `licenses\SQLitePCLRaw-NOTICE.txt`.
