# Validation of the driver values

> The figures of sections 1 and 2 were run on the values of the end of 2026. The published values are now those of 1 January 2027, at most two points away for each driver, and the order of the first and the last does not change. See METHOD.md.

**Verdict: the method passes. No value of the 20 has to change before use.** Do not narrow Pace. The larger problem is in the race engine: it makes Pace count about twice too much in the race, and Racecraft about a quarter of what it should.

The validator did not design the method. Simulations use the game's own engine with 20 identical cars (the harness runs `RaceWeekend` of F1-Management-Game-Specs; it is not kept here).

## 1. Equal cars, six circuits

New value, present value in brackets. Dry: 1,050 races a circuit. Wet: 300 a circuit. Gap = seconds to the fastest in qualifying.

| Driver | Pace | Mean place | Wins % | Podiums % | Gap s | Place, wet |
|---|---|---|---|---|---|---|
| Max Verstaan | 96 (90) | 4.6 (5.5) | 50 (28) | 68 (56) | 0.00 (0.00) | 7.8 (8.5) |
| Landon Norris | 88 (82) | 6.2 (9.0) | 12 (3) | 44 (16) | 0.16 (0.16) | 9.1 (10.0) |
| Carl Leclear | 85 (89) | 7.5 (5.9) | 7 (22) | 29 (50) | 0.22 (0.02) | 9.3 (8.6) |
| Oscar Piaster | 85 (79) | 7.6 (11.4) | 6 (1) | 28 (5) | 0.22 (0.22) | 9.5 (10.9) |
| Oliver Bearmann | 85 (84) | 7.6 (8.3) | 7 (7) | 28 (22) | 0.22 (0.12) | 9.5 (9.7) |
| Fernando Alonzo | 84 (77) | 7.8 (12.4) | 5 (1) | 25 (3) | 0.24 (0.26) | 9.7 (11.3) |
| Isack Hadjari | 82 (83) | 9.3 (8.8) | 3 (5) | 14 (19) | 0.28 (0.14) | 10.2 (10.0) |
| Pierre Gaslin | 81 (76) | 9.9 (13.1) | 2 (0) | 11 (3) | 0.30 (0.28) | 10.3 (11.5) |
| George Russel | 81 (81) | 9.9 (10.0) | 2 (3) | 11 (12) | 0.30 (0.18) | 10.2 (10.0) |
| Carlos Sainzo | 81 (84) | 10.1 (8.2) | 2 (7) | 10 (23) | 0.30 (0.12) | 10.2 (9.5) |
| Lewis Hamiltonne | 79 (83) | 10.8 (8.5) | 1 (5) | 7 (20) | 0.34 (0.14) | 10.3 (9.6) |
| Andrea Antonelle | 79 (86) | 11.3 (7.2) | 1 (11) | 6 (34) | 0.34 (0.08) | 10.8 (9.1) |
| Alex Albonn | 77 (77) | 11.9 (12.3) | 1 (1) | 4 (4) | 0.38 (0.26) | 11.1 (11.3) |
| Esteban Oconne | 77 (77) | 12.0 (12.4) | 1 (1) | 4 (3) | 0.38 (0.26) | 11.1 (11.2) |
| Nico Hulkenbergg | 76 (73) | 12.6 (14.2) | 0 (0) | 3 (1) | 0.40 (0.34) | 11.4 (12.1) |
| Gabriel Bortole | 77 (83) | 12.6 (9.1) | 0 (5) | 3 (17) | 0.38 (0.14) | 11.3 (10.2) |
| Franco Colante | 73 (73) | 14.1 (14.6) | 0 (0) | 1 (1) | 0.46 (0.34) | 11.9 (12.3) |
| Liam Lawsen | 73 (79) | 14.1 (11.7) | 0 (1) | 1 (6) | 0.46 (0.22) | 11.8 (10.9) |
| Lance Stroller | 70 (73) | 14.9 (14.6) | 0 (0) | 1 (1) | 0.52 (0.34) | 12.1 (12.1) |
| Yuki Tsunodo | 71 (77) | 15.0 (12.7) | 0 (1) | 1 (3) | 0.50 (0.26) | 12.3 (11.3) |

Per circuit, dry: mean place (present value), wins %, podiums %. The standard error of a mean place is below 0.19. Qualifying gaps are the same on every circuit within 0.01 s.

