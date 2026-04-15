---
name: SnapStack project overview
description: Core project context - .NET CLI photo pipeline from Google Takeout, layered architecture, design spec in docs/plan.md
type: project
---

SnapStack is a .NET CLI tool for organizing, deduplicating, and enhancing photos from Google Takeout exports. Layered pipeline: Import → Organize → Deduplicate → Enhance → Export. SQLite for metadata, ONNX Runtime for ML enhancement.

**Why:** User has ~20K photos in Google Photos, wants them organized into albums by date/location with duplicate removal and auto-enhancement.

**How to apply:** Design spec lives at `docs/plan.md`. All architecture decisions are documented there. Refer to it when implementing any layer.
