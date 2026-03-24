# Current Architecture

## Purpose

This document describes the current technical architecture of the project.

It is intended to serve two goals:

1. give humans and future AI agents a shared understanding of how the game is structured today
2. provide a place where a coding agent with direct knowledge of the codebase can complete the concrete implementation details

This document should be updated as the project evolves. It should describe the architecture as it currently exists, not as it is ideally imagined.

---

## How to Use This Document

This file should contain:

* the actual current architectural structure
* the major modules and their responsibilities
* the current domain boundaries
* the main data flow between systems
* the most important integration points
* known temporary compromises and weak spots

When a section is not yet fully known from design discussion alone, it should be completed by inspecting the codebase.

Contributors should prefer:

* concrete names when known
* real code/module references when known
* concise explanations of responsibilities
* explicit mention of temporary or placeholder systems

Avoid filling this document with vague aspirations. If something is not implemented yet, label it clearly as planned or placeholder.

---

## Architecture Overview

At a high level, the game currently follows a management-game pipeline built around season progression.

### Architecture Update (2026-03-13)

Recent hardening work clarified several cross-cutting boundaries that were previously implicit:

* `TimeProgressionService` now persists lightweight workflow state through `ITimeProgressionWorkflowRepository` for high-risk progression attempts
* progression and weekend finalization still do not use a generic transaction framework, but unsafe partial failures are no longer fully silent
* `GameSessionBootstrapService` now owns dashboard-entry mark-played + seed-if-empty side effects instead of `Dashboard.razor`
* dashboard car/finance projections now surface explicit unavailable states instead of substituting valid-looking zero values
* simulation and development profile families now follow the rules-engine pattern more closely by adding validator classes
* SQLite remains the authoritative mutable gameplay store; JSON session persistence remains a save/session shell rather than the source of sporting or finance truth

The core implemented flow is:

```text
Save / Team Selection
    ↓
Game Start / Active Team Context
    ↓
Calendar Progression
    ↓
Race Weekend Trigger
    ↓
Weekend Resolution
    ↓
Rules Engine
    ↓
Official Result
    ↓
Standings / Season State Update
    ↓
Finance / Team State Update
    ↓
Dashboard / Management Flow
```

This architecture is intended to remain modular, with major systems connected through explicit state changes rather than hidden UI logic.

---

## Architectural Principles

The current architecture is intended to follow these principles:

* modular systems with clear responsibilities
* explicit domain state rather than implicit UI-derived state
* data-driven configuration where possible
* support for multiple series, seasons, and rulesets
* replaceable placeholder systems that can later be upgraded
* minimal hardcoding of series-specific behavior into unrelated systems

This section should be updated with any codebase-specific architectural conventions actually in use.

### Codebase conventions in practice

**Solution:** `GrandPrixTycoon/GrandPrixTycoon.sln`

**6 projects:**

```
GrandPrixTycoon.Domain/          Core entities, value objects, enums
GrandPrixTycoon.Application/     Interfaces, services, view models, use cases
GrandPrixTycoon.Infrastructure/  SQLite + JSON implementations of application interfaces
GrandPrixTycoon.UI/              Blazor .razor pages and components (MudBlazor)
GrandPrixTycoon.App/             MAUI host, DI wiring (MauiProgram.cs), seed data
GrandPrixTycoon.TrackLayoutTool/ Windows-only WPF authoring utility for Step 8 layout content
```

**Stack:**
- .NET MAUI + Blazor WebView for cross-platform UI
- MudBlazor v8 Material Design component library
- SQLite (`fia_drivers.sqlite`) for historical world data and game state
- JSON files for game session persistence (`GameSessionDocument`)

**Naming conventions:**
- Services: `XxxService.cs` implements `IXxxService.cs`
- Repositories: `SqliteXxxRepository.cs` implements `IXxxRepository.cs`
- Seed services: `XxxSeedService.cs` implements `IXxxSeedService.cs`
- View models: `XxxViewModels.cs` (multiple VMs in one file per domain area)
- Pages: `GameXxx.razor` for in-game pages, no prefix for data-browsing pages

**DI conventions:**
- All services registered as **Singleton** in `MauiProgram.cs`
- Interface-based DI throughout (all services consumed through interfaces)
- No factory or scoped services — singleton state expected

**State management:**
- `ICurrentGameSession` / `CurrentGameSession` — ambient singleton; set on Dashboard load, cleared on Dispose
- Blazor component state via `@code` blocks; no separate state management library
- In-game navigation under `/dashboard/{GameId:guid}/...`

**Frontend/backend split:**
- No HTTP API — application services called directly from Blazor components via DI
- UI layer depends only on Application interfaces, never on Infrastructure or Domain directly

---

## High-Level Module Map

This section should list the main existing modules/subsystems and what each is responsible for.

### 1. Historical Data / World Data

Responsibility:

* stores and exposes historical motorsport data
* provides series, seasons, races, drivers, teams, and results as the world foundation

Implementation:

* Source: `fia_drivers.sqlite` (embedded resource, loaded via `MauiDriverDatabaseSource`)
* Domain entities: `Series`, `Season`, `Race`, `Track`, `SeasonEntry`, `DriverAssignment`, `RaceResult`
* Application interfaces: `ISeriesCatalog`, `ISeasonCatalog`, `IRaceCatalog`, `IDriverCatalog`, `ITeamCatalog`, `IRaceResultCatalog`, `ISeasonEntryCatalog`, `IDriverAssignmentCatalog`
* Infrastructure: `SqliteSeriesCatalog`, `SqliteSeasonCatalog`, `SqliteRaceCatalog`, `SqliteDriverCatalog`, `SqliteTeamCatalog`, etc.
* Coverage: ~2000–2025 historical data scraped from Wikipedia

World data is read-only — never mutated during gameplay. Strictly separated from game state.

### 1A. Step 8 Track Layout Authoring Content

Responsibility:

* defines the authored JSON contract for canonical track layouts
* supports normalization, validation, projection preview, and derived demand-summary generation
* powers the separate desktop authoring workflow without leaking editor UI concerns into runtime gameplay code

Implementation:

* Shared application-layer content contract under `Application/Tracks/Layouts/`
* Main types: `TrackLayoutDocument`, `TrackLayoutGeometry`, `TrackLayoutPoint`, `TrackLayoutMinisector`, `TrackLayoutMarker`, `TrackLayoutAuthoringMetadata`
* Shared services: `TrackLayoutSerializer`, `TrackLayoutValidator`, `TrackLayoutNormalizer`, `TrackLayoutProjectionService`, `TrackLayoutDemandProfileBuilder`, `TrackLayoutWorkspaceService`
* Canonical content path: `GrandPrixTycoon.App/Resources/Raw/data/tracks/layouts/`
* Desktop host: `GrandPrixTycoon.TrackLayoutTool` (WPF, Windows-only first pass)

Current boundary:

* this shared layer now owns authored layout schema and tooling helpers
* the live runtime Step 8 simulation path still uses the existing `TrackDemandProfileProvider` fallback and does not yet load authored layout JSON

### 2. Encyclopedia / Exploration UI

Responsibility:

* allows browsing of motorsport world data
* acts as an in-game motorsport encyclopedia

UI pages (no in-game layout, use `MainLayout`):