| Driver | Sakhir | Suzumi | Montevista | Silverbrook | Monzano | Interlaguna |
|---|---|---|---|---|---|---|
| Verstaan | 5.3 (6.2), 45, 59 | 5.7 (6.5), 43, 56 | 3.1 (4.1), 60, 87 | 5.5 (6.5), 42, 57 | 2.8 (3.8), 70, 89 | 5.2 (6.1), 42, 60 |
| Hamiltonne | 10.6 (8.8), 2, 10 | 10.8 (9.0), 1, 8 | 10.9 (7.8), 0, 3 | 10.8 (8.8), 2, 8 | 10.8 (7.8), 0, 4 | 10.8 (8.8), 2, 9 |
| Russel | 10.0 (10.0), 2, 11 | 9.9 (9.9), 3, 13 | 9.7 (9.9), 1, 7 | 10.2 (10.1), 2, 13 | 9.7 (9.8), 1, 10 | 10.1 (10.1), 2, 14 |
| Albonn | 11.7 (12.0), 1, 6 | 11.7 (12.1), 1, 5 | 12.3 (12.8), 0, 2 | 11.7 (11.9), 1, 6 | 12.3 (12.8), 0, 1 | 11.9 (12.2), 1, 6 |
| Hadjari | 9.7 (9.3), 3, 15 | 9.2 (8.8), 4, 16 | 8.9 (8.3), 2, 13 | 9.7 (9.3), 4, 14 | 8.9 (8.2), 1, 13 | 9.4 (9.1), 3, 16 |
| Stroller | 14.1 (13.9), 0, 2 | 14.4 (14.1), 0, 2 | 16.3 (15.9), 0, 0 | 14.2 (13.9), 0, 2 | 16.0 (15.8), 0, 0 | 14.2 (14.0), 0, 2 |

The order of the drivers is the same everywhere (each circuit correlates 0.998 or more with the average). Montevista and Monzano spread the field more only because rivals make no stop there. The game has no circuit specialists.

## 2. Against real seasons not used for the values

Values of the end of year Y-1, team-mates of year Y. Real gap: median dry qualifying gap, computed separately from the designers' code. One point is 0.02 s in the engine. Slope 1 = right spread, below 1 = values too far apart.

| Qualifying gap | Pairs | Correlation | Slope (95 %) | Mean error s (no gap assumed) |
|---|---|---|---|---|
| 2024-2026 | 34 | 0.61 | 0.64 (0.32-0.99) | 0.171 (0.199) |
| 2024 / 2025 / 2026 | 12 / 11 / 11 | 0.80 / 0.67 / 0.26 | 0.89 / 0.77 / 0.22 | 0.127 / 0.185 / 0.198 |
| 2012-2026 | 162 | 0.59 | 0.82 (0.65-0.99) | 0.181 (0.221) |
| 2012-2026, both with 30+ starts | 86 | 0.67 | **1.00 (0.78-1.21)** | 0.144 (0.198) |
| 2012-2026, one with 1-29 starts | 43 | 0.56 | 0.63 (0.35-0.94) | 0.194 (0.216) |

- **Pace should not be narrowed.** The 0.78 in METHOD.md is measured before the factor 0.8; I find 0.80 there too. The published values already contain that factor. All 20 drivers have more than 30 starts.
- **Young drivers are set too low.** The value describes the season that ended, and they improve. The method's own forecast for the next season corrects most of it (slope 0.83).
- **2026 went badly:** the values did worse than assuming no gap at all (0.198 against 0.160). One season of 11 pairs proves little, but it is the latest one.
- **Worst misses** (first driver less second, simulated / real, s): Russell-Antonelli 2026 -0.34 / +0.18; Ocon-Bearman 2025 -0.26 / +0.18; Verstappen-Hadjar 2026 -0.52 / -0.09; Lawson-Hadjar 2025 -0.18 / +0.14; Bottas-Zhou 2024 -0.14 / -0.45. Four of the five underrate a driver in the first or second season.

**Share of races ahead of the team-mate**, 2024-2026: correlation 0.64, slope 0.58 (0.28-0.82). This is the engine and not the values: with Pace narrowed to 60 % the slope is still 0.62. Per 0.1 s of gap a driver gains 14 % of the duels in the engine and 6 % in reality. A point of Racecraft gives 0.3 % or less in the engine and 1.0 % (0.55-1.5) in reality.

## 3. Drivers from elsewhere

