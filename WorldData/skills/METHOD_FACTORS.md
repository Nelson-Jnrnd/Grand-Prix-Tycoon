# Speed that depends on the circuit

**For the owner.** Pace is now split into three ratings: **Slow corners** (hairpins and chicanes), **Fast corners** (long, quick corners) and **Street circuits** (walls beside the track). Each circuit mixes them in its own way, so a driver is faster at some circuits than at others. The results show that such differences exist only faintly: about 2 points between a driver's best and worst circuit, and most errors are larger than the difference itself. A player would hardly see that. The game uses the version `game`: each profile 1.5 times larger, by one rule for all. All three ratings are **estimates, not measurements**. Street is "direction from results, size chosen for the game". Slow against Fast is "design choice, not shown by results". `measured` is only the reference: the size the results support, with one value for all corners. Nobody is a proven specialist. Six drivers with too little Formula One qualifying get no profile. Nearly all of the effect shows at Montevista; the other five circuits differ little.

**Files** (`python3 -m skills --game ...`, as before; `values20.json` does not change). In `data/skills/`: `factors20.json` (whole numbers, both versions), `factors20_details.json` (decimals, errors, Pace at each circuit, the weekends behind each profile), `factors.json` (1,822 drivers), `factors/measured` and `factors/game` (each past season, for tests). Circuit weights: `skills/circuit_weights.json`.

**At a circuit:** speed = sum of weight x rating. The weights add up to 1 and are the same for all drivers. Corner weights are **shares of cornering time**, not a count of corners or a level of downforce. They come from a simulated lap on the public track map (MIT licence); wall weights (0.5, 0.25, 0) are a judgement. **Why Monza is above Silverstone and Suzuka on Fast:** in the simulation it has only five corners; one slow chicane takes 20 % of the cornering time and the other four are taken at 134 to 174 km/h. Suzuka and Silverstone have faster corners, but also a hairpin or several slow turns (65 to 91 km/h) that take about 30 %. The map rounds off the second chicane, so Monza is probably a little too high; this is worth less than half a point.

| | Sakhir | Suzumi | Montevista | Silverbrook | Monzano | Interlaguna | Mean |
|---|---|---|---|---|---|---|---|
| Slow / Fast / Street | .67/.33/0 | .37/.63/0 | .38/.12/.50 | .34/.66/0 | .30/.70/0 | .52/.48/0 | .43/.487/.083 |

**Overall Pace** = 0.43 Slow + 0.487 Fast + 0.083 Street. This is exactly the average of the six circuits (within 1 point with whole numbers).

**How the ratings are found.** Only our own dry qualifying times, 2006 to 2026: 3,806 weekends of team-mates. From each gap the average of that pair's season is taken off, so overall Pace cannot leak in. What is left is explained by two lasting differences per driver: Fast less Slow, and Street less open circuits. Both are drawn to zero (spreads 0.15 % and 0.17 % of a lap), more so when there is little evidence. Sakhir's other layouts (2010, second race of 2020) are left out.

**The `game` version** multiplies every profile by 1.506. The aim was a median of 3.5 points between best and worst circuit with no one above 8. It starts from both differences as estimated, before the merge in `measured`. The limit of 8 decides: the median is 3.4 among the 14 drivers with a profile. Under 60 dry weekends (three seasons) the three ratings are equal. Ratings end at 100.

**Tests.** Each season from 2010 is forecast from earlier ones, against 1,000 false factors (`python3 -m skills.test_factors`, log in `tried/factors.txt`).

| | Log likelihood gained | False factors as good |
|---|---|---|
| Both factors | +5.3 ± 3.3 | under 0.1 % |
| Street alone | +4.6 ± 3.1 | 0.3 % |
| Corners alone | +1.4 ± 1.0 | 7 % |
| Both, without Pérez / Baku / Singapore | +2.3 / +2.2 / +1.4 (± 2.5 to 2.7) | 1.5 / 3.8 / 7.6 % |

**Weak points**
- **Monaco itself is not foretold.** Slope -0.45 ± 1.00 over 134 qualifyings (1 = right, 0 = no use), yet Montevista carries most of the effect. The support comes from Baku (3.5 ± 1.2) and partly Singapore (1.3 ± 0.8).
- **Without Singapore and Baku together nothing is left** (z 0.4, against 2.7 with all).
- **Not a blind test.** The factors, limits and spreads were chosen after looking at the same seasons. Weights, spreads and the 1.506 are now frozen. 2027 is the only new test: if Street fails there, set it to zero.
- **Corners are not shown by results,** and telemetry did not confirm them.
- **Team-mates share evidence.** The profiles of Alonzo and Stroller, and of Sainzo and Leclear, are partly the same weekends seen from both sides.
- **Choices, not measurements:** the 1.506, the limit of 60 weekends (set after seeing how many each driver had), and the wall weights.
- **Present track maps** are used for older layouts of some circuits. Car set-up cannot be separated from the driver.
- **Drivers without enough Formula One qualifying** have three equal ratings, "not measured".

Theory: `THEORY_FACTORS.md`. Independent verdict: `EVALUATION_FACTORS.md`.