* `Series.razor` → `SeriesOverview.razor`
* `SeasonDetails.razor`
* `RaceDetails.razor`
* `DriverIndex.razor`, `DriverProfile.razor`
* `TeamProfile.razor`

Data access: catalog interfaces called directly from page code-behind. Cleanly separated from active gameplay state.

### 3. Save / Game Start Context

Responsibility:

* manages save selection, team selection, and the active game context

Key classes:

* `GameSession` (Domain) — `Id (Guid), Name, SeriesId, TeamId, CurrentDate (DateOnly), CurrentSeasonId, GameStatus`
* `GameSessionService` / `IGameSessionService` (Application) — create/load/list saves
* `JsonGameSessionRepository` (Infrastructure) — persists `GameSessionDocument` to JSON
* `CurrentGameSession` / `ICurrentGameSession` (Application) — ambient singleton, set on dashboard load

Pages: `LoadGame.razor`, `StartGame.razor`

Initialization flow: `StartGame.razor` → `GameSessionService.CreateAsync` → navigate to `/dashboard/{GameId}`

### 4. Calendar and Timeline System

Responsibility:

* drives in-game date progression
* identifies the next meaningful event
* triggers race weekends

Key classes:

* `TimeProgressionService` / `ITimeProgressionService` — advances the game date and returns `AdvanceResult`
* `CalendarResolver` — identifies next calendar event from `SeasonEvent` list
* `SimulatedCalendarGenerator` / `ISimulatedCalendarGenerator` — generates deterministic placeholder dates when historical dates are missing
* `SeasonEvent` (Domain) — calendar event with type and date
* `CalendarItem` (Domain) — race calendar entry (`RaceId`, `Round`, `TrackName`, `Country`)

Date generation compromise: when historical race dates are absent, mock dates are distributed across the year and kept deterministic per save.

UI: `GameCalendar.razor` (shows upcoming events and the Advance CTA)

### 5. Championship Season State

Responsibility:

* tracks sporting progression of the active championship season

Key classes:

* `ChampionshipService` / `IChampionshipService` — updates standings, records completed races
* `SqliteChampionshipRepository` — persists standings to SQLite
* `CompletedRace`, `DriverRaceResult` (Domain) — race outcome records
* `DriverStandingRow`, `TeamStandingRow` (Domain) — standings view models

UI: `GameStandings.razor`

Standings update flow: `Rules Engine → Official Result → ChampionshipService.ApplyResultAsync`

### 6. Race Weekend Resolution Pipeline

Responsibility:

* turns a scheduled calendar event into a sporting result

Key classes:

* `IRaceWeekendResolver` / `PlaceholderRaceWeekendResolver` — current implementation returns randomized qualifying + race order
* `RaceWeekendService` / `IRaceWeekendService` — orchestrates the pipeline (context → resolve → score → apply)
* `RaceWeekendContext` — context object passed to the resolver
* `RaceWeekendResult`, `QualifyingResult`, `RaceClassification` (Domain) — output models

Important: The resolver is intentionally replaceable. `PlaceholderRaceWeekendResolver` must not absorb championship rules or long-term state.

UI: `RaceWeekendPage.razor` (exists; limited functionality)

### 7. Rules Engine

Responsibility:

* transforms raw weekend outcome into official championship points and result

Key classes:

* `ChampionshipRulesResolver` / `IChampionshipRulesResolver` — loads rules profile for a series
* `ResultScorer` / `IResultScorer` — applies scoring to the race classification
* `ScoringProfiles`, `SeasonRulesProfiles`, `WeekendFormats`, `RoundOverrides` — data-driven configuration
* Domain: `SeasonRulesProfile`, `ScoringProfile`, `WeekendFormat`, `SessionDefinition`, `ResolvedRoundRules`

Pipeline position:

```text
PlaceholderRaceWeekendResolver → RaceWeekendService → ResultScorer → ChampionshipService.ApplyResult
```

