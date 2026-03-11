# Project Vision

## Purpose

This document defines the high-level vision for the motorsport management game. It is meant to stay relatively stable over time and act as the reference point for feature decisions, prioritization, and architectural choices.

It should answer:

* what fantasy the game delivers
* what kind of management experience it aims to create
* what the player is expected to do
* what the project values and avoids
* how realism and abstraction should be balanced

---

## Core Fantasy

The game is a **motorsport management game built on real historical motorsport data**.

The player takes the role of a **team manager**, leading a real team in a real championship season, making high-level strategic decisions across sport, finance, staff, and technical development.

The fantasy is not to roleplay every employee or click through every operational detail. The fantasy is to:

* take control of a motorsport organization
* understand its strengths and weaknesses
* make the right strategic decisions over time
* guide its sporting and financial future
* build a stronger team identity through management choices

The player should feel like they are running a real racing team, not just moving numbers around in abstract menus.

---

## Player Promise

The game promises the player that:

* they will manage **real motorsport series, seasons, teams, and drivers**
* their decisions will have meaningful medium- and long-term consequences
* teams will feel different because of their finances, staff, car, and context
* the game will be grounded in believable motorsport logic
* complexity will serve strategy, not micromanagement for its own sake

The player should feel that every season tells a credible motorsport story shaped by:

* team choice
* driver and staff decisions
* budget pressure
* technical development
* championship rules
* race outcomes

---

## Design Pillars

### 1. Real-world motorsport structure

The game is rooted in real historical series, teams, drivers, seasons, and race results.

Real data is not only flavor. It is part of the game’s identity and should shape:

* the available world
* the championships
* the participants
* the rules context
* the credibility of the career/season experience

### 2. Management over micromanagement

The game should focus on meaningful strategic choices, not busywork.

The player should make decisions such as:

* who to hire
* where to spend money
* how to develop the car
* how to build the organization
* how aggressively to pursue performance

The player should generally not be forced into excessive low-level control unless it creates real strategic value.

### 3. Teams as organizations, not just entries

A team should feel like a real structure with:

* financial strengths and weaknesses
* key staff
* technical identity
* development potential
* long-term trajectory

Different teams should not only differ by current results. They should differ by organizational reality.

### 4. Data-driven, modular systems

The game should be built around clear systems and replaceable modules.

Rules, finances, staffing, and technical progression should be:

* modular
* data-driven
* extensible
* cleanly integrated

This allows support for multiple series, formats, and future expansion without fragile hardcoding.

### 5. Believable realism, not full simulation obsession

The game should aim for **believable motorsport realism**, not perfect engineering or accounting realism.

It should feel authentic and internally coherent, while remaining understandable and playable.

Where realism and usability conflict, the preferred answer is usually:

* preserve the spirit of motorsport reality
* abstract the implementation into a cleaner management-game system

### 6. Long-term progression matters

The game should create meaning not only within a race weekend, but across:

* a season
* multiple seasons
* a team’s organizational evolution

Good management should reshape a team over time.

---

## Intended Player Experience

The player experience should feel like:

* choosing a team with a specific identity and challenge
* entering a season with real context and constraints
* managing the team between race weekends
* making tradeoffs in money, staffing, and development
* seeing those decisions reflected in competitiveness over time
* progressing through a credible championship structure

The game should support different kinds of team stories, for example:

* a rich team trying to convert resources into dominance
* a small team surviving through careful management
* a rebuilding team improving its organization over multiple seasons
* a team taking technical risks to punch above its weight

---

## Scope of Management

The player is primarily responsible for high-level team management.

That includes:

* team selection and save progression
* contracts and personnel decisions
* financial management
* staff and organizational building
* car development direction
* navigating the season calendar and championship progression

Over time, the game may grow into deeper systems, but the core scope should remain centered on **strategic leadership of a motorsport team**.

---

## What the Game Is Not Trying to Be

The project should avoid drifting into the wrong fantasy.

It is **not primarily**:

