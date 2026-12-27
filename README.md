# Factory Tycoon

![Unity](https://img.shields.io/badge/Unity-6000.6.7f1-000000?logo=unity&logoColor=white)
![C#](https://img.shields.io/badge/C%23-.NET-512BD4?logo=csharp&logoColor=white)
![Render Pipeline](https://img.shields.io/badge/URP-17.6.0-0A66C2)
![UI](https://img.shields.io/badge/UI-Unity%20UI%20Toolkit-2B5B84)
![Tests](https://img.shields.io/badge/EditMode%20Tests-56%20Passing-2EA043)
![Platform](https://img.shields.io/badge/Platform-Windows%20PC-0078D6?logo=windows&logoColor=white)

**Factory Tycoon** is a 3D low-poly industrial management and economic simulation game built in **Unity 6 (URP)**. Players start with an empty industrial plot and grow a multi-factory manufacturing group—managing production lines, supply chains, HR, R&D, finances, and logistics across an organic 3D industrial zone.

> **Portfolio Focus:** This repository showcases clean, production-grade Unity C# architecture—featuring a **decoupled pure-C# deterministic simulation core**, **10-assembly `.asmdef` dependency boundaries**, **56 automated EditMode unit tests**, **procedural 3D road/world generation**, and a **UI Toolkit HUD with custom vector charts**.

---

## Engineering Highlights

- **Deterministic Pure-C# Simulation Core:** All economic, production, HR, R&D, loan, and event logic lives in `FactoryTycoon.Simulation` with zero dependencies on `UI`, `Camera`, or `Audio`. Fixed simulation ticks guarantee identical cash, inventory, and FIFO queue outcomes at `1×` and `8×` speed.
- **Compiler-Enforced Layered Architecture:** Split into **10 Assembly Definitions (`.asmdef`)** across **60 C# scripts** to prevent circular dependencies, keep compile times fast, and enable headless EditMode testing.
- **Automated Test Coverage:** **56 NUnit EditMode tests across 14 test suites** validating speed determinism, FIFO + part reservation, quality/defect formulas, HR seniority/severance/retirement, multi-factory scaling, strikes/events, localization, and save/load integrity.
- **Procedural 3D World & Traffic:** Organic Industrial Zone (OSB) featuring variable-size land plots, procedural road meshes, curved viaducts, roundabouts, canal bridges, right-hand ambient & delivery traffic, and Kenney FBX assets integrated via an Auto-Fit prefab pipeline.
- **Modern UI Toolkit Interface:** Built with UXML, USS, and TSS—including interactive financial & production vector charts, global hover tooltips, a 5-slot JSON save/load manager, full keyboard shortcuts, and a 7-step interactive tutorial.
- **Data-Driven Design & Bilingual Localization:** ScriptableObject-based definitions for buildings, sectors, products, and audio libraries, paired with full Turkish/English runtime localization.
- **Decoupled Lighting & Visuals:** Real-time day-night atmosphere cycle decoupled from simulation speed, URP post-processing, procedural textures, streetlamps, and 3D building status beacons.

---

## Architecture Overview

Strict unidirectional dependencies are enforced at compile time via Unity Assembly Definitions:

```mermaid
flowchart TD
    Core["FactoryTycoon.Core"]
    Util["FactoryTycoon.Utilities"]
    Sim["FactoryTycoon.Simulation"]
    Grid["FactoryTycoon.Grid"]
    Cam["FactoryTycoon.Camera"]
    Aud["FactoryTycoon.Audio"]
    UI["FactoryTycoon.UI"]
    Ed["FactoryTycoon.Editor (Editor Only)"]
    TE["Tests.EditMode"]
    TP["Tests.PlayMode"]

    Sim --> Core
    Sim --> Util
    Grid --> Core
    Grid --> Sim
    Grid --> Util
    Cam --> Core
    Cam --> Util
    Aud --> Core
    Aud --> Util
    UI --> Core
    UI --> Sim
    UI --> Grid
    UI --> Aud
    UI --> Util
    Ed --> Core
    Ed --> Sim
    Ed --> Grid
    Ed --> Util
    TE --> Sim
    TE --> Grid
    TP --> UI
    TP --> Cam
```

### Assembly Breakdown

| Assembly | Scripts | Responsibility |
|---|---:|---|
| `FactoryTycoon.Core` | 5 | Zero-dependency contracts, game state interfaces, clock/calendar events, localization, and save/load models |
| `FactoryTycoon.Simulation` | 30 | Pure C# simulation engine: production queues (FIFO), quality/defects, HR & payroll, R&D/P&D, contracts, loans, multi-factory automation, strikes & rare events |
| `FactoryTycoon.Grid` | 14 | Grid placement & validation, variable-size land plots, 7-stage construction visuals, procedural road mesh builder, OSB environment & traffic |
| `FactoryTycoon.UI` | 5 | UI Toolkit HUD controller, custom vector charts, tooltips, 5-slot save/load UI, pause menu & onboarding tutorial |
| `FactoryTycoon.Audio` | 4 | Data-driven `FactoryAudioLibrary` and event-driven SFX/ambient cues |
| `FactoryTycoon.Camera` | 1 | 360° isometric camera controller with bounds, zoom, and modal input blocking |
| `FactoryTycoon.Editor` | 1 | Editor-only tooling and automated Windows player build script |
| `FactoryTycoon.Tests.EditMode` | 14 | 56 NUnit unit tests verifying simulation rules, determinism, and edge cases |

---

## Implemented Game Systems

- **Core Economy & Production:** Two playable manufacturing sectors (*Home Appliances* & *Furniture*), machine tiers, raw material procurement, FIFO production queues with part reservation, volume-based warehouses, quality/defect calculations, and contract negotiation.
- **HR, Services & Research:** Role-based radar stats, team synergy, morale/productivity modeling, seniority & severance, retirement rules, annual inflation & raise caps, facility services (cafeteria, housing, security, safety), and company-wide R&D / P&D trees.
- **Multi-Factory Scaling & Lifecycle:** 11 building types with tiered upgrades (Lv. 1–5), distance-weighted land acquisition, per-site metrics & staff transfers, bank loans, factory automation at 201+ staff, and retail outlets.
- **Events, Progression & Polish:** Factory-wide strike negotiation system, rare operational events, 4 scenario modes, 12 Steam-ready achievements, Victory/Bankruptcy endgame states, and a 7-step interactive onboarding tutorial.

---

## Testing & Code Quality

- **EditMode Test Suites (14 files, 56 tests):**
  - `SimulationClockTests` — `1×` vs `8×` speed determinism & calendar boundaries
  - `Phase2ProductionEconomyTests` — FIFO queues, part reservation, quality/defect math, contracts
  - `Phase3HrResearchTests` — HR stats, seniority/severance, retirement, R&D & P&D unlocks
  - `Phase4ScalingLifecycleTests` — Multi-factory scaling, loans, automation, prestige
  - `Phase5EventsAndStrikeTests` — Strike triggers, negotiation, rare event cooldowns
  - `FactoryGridTests`, `ConstructionAndFinanceTests`, `CatalogAndOptionalBuildingsTests`, `DifficultyPresetsTests`, `ScenarioAndAchievementsTests`, `HistoryAndAnalyticsTests`, `LocalizationTests`, `OnboardingTutorialTests`, `AudioSystemTests`
- **Code Style:** Enforced via root [`.editorconfig`](./.editorconfig) (Allman braces, `_camelCase` private fields, `PascalCase` public members, 4-space indentation).

---

## Project Structure

```text
Factory Tycoon/
├── .editorconfig                  # C# formatting & naming conventions
├── Docs/                          # Design, balance, art style & architecture specs
│   ├── Architecture.md
│   ├── ArtStyle.md
│   ├── Balance.md
│   └── GDD.md
├── Packages/                      # Unity UPM manifest & lockfile
├── ProjectSettings/               # Unity 6 URP & Input System settings
└── Assets/
    ├── _Project/
    │   ├── Art/                   # Materials, shaders, procedural textures
    │   ├── Audio/                 # AudioLibrary ScriptableObjects & SFX
    │   ├── Data/                  # ScriptableObject catalogs (Buildings, Economy, HR, Products)
    │   ├── Prefabs/               # Auto-Fit building, vehicle & environment prefabs
    │   ├── Scripts/               # Layered C# source (1 .asmdef per layer)
    │   ├── Tests/                 # EditMode (56 tests) & PlayMode test suites
    │   └── UI/                    # UI Toolkit layouts (UXML), stylesheets (USS) & themes (TSS)
    ├── Settings/                  # URP PC renderer & pipeline assets
    └── ThirdParty/                # Isolated third-party assets (Kenney 3D kits)
```

---

## Getting Started

### Prerequisites
- **Unity `6000.6.7f1`** (Unity 6) with Windows Build Support (`x86_64`)

### Setup & Running Tests
1. Clone the repository:
   ```bash
   git clone https://github.com/melihsapmaz/Factory-Tycoon.git
   ```
2. Open the cloned folder via **Unity Hub** using Unity `6000.6.7f1`.
3. To run the automated test suite:
   - Open **Window → General → Test Runner** in Unity Editor.
   - Select the **EditMode** tab and click **Run All**.
4. Press **Play** to run the simulation, or use the editor build menu (`BuildWindowsPlayer`) to create a standalone Windows build.

---

## Documentation

Detailed design and technical specifications live in [`Docs/`](./Docs/README.md) *(written in Turkish)*:

- [Architecture.md](./Docs/Architecture.md) — Layer rules, tick determinism, ScriptableObject data model, and save/load architecture
- [GDD.md](./Docs/GDD.md) — Complete game design document (v0.4)
- [Balance.md](./Docs/Balance.md) — Economic formulas, break-even curves, and production tables
- [ArtStyle.md](./Docs/ArtStyle.md) — 3D low-poly visual language, palette, and hardware performance targets

---

## Author

**Melih Sapmaz** — [@melihsapmaz](https://github.com/melihsapmaz)