Eight guests replaced eight of the 20 (900 dry races). Every Pace here except Vettel's (± 4) carries ± 11 points, about 6 places.

| Guest | Pace | Mean place | Gap s | Opinion |
|---|---|---|---|---|
| Álex Palou, IndyCar champion | 81 | 8.2 | 0.30 | Possible, not checkable: range from front row to back of the midfield |
| Sebastian Vettel, retired 2022 | 77 | 10.1 | 0.38 | Fair for 2022, not for his best years |
| Ayumu Iwasa, Super Formula | 73 | 12.0 | 0.46 | Believable |
| Alex Dunne, F2 champion | 68 | 13.7 | 0.56 | Believable, may be low |
| Gabriele Minì, F2 | 67 | 13.9 | 0.58 | Believable |
| Nikola Tsolov, F2 runner-up | 62 | 15.2 | 0.68 | Believable, may be low |
| Ugo Ugochukwu, F3 champion | 57 | 15.8 | 0.78 | Order right, size a guess |
| Luka Sammalisto, Italian F4 champion | 41 | 17.1 | 1.09 | Order right, size a guess (retirements of others flatter the place) |

- **39 real newcomers since 2012** support the F2 values: after one season the value had moved by +2.4 on average, spread 5.8, correlation 0.66. The stated ± 11 is careful. The big misses are upward: Russell +15, Leclerc +12, Wehrlein +11.
- **F3, F4, IndyCar, Super Formula and Formula E have almost no such check.** Use the order inside a championship, not the number as an F1 level. Racecraft, Consistency and WetWeather there are filled in, not measured.

## 4. Published opinions

Rank correlation with Pace of the 20. Nothing was tuned on it. Season opinions also reward the car and the results.

New (present): [The Race 2026](https://the-race.com/formula-1/every-2026-f1-driver-ranked-worst-best) 0.66 (0.72); [Sky 2026](https://www.skysports.com/share/13621461) 0.52 (0.56); [GPFans 2026](https://www.gpfans.com/en/f1-news/1093983/f1-driver-ratings-2026-kimi-antonelli-max-verstappen-lewis-hamilton/) 0.40 (0.52); [The Race 2025](https://www.the-race.com/formula-1/every-2025-f1-driver-ranked-from-worst-to-best/) 0.88 (0.53); [EA game, 2025 overall](https://www.ea.com/games/f1/f1-25/news/f1-25-final-driver-ratings) 0.75 (0.38); [EA 2026 pack](https://www.destructoid.com/all-f1-25-2026-season-pack-driver-ratings/) pace 0.78 (0.45), racecraft against Racecraft 0.14 (0.71), awareness against Consistency 0.69 (0.72).

The new values agree with 2025 opinions and with the game ratings; for 2026 they are no closer than the present ones. Largest disagreements: **Antonelli** (world champion, 2nd at The Race; here 11th-12th), **Lawson** (6th; here 17th-18th), **Hamilton** (4th; here 11th-12th), and the other way **Piastri** (13th; here 3rd-5th) and **Bearman** (9th; here 3rd-5th). The team principals' vote was found for 2025 only and is not used.

## 5. Verdict per skill

| Skill | Verdict | Why |
|---|---|---|
| Pace | Usable | Right spread for settled drivers; caution under 30 starts and outside F1 |
| Racecraft | Usable with caution | Predicts races ahead beyond pace in my own test; no agreement with EA; nearly silent in the engine |
| Consistency | Usable with caution | Predicts mistakes weakly (correlation -0.19; 7.1 % a start in the lowest third, 4.9 % in the highest) |
| WetWeather | Not proven, harmless | My test finds no clear effect (0.9 % a point, -0.7 to 2.5); the engine does not read it |
| TechnicalFeedback | Not validated | Not estimated; the game's old value is kept |

**To fix, in order**
1. *Engine:* before these values reach players, make race results less certain for a given Pace gap and raise the Racecraft effect about four times. Otherwise Verstaan at 96 wins half of the equal-car races. Test the size in the engine first.
2. *Drivers with fewer than 30 starts:* publish the forecast for the coming season. None of the 20 is concerned today. For the 20 the forecast moves nobody by more than 2 points, but it puts Antonelle (81) ahead of Russel (80), as in 2026. Check that the game's own ageing does not count the same growth twice.
3. *Other championships:* show F3 and F4 values as a rank with low certainty.
4. *METHOD.md:* replace "Pace may be spread too wide" by the result above.
