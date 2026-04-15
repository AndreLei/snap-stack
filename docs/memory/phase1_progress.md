---
name: Phase 1 implementation progress
description: Phase 1 (Foundation + Import) is complete — 27 tests passing, CLI working end-to-end
type: project
---

Phase 1 (Foundation + Import) is fully implemented and verified. 27 tests passing, CLI smoke-tested.

**Why:** Establishes the core scaffolding and working import pipeline before building Organize/Deduplicate/Enhance/Export layers.

**How to apply:** When resuming, start Phase 2 (Organize + Deduplicate). Plan is at `docs/plans/phase-1-foundation-and-import.md`. Phase 2 plan has not been written yet — needs writing-plans skill first.

## What's built

- `src/SnapStack.Core/` — PhotoRecord, PhotoStatus, EnhancementStatus, IPipelineStep, PipelineContext, PipelineEngine, SnapStackOptions
- `src/SnapStack.Data/` — SnapStackDbContext (EF Core SQLite), PhotoRepository, IPhotoRepository
- `src/SnapStack.Import/` — ImportStep, TakeoutJsonReader, ExifMetadataReader, FileHasher, GeoNamesGeocoder
- `src/SnapStack.CLI/` — Program.cs, ImportCommand, StatusCommand (Spectre.Console)
- `src/SnapStack.Organize/`, `src/SnapStack.Deduplicate/`, `src/SnapStack.Enhance/`, `src/SnapStack.Export/` — scaffolded, empty
- `tests/` — 27 tests (Core: 4, Data: 7, Import: 16)

## Key design decisions locked in

- `PhotoRecord` is a plain `class` (not `record class`) — EF Core tracking conflict
- `FileHash` index is UNIQUE in the schema
- Composite indexes: `(DuplicateGroupId, IsPreferred)` and `(Status, DateTaken)`
- Tests run on real SQLite in-memory (`DataSource=:memory:`), not EF InMemory provider
- `GetCountByStatusAsync` uses server-side GROUP BY
- `ExifMetadataReader` catches both `ImageProcessingException` and `IOException`
- Reverse geocoding NOT done in ImportStep — deferred to Organize layer
- Metadata priority: TakeoutJsonReader first, ExifMetadataReader fallback

## GeoNames data

The `data/geonames/` directory is empty — the `cities15000.txt` file must be downloaded from GeoNames.org before the Organize layer can geocode. This needs to be wired up in Phase 2.

## Phase 2 scope (not started)

Per `docs/plan.md`:
- Organize layer: IGroupingStrategy, CountryCityGroupingStrategy, OutputPath computation
- Deduplicate layer: perceptual hashing, similarity scoring, blocking strategy, group resolution
- New CLI commands: `organize`, `deduplicate`
