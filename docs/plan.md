# SnapStack - Photo Organization & Enhancement Pipeline

> **Status:** Design phase
> **Created:** 2026-04-15
> **Stack:** .NET (C#), SQLite, ONNX Runtime, ImageSharp

## Overview

SnapStack is a CLI tool that takes a Google Takeout photo export, organizes photos into albums by date and location, detects and merges duplicates, and enhances images using ML-based processing.

**Input:** Google Takeout extracted folder (photos + JSON sidecar metadata)
**Output:** Organized folder structure with enhanced, deduplicated photos

## Design Decisions

| Decision | Choice | Rationale |
|----------|--------|-----------|
| Photo source | Google Takeout (local files) | Fast local reads, no API rate limits |
| Interface | CLI (no UI for now) | Focus on processing pipeline, UI can be added later |
| Location grouping | Country / City | Simple start, strategy is pluggable for finer granularity later |
| Metadata priority | JSON sidecar first, EXIF fallback | Takeout JSON is most reliable; EXIF covers non-Takeout sources |
| Enhancement | ML-based (ONNX), algorithmic fallback | Best results from ML; ImageSharp fallback if no model available |
| Duplicate detection | Hash + perceptual similarity | Catches exact dupes, near-dupes, and burst/similar shots |
| Architecture | Layered pipeline, independently runnable steps | Each layer can be run, tested, and developed separately |
| Metadata store | SQLite | Lightweight, no setup, tracks photo state across re-runs |
| Scale | ~20K photos, powerful machine | Can leverage GPU acceleration and aggressive parallelism |

## Solution Structure

```
snap-stack/
├── src/
│   ├── SnapStack.CLI/              # Console app entry point, command routing
│   ├── SnapStack.Core/             # Shared models, interfaces, pipeline engine
│   ├── SnapStack.Data/             # SQLite context, repositories
│   ├── SnapStack.Import/           # Takeout ingestion (JSON + EXIF parsing)
│   ├── SnapStack.Organize/         # Date + location grouping into albums
│   ├── SnapStack.Deduplicate/      # Perceptual hashing, similarity scoring
│   ├── SnapStack.Enhance/          # ML-based image enhancement (ONNX)
│   └── SnapStack.Export/           # Output organized folder structure
└── tests/
    ├── SnapStack.Import.Tests/
    ├── SnapStack.Organize.Tests/
    ├── SnapStack.Deduplicate.Tests/
    └── SnapStack.Enhance.Tests/
```

Each layer is a separate class library implementing `IPipelineStep`. The CLI wires them via dependency injection.

## Key Libraries

| Library | Purpose |
|---------|---------|
| MetadataExtractor | Read EXIF metadata from images |
| System.Text.Json | Parse Takeout JSON sidecar files |
| SixLabors.ImageSharp | Image manipulation, algorithmic enhancement fallback |
| Microsoft.ML.OnnxRuntime | Run ML models for enhancement and similarity |
| Microsoft.Data.Sqlite | SQLite database access |
| Spectre.Console | Rich CLI output, progress bars, command routing |

## Core Model

### PhotoRecord (SQLite)

| Field | Type | Source |
|-------|------|--------|
| Id | GUID | Generated |
| OriginalPath | string | File system |
| FileName | string | File system |
| DateTaken | DateTime? | JSON sidecar, EXIF fallback |
| Latitude | double? | JSON sidecar, EXIF fallback |
| Longitude | double? | JSON sidecar, EXIF fallback |
| Country | string? | Reverse geocoded |
| City | string? | Reverse geocoded |
| FileHash | string | SHA256 of file bytes |
| PerceptualHash | string? | Computed during dedup |
| DuplicateGroupId | GUID? | Set during dedup |
| IsPreferred | bool | Best photo in duplicate group |
| EnhancementStatus | enum | None / Pending / Completed / Failed |
| OutputPath | string? | Final organized path |
| Status | enum | Imported / Organized / Deduplicated / Enhanced / Exported |

### Pipeline Interface

```csharp
public interface IPipelineStep
{
    string Name { get; }
    Task ExecuteAsync(PipelineContext context, CancellationToken ct);
}
```

`PipelineContext` holds config (input/output dirs, options) and provides access to the database. The engine runs steps in sequence, with progress reporting via Spectre.Console. Each step only processes photos at the appropriate `Status`, so re-runs skip already-processed items.

## Layer Details

### Layer 1: Import

- Recursively scans input directory for image files (jpg, png, heic, webp, etc.)
- For each image, looks for a matching `.json` sidecar file (Takeout naming: `photo.jpg.json` or `photo.json`)
- Parses JSON sidecar for timestamp, GPS coordinates, description
- Falls back to EXIF via MetadataExtractor if JSON is missing or incomplete
- Computes SHA256 file hash for exact duplicate detection
- Inserts `PhotoRecord` with `Status = Imported`
- Skips files already in the DB (by original path + file hash)
- **Reverse geocoding:** Uses an offline reverse geocoder (local GeoNames dataset) to convert lat/long to country/city. No network dependency for bulk processing.

### Layer 2: Organize

- Reads all photos with `Status = Imported`
- Groups by Country / City / Date using a pluggable strategy
- Output structure: `{Country}/{City}/{YYYY-MM-DD}/photo.jpg`
- `Unknown Location/{YYYY-MM-DD}/` for photos without GPS data
- `{Country}/{City}/Unknown Date/` for photos without timestamps
- `Unsorted/` for photos missing both

**Grouping is pluggable:**

```csharp
public interface IGroupingStrategy
{
    string GetAlbumPath(PhotoRecord photo);
}
```

Default: `CountryCityGroupingStrategy`. Swap in proximity-based or landmark-level strategies later without touching other code.

This layer only computes and stores `OutputPath` on the `PhotoRecord`. It does NOT copy/move files (that's Export). Keeps organize fast and non-destructive.

Updates status to `Organized`.

### Layer 3: Deduplicate

**Two-pass approach:**

**Pass 1 - Exact duplicates:**
- Group photos by SHA256 `FileHash` (already computed at import)
- Same hash = identical file regardless of filename
- Fast, zero false positives

**Pass 2 - Near-duplicates & similar shots:**
- Compute perceptual hashes (pHash / difference hash) using ImageSharp
- Compare using Hamming distance; photos below configurable threshold are "similar"
- **Blocking strategy** to avoid O(n^2): only compare photos within the same time window (+/-1 hour) and same location cluster
- Catches burst shots, re-saves, different compressions

**Duplicate group resolution:**
- Each group gets a `DuplicateGroupId`
- Auto-select preferred photo: highest resolution, largest file size, earliest filename
- `IsPreferred = true` on winner; others flagged but not deleted
- User can review duplicate groups via CLI report or JSON output

Updates status to `Deduplicated`.

### Layer 4: Enhance

**Architecture:**

```csharp
public interface IImageEnhancer
{
    string Name { get; }
    Task<EnhanceResult> EnhanceAsync(string inputPath, string outputPath, CancellationToken ct);
}
```

- Only processes preferred photos (`IsPreferred = true`)
- Runs enhancers in sequence; saves enhanced version alongside original (never overwrites source)
- Naming: `photo_enhanced.jpg` (configurable)

**ML approach:**
- ONNX Runtime for pre-trained models
- Candidates: Real-ESRGAN (upscaling/enhancement), Zero-DCE (low-light), general tone correction models
- Models stored in `models/` directory, downloaded on first run or bundled
- Start with a single general-purpose model, add specialized ones later

**Fallback (no ML model available):**
- ImageSharp algorithmic corrections: auto white balance, histogram equalization, basic sharpening

Updates `EnhancementStatus` and `Status = Enhanced`.

### Layer 5: Export

- Exports preferred photos (non-duplicates) to organized folder structure
- Uses enhanced version if available, otherwise original
- Preserves original EXIF metadata in exported files
- Generates summary report (`_report.json`): total photos, albums created, duplicates found, photos enhanced

**Export modes (CLI flags):**
- `--copy` (default) - copies files, source untouched
- `--move` - moves files, frees disk space (destructive)
- `--dry-run` - prints plan without touching anything

**Output example:**
```
output/
├── Spain/
│   └── Barcelona/
│       ├── 2024-03-15/
│       │   ├── IMG_001_enhanced.jpg
│       │   └── IMG_002_enhanced.jpg
│       └── 2024-03-16/
│           └── IMG_003.jpg
├── Unknown Location/
│   └── 2024-04-01/
│       └── IMG_050.jpg
└── _report.json
```

Updates status to `Exported`.

## CLI Commands

```
snap-stack import --input <takeout-folder> [--db <path>]
snap-stack organize [--strategy country-city] [--db <path>]
snap-stack deduplicate [--threshold 0.9] [--db <path>]
snap-stack enhance [--model <name>] [--fallback-algorithmic] [--db <path>]
snap-stack export --output <folder> [--copy|--move|--dry-run] [--db <path>]
snap-stack run --input <takeout-folder> --output <folder>   # full pipeline
snap-stack status [--db <path>]                              # show progress summary
```

**Global options:**
- `--db` defaults to `snapstack.db` in current directory
- `--verbose` for detailed logging
- `--parallel <n>` to control concurrency (defaults to CPU count)

Each command shows a Spectre.Console progress bar with photo count and ETA.

## Implementation Phases

### Phase 1: Foundation
- [ ] Solution scaffolding and project structure
- [ ] Core models, interfaces, pipeline engine
- [ ] SQLite schema and data layer
- [ ] CLI command routing with Spectre.Console

### Phase 2: Import
- [ ] Google Takeout folder scanner
- [ ] JSON sidecar parser
- [ ] EXIF metadata reader (MetadataExtractor)
- [ ] SHA256 file hashing
- [ ] Offline reverse geocoding (GeoNames)

### Phase 3: Organize
- [ ] IGroupingStrategy interface
- [ ] CountryCityGroupingStrategy implementation
- [ ] OutputPath computation
- [ ] Handle missing metadata edge cases

### Phase 4: Deduplicate
- [ ] Exact duplicate detection (SHA256 grouping)
- [ ] Perceptual hash computation
- [ ] Similarity comparison with blocking strategy
- [ ] Duplicate group resolution (prefer best quality)
- [ ] Duplicate review report

### Phase 5: Enhance
- [ ] IImageEnhancer interface
- [ ] ONNX Runtime integration
- [ ] Research and integrate best open-source enhancement model
- [ ] ImageSharp algorithmic fallback
- [ ] Enhanced file output alongside originals

### Phase 6: Export
- [ ] File copy/move to organized structure
- [ ] EXIF preservation
- [ ] Summary report generation
- [ ] Dry-run mode

### Future Considerations
- UI layer (web-based album viewer)
- Google Photos API integration (direct pull without Takeout)
- More granular location grouping (landmarks, proximity clusters)
- Additional ML models (specialized enhancers)
- Face detection / people-based albums
- Video file support
