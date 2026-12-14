# SnapStack - Design and Current State

> **Status:** Working. Import, Organize, Deduplicate and Export have run on a complete real Takeout export (42 archives, 42,307 photos) and every outcome was proofed by random samples.
> **Created:** 2026-04-15, last revised 2026-12-14
> **Stack:** .NET 10 (C#), SQLite (EF Core), Magick.NET, MetadataExtractor, ONNX Runtime, Spectre.Console. Tested on Windows and Linux (CI); macOS is expected to work but untested.

## Goal

Take a photo library, typically a Google Takeout export of tens of thousands of photos, and produce a smaller, sorted collection of printable candidates for a photo album: every day in its own folder, duplicates and near-duplicates reduced to their best shot, blurry, too-small and non-photo images set aside, and a short list of highlights per day. A person then picks the album photos from what is left.

**Input:** any folder of photos; an extracted Google Takeout export adds sidecar metadata (dates, GPS, view counts). Only read, never modified.
**Output:** a folder of album candidates, `_highlights`, a `_rejected` folder for review, and a SQLite database with the state of every photo.

## Design Decisions

| Decision | Choice | Rationale |
|----------|--------|-----------|
| Photo source | Local files: a Google Takeout export or any photo folder | Fast local reads, no API rate limits, photos never leave the machine |
| Interface | CLI | The work is in the pipeline; a UI can come later |
| Album folders | Date first: `2024/2024-03-15 Barcelona` | A trip stays together and photos without GPS sit next to the ones that have it. Location first (`ES/Barcelona/2024-03-15`) is still available as `--strategy country-city` |
| File names | Capture time in front: `20240315_090000_IMG_0001.jpg` | A folder reads in the order things happened, whichever device took the photo |
| Metadata priority | JSON sidecar first, EXIF fills gaps, field by field | The sidecar has what Google knows; EXIF covers what it lacks |
| Duplicate detection | SHA-256, then 64-bit difference hash | Exact copies are certain; the hash catches re-saves and bursts |
| Blur detection | Detail energy in the most detailed image tiles, weakest of four directions; used as a junk filter only | Catches black, blank and heavily smeared frames. The score depends on the subject as much as on focus, so mild blur cannot be told from a sharp photo of smooth surfaces; four other metrics tried on labelled real photos did no better |
| Rejects | Copied to `_rejected/<reason>/`, never dropped | Thresholds are estimates; every decision stays reviewable and reversible |
| Image library | Magick.NET only | Reads HEIC; ImageSharp was removed (license-key enforcement from 3.2, open advisories in 3.1) |
| Metadata store | SQLite, schema via `EnsureCreated` | No setup; no migrations yet, so a schema change means deleting the database |
| Face models | YuNet (OpenCV Zoo, MIT) for faces and eye positions, OpenVINO open-closed-eye-0001 (Apache-2.0) for eye state, both through ONNX Runtime | Free for any use. The first detector, InsightFace SCRFD, was replaced because its weights are licensed for non-commercial research only |
| Scale | 100,000 photos on one machine | Parallel per-photo work, single batching writer, resumable steps |

## Solution Structure

```
src/
  SnapStack.CLI/          commands, composition root, progress display, file logging
  SnapStack.Core/         PhotoRecord, options, IPipelineStep, ParallelBatchRunner
  SnapStack.Data/         EF Core context and PhotoRepository
  SnapStack.Import/       file scan, Takeout sidecar matching, EXIF, SHA-256
  SnapStack.Organize/     reverse geocoding, album folder strategies, output paths
  SnapStack.Deduplicate/  image analysis (hash + sharpness), face and eye analysis, duplicate grouping
  SnapStack.Export/       outcome rules, highlights, copying and hard links
tests/                    one test project per layer
samples/                  demo library generator and run-demo.ps1
input/                    photos to process (git-ignored)
runs/                     one folder per `run` (git-ignored)
```

Each layer implements `IPipelineStep`; the CLI wires them with dependency injection. A step picks up photos by `Status` (Imported → Organized → Deduplicated → Exported), saves in batches, and can be interrupted and re-run.

## Layers

### Import

- Recursively finds jpg, png, heic/heif, webp, bmp, tiff, gif. Videos are ignored.
- Skips files whose path is already in the database, so later exports can be added to the same folder.
- Finds the Takeout sidecar despite its naming variants: `.json`, `.supplemental-metadata.json`, names truncated around 51 characters, `(1)` suffixes, `-edited` copies sharing the original's sidecar. When archive parts are extracted side by side, the same album folder of every part is searched, never outside the import folder.
- Stores the local capture time (EXIF), which drives album dates and burst windows; without it the sidecar's UTC time stands in.
- Stores exact copies as separate rows; Deduplicate groups them.
- Stores the sidecar's `imageViews` (how often the photo was opened in Google Photos) for the highlights. Favourites are not used: only 5 of 42,307 photos were marked.

### Organize

- Reverse geocodes GPS coordinates against GeoNames `cities15000.txt` (nearest city, offline). City districts (feature code PPLX) are skipped so central Barcelona is "Barcelona", not "Eixample".
- `DateGroupingStrategy` (default): `yyyy/yyyy-MM-dd City`, the city being the most common one among that day's photos; `Undated` for photos without a date.
- `CountryCityGroupingStrategy`: `ES/Barcelona/2024-03-15`, with `Unknown Location`, `Unknown Date` and `Unsorted` fallbacks.
- Only computes `OutputPath`; no files are touched. Name collisions get ` (2)`, ` (3)`.

### Deduplicate

One decode per photo at 1024 px or less (JPEG shrink-on-load, orientation applied) yields:

- **Perceptual hash:** the image averaged to 9x8 cells, one bit per horizontally adjacent pair.
- **Sharpness:** second-derivative energy along four directions per tile of an 8x8 grid; over the six most detailed tiles, the mean energy of the weakest direction.

Groups are rebuilt from scratch on every run from three kinds of links:

1. **Exact:** same SHA-256.
2. **Re-save:** hash distance of at most 4 and the same aspect ratio (2% tolerance), between photos taken more than an hour apart or undated (closer ones are left to the burst rule, which does not chain). Covers messenger and edited copies whose date differs or is missing. Hashes without structure (blank frames, paper, screens: fewer than 12 bit changes along their rows) are left out, because they match each other whatever the photos show.
3. **Burst:** hash distance of at most `--threshold` (default 10) within one hour, or 1.6 times that (16) within 10 seconds, anchored on the first photo of the group so a slowly changing series does not chain together. Times are compared on the local clock, which nearly every camera photo has in EXIF; the UTC time needs a sidecar that many photos lack. A hash without structure only counts within the 10 seconds.

Within a group the preferred photo is one that passes the blur cutoff (otherwise the group would have nothing in the album while a sharp shot of the same moment sits in `_rejected/similar`), then has the highest resolution, then the most faces with open eyes net of faces with closed eyes, then the highest sharpness, then the largest file. Byte-identical copies of a better-ranked photo are marked Exact, the other members Similar.

**Faces** are checked only in groups holding different files, once per distinct file (about 26k of 42k photos, roughly half an hour once; the counts are stored): a second decode at 1600 px, YuNet finds faces and eye positions at 960 px with a confidence cutoff of 0.6, OpenVINO open-closed-eye-0001 judges each eye from a 32 px patch levelled with the eye line. On 400 real photos, OpenCV's default cutoff of 0.9 missed faces in 28% of the photos that had them; at 0.6 and 960 px YuNet finds about as many faces as the larger SCRFD model did, and 61% get a clear open/closed verdict (58% at 640 px). Faces narrower than half the largest face (bystanders) and eyes under 16 px are ignored. A face counts as open when both eyes are at least 90% likely open, as closed when both are at most 10%; anything between (a turned head with one hidden eye, a squint, a glance down) counts as neither, so near-identical shots fall through to sharpness instead of trading places on noise. In samples, "clearly closed" was mostly sunglasses and people looking down, and only sometimes a true blink. The YuNet model is checked into `src/SnapStack.Deduplicate/Faces/Models/` with its license; the eye model comes from the `FaceAiSharp.Models.OpenVino.open-closed-eye-0001` NuGet package (model file only).

### Export

Decides per photo, in this order: exact copy (not copied), similar (`_rejected/similar`), not a camera photo by file name (`_rejected/screenshots`, `collages`, `social`; on the real library these names matched only screenshots, memes and app collages, while Messenger's `received_` photos are real moments and stay), longer side under `--min-long-edge` (default 900, `_rejected/small`), sharpness under `--min-sharpness` (default 8, `_rejected/blurry`), otherwise kept in its album folder. Unknown size or sharpness never rejects a photo.

Every run decides all photos again and moves only the files whose outcome changed (into a folder without the `.snapstack-output` marker everything is placed, since the stored outcomes describe another folder), so thresholds can be tuned after the fact and files the user deleted from the output stay deleted. Files are written under a temporary name and renamed into place. `--link` creates hard links instead of copies (`CreateHardLinkW` on Windows, `link(2)` on Linux and macOS).

`_highlights/` is rebuilt from the kept photos on every run: per album folder the ceiling of the square root of its photo count, ranked by Google Photos views, then open-eyed faces, then sharpness. Views are compared within a day, so old photos with years of views do not crowd out recent ones.

The output folder gets a `.snapstack-output` marker; Import skips any folder containing one, so an output folder inside the library is never imported. Export refuses an output folder that contains library photos, since the marker would hide the library from Import and export's renames and deletes would happen among the originals.

## Known gaps

- **Mild blur is not detected.** Soft and motion-blurred photos that still hold some contrast are kept.
- **"Closed eyes" mostly means sunglasses or looking down.** Within a burst that still favours the shot looking at the camera, but true blinks are a minority of what the eye model catches. Smiles and expressions are not judged.
- **Series that look alike collapse.** Scans, slides, documents, or near-identical portraits taken one after another against the same background end up with few keepers (one real series: 14 of 52 kept). The rest are in `_rejected/similar`.
- **Highlights do not spread across a day:** three near-identical shots of one scene can all win over a different moment of the same day.
- **Screenshots, memes and collages are recognized by file name only.** Ones saved under other names (a meme forwarded through WhatsApp, a screenshot from another app) stay in the album.
- **`deduplicate` and `export` must get the same `--min-sharpness`**, or a group's keeper can still be set aside as blurry; `run` passes one value to both.
- **One output folder per database:** the stored outcomes describe the last folder exported to. Exporting to a new folder writes everything, but going back to an earlier folder afterwards leaves it partly out of date.
- **Thresholds rest on one library** (42,307 phone photos, 2013–2026).
- **HEIC has never been decoded in a test** (Magick.NET cannot write HEIC fixtures).
- **Missing metadata is normal.** Sidecars are spread over the archive parts; until all parts are present most photos have none, and without GPS a day folder carries no place name. `Archive` album photos are imported like any others; videos are ignored.
- **Late-evening photos** whose only date is the sidecar's UTC time can land in the neighbouring day's folder; there is no timezone lookup.
- **Flat images** (black frames, blank screenshots) hash alike and can be grouped as similar to each other. They also score as blurry, so they are rejected either way.
- **Re-save links are transitive** across dates: the same view photographed on different days with nearly identical hashes joins into one group (seen with screenshots of the same screen).
- **Incremental imports and day folders:** the day's city is chosen from the batch being organized, so photos of an already organized day imported later can land in a second folder for that day.
- **Regrouping is not one transaction:** a crash while Deduplicate saves leaves old and new groups mixed until Deduplicate runs again.
- **No migrations:** a `PhotoRecord` change means deleting the database and running again.
- **Not built from the original plan:** `--move` and `--dry-run` export modes, `_report.json`, EXIF rewriting on export.

## Later, if needed

- Contact-sheet or HTML report of duplicate groups and rejects for faster review.
- Document detection, and screenshot detection beyond file names.
- Highlights spread over the moments of a day.
- Video and RAW support.
- Image enhancement (upscaling, low-light) of the kept photos.
- UI for reviewing and picking.
