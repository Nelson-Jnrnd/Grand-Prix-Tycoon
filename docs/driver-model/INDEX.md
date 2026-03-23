# Driver Implementation Specs — Milestone B Starter

This bundle extends the implementation-oriented transformation of the driver-model design work through the context, event, state-transition, and orchestration layers.

## Included files

1. **Driver Simulation Contract**  
   Canonical foundation document for vocabulary, enums, subsystem boundaries, truth layers, update cadence, and minisector runtime semantics.

2. **Driver Model State Ownership Spec**  
   Canonical ownership reference for permanent truth, temporary truth, contextual state, relationship state, external subsystem ownership, and player-belief separation.

3. **Tire Model V2 — Implementation Spec**  
   Subsystem-level engineering spec with exact tire-side state containers, runtime input/output contracts, persistence rules, driver-to-tire hooks, and per-minisector update order.

4. **Driver Derived Outputs Spec**  
   Canonical shared runtime packet for phase execution, mistake exposure, tire interaction, balance tolerance, and racecraft-facing derived outputs used by downstream layers.

5. **Wet Weather Behavior — Implementation Spec**  
   Canonical wet-context modifier spec defining `WeatherGripContext`, wet-adjusted runtime outputs, wet-to-tire interface outputs, wet-to-mental hooks, and wet-to-racecraft context without introducing a stored `wetSkill` stat.

6. **Racecraft Event Resolution Spec**  
   Canonical event-resolution spec defining racecraft triggers, preconditions, event-local context packets, overtake/defense/start/restart/traffic/issue-management pipelines, and local timing-position-stability consequences without introducing stored headline racecraft stats.

7. **Mental State Transitions Spec**  
   Canonical state-transition spec defining confidence, morale, pressure, recovery, directional relationship updates, cross-weekend carryover, and cooperation/obedience runtime outputs without rewriting permanent driver talent.

8. **Driver Simulation Update Order Spec**  
   Canonical orchestration spec defining cadence boundaries, the per-minisector runtime pipeline, event-trigger insertion points, deferred mental commits, and authoritative write-back timing across the driver, wet, tire, racecraft, and mental layers.

9. **Driver Model Tuning Boundaries**  
   Canonical boundary spec separating architectural structure from tunable coefficients, thresholds, curves, placeholder formulas, and config-driven behavior while protecting the model's non-negotiable guardrails.

10. **Driver Observability and Reporting Spec**  
   Canonical observability spec defining hidden truth vs player belief separation, evidence acquisition, belief update rules, visibility gates, and confidence-limited scouting/testing/session reporting without leaking exact simulation truth.

11. **Driver Model Validation Plan**  
   Canonical validation scaffolding spec defining contract tests, deterministic subsystem scenarios, cross-layer integration tests, persistence roundtrips, replay/regression suites, and architectural non-regression assertions protecting the full driver-model stack.

12. **Driver Model Implementation Task Breakdown**  
   Canonical execution-oriented work package translating the completed driver-model spec stack into engineering milestones, subsystem tasks, dependencies, vertical slices, implementation deliverables, and definitions of done for code, tests, config, diagnostics, and regression safety.

13. **Implementation Prompts Pack**  
   Canonical coding-agent prompt pack translating the completed driver-model implementation stack into reusable implementation prompts for contracts, orchestration, shared outputs, tire, wet, mental, racecraft, observability, validation, and hardening work.

## Notes

- These documents are written to fit the style and decisions already locked in the Step 01–09 driver-model bundles.
- They are not balancing documents.
- Their purpose is to make later implementation specs shorter, stricter, and less ambiguous.
- The wet-weather layer is defined as a deterministic modifier/context layer on top of the shared derived outputs and Tire Model V2 interfaces.
- The racecraft layer is defined as an event-driven resolution system consuming shared derived outputs, wet context, tire support, and local battle geometry rather than stored generic racecraft headline stats.
- The mental layer is defined as a multi-cadence state-transition system that owns temporary psychological state and directional relationship write-backs while exposing reusable runtime influence outputs.
- The update-order layer is defined as the canonical orchestration contract that makes the other specified layers execute coherently as one deterministic simulation pipeline.
- The tuning-boundaries layer is defined as the canonical contract separating stable simulation architecture from externally tunable behavior, placeholder formulas, and calibration-friendly coefficient groups.
- The observability/reporting layer is defined as the canonical belief-and-evidence system separating what the simulation knows from what the player can infer, preserving uncertainty, source provenance, and confidence-limited reporting.
- The validation-plan layer is defined as the canonical test and regression scaffold protecting subsystem contracts, orchestration order, persistence behavior, player-knowledge separation, and the architecture's anti-drift guardrails.
- The implementation-task-breakdown layer is defined as the canonical bridge from architecture specs to executable engineering work, organizing the stack into milestones, workstreams, vertical slices, and acceptance gates.
- The implementation-prompts-pack layer is defined as the canonical coding-agent bridge from execution planning to repository work, packaging the spec stack into reusable, bounded prompts for Claude Code, Codex, or similar agents.

## Suggested next step

- The implementation-spec roadmap and first execution breakdown are now complete.

The next logical artifact is now a repository-facing task board / work-order breakdown aligned with this document, since the implementation prompt pack has been completed.
