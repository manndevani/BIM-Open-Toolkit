# BIM-Open-Toolkit design

Status: approved 2026-12-28.

**Why.** Everyday BIM chores (sheet export, Excel editing, clean-up, clash
grouping) are mostly solved by paid add-ins. This gives people a free, open,
offline alternative in one repo.

**Revit tools:** batch sheet export (PDF/DWG, naming rules); parameters to Excel
and back with preview; warnings manager; bulk rename/renumber (sheets, views,
rooms); model health check; property and coordinate export; find by ID.

**Navisworks tools:** group clashes by level, grid or element; clash report to
Excel; search sets from any property; property export from all models.

**Constraints**
- Revit 2024 (.NET Framework 4.8), 2025-2026 (.NET 8), 2027 (.NET 10).
- Navisworks Manage 2024-2027 (.NET Framework 4.8). Simulate has no clash API.
- Every bulk edit shows a preview first and is a single undo step.
- No network access, no telemetry, no third-party runtime libraries.
- README states exactly which versions were tested in the real application.

**Non-goals:** rotating the whole model (dropped, unsafe), AI features, cloud sync,
type-parameter editing through Excel.

**Approaches considered**
1. *One new C# repo, shared core* - chosen. One place to fix bugs, covers both products.
2. *Patch the two old repos* - keeps committed build output and duplicated code.
3. *pyRevit scripts* - quick, but cannot cover Navisworks and needs pyRevit installed.

**Builder's calls:** core source is compiled into each plugin, so there are no
shared DLLs to conflict; Excel files are read and written by a small built-in
class; windows are modal; bulk rename uses temporary names so swaps work.
