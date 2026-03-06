# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

> Design vision, gameplay priorities, and architecture expectations are in `.claude/CLAUDE.md`. Read that file first for context on what to build and why.

---

## Tech stack

- **.NET 10 / C#** — all projects target `net10.0`
- **MAUI** — cross-platform host (Windows, Android, iOS, macCatalyst)
- **Blazor** (Razor components inside a MAUI WebView) — all UI
- **MudBlazor 8.15.0** — Material Design component library
- **SQLite** (Microsoft.Data.Sqlite 9.0.0) — both historical data and game state
- **NuGet** — package management via `.csproj` files

---

## Build & run

```bash
# Build the solution
dotnet build GrandPrixTycoon/GrandPrixTycoon.slnx

# Run the app (Windows target)
dotnet run --project GrandPrixTycoon/GrandPrixTycoon.App/GrandPrixTycoon.App.csproj
```

There are no test projects, lint scripts, or CI pipelines at this time.

---

## Project structure

```
GrandPrixTycoon/
├── GrandPrixTycoon.Domain/         Pure domain entities, no external deps
├── GrandPrixTycoon.Application/    Use cases, services, interfaces, DTOs
├── GrandPrixTycoon.Infrastructure/ SQLite & JSON data access implementations
├── GrandPrixTycoon.UI/             Blazor Razor components & pages
└── GrandPrixTycoon.App/            MAUI entry point, DI container, platform code
```

Dependency rule: `Domain ← Application ← Infrastructure`, `Application ← UI`, `App → all`.

---

## Architecture

### Layer responsibilities

| Layer | Responsibility |
|---|---|
| **Domain** | Entities (`GameSession`, `Contract`, `Negotiation`), value objects, no framework deps |
| **Application** | `*Service` — orchestration; `I*Catalog` / `I*Repository` — abstraction interfaces; DTOs |
| **Infrastructure** | `Sqlite*` — SQLite implementations; `Json*` — JSON implementations |
| **UI** | Blazor pages and components; injects Application services only |
| **App** | `MauiProgram.cs` — registers everything as `Singleton`; MAUI WebView host |

### Key patterns

**Catalog vs. Repository**
- `I*Catalog` (e.g. `IDriverCatalog`, `ISeriesCatalog`) — read-only access to historical FIA data
- `I*Repository` (e.g. `IContractRepository`, `INegotiationRepository`) — read/write game state

**Database-per-game**
Each save gets an isolated `game_{gameId}.sqlite` file (contracts, negotiations, inbox). Concurrency is guarded by a `SemaphoreSlim` keyed on game ID inside `SqliteGameStateDatabase`.

**Ambient session context**
`ICurrentGameSession` / `CurrentGameSession` is a singleton ambient that holds the active game ID, team, and series. UI components read from it and subscribe to `OnSessionChanged` for reactive updates.

**All DI lifetimes are Singleton** — appropriate for a single-user MAUI app with no per-request scoping.

### Data sources

| Source | Contents |
|---|---|
| `fia_drivers.sqlite` (~36 MB) | Read-only historical data: series, seasons, races, drivers, teams, results (2000–2025) |
| `game_{id}.sqlite` | Per-save mutable state: contracts, negotiations, inbox |
| `game_sessions.json` | Save list metadata |
| `countries.json` | Country reference data |
| `personnel.json` | Personnel roster seed data |

Historical data is the source of truth for series, seasons, races, drivers, and team entries. Game features should map from this data rather than recreating it.

### UI routing

Pages live in `GrandPrixTycoon.UI/Components/Pages/`. Navigation uses Blazor's `NavigationManager`. Layouts:
- `MainLayout` — unauthenticated / pre-game screens
- `InGameLayout` — bottom navbar with Dashboard, Roster, Negotiations, etc.

---

## Domain model quick reference

```
GameSession         — save state: SeriesId, TeamId, CurrentDate, CurrentSeasonId
Contract            — employment: PersonName, Role, Salary, clauses (Exit/Bonus/Extension)
Negotiation         — state machine: Status, list of NegotiationProposal with diffs
```

`GameSession.AdvanceTo()` and `GameSession.TransitionToSeason()` are the hooks for the calendar/season progression system currently being built.
