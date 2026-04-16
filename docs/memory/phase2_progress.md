---
name: Phase 2 implementation progress
description: Phase 2 (Organize + Deduplicate) in progress — Tasks 1-7 complete, Task 8 next
type: project
---

Phase 2 (Organize + Deduplicate) is being implemented via subagent-driven development on branch `feature/phase2-organize-deduplicate` in worktree `.worktrees/phase2-organize-deduplicate`.

Plan file: `docs/superpowers/plans/2026-04-16-phase2-organize-deduplicate.md`

**Why:** Extends the import pipeline with album organization (Country/City/Date) and duplicate detection (SHA256 + perceptual hash).

**How to apply:** When resuming, check this file for current status. Use subagent-driven-development skill to continue from Task 8. Worktree already exists at `.worktrees/phase2-organize-deduplicate`.

## Completed tasks (1-7)

- **Task 1** ✅ `UpdateRangeAsync` added to `IPhotoRepository` + `PhotoRepository` (with test)
- **Task 2** ✅ Geocoding moved: `IReverseGeocoder` → Core, `GeoNamesGeocoder` + `GeoNameEntry` → Organize
- **Task 3** ✅ `SnapStack.Organize.Tests` project created, `GeoNamesGeocoderTests` (3 tests)
- **Task 4** ✅ `IGroupingStrategy` + `CountryCityGroupingStrategy` with 5 tests
- **Task 5** ✅ `OrganizeStep` (IPipelineStep) with 4 tests
- **Task 6** ✅ `OrganizeCommand` CLI wired into `Program.cs`
- **Task 7** ✅ `PerceptualHasher` (dHash algorithm) with 6 tests in new `SnapStack.Deduplicate.Tests` project

## Remaining tasks (8-11)

- **Task 8** 🔲 `DuplicateDetector` + `DuplicateResolver` + add `FileSize` to `PhotoRecord`
- **Task 9** 🔲 `DeduplicateStep` (IPipelineStep)
- **Task 10** 🔲 `DeduplicateCommand` CLI
- **Task 11** 🔲 Final integration verification

## Current test count

46 tests passing (4 Core + 8 Data + 12 Organize + 6 Deduplicate + 16 Import)

## Key design decisions made

- Country codes (e.g. "ES") used directly in folder paths, not full names
- `IReverseGeocoder` is optional in OrganizeStep (registered only if `--geonames` flag provided)
- dHash: 9x8 grayscale, compare adjacent horizontal pixels, 64-bit output as 16-char hex
- Blocking strategy for near-dupe detection: only compare photos within ±1 hour time window
