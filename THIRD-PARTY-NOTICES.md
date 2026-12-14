# Third-party notices

SnapStack itself is MIT licensed (see [LICENSE](LICENSE)). It builds on the components below. Every one of them
allows free use, including commercial use, under the license named.

## Bundled in this repository

| Component | Where | License | Source |
|---|---|---|---|
| YuNet face detector (`face_detection_yunet_2026may.onnx`, SHA-256 `ebafce4e3c118d6554634be5c27ab333b4c047a9a8c3faf1d7cf93101c22f0f0`) | `src/SnapStack.Deduplicate/Faces/Models/`, copied with its license to `onnx/` in the build output | MIT, Copyright (c) 2020 Shiqi Yu ([LICENSE-yunet](src/SnapStack.Deduplicate/Faces/Models/LICENSE-yunet)) | [opencv/opencv_zoo @ 26cc381](https://github.com/opencv/opencv_zoo/tree/26cc381e4d2594bb9f47a26eb8fd96c94a13660d/models/face_detection_yunet) |
| Test fixture: NASA portrait of Neil Armstrong | `tests/SnapStack.Deduplicate.Tests/Faces/Fixtures/` | Public domain (work of the US federal government) | [Wikimedia Commons](https://commons.wikimedia.org/wiki/File:Neil_Armstrong_pose.jpg) |

## NuGet packages (restored at build time)

| Package | License |
|---|---|
| [Magick.NET](https://github.com/dlemstra/Magick.NET) (`Magick.NET-Q8-AnyCPU`), including ImageMagick and its native image codecs | Apache-2.0; ImageMagick under the [ImageMagick license](https://imagemagick.org/script/license.php); bundled codecs under their own open-source licenses (for example libheif and libde265 for HEIC under LGPL) |
| [MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet) | Apache-2.0 |
| [ONNX Runtime](https://github.com/microsoft/onnxruntime) (`Microsoft.ML.OnnxRuntime`) | MIT |
| `FaceAiSharp.Models.OpenVino.open-closed-eye-0001`: Intel's [open-closed-eye-0001](https://github.com/openvinotoolkit/open_model_zoo/tree/master/models/public/open-closed-eye-0001) eye-state model. Only the model file is used, not the FaceAiSharp library | Apache-2.0 |
| [Spectre.Console](https://github.com/spectreconsole/spectre.console), Spectre.Console.Cli | MIT |
| Microsoft.EntityFrameworkCore.Sqlite, Microsoft.Data.Sqlite, Microsoft.Extensions.* | MIT |
| [SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw) (pulled in by Microsoft.Data.Sqlite), bundling [SQLite](https://sqlite.org/) | Apache-2.0; SQLite is public domain |
| Test only: xunit, xunit.runner.visualstudio, Microsoft.NET.Test.Sdk, coverlet.collector | Apache-2.0 / MIT |

## Downloaded at runtime, not part of the repository

| Data | License | Used by |
|---|---|---|
| [GeoNames](https://www.geonames.org/) `cities15000.txt` | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/): city names in album folders come from GeoNames | Organize step (optional) |
| Sample photos from [Lorem Picsum](https://picsum.photos/) (Unsplash photos) | [Unsplash License](https://unsplash.com/license) | `samples/run-demo.ps1` only |
