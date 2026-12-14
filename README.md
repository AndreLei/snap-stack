<h1 align="center">SnapStack</h1>

<p align="center">
  <strong>Turn a mountain of phone photos into a sorted, printable shortlist, on your own computer.</strong>
</p>

<p align="center">
  <a href="https://github.com/AndreLei/snap-stack/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/AndreLei/snap-stack/actions/workflows/ci.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-blue.svg"></a>
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4.svg">
  <img alt="Runs offline" src="https://img.shields.io/badge/runs-100%25%20offline-2ea44f.svg">
  <img alt="Built with Claude Code" src="https://img.shields.io/badge/built%20with-Claude%20Code-D97757.svg">
</p>

<p align="center">
  <a href="#why-this-exists">Why</a> ·
  <a href="#built-with-ai">Built with AI</a> ·
  <a href="#what-it-does">What it does</a> ·
  <a href="#quick-start">Quick start</a> ·
  <a href="#how-photos-are-judged">How photos are judged</a> ·
  <a href="#commands">Commands</a> ·
  <a href="#limitations">Limitations</a>
</p>

---

SnapStack is a command-line tool that takes a photo library, such as a Google Photos export with tens of thousands
of pictures, and hands back a folder you can actually make a photo album from:

- every day in its own folder, named by date and place;
- exact copies dropped, and each burst or re-saved copy reduced to its **best shot**, the one where everyone has their eyes open;
- blurry frames, tiny images, **screenshots, memes and app collages** set aside;
- a **highlights** folder with a short list for every day to start from.

Nothing is deleted or modified. Your photos are only read, every decision lands in a reviewable `_rejected` folder, and
everything runs offline on your machine.

> On the real library it was built for, **42,307 photos became 23,597 album candidates and 6,113 highlights.**

## Why this exists

More than ten years of photos lived in Google Photos: 42,307 pictures. The plan was simple: **print photo albums.**

Picking album photos by hand from that turned out to be hopeless. Every moment was there five times as a burst, every
album photo twice because Google Takeout exports it once per album, and in between sat screenshots, memes from group
chats, collages and blurry pocket shots. Google Photos shows all of it but has no way to hand over a cleaned-up,
date-sorted folder that a print service can work with.

So the boring part became a program: throw out what no one would ever print, keep the best shot of every moment,
sort the rest by day and place, and let a person spend their time on the part that matters, which is choosing the
moments.

The design follows from that goal:

- **The human decides.** The tool narrows things down and explains itself; nothing is lost, every reject can be moved back.
- **Private by default.** Your photos never leave the computer. No cloud services, no accounts, no telemetry.
- **Tested on real life.** Every threshold was set by running on the real library and looking at what it did, not by guessing.

## Built with AI