* a race engineer simulator
* a setup micromanagement simulator
* a CAD/CFD engineering sandbox
* a pure spreadsheet economy game
* a story-first visual novel
* an arcade race game

Those elements may influence subsystems, but they are not the core promise.

---

## Realism and Abstraction Philosophy

The project should use a layered approach:

* store meaningful management-facing attributes and states
* derive detailed behavior from those systems internally
* avoid fake headline stats when they should instead emerge from deeper factors

Examples of this philosophy:

* no single “overall pace” stat as the true foundation of a car
* no universal hardcoded rules for all series
* no shallow “team strength” abstraction where organizational systems should exist

At the same time, the game should avoid unnecessary detail where the player cannot act meaningfully on it.

The correct question is not “is this realistic enough?” but:
**does this create believable motorsport behavior through management decisions the player can understand and influence?**

---

## Historical Data Philosophy

The project uses real historical data as the foundation of the game world.

However, not every system needs exact historical reconstruction.

The intended approach is:

* use real historical entities and structures wherever practical
* use curated approximations where exact real-world data is unavailable or unnecessary
* prefer believable and scalable systems over false precision

This is especially important for areas such as:

* team finances
* staff quality
* technical baselines
* development potential

---

## Core Gameplay Loop

The long-term game loop should resemble:

1. Start or load a save
2. Select or continue managing a team
3. Review the current team state
4. Make management decisions between events
5. Progress through the season timeline
6. Reach a race weekend
7. Resolve the race weekend
8. Update standings, finances, and organizational state
9. Continue to the next event
10. End the season and carry consequences forward

The key idea is that the race weekend is important, but it sits inside a broader management loop.

---

## Team Identity Model

A team’s identity should emerge from several interacting pillars:

* championship/series context
* financial situation
* staff quality and structure
* car technical profile
* driver lineup
* long-term strategic choices

The player should quickly understand that choosing a team means choosing:

* a challenge
* a budget reality
* an organizational profile
* a technical baseline
* a path of progression

---

## Technical Vision for Systems

From a systems point of view, the project should evolve through clear layers such as:

* calendar and season progression
* championship state and rules
* finance and budget
* staff and team organization
* car performance and development
* race simulation
* long-term progression systems

Each layer should integrate with the others through clean domain boundaries.

The project should prefer:

* explicit state
* clear ownership
* modular services
* data-driven configuration
* replaceable simulation layers

It should avoid:

* hardcoding rules inside unrelated systems
* duplicating business logic across UI and backend
* tightly coupling temporary placeholder systems with long-term foundations

---

## Competitive Identity Across Series

The game should support many kinds of series with different organizational and technical realities.

That means:

* rules should vary by series and era
* finances should vary by series
* staff structures should vary by series
* technical development should vary by series
* spec and non-spec series should feel different

The game should therefore aim for a shared architecture with configurable behavior rather than separate code paths for every championship.

---

## Long-Term Product Direction

In the long run, the game should become a strong management sandbox where:

* historical motorsport structure gives authenticity
* systems interact in meaningful ways
* each team offers a different strategic experience
* seasons produce emergent sporting narratives
* organizational and technical progression create attachment over time

The player should feel that success comes not from exploiting a simplistic formula, but from understanding how motorsport organizations work and making better strategic decisions than their rivals.

---

## Success Criteria for the Vision

The vision is being fulfilled if the game increasingly makes the player feel that:

* team choice matters
* every system reinforces the management fantasy
* technical, financial, and organizational decisions interact credibly
* race results feel like the consequence of broader management work
* realism supports gameplay instead of blocking it
* the project remains extensible without losing coherence

---

## Summary

This project is a **data-driven motorsport management game** centered on **leading real teams through real championship structures**.

Its core identity is built on:

* real-world motorsport context
* strategic management decisions
* organizational progression
* believable realism
* modular systems
* long-term team building

The goal is to create a game where the player is not just watching results, but actively shaping the sporting, financial, and technical future of a racing team across seasons.
