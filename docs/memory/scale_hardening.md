---
name: Scale hardening (phase 2.5)
description: 2026-10-11 rework so the pipeline runs on thousands of photos — batching, parallelism, checkpointing, Takeout metadata fixes, duplicate kinds; open ImageSharp licensing decision
type: project
---

Done 2026-10-11 after a scale review of phases 1-2. 123 tests passing, Release build clean apart from ImageSharp advisories.

**Why:** Phase 2 worked on a handful of test files but would be slow (O(n²) EF change tracking, sequential full-size decodes), lose work on crash, silently drop HEIC from dedup, and mis-read real Takeout exports.

**How to apply:** Next step is a run on the user's real photo sample; tune from what it shows before starting Enhance/Export.

## Key decisions
- `ParallelBatchRunner` (Core): parallel workers + single writer saving batches of 500; saves ignore cancellation so Ctrl+C keeps completed work. Used by Import and Deduplicate.
- Repository returns detached entities; `UpdateRangeAsync`/`AddRangeAsync` chunk and clear the change tracker. `OriginalPath` index is unique. SQLite runs in WAL mode.
- Import skips by path (not hash) so exact copies (Takeout album duplicates) are stored and grouped by Deduplicate.
- Metadata readers merge field by field (JSON first, EXIF fills gaps). `DateTaken` = local wall clock (albums), `DateTakenUtc` = UTC (dedup windows). Each falls back to the other when only one is known.
- `TakeoutSidecarLocator` handles `.json`, `.supplemental-metadata.json`, ~51-char truncation, `(1)` duplicate suffixes, `-edited`.
- `DuplicateKind` Exact vs Similar: Export should drop only Exact; Similar needs review. Dedup regroups across Organized+Deduplicated each run (incremental imports are compared against earlier ones).
- Perceptual hash stored as `long`; decode at 64px via `DecoderOptions.TargetSize`, AutoOrient; Magick.NET for HEIC/unknown formats.
- Failed hashes don't block a photo: `LastError` records it, `status` shows the count. CLI logs to `<db>.log` (console logging would break the progress bars).
- Schema changed without migrations (EnsureCreated) — delete old `snapstack.db` files.

## Next session (decided 2026-10-12)
1. **Replace ImageSharp with Magick.NET in production code** (user chose this over a Six Labors license key). Why: ImageSharp 3.1.12 is the last version without license-key enforcement (3.2.0+ fail Release builds without a key) and its 5 open advisories are only fixed in 4.1.2+. Magick.NET (Apache-2.0) is already a dependency for HEIC. Use JPEG shrink-on-load (`jpeg:size` define) to keep decoding cheap; ImageSharp may stay in test projects only for fixture generation, or be replaced there too. The Enhance plan in `docs/plan.md` mentions ImageSharp — update it to Magick.NET.
2. Run the pipeline on the user's real photo sample and check: photos with no date (sidecar matching), HEIC hashing (no HEIC fixture could be generated — Magick.NET can't encode HEIC), and how many Similar groups come from undated screenshots (undated photos are compared all-against-all).
