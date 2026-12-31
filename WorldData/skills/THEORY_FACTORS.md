# Splitting Pace into factors that depend on the circuit

Scale: 1 point = 0.022 % of a lap. Probes are in `theory/f3`; weights in `theory/circuit_weights.json`.

## 1. Decision

Three ratings replace Pace on the driver's page. Each circuit mixes them with weights that sum to one.

| Rating | What the player reads | What it covers | Evidence |
|---|---|---|---|
| **Slow corners** | Hairpins and chicanes: braking late, turning, getting the power down | Time from the speed peak before a slow corner to the peak after it | **Weak.** Ship it close to Pace |
| **Fast corners** | Long, quick corners: confidence and keeping speed | The same for a fast corner | **Weak.** Same reason |
| **Street circuits** | Precision with walls beside the track | What a driver gains or loses on walled streets beyond the corner mix | **Moderate.** The best supported circuit factor, but not proven |

**Overall Pace stays** as the calendar average of the three and remains the main number. Drivers differ mostly in overall Pace; circuit specialists are small. At the six circuits, the factors I estimated move a current driver by about ±0.5 points (0.01 s a lap), except at Montevista: ±2.7 (0.05 to 0.06 s).

**Not separate ratings:**
- *Medium corners:* no signal at any limit. They count partly as slow, partly as fast, by speed.
- *Braking and traction:* they happen at slow corners, so a separate rating would count the same time twice.
- *Qualifying against race pace:* a real and repeatable difference, in fact the strongest signal I found. But it does not depend on the circuit, it needs lap data that may not ship, and it overlaps with the present Racecraft. See section 6.

## 2. How a lap is made

`driver effect at circuit c = wS(c)·Slow + wF(c)·Fast + wW(c)·Street`, with wS + wF + wW = 1.

A driver with three equal ratings is as fast as today everywhere. The engine keeps its 2 s for 100 points and replaces `Pace` by this sum in race and qualifying.