**SnapStack was built through AI-assisted development, and this README says so up front.** Nearly all of the code,
tests and documentation were written by [Claude Code](https://claude.com/claude-code), Anthropic's coding agent,
working in this repository. The author supplied what an AI cannot: the vision, the decisions, and the judgement of
results on a real 42,000-photo library.

The workflow was a loop, repeated for every feature:

```mermaid
flowchart LR
    A["Author sets the goal<br/><i>'keep the shot where nobody blinks'</i>"] --> B["Claude Code designs,<br/>implements and tests it"]
    B --> C["Run on the real<br/>42k-photo library"]
    C --> D["Inspect random samples<br/>of every outcome<br/>(contact sheets, 100% crops)"]
    D --> E{"Better?"}
    E -- "no: findings feed the next attempt" --> B
    E -- yes --> F["Author approves,<br/>docs updated"]
```

A few examples of what that loop caught:

- The first blur filter rejected 19% of the library, mostly good photos: sharp indoor portraits scored barely higher
  than a blurred street scene, because the score depends on the subject as much as on focus. It is now a junk filter
  for black, blank and heavily smeared frames (0.6% rejected).
- The first eye check judged each eye on its own and flagged turned heads and sunglasses as blinks. Now a face only
  counts when the model is confident about both eyes.
- The first face detector's weights turned out to be licensed for non-commercial research only. It was replaced with
  the MIT-licensed YuNet before publishing, and re-validated on the same photos.

What this means for you:

- The code follows the conventions in [`CLAUDE.md`](CLAUDE.md) (which also guides the AI) and has 224 automated tests that run on Windows and Linux.
- The heuristics were validated on **one** real library. They will need tuning for yours; see [Re-running and tuning](#re-running-and-tuning).
- [`docs/plan.md`](docs/plan.md) records every design decision, the evidence behind it, and the known gaps;
  [`docs/history/`](docs/history/) keeps the original implementation plans the agent worked from.

## What it does

```mermaid
flowchart LR
    IN[("Your photos<br/>(read-only)")] --> I["<b>Import</b><br/>scan, hash,<br/>read dates, GPS, views"]
    I --> O["<b>Organize</b><br/>album folder<br/>by day and place"]
    O --> D["<b>Deduplicate</b><br/>group copies and bursts,<br/>pick the best shot"]
    D --> E["<b>Export</b><br/>album, highlights,<br/>_rejected"]
    E --> OUT[("Album folder")]
    DB[("SQLite<br/>state")] -.-> I & O & D & E
```

| | |
|---|---|
| **Exact copies** | Same file content (SHA-256), as Takeout produces for every photo that is also in an album. |
| **Re-saved and edited copies** | A perceptual hash finds the same picture even when it was resized, recompressed by a chat app or shared years later. |
| **Bursts and retakes** | Similar shots taken within an hour (more leeway within 10 seconds) form a group; one shot is kept. |
| **Best shot** | Within a group: not blurry, highest resolution, most faces with eyes clearly open, then sharpest. Faces are found with YuNet and eyes judged with an open/closed-eye model, both via ONNX Runtime. |
| **Junk filters** | Black, blank and heavily smeared frames; images too small to print; screenshots, memes saved from Facebook and Messenger, and app collages (recognized by file name). |
| **Album folders** | `2024/2024-03-15 Barcelona`: city names from offline reverse geocoding with GeoNames; file names start with the capture time so folders read in order. |
| **Highlights** | Per day about √n photos (1 of 1, 5 of 25, 10 of 100): the ones you opened most often in Google Photos, then open eyes, then sharpness. |
| **Safe re-runs** | An interrupted run continues where it stopped. Thresholds can be changed later without analyzing the photos again; only files whose outcome changed are moved. |

### Which libraries it works with

| Source | Support |
|---|---|
| **Google Photos** (Google Takeout export) | Best. Dates, GPS and view counts come from Takeout's JSON sidecar files, which are matched despite Takeout's naming quirks and even when they sit in a different archive part than the photo. |
| **Any other folder of photos** (phone backup, camera card, iCloud or OneDrive export) | Works. Dates and GPS come from the photos' own EXIF data. Without view counts, highlights are ranked by open eyes and sharpness. |

Formats: JPEG, PNG, HEIC/HEIF, WebP, BMP, TIFF, GIF. Videos and RAW files are skipped.

## Quick start

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). SnapStack is tested on Windows and Linux;
macOS should work (every dependency supports it) but is not tested yet.

```bash
git clone https://github.com/AndreLei/snap-stack.git
cd snap-stack
```

**1. Try the demo.** It builds a 16-photo library with every case the pipeline handles (bursts, chat-app copies,
blurry shots, a screenshot, album duplicates) out of freely licensed sample photos, and runs the whole pipeline on it:

```bash
pwsh samples/run-demo.ps1     # macOS and Linux (PowerShell 7)
.\samples\run-demo.ps1        # Windows PowerShell
```

The result is in `samples/demo-output`.

**2. Get place names (optional).** Download [`cities15000.zip`](https://download.geonames.org/export/dump/cities15000.zip)
from GeoNames and unzip `cities15000.txt` into `data/geonames/`. The demo does this for you. Without it, day folders
carry only a date.

**3. Run it on your photos.** Put them in the `input` folder of the repository (for Google Takeout: extract every
archive part there, side by side), then:

```bash
dotnet run --project src/SnapStack.CLI -c Release -- run --link
```

Every run gets its own folder, `runs/<date_time>/`, with the `album`, the database and a log. Use `--input`,
`--output` and `--db` to put things elsewhere.

> [!WARNING]
> `--link` creates hard links instead of copies: the album takes **no extra disk space**, but each album file *is* the
> original under a second name. Deleting or moving album files is safe; editing one in place can change the original.
> Leave out `--link` to get independent copies.

## What you get

```
album/
├── 2024/
│   ├── 2024-03-15 Barcelona/
│   │   ├── 20240315_090000_IMG_0001.jpg      album candidates, in the order they were taken
│   │   └── 20240315_093000_IMG_0004.jpg
│   └── 2024-06-01 Ljubljana/
├── Undated/                                   no capture date found
├── _highlights/2024/2024-03-15 Barcelona/     a short list per day to start the album from
└── _rejected/
    ├── similar/2024/2024-03-15 Barcelona/     lost to a better shot of the same moment
    ├── blurry/...                             black, blank or heavily smeared
    ├── small/...                              too few pixels to print
    ├── screenshots/...                        phone screenshots
    ├── collages/...                           collages made by apps from photos that are in the album anyway
    └── social/...                             images saved from Facebook or Messenger (mostly memes)
```

Rejects mirror the album's folder structure, so a wrongly rejected photo is easy to find and move back. Byte-identical
copies are not written at all. `_highlights` is rebuilt on every export, so do your picking in your print app or a
copy, not inside that folder.

### Results on the library it was built for

| | Photos | Share |
|---|---:|---:|
| Input (42 Takeout archives, 163 GB, 2013–2026) | 42,307 | 100% |
| **Album candidates** | **23,597** | **56%** |
| **Highlights** (subset of the album) | **6,113** | 14% |
| Similar to a better shot | 16,928 | 40% |
| Screenshots | 444 | 1.0% |
| Saved from social media | 357 | 0.8% |
| Exact copies (not written) | 306 | 0.7% |
| App collages | 275 | 0.7% |
| Blurry | 261 | 0.6% |
| Too small to print | 139 | 0.3% |

A first run took 45 minutes on a 16-core desktop. About half of that is the one-time face check of the roughly
26,000 photos that have look-alikes; before the face check existed, the same run took 16 minutes. Re-grouping and re-exporting with different thresholds takes a
minute or two.

## How photos are judged

| Outcome | Rule |
|---|---|
| **Exact copy** | Same SHA-256 as a better-ranked photo. Not written. |
| **Similar** | Same moment as a better shot: nearly the same perceptual hash anywhere in the library with the same aspect ratio (a re-saved or edited copy, whatever its date), or a similar hash within one hour, with more leeway within 10 seconds (a burst or retake). The kept shot passes the blur filter, then has the highest resolution, then the most faces with both eyes clearly open (minus faces with both eyes clearly closed), then the highest sharpness, then the largest file. |
| **Screenshot, collage, social** | By file name: names starting with `Screenshot`, `FunPic_`, `inCollage_`, `FB_IMG_` or `Messenger_creation_`, or containing `-COLLAGE`. Photos people sent you through Messenger (`received_…`) are real moments and stay. |
| **Too small** | Longer side under `--min-long-edge` (default 900 px, enough for a 9×13 cm print). |
| **Blurry** | Sharpness score under `--min-sharpness` (default 8). A junk filter for black, blank and heavily smeared frames. Mild blur is not caught: the score depends on the subject as much as on focus. |

> [!NOTE]
> The defaults were set by judging random samples of each outcome on one real library. Look through `_rejected` after
> your first run and adjust; nothing is ever lost.

## Commands

`snap-stack` below stands for `dotnet run --project src/SnapStack.CLI -c Release --`.

| Command | Does |
|---|---|
| `run [--input <dir>] [--output <dir>] [--link]` | All four steps below in order. Also takes the options of the steps. |
| `import --input <dir>` | Finds image files, reads Takeout sidecars and EXIF, hashes the files. |
| `organize [--geonames <file>] [--strategy date\|country-city]` | Assigns each photo its album folder and file name. |
| `deduplicate [--threshold 10] [--min-sharpness 8]` | Computes perceptual hash and sharpness, groups look-alikes, checks faces in groups, picks the best shot (never one below the blur cutoff when a sharper one exists). |
| `export --output <dir> [--min-sharpness 8] [--min-long-edge 900] [--link]` | Writes the album, `_highlights` and `_rejected`. |
| `status` | Counts per step and outcome. |

Every command takes `--db <file>`. For `run` without `--output` it defaults to the new run folder; otherwise
(including `run --output <dir>` without `--db`) it is `snapstack.db` in the current folder. All commands except `status` also take `--parallel <n>`
(default: all cores) and `--verbose`. Per-photo warnings go to a `.log` file next to the database.

### Re-running and tuning

`run` on its own starts a fresh run folder every time. To continue an interrupted run, or to add photos that
arrived later, point it at the existing run; photos already processed are skipped, and new ones are compared against
everything already there:

```bash
snap-stack run --output runs/<run>/album --db runs/<run>/snapstack.db --link
```

Thresholds can be changed without analyzing the photos again. Give `deduplicate` and `export` the same
`--min-sharpness`, so a group's best shot is never one that export then sets aside as blurry:

```bash
snap-stack deduplicate --db runs/<run>/snapstack.db --threshold 8 --min-sharpness 15
snap-stack export --db runs/<run>/snapstack.db --output runs/<run>/album --min-sharpness 15
```

Export only touches a photo whose outcome changed, so a file you delete from the album stays deleted (and stays out
of `_highlights`). Exporting into a new, empty folder writes everything. Keep one output folder per database:
after exporting to a second folder, the database describes that one, and going back to the first leaves it partly
out of date.

The output folder may sit inside the photo folder: it is marked with a `.snapstack-output` file, and import skips any
folder that has one. Export refuses an output folder that contains photos of the library itself.

## Privacy

- Photos are opened read-only. Nothing is renamed, moved or deleted in your library.
- The program makes no network connections. Place names come from a GeoNames file on disk. Only the demo script
  downloads anything: sample photos and the GeoNames file.
- All state is a SQLite database (`snapstack.db` with its `-wal` and `-shm` files) and a `.log` file: in the run
  folder for `run`, otherwise wherever `--db` points. Delete them and the output folder, and nothing is left behind.

## Limitations

- **Mild blur is not detected**, only heavy blur and blank frames.
- **"Closed eyes" mostly catches sunglasses and people looking down.** Within a burst that still favours the shot
  looking at the camera; smiles and expressions are not judged.
- **Look-alike series collapse:** a run of scans, slides or documents photographed one after another
  can end up with few keepers. The rest are in `_rejected/similar`.
- **Screenshots and memes are recognized by file name only.** One saved under a camera-like name stays in the album.
- **Highlights do not spread across a day yet:** three shots of one scene can win over a different moment.
- **No database migrations yet:** after an update that changes the data model, delete old `.db` files and run again.

The full list, with the evidence behind each design decision, is in [`docs/plan.md`](docs/plan.md).

## Project layout

```
src/
  SnapStack.CLI/          commands, progress display, logging
  SnapStack.Core/         PhotoRecord, options, pipeline abstractions, parallel batch runner
  SnapStack.Data/         EF Core context and repository (SQLite)
  SnapStack.Import/       file scan, Takeout sidecar matching, EXIF, hashing
  SnapStack.Organize/     reverse geocoding, album folder strategies
  SnapStack.Deduplicate/  perceptual hash, sharpness, face and eye analysis, grouping
  SnapStack.Export/       outcome rules, highlights, copying and hard links
tests/                    one test project per layer (224 tests)
samples/                  demo library generator and run-demo.ps1
docs/plan.md              design, decisions and known gaps
```

## Contributing

Issues and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md): changes to a heuristic should come with
evidence from real photos, and **please never attach your own photos** to an issue. Security problems go through private
reporting instead of an issue; see [SECURITY.md](SECURITY.md).

## License and credits

SnapStack is released under the [MIT License](LICENSE). It stands on the shoulders of
[Magick.NET](https://github.com/dlemstra/Magick.NET), [MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet),
[ONNX Runtime](https://github.com/microsoft/onnxruntime), [Spectre.Console](https://github.com/spectreconsole/spectre.console),
the [YuNet](https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet) face detector, Intel's
[open-closed-eye-0001](https://github.com/openvinotoolkit/open_model_zoo/tree/master/models/public/open-closed-eye-0001)
model and [GeoNames](https://www.geonames.org/) (CC BY 4.0). Full list and licenses: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
