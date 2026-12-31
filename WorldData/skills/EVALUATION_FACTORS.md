# Verdict on the split of Pace (build3)
Judged with CRITERIA_FACTORS.md, no threshold moved. 1 point = 0.02 s on a 90 s lap.

| | `measured` | `game` (x 1.5) |
|---|---|---|
| **Street circuits** | May ship, labelled | May ship, labelled as a game choice |
| **Slow / Fast corners** | Not supported as two ratings: merge | May ship only as a design choice, labelled so |
| **Whole version** | May ship after the fixes | May ship after the fixes |

Nothing is proven. Nothing is refused outright, except calling any driver a "specialist".

**It reproduces.** My rerun gives the builder's files byte for byte. The code fits earlier seasons only, overall Pace does not leak in, and the average of the six circuits equals Pace (within 0.45 with whole numbers).

## The fixed tests
| | Needed for "proven" | `measured` | `game` |
|---|---|---|---|
| Qualifying: slope, z, shuffled circuits | z ≥ 2, p ≤ 0.05 | 1.05, 2.9, 0.004 | 0.75, 3.0, 0.003 |
| Race laps: z | > 0 | 1.8 | 2.6 |
| 2012-18 / 2019-26 / new team: slope | all > 0 | 0.61 / 1.25 / 1.29 | 0.64 / 0.79 / 0.70 |
| Saved on one Pace: duels; gap in % | better | 0.0012 ± 0.0010; 0.0012 ± 0.0006 | 0.0010 ± 0.0013; 0.0012 ± 0.0008 |
| Swing of the 14 with a profile: median, largest | ≥ 3 to be visible; to ship ≤ 5 and ≤ 8 | 2.2, 5.3 | 3.5, 8.0 |

**The numbers pass, yet it is not "proven".** The criteria ask for weights fixed before any look at driver results. The theorist set the final corner limits after seeing a first result, and about six kinds of factor were tried on these same seasons. Only 2027 is a blind test.

**An error of mine.** The bench's line per factor left overall Pace inside each factor. Corrected, Street alone gives z 2.8 (it printed 1.5), Fast 1.9 (0.0) and Slow 0.9 (-0.1). The script prints both.

## The questions
**Montevista: the weakest point.** It carries nearly all the effect, yet at Monaco itself the profile foretells nothing: slope -0.45 ± 1.00 over 134 qualifyings (1 = right, 0 = no use), right sign 53 % of the time. The support comes from Baku (3.5 ± 1.2) and partly Singapore (1.3 ± 0.8). The error is too wide to say that Monaco contradicts it.

**Singapore, Baku, Pérez** (qualifying z 2.7 with everything, all drivers included). Without Singapore 2.0, without Baku 1.7, without Pérez 2.0. **Without Singapore and Baku 0.4: nothing is left.** I added this check after seeing the results.

**Wall weight .5.** The test cannot choose: z 2.8 / 2.7 / 2.5 for .3 / .5 / .7. The size at Montevista does change (`measured`): Alonzo +3.1 / +4.0 / +4.5, Sainzo -2.1 / -3.0 / -3.7. Directions hold, except for drivers near zero. Keep .5, declared as a judgement.

**Alonzo, swing of 8.** The best supported profile: Street +8.2 ± 5.1, or 1.6 errors, from nine team-mates, and present without Stroller. Without Singapore his gain at Montevista falls from +4.0 to +2.5. In `game` he gains 6 points there (0.12 s, about two places), exactly at my limit of 8. Allowed, but no higher.

**Verstaan at 100.** The cap costs him 0.6 point at Montevista. Harmless. His own direction is not reliable: +1.3 at Montevista, 0.0 without Singapore, +3.3 without Baku.

**Team-mates sharing evidence.** Mild: their errors correlate at 0.25. Alonzo barely depends on Stroller (+3.7 without them). Sainzo does depend on Leclear: -3.0 becomes -1.4. Most of Stroller's own street value comes from Alonzo.

**The flat rule (60 weekends).** Harmless: any limit from 48 to 85 gives the same six flat drivers. Limits from 0 to 170 move the factor only between 1.39 and 1.51.

**Slow against Fast: merge on the evidence.** Alone: z 1.8 in qualifying, 0.2 in race laps; 7 % of false factors do as well; telemetry did not confirm it. Street alone forecasts almost as well (z 2.5 against 2.7). The two ratings move the five open circuits by 1.1 points (`measured`) or 1.6 (`game`) in the median, never 3: a player will not notice. But after a merge those five circuits are identical for every driver, which is not what the owner asked for. Keeping two ratings in `game` is therefore a legitimate owner's choice, not a finding.

**Circuit weights: two of my orders fail as written.** Monaco is not highest on slow corners (.38; Sakhir .67), though it is by share of its corner weight (76 %). Monza is highest on fast corners (.70), above Silverstone (.66) and Suzuka (.63). The effect is under half a point.

## Must fix before shipping
1. **METHOD_FACTORS.md:** add that the profile does not foretell Monaco itself (-0.45 ± 1.00), and that nothing is left without Singapore and Baku together.
2. **Label seen by the player**, beside the ratings: "estimate, not measured"; for `game`: "direction from results, size chosen for the game". The labels in `factors20.json` are fine; the status "measured, small and uncertain" in `factors20_details.json` must say "estimate". No "specialist" for anyone.
3. **Slow / Fast:** in `measured`, merge them into one rating. In `game`, merge, or keep both with the words "design choice, not shown by results".
4. **If both corner ratings stay:** say that weights are shares of cornering time, and explain or correct Monza above Suzuka and Silverstone from circuit data, never from driver results.
5. **Freeze** weights, spreads and the 1.5 now, and test them once on 2027. If Street fails there, set it to zero.

**Recommendation:** ship `game`, with both corner ratings if the owner accepts them as design. `measured` is the honest size, but a player would hardly see it.

Code: `factor_bench.py FOLDER`, `factor_stress.py` (refits; it reuses the builder's fitting class, the tests are mine).