**Rule for corners (measured from geometry).** I took the public centre line of each circuit ([f1-circuits](https://github.com/bacinger/f1-circuits), MIT licence, so usable in a sold game) and simulated a lap. Grip is then raised by 1 % in one corner at a time; the time saved is that corner's weight. A corner is slow below a simulated 60 km/h at the apex, fast above 160, and in proportion between. Real cars take these corners faster than the simulation: 60 and 160 there are roughly 75 and 190 km/h on the track. The limits were set so that the average calendar splits about half and half.
*Check:* against real speeds from telemetry at 14 circuits, the fast share correlates at 0.90 with how fast the real corners are.

**Rule for walls (a judgement).** 0.5 for streets lined with barriers, 0.25 where walls stand in parts, 0 elsewhere. The other weight is shared by slow and fast corners. No data fix the 0.5: a smaller weight would only make the Street rating spread wider.

| Game circuit (real) | Slow | Fast | Street |
|---|---|---|---|
| Sakhir Sands (Sakhir) | 0.67 | 0.33 | 0 |
| Suzumi (Suzuka) | 0.37 | 0.63 | 0 |
| Montevista Harbour (Monaco) | 0.38 | 0.12 | 0.50 |
| Silverbrook (Silverstone) | 0.34 | 0.66 | 0 |
| Monzano Park (Monza) | 0.30 | 0.70 | 0 |
| Interlaguna (Interlagos) | 0.52 | 0.48 | 0 |
| **Mean of the six** | **0.43** | **0.49** | **0.08** |

The file holds all 39 circuits of 2006-2026 (46 identifiers in our database, which names some circuits twice). Exceptions, marked there:
- Fuji, Korea and Buddh: no centre line found, so they get the calendar average. Valencia: the same, with walls.
- Centre lines show the present layout. Older ones differ at Melbourne, Barcelona, Yas Marina, Singapore and Imola. Exclude Sakhir's outer layout of 2020.

**The three existing fields** (low, medium and high-speed corner sensitivity) can carry this: low = Slow, high = Fast, medium = 0. Street needs one new field; do not hide it in "medium".

## 3. What the data say

**Ceiling.** Dry team-mate qualifying gaps 2006-2026: 224 pair-seasons, 3,824 sessions, scatter 0.47 % around the season gap. The part that returns when the same pair meets the same circuit in another year has a variance of 0.009 (-0.005 to 0.020), about 0.07 % per driver. With another team-mate it is 0.0015 (-0.002 to 0.005), about 0.04 %. So **all circuit effects together, of any kind, are worth about 2 to 3 points per driver**, and could be zero.

**Factors.** Gain in log likelihood of a lasting driver effect. A "false factor" gives the same weights to circuits chosen at random, 200 times.

| | Gain | False factors as good | Forecast of later seasons | False factors as good |
|---|---|---|---|---|
| Slow against fast, final limits | 3.0 | 1.5 % | +1.7 ± 3.0 | 4 % |
| the same, first limits (100, 200) | 2.2 | 4 % | +0.9 ± 3.0 | 7 % |
| Walls | 7.1 | 0.5 % | +4.9 ± 3.4 | 0.5 % |
| Walls without Pérez | 2.9 | 3 % | +0.7 ± 2.7 | 3 % |
| Walls without Baku | 2.0 | 5.5 % | +1.1 ± 2.7 | 4.5 % |

- *Slow against fast* is borderline: it depends on the limits, and I had seen the first result when I set the final ones.
- *Walls* used Monaco, Singapore, Baku, Jeddah and Las Vegas. With Valencia: 5.9 and +4.5 ± 3.2. The effect is **fragile**: more than half of it rests on Pérez, or on Baku. Partly walled circuits alone show nothing (0.1). I tried about six kinds of factor, so 0.5 % is nearer to 3 %.
- No forecast gain is larger than two errors.
- *Halves of a season* agree weakly for every factor (correlation 0.03 to 0.14). Noise dominates.

**Telemetry** (OpenF1, best qualifying laps of 2025, seven pairs, 14 circuits, about 210 requests, for testing only). The gap in slow zones repeats from circuit to circuit, and so does the gap in fast zones (p < 0.001 each). **The difference between the two does not** (p = 0.14; one circuit has a reliability of 0.05). The faster team-mate is mostly faster everywhere.

**Published work.** I found no study that measures lasting corner-type profiles of F1 drivers.
- [Bell et al. 2016](https://eprints.whiterose.ac.uk/id/eprint/96995/): driver differences count more on street circuits, and team differences less.
- [Van Kesteren and Bergkamp 2023](https://pmc.ncbi.nlm.nih.gov/articles/PMC10660124/): a circuit-type term for teams barely changes the fit.
- [The Race on Pérez](https://www.the-race.com/formula-1/f1s-modern-street-circuit-master-perezs-reputation-assessed.md): ahead of team-mates in 57.5 % of street qualifyings, 46 % overall.
- [Autosport on driving styles](https://www.autosport.com/f1/news/the-driving-style-secrets-of-f1s-current-stars/10568984/): corner profiles from onboard video, hardly any numbers.

## 4. Estimation model for the builder

Use only our own qualifying times and the weights file: no lap data are needed, so this can ship. Keep Pace exactly as now. Take the residual of each dry qualifying gap, for pair (i, j) in season y at circuit c:

`gap(c) = P_ijy + x(c)·(d_i - d_j) + wW(c)·(h_i - h_j) + noise`

- `x(c) = wF(c) - (1 - wW(c))·0.486`, where 0.486 is the average fast share.
- `P_ijy` is free for each pair-season, so overall Pace cannot leak in.
- `d` = Fast less Slow; `h` = Street less an average open circuit. Both are lasting per driver, in % (+ = faster).
- Clip residuals at ±1 %. Noise variance per pair-season = (sum of squares + 8·0.43²)/(n + 7).
- **Priors (this is the shrinkage):** `d ~ N(0, 0.15²)`, `h ~ N(0, 0.17²)`. Solve once as a linear system; error from its inverse.

**To ratings,** in points (divide by 0.022): Slow = a - 0.486·d; Fast = a + 0.514·d; Street = a + h. Choose `a` so that 0.43·Slow + 0.487·Fast + 0.083·Street = Pace. A season over the six circuits then gives the same average as today.

**Expected size with these priors:** Fast less Slow within about ±5 points, error ±6; Street from about -8 to +12, error ±5 to 7. Largest among 2026 drivers: Pérez +12, Alonso +8.5, Bottas -8, Bortoleto -7, Sainz -6. Most errors are larger than the value. Show "street specialist" only when the value exceeds 1.5 errors: in my probe only Pérez (not among the game's 20) and Alonso.

**Drivers without F1 qualifying:** d = h = 0, so three equal ratings, marked "not measured".

## 5. Tests that can fail

Fix everything above, then compare each season from 2010 on with a forecast from earlier seasons. Repeat with 1,000 false factors (circuit weights shuffled).

| Factor | If it is real, then... | If it fails |
|---|---|---|
| Street | the forecast beats 95 % of false factors, **also without Pérez and without Baku**; and it improves the walled races of 2027 | halve the prior of h; if 2027 fails too, set h = 0 |
| Slow / Fast | the forecast beats 95 % of false factors; telemetry of another season shows a repeating slow-less-fast difference | set d = 0 |
| All | season averages, championship order and overall Pace do not change in the equal-car harness | correct `a` or the weights |

**Already known:** both factors pass the forecast test narrowly (3 to 5 %), and Slow / Fast fails the telemetry test. They may ship only shrunk, labelled "small, uncertain". If the owner wants proven differences only, set d = h = 0: all three ratings then equal Pace. The circuit weights stay useful for the **car**, whose strengths by corner speed can be designed separately.

**If the owner wants stronger specialists,** that is a game choice. Multiply d and h by a declared factor and label the values "game balance", not "measured".

## 6. Next candidate: one lap against race distance

The difference between a pair's qualifying gap and race gap returns in other years (product 0.024 ± 0.006, 44 cases) and with another team-mate (0.0070 ± 0.0033). That is about 0.08 % or 4 points per driver, more than any corner factor. It rests on non-commercial lap data and few drivers. Consider it only with a licence, and together with a new definition of Racecraft.