Configuration is code-based data (C# static profiles) rather than external JSON/DB. Multiple series supported.

### 8. Finance System

Responsibility:

* manages team cash state and economic progression

Key classes:

* **Domain:** `TeamFinanceState`, `FinancialTransaction`, `RecurringObligation`, `TransactionCategory`, `FinancialHealth`, `SeriesEconomyProfile`, `TeamFinancialTier`
* **Application:** `FinanceService` / `IFinanceService`, `FinanceSeedService` / `IFinanceSeedService`, `SeriesEconomyProfiles`, `FinanceViewModels`
* **Infrastructure:** `SqliteFinanceRepository` / `IFinanceRepository`

Financial timing model:
* Monthly recurring obligations (`RecurringObligation`) processed via `TimeProgressionService`
* Event-based effects applied on race weekend completion
* Immediate one-off transactions for development spending and contracts

UI: `GameFinances.razor` — treasury, category summaries, transaction history

Note: Financial failure consequences (game over path) are modeled in the domain but not yet enforced in the progression loop.

### 9. Staff and Team Management

Responsibility:

* models key organizational staff, their skills, and hiring flow

Key classes:

* **Domain:** `StaffMember`, `TeamStaffStructure`, `SkillSet`, `CoreSkill`, `DomainSkill`, `StaffRole`, `Person`
* **Application:** `StaffService` / `IStaffService`, `StaffSeedService` / `IStaffSeedService`, `StaffNameGenerator`, `StaffSkillGenerator`, `StaffSalaryProfiles`, `StaffStructureProfiles`, `StaffViewModels`
* **Infrastructure:** `SqliteStaffRepository` / `IStaffRepository`

Staff generation: names and skills are procedurally generated. Structures vary by series via `StaffStructureProfiles`.

UI: `GameStaffOverview.razor`, `StaffCandidates.razor`, `StaffDetail.razor`

### 10. Car / Technical Development

Responsibility:

* models team car technical state, parts, and development project pipeline

Key classes:

* **Domain:** `CarAttribute`, `CarSnapshot`, `DevelopmentArea`, `DevelopmentProject`, `PartCategory`, `PartSpec`, `ProjectStatus`, `SeriesDevelopmentProfile`
* **Application:** `CarDevelopmentService` / `ICarDevelopmentService`, `CarSeedService` / `ICarSeedService`, `CarPerformanceCalculator`, `PartAttributeMapping`, `SeriesDevelopmentProfiles`, `CarViewModels`
* **Infrastructure:** `SqliteCarRepository` / `ICarRepository`

Current state:
* Domain and application fully implemented
* `CarPerformanceCalculator` derives `CarAttribute` values from `PartSpec` attributes
* `CarSeedService` initializes season-start car state
* **UI is placeholder**: `CarParts.razor` and `RnDProjects.razor` exist but are not connected

### 11. Contract and Negotiation System

Responsibility:

* manages driver and staff contracts, negotiation workflows, and contractual clauses

Key classes:

* **Domain:** `Contract`, `ContractTerms`, `BonusClause`, `ExitClause`, `ExtensionClause`, `PerformanceCondition`, `Negotiation`, `NegotiationProposal`
* **Application:** `ContractManagementService`, `NegotiationService`, `ContractSeedService`, `ConditionFormatter`
* **Infrastructure:** Hybrid — `SqliteContractRepository` + `JsonContractRepository` (file-based fallback)

UI: Full negotiation and contract workflow — `ContractsIndex.razor`, `NegotiationsHub.razor`, `NegotiationDetail.razor`, `OfferBuilderPage.razor`, `FinalSigningPage.razor`, `GameRosterOverview.razor`

---

## Layered View of the Architecture

This section should describe the architecture by layer rather than by feature.

### Data / Persistence Layer

* **World data:** SQLite (`fia_drivers.sqlite`) — read-only historical database, loaded via `MauiDriverDatabaseSource`
* **Game state:** SQLite (`SqliteGameStateDatabase`) — finance, staff, car, championship, contracts, inbox, negotiations
* **Session persistence:** JSON files — `GameSessionDocument` via `JsonGameSessionRepository`
* **Contracts:** hybrid — `SqliteContractRepository` + `JsonContractRepository`
* **Countries/Personnel:** embedded JSON resources via `MauiRawCountryJsonSource` / `MauiRawPersonnelJsonSource`
* No ORM — raw SQL queries with Dapper or `SqliteCommand`; no migration framework

### Domain Layer

`GrandPrixTycoon.Domain/` — pure C# models, no external dependencies

Domain folders:
* `Racing/` — historical entities: `Series`, `Season`, `Race`, `Track`, `RaceResult`, `DriverStandingRow`, etc.
* `Game/` — `GameSession`, `GameStatus`, `SeasonPhase`
* `Championship/` — `CompletedRace`, `DriverRaceResult`
* `ChampionshipRules/` — `SeasonRulesProfile`, `ScoringProfile`, `WeekendFormat`, `SessionDefinition`, `ResolvedRoundRules`
* `RaceWeekend/` — `RaceWeekendResult`, `QualifyingResult`, `RaceClassification`
* `Management/Finance/` — `TeamFinanceState`, `FinancialTransaction`, `RecurringObligation`, `TransactionCategory`, `FinancialHealth`
* `Management/Personnel/` — `StaffMember`, `SkillSet`, `CoreSkill`, `DomainSkill`, `StaffRole`, `Person`
* `Management/Car/` — `CarSnapshot`, `CarAttribute`, `DevelopmentProject`, `PartSpec`, `PartCategory`, `ProjectStatus`, `SeriesDevelopmentProfile`
* `Management/Contracts/` — `Contract`, `ContractTerms`, `BonusClause`, `ExitClause`, `ExtensionClause`, `PerformanceCondition`
* `Management/Negotiations/` — `Negotiation`, `NegotiationProposal`, `NegotiationStatus`
* `Management/Inbox/` — `InboxMessage`, `InboxSeverity`

No domain services in Domain layer — business logic lives in Application services.

### Application / Service Layer

`GrandPrixTycoon.Application/` — orchestration and use cases

Structure mirrors domain with service, interface, and view-model files per subdomain:

* `Game/` — `TimeProgressionService`, `CalendarResolver`, `GameSessionService`, `DashboardService`, `CurrentGameSession`
* `Game/Finance/` — `FinanceService`, `FinanceSeedService`, `SeriesEconomyProfiles`
* `Game/Staff/` — `StaffService`, `StaffSeedService`, `StaffNameGenerator`, `StaffSkillGenerator`
* `Game/Car/` — `CarDevelopmentService`, `CarSeedService`, `CarPerformanceCalculator`, `SeriesDevelopmentProfiles`
* `Game/Rules/` — `ChampionshipRulesResolver`, `ResultScorer`, `ScoringProfiles`, `SeasonRulesProfiles`, `WeekendFormats`
* `Game/RaceWeekend/` — `RaceWeekendService`, `PlaceholderRaceWeekendResolver`
* `Game/Contracts/` — `ContractManagementService`, `ContractSeedService`
* `Game/Negotiations/` — `NegotiationService`
* `Game/Inbox/` — `InboxService`
* `Game/Roster/` — `RosterService`
* `Championship/` — `ChampionshipService`
* `Catalog/*` — read-only interfaces for world data browsing

### UI / Presentation Layer

`GrandPrixTycoon.UI/` — Blazor components and pages (MudBlazor)

**Layout:**
* `MainLayout.razor` — used by world-data browsing pages (no game context required)
* `InGameLayout.razor` — used by all in-game pages; includes `BottomNavBar`

**Routing:**
* Data browser: `/series`, `/seasons/{id}`, `/races/{id}`, `/drivers`, `/teams/{id}`
* In-game: `/dashboard/{GameId}`, `/dashboard/{GameId}/calendar`, `/dashboard/{GameId}/finances`, etc.

**Key in-game pages:**
* `Dashboard.razor` — main hub
* `GameCalendar.razor` — season timeline and advance
* `GameFinances.razor` — treasury and transactions
* `GameStaffOverview.razor` — staff management
* `GameRosterOverview.razor` — contract visibility
* `GameStandings.razor` — championship standings
* `GameInbox.razor` — inbox

**Placeholder pages:**
* `CarParts.razor` — not connected to backend
* `RnDProjects.razor` — not connected to backend

**Component library:**
* MudBlazor v8 for all UI components
* Custom dashboard components in `Components/Dashboard/`

---

## Current Core Gameplay Flow

This section should describe the main live gameplay flow in concrete architectural terms.

### 1. Save and Team Selection

* Player navigates to `LoadGame.razor` or `StartGame.razor`
* `GameSessionService.CreateAsync` or `LoadAsync` creates/loads a `GameSession`
* On Dashboard load: `ICurrentGameSession.Set(gameId)` establishes ambient context
* Seed services initialize finance, staff, car state if a new game

### 2. Active Season Context Initialization

* `DashboardService.GetDashboardViewModelAsync(gameId)` aggregates all dashboard data
* State is loaded eagerly on dashboard mount; no lazy-loading pattern currently
* `ICurrentGameSession` caches `GameId`, `TeamName`, `SeriesName` for the session

### 3. Calendar Progression

Entry point: `AdvanceConfirmSheet` → user confirms → `TimeProgressionService.AdvanceAsync(gameId)`

`TimeProgressionService.AdvanceAsync`:
1. Loads `GameSession` and `SeasonEvent` list
2. Identifies next event via `CalendarResolver`
3. Updates `GameSession.CurrentDate`
4. If event is a race weekend: delegates to `RaceWeekendService.ResolveAsync`
5. If event triggers monthly processing: `FinanceService.ProcessMonthlyAsync`
6. Returns `AdvanceResult` (event type, date, any debrief data)

### 4. Weekend Resolution

`RaceWeekendService.ResolveAsync(weekendContext)`:
1. Constructs `RaceWeekendContext` from the scheduled race
2. Calls `IRaceWeekendResolver.ResolveAsync` → currently `PlaceholderRaceWeekendResolver` returns randomized order
3. Calls `ResultScorer.Score(classification, rulesProfile)` → official points per driver/team
4. Calls `ChampionshipService.ApplyResultAsync` → updates standings and records `CompletedRace`

### 5. Result Application

After `RaceWeekendService.ResolveAsync` returns:
* `ChampionshipService` updates `DriverStandingRow` / `TeamStandingRow` in SQLite
* `FinanceService` applies event-based financial consequences (race weekend costs)
* Dashboard refreshes on next mount from `DashboardService`

Consistency: no transactional guarantee across SQLite tables — multiple repository calls in sequence.

### 6. Return to Management Loop

* `AdvanceResult` returned to UI triggers navigation or refresh
* Dashboard re-mounts → `DashboardService` re-queries standings, next event, finance summary
* Player accesses management screens via `BottomNavBar`

---

## Domain Boundaries and Ownership

This section should clarify which system owns which responsibilities.

### Historical Data Domain

Owns:

* real-world motorsport reference data

Should not own:

* active save progression logic
* mutable management state

### Save / Active Game Domain

Owns:

* current player-controlled context
* current gameplay progression state

### Calendar Domain

Owns:

* time progression
* upcoming event identification
* date-driven triggering

Should not own:

* finance rules themselves
* standings logic themselves
* race simulation logic themselves

### Weekend Resolution Domain

Owns:

* turning a scheduled event into a sporting outcome

Should not own:

* championship scoring rules
* long-term financial rules

### Rules Domain

Owns:

* sporting interpretation of results
* scoring systems
* weekend/race format rules

### Championship State Domain

Owns:

* standings and sport progression for the active season

### Finance Domain

Owns:

* treasury/cash state
* transaction ledger
* recurring/event/one-off money flows

### Staff Domain

Owns:

* key staff members
* team role slots
* staffing-related contracts/assignments

### Car / Development Domain

Owns:

* team car technical state
* parts
* development projects
* technical progression

**Current assessment:**

Domain boundaries are mostly respected. Observed potential concerns:
* `DashboardService` is a broad aggregator — acceptable as a facade but should not absorb business logic
* Finance consequences from race weekends are applied inside `RaceWeekendService` — slightly crosses boundaries; acceptable for now
* No transactional integrity across SQLite tables in the same operation

---

## Data-Driven Configuration

The architecture relies or is expected to rely on configuration-driven behavior in several areas.

### Current or intended configuration-driven areas

* series rules profiles
* scoring profiles
* weekend format definitions
* economy profiles
* team structure profiles
* development profiles

**Current state:**

Configuration is **code-based static C# profiles**, not external JSON/DB:
* `ScoringProfiles.cs` — points tables per series
* `SeasonRulesProfiles.cs` — rules profile per series/era
* `WeekendFormats.cs` — race/qualifying format definitions
* `RoundOverrides.cs` — per-round format exceptions
* `SeriesEconomyProfiles.cs` — team financial tiers per series
* `StaffStructureProfiles.cs` — organizational depth per series
* `SeriesDevelopmentProfiles.cs` — development behavior per series

Trade-off: easy to read and maintain, but expanding series coverage requires code changes.

---

## Integration Points Between Major Systems

This section should make the main cross-system connections explicit.

### Calendar ↔ Weekend Resolution

The calendar identifies when a race weekend should trigger.

### Weekend Resolution ↔ Rules Engine

Weekend outcome is passed to rules processing to produce official results.

### Rules Engine ↔ Championship State

Official result updates standings and round progression.

### Calendar ↔ Finance

Time progression should trigger recurring finance checkpoints.

### Contracts ↔ Finance

Salary and contract obligations should feed financial processing.

### Staff ↔ Finance

Staff salaries should be reflected as recurring financial obligations.

### Staff ↔ Development

Technical staff quality should influence development speed/quality.

### Calendar ↔ Development

Project progress and completion should advance via calendar progression.

### Development ↔ Car State

Completed projects should update parts and therefore the derived car profile.

### Car State ↔ Future Race Simulation

Car attributes should later feed the minisector-based race simulation.

**Integration pattern:** direct service-to-service calls within the Application layer. No event bus or message queue — orchestration is synchronous and sequential. `TimeProgressionService` is the main orchestration hub for time-driven integrations.

---

## Current Placeholder and Transitional Systems

This section is important because the project intentionally contains temporary systems that must later be replaced.

### Placeholder race dates

Current status:

* Real historical race dates are not always stored in `fia_drivers.sqlite`
* `SimulatedCalendarGenerator` generates deterministic placeholder dates when missing
* Acceptable for season flow; should improve as data quality improves

### Transitional weekend simulation layer

Current status:

* `AdvancedRaceWeekendResolver` is now the live `IRaceWeekendResolver` implementation
* `PlaceholderRaceWeekendResolver` still exists in the codebase as a legacy replaceable implementation, but is no longer the active runtime path
* the current advanced flow is structurally stronger than the original placeholder, and the live driver shell now has real shared derived outputs plus a real Tire Model V2 dry path, but setup remains neutrally seeded and wet/racecraft/mental behavior are still placeholder layers

### Car/R&D UI

Current status:

* `CarParts.razor` and `RnDProjects.razor` are live backend-driven pages
* the application layer now owns grouped car summaries, launch options, blocked launch reasons, technical department summaries, and recent upgrade visibility
* the management loop is no longer missing a player-facing technical surface; the remaining work is simulation depth and tuning, not UI connection

### Dashboard stub values

Current status:

* `DashboardService` returns stub/hardcoded values for morale, form trend, and some action items
* `FormTrend` is hardcoded `"="` — needs real per-race data when race simulation improves
* `DaysAway` on `NextEventVm` is always `null` — `Race` entity has no `Date` field
* Acceptable for now; these improve as calendar data and simulation deepen

---

## Known Architectural Strengths

This section should be updated with actual observed strengths from the implementation.

Confirmed strengths from codebase inspection:

* **Rules engine properly isolated** — `ResultScorer` / `ChampionshipRulesResolver` sit cleanly between raw resolution and standings; no scoring logic leaks into UI or resolver
* **Interface-based DI throughout** — every service consumed through an interface; easy to substitute implementations
* **Data-driven configuration profiles** — series rules, economy, development, and staff structures are code-based profiles, not hardcoded conditionals
* **Clean domain separation** — historical world data never mutated during gameplay; game state lives in separate tables
* **Replaceable resolver architecture** — `IRaceWeekendResolver` is the only coupling point; the placeholder can be swapped cleanly
* **Full management loop implemented** — finance, staff, car development, contracts, and negotiations all have complete domain/application/infrastructure layers

---

## Known Architectural Weaknesses / Risks

This section should document real current risks.

Confirmed risks from codebase inspection:

* **Test coverage is still uneven** — the repo now has a legacy executable harness plus new unit/integration test projects, but progression orchestration and several persistence boundaries still need broader protection
* **No transactional integrity** — multiple SQLite repositories called in sequence during season progression; partial failures are undetected
* **`DashboardService` is a broad aggregator** — risk of becoming a god-service if business logic accumulates there
* **Configuration profiles are code-based** — adding a new series requires modifying multiple C# files (`ScoringProfiles`, `SeasonRulesProfiles`, etc.)
* **Simulation depth is still partial** — the live advanced resolver now has real shared driver outputs and dry tire behavior, but wet/racecraft/mental plus richer setup/reliability depth are still first-pass placeholders
* **Track-demand data breadth is still limited** — the simulation bridge depends on curated profile coverage that remains relatively small and code-embedded
* **All DI services are singleton** — if stateful services are added that need per-request scoping, the current pattern will need revisiting

---

## Testing and Validation Strategy

Current validation now uses a mixed test setup:

* `GrandPrixTycoon.Tests` — executable smoke/regression harness with hand-rolled assertions and stubs
* `GrandPrixTycoon.Tests.Unit` — xUnit project for deterministic service/formula tests
* `GrandPrixTycoon.Tests.Integration` — xUnit project for SQLite-backed repository/integration tests
* `GrandPrixTycoon.Tests.Support` — shared temp-database and builder/helper support

Current covered areas:

* Layer 1 checkpoint progression smoke coverage in the executable harness
* Layer 2 championship application and validation smoke coverage in the executable harness
* Layer 4 rules validation and officialization smoke coverage in the executable harness
* Layer 5 finance restriction and contract-obligation sync smoke coverage in the executable harness
* Layer 6 staff-development integration smoke coverage in the executable harness
* Layer 7 bridge profile/explanation coverage in the executable harness
* dedicated unit tests for `CalendarResolver` and `CarPerformanceCalculator`
* dedicated integration tests for `SqliteFinanceRepository` and `SqliteRaceWeekendCompletionRepository`

Most dangerous remaining gaps:
* `TimeProgressionService` end-to-end repository-backed orchestration
* `RaceWeekendService.FinalizeAsync` recovery/idempotency flows beyond repository round-trip checks
* broader finance persistence and progression interaction coverage
* config/profile validation across rules, economy, staff, development, and simulation profiles

---

## Important Files / Entry Points

This section should become one of the most useful parts of the document once completed.

It should include:

* main project/solution files
* core gameplay entry points
* key services/classes per subsystem
* major UI routes/pages
* configuration file locations
* database context / model definitions

### Solution / Projects

| File | Purpose |
|------|---------|
| `GrandPrixTycoon/GrandPrixTycoon.sln` | Solution root |
| `GrandPrixTycoon.App/MauiProgram.cs` | DI registration — **start here for wiring** |

### Core Gameplay Entry Points

| File | Purpose |
|------|---------|
| `Application/Game/TimeProgressionService.cs` | Season advancement orchestration hub |
| `Application/Game/GameSessionService.cs` | Save create/load |
| `Application/Game/DashboardService.cs` | Dashboard data aggregation |
| `Application/Game/CurrentGameSession.cs` | Ambient game context singleton |
| `Application/Championship/ChampionshipService.cs` | Standings update and round progression |
| `Application/Game/RaceWeekend/RaceWeekendService.cs` | Race weekend orchestration |
| `Application/Game/RaceWeekend/AdvancedRaceWeekendResolver.cs` | Live advanced weekend resolver built on the simulation bridge |
| `Application/Game/RaceWeekend/PlaceholderRaceWeekendResolver.cs` | Legacy placeholder resolver kept as a replaceable fallback/reference |

### Rules Engine

| File | Purpose |
|------|---------|
| `Application/Game/Rules/ResultScorer.cs` | Core scoring logic |
| `Application/Game/Rules/ChampionshipRulesResolver.cs` | Loads rules profile for a series |
| `Application/Game/Rules/ScoringProfiles.cs` | Points tables per series |
| `Application/Game/Rules/SeasonRulesProfiles.cs` | Weekend format + rules per series/era |

### Finance System

| File | Purpose |
|------|---------|
| `Domain/Management/Finance/TeamFinanceState.cs` | Core financial state aggregate |
| `Application/Game/Finance/FinanceService.cs` | All financial operations |
| `Application/Game/Finance/SeriesEconomyProfiles.cs` | Curated economy data per series |
| `Infrastructure/Finance/SqliteFinanceRepository.cs` | Finance persistence |
| `UI/Components/Pages/GameFinances.razor` | Finance UI page |

### Staff System

| File | Purpose |
|------|---------|
| `Domain/Management/Personnel/StaffMember.cs` | Key staff entity |
| `Domain/Management/Personnel/TeamStaffStructure.cs` | Team role slot assignments |
| `Application/Game/Staff/StaffService.cs` | Staff operations |
| `Application/Game/Staff/StaffStructureProfiles.cs` | Role structure per series |
| `Infrastructure/Staff/SqliteStaffRepository.cs` | Staff persistence |
| `UI/Components/Pages/GameStaffOverview.razor` | Staff management UI |

### Car / Development System

| File | Purpose |
|------|---------|
| `Domain/Management/Car/CarSnapshot.cs` | Car state with attributes |
| `Domain/Management/Car/DevelopmentProject.cs` | Active/completed development projects |
| `Application/Game/Car/CarDevelopmentService.cs` | All car/development operations |
| `Application/Game/Car/CarPerformanceCalculator.cs` | Derives attributes from parts |
| `Infrastructure/Car/SqliteCarRepository.cs` | Car/development persistence |
| `UI/Components/Pages/CarParts.razor` | Live car overview and technical state page |
| `UI/Components/Pages/RnDProjects.razor` | Live development management page |

### UI Layout and Navigation

| File | Purpose |
|------|---------|
| `UI/Components/Layout/InGameLayout.razor` | In-game layout with bottom nav |
| `UI/Components/Dashboard/BottomNavBar.razor` | 5-item fixed navigation bar |
| `UI/Components/Dashboard/AdvanceConfirmSheet.razor` | Season advance dialog |
| `UI/Components/Pages/Dashboard.razor` | Main management hub |

### Infrastructure

| File | Purpose |
|------|---------|
| `App/Infrastructure/MauiDriverDatabaseSource.cs` | Loads `fia_drivers.sqlite` |
| `Infrastructure/Contracts/SqliteGameStateDatabase.cs` | Game state SQLite connection |
| `Infrastructure/Game/JsonGameSessionRepository.cs` | Session save/load (JSON) |

---

## Recommended Maintenance Rules for This Document

When updating this file:

* describe what exists now, not only what is planned
* prefer concrete names over abstract wording when known
* clearly label placeholder systems
* update architectural diagrams/flows when major pipelines change
* keep future intent in separate roadmap/spec documents when possible

This file should stay focused on **current architecture**, not become a dumping ground for all future design ideas.

---

## Summary

The project is a 5-layer Clean Architecture (.NET MAUI + Blazor WebView) with:

* Read-only historical world data in SQLite (`fia_drivers.sqlite`)
* Mutable game state in SQLite (separate game-state database) and JSON (session saves)
* Interface-based DI throughout; all services as singletons
* No event bus — synchronous orchestration via `TimeProgressionService`
* Test coverage exists, but it is split between a legacy smoke harness and an early conventional test structure

**Fully implemented systems:** historical data, encyclopedia browsing, save/team selection, dashboard, calendar progression, championship state, rules engine, finance, staff management, car/development management UI and backend, contracts, negotiations, inbox.

**Placeholder / in progress:** some dashboard stub values, public Step 8 diagnostics/reporting consumption, persistence for runtime/weekend continuity, and broader track-demand dataset coverage.

**Immediate next target:** decide whether the next Step 8 batch should expose the new internal diagnostics through a player-facing observability/reporting layer or persist selected continuity once the surrounding weekend/save lifecycle genuinely requires it.

## Step 7C Update (2026-03-12)

Car / Development UI is no longer a placeholder.

Current architecture update:

* `CarParts.razor` and `RnDProjects.razor` now consume `CarDevelopmentService` view models
* the application layer owns grouped car summaries, launch availability, blocked project reasons, and recent upgrade visibility
* `ICarRepository` / `SqliteCarRepository` now expose part history for upgrade comparisons
* the remaining major follow-up is simulation integration and deeper staff influence, not the basic UI connection

## Layer 1 Update (2026-03-12)

Calendar / time progression is no longer only a thin next-event jump service.

Current architecture update:

* `TimeProgressionService` now expands crossed date ranges into ordered checkpoints and owns canonical date advancement
* month-boundary finance, contract expiry, project completion, and financial review now run as explicit checkpoint processors
* `RaceWeekendService.FinalizeAsync` no longer advances session date directly; it delegates post-race progression back into `TimeProgressionService`
* `AdvanceResult` is now a richer UI-facing contract rather than only previous/new date plus event
* `GrandPrixTycoon.Tests` now exists as a lightweight executable test harness and covers Step 8 bridge behavior plus key Layer 1 orchestration paths
* `GrandPrixTycoon.Tests.Unit`, `GrandPrixTycoon.Tests.Integration`, and `GrandPrixTycoon.Tests.Support` now provide a scalable test structure for new automated coverage

## Layer 2 Update (2026-03-12)

Championship season state is no longer only a standings rebuild over a completed-races marker.

Current architecture update:

* `ChampionshipService` now owns authoritative sporting season state for the active save
* official result ingestion now uses explicit `OfficialRoundResult` contracts with separate driver/team result payloads
* `SqliteChampionshipRepository` now persists `championship_season_state`, `championship_official_rounds`, `championship_official_driver_results`, and `championship_official_team_results`
* the old championship tables remain only as a legacy migration source for existing saves
* `RaceWeekendService.FinalizeAsync` now submits an official round result to Layer 2 and no longer advances `GameSession.CurrentRound` itself
* `GameSession.CurrentRound` is now treated as a synchronized projection of championship state rather than an independent sporting source of truth
* season finalization is explicit via `IChampionshipService.FinalizeSeasonAsync`, and `SeasonTransitionService` now consumes championship summary data

## Weekend Boundary Update (2026-03-12)

Weekend pipeline architecture is now more explicitly staged.

Current architecture update:

* `IRaceWeekendResolver` now returns `RawWeekendOutcome` with session-oriented raw outputs and no points fields
* `WeekendResultOfficializer` now sits between resolver output and championship ingestion, producing `OfficialWeekendResult`
* `AdvanceConfirmSheet` now calls `TimeProgressionService.PrepareRaceWeekendAsync` before opening the race page, so crossed pre-race checkpoints are processed before weekend simulation
* `RaceWeekendService.FinalizeAsync` now returns `WeekendCompletionResult` and coordinates staged completion instead of exposing only side effects
* `SqliteRaceWeekendCompletionRepository` persists weekend completion stage state for visibility and guarded retry behavior
* event-based finance now uses explicit `RaceWeekendFinanceRequest` date/reference data instead of implicitly reading `GameSession.CurrentDate`
* `RaceWeekendPage.razor` now uses official processed team results for debrief presentation rather than recomputing constructor points from unofficial session data

## Layer 4 Update (2026-03-12)

Rules and official-result architecture is now stronger than the original Step 4 implementation.

Current architecture update:

* `ResolvedRoundRules` now carries explicit profile/format metadata, championship-bearing session set, team-points policy, and amendment-support flags
* `ChampionshipRulesValidator` now validates static rules datasets and raw weekend compatibility against the resolved format
* `WeekendResultOfficializer` now builds per-session championship contribution data and accumulates round totals across all championship-bearing sessions instead of assuming the feature race is the only scoring authority
* `OfficialRoundResult` now carries rules provenance and per-session championship breakdown alongside round-total driver/team results
* `ChampionshipService.ApplyOfficialRoundResultAsync` now returns `ChampionshipApplyResult` with pre/post snapshots plus driver/team standings deltas
* `race_weekend_completions` persistence now stores championship-apply output for recovery-safe debrief use
* `RaceWeekendPage.razor` now renders scored sessions generically and uses championship-apply deltas as the source for standings movement presentation

Current limit:

* the live advanced resolver still emits only qualifying + feature-race sessions, so Layer 4 is now safer and stricter than the current resolver breadth

## Layer 5 Update (2026-03-12)

Finance is no longer only a ledger plus warning badge.

Current architecture update:

* `FinanceService` now owns richer finance checkpoint outcome contracts, discretionary-spend restriction assessment, and contract-salary obligation synchronization
* recurring salary obligations now use stable finance reference IDs tied to contract identity rather than fragile name matching
* development and staff hiring now consume finance-side restriction checks before creating new discretionary commitments
* finance checkpoint summaries now expose before/after treasury, delta items, restriction state, and operations-failed state for progression/debrief consumers
* `TimeProgressionService` now marks the save as failed when finance reaches operational failure and blocks further progression/race-weekend entry for failed sessions
* weekend debrief now displays weekend finance effect details instead of treating weekend operating cost as an invisible side effect

## Layer 6 Update (2026-03-13)

Architecture correction after code verification:

* `CarParts.razor` and `RnDProjects.razor` are no longer placeholder pages; they now consume live `CarDevelopmentService` view models.
* Staff influence on development is no longer a thin ad hoc hook. The application layer now contains a dedicated `TechnicalDepartmentEvaluator` that produces `TechnicalDepartmentSnapshot` values from staff roster state and series development profiles.
* `CarDevelopmentService` now consumes that snapshot to build and persist launch-time `DevelopmentExecutionPlan` records and completion-time `DevelopmentOutcomeBreakdown` records.
* `DevelopmentProject` persistence now stores execution-plan and outcome-breakdown JSON so in-flight projects remain tied to the launch snapshot rather than live staff changes.
* Current architectural risk is no longer "missing UI" or "no staff wiring"; it is formula tuning, AI adoption, and keeping explanation payloads aligned with the calculations.

## Layer 7 Update (2026-03-13)

Simulation-bridge architecture is now stronger than the earlier first-pass Step 8 implementation.

Current architecture update:

* `RaceWeekendSimulationContext` now carries explicit `SeriesSlug`, `SeriesSimulationProfile`, and per-entrant hook inputs rather than only track profile plus generated driver values
* `SeriesSimulationProfileProvider` is now the simulation-side configuration source for energy-deployment activation, hardware differentiation, setup influence, tire influence, reliability influence, and spec-series compression
* `TrackDemandProfile` now includes aggregate demand summaries, while each `MinisectorDefinition` carries tire stress, reliability stress, and energy relevance
* `RaceWeekendSimulationBridge` now returns `EntrantEventPerformanceProfile` objects with base car attributes, authoritative per-minisector performance, separated modifier channels, session-pace outputs, and explanation payloads
* `AdvancedRaceWeekendResolver` now consumes bridge-owned session pace and exposure outputs instead of reading a thinner ad hoc bridge model

Current limit:

* the live bridge still uses curated built-in track profiles as authored-layout fallback
* wet behavior is now real in the shell, and weekend weather truth is now resolved upstream once per weekend; intra-session weather evolution and forecast/player-facing weather are still deferred
* mental and racecraft are now real deterministic runtime layers, but broader full-grid continuity, public observability, and persistence remain intentionally deferred; future driver/setup/tire/weather systems should keep plugging into the established hook contracts rather than replacing the bridge contract

## Driver Model Foundation Update (2026-03-23)

Step 8 now has a real driver-model foundation layer rather than only scalar bridge hooks.

Current architecture update:

* `GrandPrixTycoon.Domain/Simulation/Drivers` is now the shared source of truth for `MinisectorPhase`, `MinisectorSpeedClass`, update-boundary enums, and the first canonical driver-model contract families
* the root ownership split is explicit in code: `DriverProfileTruth`, `DriverDynamicState`, `DriverFamiliarityState`, `DriverRelationshipState`, `DriverBeliefEstimateState`, and non-persistent `DriverDerivedOutputs` are separate types
* `SimulationEntrant` now carries `DriverSimulationFoundation`, which groups driver-owned state with external refs (`SetupBalanceState`, `VehiclePerformanceState`, `WeatherTrackState`, `TireSetState`, `TireCompoundDefinition`, `SessionContext`, `DriverDrivingIntentContext`) without merging those ownership domains
* `RaceWeekendSimulationBridge` now runs a dedicated `IDriverSimulationPipeline` across each minisector before aggregating back into the unchanged `SimulationBridgeResult` / `EntrantEventPerformanceProfile` surface consumed by `AdvancedRaceWeekendResolver`
* the pipeline order is explicit and traceable: load local truth/context, derive shared outputs, fold mental runtime influence, resolve wet layer, assemble tire input, update tire truth, resolve baseline pace/mistake exposure, evaluate racecraft triggers, resolve racecraft, apply immediate consequences, process mental triggers, finalize minisector
* track-layout runtime/tool code now references the domain minisector enums directly, so authored layout JSON and the Step 8 shell share one enum source
* shared derived outputs and Tire Model V2 dry behavior are now real deterministic stages, and the wet-weather stage is also now a real deterministic modifier layer on the same single runtime path
* setup and reliability runtime refs are now seeded non-neutrally in `DriverPerformanceProfileFactory` from live car/track/series context rather than entering the shell as mostly flat defaults
* `RaceWeekendSimulationContextFactory` now resolves one hidden `WeekendWeatherTruth` per weekend through `IWeekendWeatherTruthResolver`, and stores it on the Step 8 application-layer weekend context rather than in driver truth containers
* `RaceWeekendSimulationBridge` now projects `SessionWeatherTruth` onto session-local `WeatherTrackState` just before running the shell for `Qualifying` and `FeatureRace`, so `WeatherTrackState` is now a runtime projection, not the upstream owner of weather truth
* tire input assembly and baseline local pace resolution now propagate wet/setup/reliability context through the live runtime without widening the bridge-facing result family
* `DriverPerformanceProfileFactory` now seeds setup mismatch and reliability context from richer car, track, driver, and session inputs so non-neutral setup and issue context enter the shell with more realistic runtime shape
  * mental runtime influence is now real and deterministic:
    * runtime influence outputs are derived before wet/racecraft consumers read them
    * mental transitions now own bounded updates to confidence, pressure, recovery, form, and limited morale
    * `DriverMentalLifecycleCoordinator` now accumulates minisector mental evidence into lap summaries and commits additional bounded mental truth at lap, session, and weekend boundaries without changing persistence ownership
  * relationship write-backs remain conservative and narrowly scoped rather than becoming a full new relationship-management subsystem
  * racecraft is no longer a dormant compatibility seam:
    * the live shell now resolves overtakes, defense, starts/restarts, traffic, and issue-management interventions through deterministic event-local outputs
    * `Step8SessionRaceStateOwner` now owns runtime-only projected local order, nearby pairing, ongoing battle continuity, traffic pressure continuity, and issue-management continuity across minisectors within a session shell run
* `RaceWeekendSimulationBridge` now orchestrates the shell around that owner instead of inventing full local battle state ad hoc inside the bridge loop
* `RacecraftContinuityContext` is now the internal continuity packet flowing from the owner into racecraft event resolution
* internal `Step8SessionProjectionModel` logic now centralizes projected-order scoring, broader per-session field snapshots, bounded session carryover summaries, and structured comparative startup diagnostics so qualifying can feed comparative context into the next Step 8 session without widening public results
* `Step8SessionRaceStateOwner` now consumes that field snapshot and owns broader nearby-order pressure/threat continuity, bounded attack/defense target selection, traffic continuity, and issue-management continuity across minisectors inside the same runtime session
* internal `Step8CompetitiveContextDiagnostics` records plus `RaceWeekendSimulationBridge.BuildInternal(...)` now provide deterministic test-facing access to startup carryover, projection breakdowns, and owner window traces without changing the public bridge/result family
* immediate local consequences now adjust belief state and local execution/pace/mistake exposure on the same shell path before mental transition processing
* the public bridge-facing contract remains unchanged even though the internal Step 8 shell is materially deeper

  Current limit:

* shared derived outputs, the Tire Model V2 dry path, wet-weather behavior, mental runtime/transitions, racecraft event resolution, deeper setup follow-through, broader issue-management follow-through, and bounded session-to-session competitive carryover are now real deterministic implementations on the live shell
* lap/session/weekend mental cadence depth, broader event-scoped comparative continuity, and a stronger upstream session race-state owner are now implemented on the live shell
* broader relationship interaction handling, player-facing observability/reporting beyond the unchanged bridge surface, and persistence of runtime continuity remain intentionally incomplete
* weekend weather truth is fixed per simulated session for the full session run; intra-session evolution, drying-line sophistication, and player-facing forecast/reporting are still deferred
* driver-model truth/runtime state, bounded session carryover, session race-state continuity, and weekend weather truth are not yet persisted outside the current race-weekend assembly path

## Driver Observability Update (2026-03-24)

Step 8 now also has a first live player-facing knowledge layer on top of the hidden runtime shell.

Current architecture update:

* `GrandPrixTycoon.Domain/Simulation/Drivers/DriverObservabilityContracts.cs` now owns a separate observability/reporting contract family rather than reusing hidden driver truth containers
* the canonical split is now explicit in code:
  * hidden truth and runtime truth remain in `DriverModelRoot`, dynamic/familiarity/relationship state, weather truth, tire truth, and runtime diagnostics
  * player/team knowledge now lives in `DriverObservabilityState`, `DriverEvidenceLedger`, domain-scoped `BeliefEstimate` blocks, `DriverReportingState`, and `DriverVisibilityFlags`
* `RaceWeekendSimulationBridge.BuildInternal(...)` still keeps the public `SimulationBridgeResult` family unchanged, but now also emits internal per-session/per-entrant observability-ready diagnostics for:
  * projection breakdowns
  * startup context
  * owner continuity windows
  * carryover summaries
  * session mental summaries
  * minisector execution outputs
* `Step8BridgeArtifactStore` now provides a bounded same-run in-memory handoff from the authoritative Step 8 bridge/resolver path into later debrief/report generation
* `DriverWeekendObservabilityService` in `Application/Game/RaceWeekend/` now owns:
  * evidence ingestion from the internal Step 8 artifact
  * belief-state recomputation
  * visibility gating
  * report generation from belief state only
* `RaceWeekendService.FinalizeAsync(...)` now consumes that service and attaches a `WeekendDriverDebrief` payload to `WeekendCompletionResult`
* `RaceWeekendPage.razor` is the first live player-facing consumer and renders driver debrief cards for the player team after official weekend completion
* `DriverReportingState` now also carries bounded delivery records plus latest-insight summaries for player-facing reuse
* new `Application/Game/Drivers/DriverInsightRuntimeStore`, `IDriverStep8StateRepository`, and `DriverInsightService` now sit above the same observability output and own:
  * persisted player-team observability state keyed by observer organization + driver
  * runtime caching of latest player-team driver insight cards keyed by game + driver
  * inbox delivery orchestration for top-priority newly changed insights
  * duplicate suppression by surface + driver + report-type + content-hash using persisted delivery records
* `RaceWeekendService.FinalizeAsync(...)` now publishes the same player-team debrief into that delivery service after observability is built, rather than creating a second reporting path
* `RaceWeekendService.FinalizeAsync(...)` now also persists final `DriverDynamicState` for all entrants through the same bounded Step 8 repository before the same-run artifact is cleared
* `RaceWeekendSimulationContextFactory.CreateAsync(...)` now overlays persisted `DriverDynamicState` onto newly seeded driver foundations while leaving familiarity, relationship, and weather ownership unchanged
* `GameTeamOverview.razor` is now the second live management-facing consumer after `RaceWeekendPage.razor`, rendering a `Driver Insights` card from persisted observability state with runtime caching as a convenience layer
* MAUI DI now wires the same deterministic Step 8 runtime stages used by the live shell/tests rather than older placeholder stage registrations for mental/racecraft/immediate consequence flow

Current limit:

* only player-team `DriverObservabilityState` and all-entrant `DriverDynamicState` now persist; broader Step 8 runtime continuity is still intentionally bounded
* live consumers are now the race-weekend debrief, persisted inbox messages, and `GameTeamOverview.razor`; broader dashboard/scouting/history flows are still deferred
* `DriverSimulationFoundation.BeliefEstimateState` remains as a bounded internal compatibility packet, but the observability aggregate is now the authoritative source for evidence, belief, gating, and report generation
* the internal bridge artifact store is intentionally in-memory and event-local for now; save/load restores observability from persisted observability rows and restores hidden runtime continuity only from persisted dynamic state, not from bridge replay
* `DriverRelationshipState`, `DriverFamiliarityState`, `WeekendWeatherTruth`, `Step8SessionCarryoverSummary`, and `Step8SessionRaceStateOwner` continuity still remain transient and are reconstructed or discarded on load rather than persisted as truth

## Driver Model Structural Hardening Update (2026-03-24)

Step 8 driver-model architecture is now through its major structural hardening pass without changing the public race-result family.

Current architecture update:

* the live Step 8 stack now reads bounded strength/threshold surfaces from a single validated tuning root: `Step8DriverModelTuning`
* the app ships `Resources/Raw/data/simulation/step8-driver-model-tuning.json`, and MAUI startup loads and normalizes it once before wiring the live runtime services
* the tuning boundary is explicit in implementation:
  * structure, ownership, update order, and public DTO shape remain code-owned
  * tuning now covers coefficients, clamps, thresholds, and weights for profile seeding, bridge projection, dry/wet runtime, mental runtime/lifecycle, racecraft, and observability
* authoritative live stage names now reflect their real behavior instead of migration-era placeholder naming:
  * `DeterministicSharedDriverDerivationStage`
  * `DeterministicTireInputAssemblyStage`
  * `DeterministicTireModelStage`
  * `DeterministicBaselineDriverPerformanceStage`
* `DriverSimulationNeutralDefaults` now owns neutral builder helpers; live behavior is no longer described as placeholder scaffolding where it is already authoritative
* the internal belief compatibility packet was renamed to `DriverBeliefEstimateState` / `BeliefEstimateState` to make its bounded role explicit and to avoid implying that it is the player-facing knowledge authority
* deterministic regression hardening now includes:
  * shipped-config equivalence checks against code defaults
  * stage-order protection under custom tuning
  * renamed production-stage wiring checks
  * a serialized `Step8BridgeBuildArtifact` snapshot fixture for a stable scenario
  * observability threshold hardening and persistence non-leakage checks

Current limit:

* `DriverBeliefEstimateState` still exists as an internal compatibility/helper packet for the live shell, but it remains non-persisted and non-authoritative next to observability state
* broader Step 8 persistence remains intentionally bounded to persisted `DriverObservabilityState` for the player team and persisted `DriverDynamicState` for entrants
* Step 8 structural work is now largely complete; the remaining deeper work is calibration, data breadth, and later lifecycle-driven durability only when concrete gameplay flows require it

## Track Tool Update (2026-03-14)

Track authoring architecture is now broader than the earlier structured-import-only pass.

Current architecture update:

* `GrandPrixTycoon.TrackLayoutTool` now supports raster-map import alongside scaffold JSON and CSV
* shared application-layer raster contracts now cover preprocessing/extraction requests plus post-extraction validation and point simplification helpers
* bitmap loading, thresholding, rotation, and candidate centerline extraction remain WPF-local services inside the tool project rather than leaking image-processing concerns into runtime projects
* raster preprocessing is now alpha-aware and polarity-aware; transparent pixels are treated as background by default and the tool can run explicit or auto foreground polarity selection for common PNG map styles
* raster extraction now uses two families:
  * `SingleStroke` keeps the lightweight thinning/graph path for already-thin line art
  * `TrackBand` now uses a distance-field-driven medial-axis approximation with ridge extraction, radius-aware pruning, dominant-cycle scoring, and final resampling/smoothing
* raster extraction now also supports an `Auto` mode that infers `SingleStroke` vs `TrackBand` from mask density and scores candidates with border/frame penalties instead of relying mainly on closed-loop + point count
* the raster review window now hands accepted `TrackGeometryImportResult` objects back into the existing `MainWindowViewModel.ImportGeometry(...)` path, so authored-layout normalization and save behavior remain unchanged
* the tool now keeps `Geometry.IsClosedLoop` as real editor state instead of collapsing all imported scaffolds into closed loops
* raster review now has a narrow cleanup layer over the imported point list before acceptance: selected-range removal, selected-point deletion, open-tail trimming, explicit close-loop, preview-stage point insertion, point dragging, and reversible smoothing preview/apply controls
* raster review now exposes foreground-polarity selection, alpha-threshold tuning, richer preview diagnostics, and a one-click opposite-polarity retry path when auto mode misclassifies the image
* preview diagnostics now surface extraction family, medial-axis pixel count, radius stats, dominant-cycle score, and final review-point count in addition to the earlier component/border metrics
* raster smoothing is handled by a dedicated tool-local `RasterImportSmoothingService`, which preserves point count/order in pixel space and validates on apply without reusing the destructive point-simplification path
* raster simplification now uses a minimum point floor so closed-loop candidates do not silently collapse into triangle-like geometry during review-state rebuilds
* canonical authored-layout save now blocks open scaffolds and self-crossing geometry even though the editor can still preview/import them for cleanup

Current limit:

* runtime gameplay still does not load authored layout JSON; the authored-content gap has shifted back to runtime lookup/loading rather than authoring/import workflow coverage
