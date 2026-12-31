# How driver skills should be measured

Numbers marked † come from my own probes (`theory/probe`, data in `theory/cache`): few races, enough to size the problem, not to publish. Gaps are in % of lap time. One Pace point = 0.022 % (0.02 s on a 90 s lap).

## 1. Conclusions

1. **Measure Pace from two sources, qualifying and clean-air race laps, comparing team-mates on the same lap.**
2. **Measure Racecraft from battles**, not from what is left of the finishing place.
3. **Consistency can only be measured as mistakes.** Lap-to-lap spread showed no repeatable driver signal in my probe.
4. **WetWeather exists but is small.** Keep it close to the average.
5. **TechnicalFeedback cannot be measured from results.** Set it by hand.

**The limit is the number of weekends, not of laps.** A pair's gap moves from weekend to weekend by about 0.4 to 0.5 %, in qualifying (0.42 robust, 0.52 plain, 154 pair-seasons)† and in race pace (0.38 and 0.49, two seasons of one pair)†. Over 20 weekends each source is good to about ±0.10 %, or 4 to 5 points. Together they reach about ±0.07 %, or 3 points, if their errors are independent.

## 2. Separating driver and car

Published models credit the car with most of the result: [Bell et al. 2016](https://eprints.whiterose.ac.uk/id/eprint/96995/) 86 %, [van Kesteren and Bergkamp 2023](https://pmc.ncbi.nlm.nih.gov/articles/PMC10660124/) 88 %. Both separate driver and car through shared cars and team changes. A [2026 model](https://arxiv.org/pdf/2608.04629) fits qualifying times and finishing order together, with moving skills. [f1metrics](https://f1metrics.wordpress.com/2019/09/10/a-new-f1metrics-model/) adds age and experience. [Amazon and F1](https://aws.amazon.com/blogs/machine-learning/the-fastest-driver-in-formula-1) chain team-mate qualifying gaps.

**Is team-mate comparison enough?** Within a team, yes. Across teams, only through drivers who moved. Use one joint model with a **free car effect for each team and each weekend**. It absorbs car, upgrades and circuit, so only team-mate differences inform the drivers, and movers link the teams.

What this does not remove: unequal parts or number-one status, a car that suits one driver, and good teams hiring good drivers. Publish the error of comparisons between teams separately; it is larger.

## 3. The five skills

### Pace
- **Is:** the lap time a driver gets from a given car, alone on a dry track, over one lap and over a stint. **Excludes:** traffic, starts, mistakes, rain.
- **Ideal experiment:** all drivers in the same car, tyres and fuel, alone, on many days.
- **Observable:** (a) dry qualifying gap in the last segment both ran; (b) race laps that both team-mates drove on the **same lap number**. Fuel, track evolution and weather then cancel, so no fuel model is needed. Only compound and tyre age remain to correct.
- **Confounders:** traffic (keep laps more than 1.5 s behind the car ahead), a leader saving the car (test without leaders far ahead), damage and team orders (robust weekend value).
- **Unit:** 1 point = 0.022 % of a lap. Average qualifying and race, because the engine uses one Pace for both. The factor 0.8 is then unnecessary.
- **Certainty:** ±3 to 5 points within a team, more across teams.
- **If not identifiable** (no usable team-mate): prior from junior results, wide error.

### Racecraft
- **Is:** passing and not being passed, given the speed difference between the two cars. **Excludes:** that speed difference, pit strategy, tyre life.
- **Ideal experiment:** thousands of staged duels with a fixed speed and tyre difference.
- **Observable:** a *battle* is a green-flag lap started within 1.0 s of the car ahead, with neither car pitting on that lap or the next. The outcome is whether the pass is made by the end of the next lap.
- **Confounders:** speed difference (clean-air pace of both cars that day), tyre age and compound, straight-line speed, circuit, team orders (drop battles between team-mates), blue flags (drop lapped cars).
- **Lap 1** depends on grid slot, start and luck. Keep it as a separate check, not in the core. Time lost in traffic is unsuitable too: my four estimates ran from -0.1 to +1.0 %†, and a [published study](https://arxiv.org/pdf/2608.03192) gives no clear penalty.
- **Unit:** log-odds of a pass. Let S be the estimated true spread between drivers; 4.5 points = S. The engine should then apply S/4.5 log-odds per point, for attack and defence.
- **Certainty:** moderate. Two races gave about 80 on-track passes each†, so a driver has perhaps 100 to 200 informative battles a season.
- **If not identifiable:** the average, marked "not measured".

### Consistency
- **Is:** how rarely a driver loses time or the car by their own mistake. **Excludes:** average speed, and contacts caused by others.
- **Ideal experiment:** the same stint repeated many times, with every error seen.
- **Observable:** mistakes per 100 green dry laps: (a) an isolated clean-air lap at least 1 % slower than the driver's stint line, with recovery afterwards; (b) spins and single-car accidents; (c) deleted laps for track limits in race control messages; (d) collisions only when that driver was penalised.
- **Confounders:** car difficulty and circuit (compare with the team-mate), traffic, yellow flags, experience.
- **Lap spread:** the normal scatter around a stint line is 0.22 to 0.35 % in dry races†. Ranks of 13 drivers in two 2026 races correlated at 0.08†. That is thin evidence, but no reason to use spread, although [Heilmeier et al. 2020](https://www.mdpi.com/2076-3417/10/12/4229/html) do so in their race simulation.
- **Unit:** log of the mistake rate; 4.5 points = one true spread between drivers. The engine should read it as mistake odds, with the same lap-to-lap variation for everyone until a signal is shown.
- **Certainty:** low to moderate. **If not identifiable:** the average for that experience.

### WetWeather
- **Is:** the *extra* time gained or lost on a wet track, beyond dry Pace. **Excludes:** Pace, and the choice of when to change tyres.
- **Ideal experiment:** same car, dry and wet, many days.
- **Observable:** team-mate gap in wet qualifying, and on race laps both drove on the same wet compound, minus their dry gap.
- **Confounders:** drying track and lap timing, strategy, few events.
- **Unit:** same as Pace, applied only in the wet.
- **Certainty:** low. The driver spread is about 0.1 % (4 to 5 points), but its interval reaches zero†. One wet session has noise of 0.68 %†, so about 10 sessions give only 28 % of the weight to the driver and 25 give 50 %. A pair-season has 2. A wet term did not improve van Kesteren and Bergkamp's fit.
- **If not identifiable:** the average (79), with Pace carrying over.

### TechnicalFeedback
- **Is:** how well a driver's reports help engineers choose a setup or development. **Excludes:** the driver's own speed.
- **Ideal experiment:** the same engineers and car with different drivers giving reports.
- **Observable:** none. Both team-mates use the resulting car, so the comparison that isolates the other skills cancels this one. Team progress after a driver arrives is confounded with budget and staff.
- **What to do:** keep a hand-set value labelled "editorial". Never derive it from Pace.

### Are these the right five?
Yes for the game, not all for measurement: three can be measured (Pace, Racecraft, Consistency as mistakes), one barely (Wet), one not at all. **Tyre care** is the missing driver skill. Its effect on stint speed is already in race Pace. Estimate the wear slope against the team-mate as a diagnostic, and propose a sixth skill only if it repeats from one half-season to the next. The same condition applies to splitting Pace into qualifying and race.

## 4. Time: age, experience, recent seasons

Skill follows a random walk plus an expected growth curve. The data choose the weight of an old season; no fixed discount is needed. For a pair, with R the error variance of one season and Q the variance of true yearly change, **last season weighs R/(R+Q) against this one**.

- **Settled drivers:** true change of a pair is about 0.075 % a year† (59 pairs, weakly determined). The first method's step (0.06 per driver) agrees. With qualifying alone, last season weighs about 0.8; with both sources, about 0.5.
- **First two yearly steps in F1:** newcomers gained 0.13 ± 0.06 % a year on settled team-mates† (19 changes), and individuals differed more. Allow about 0.15 % of extra spread: last season then weighs about 0.2. Growth after that is not visible.
- **Age:** f1metrics finds a plateau from about 26 to 35. Use a flat top with a weak decline, held by a prior.

**Test case, Antonelli against Russell** (positive = Russell faster):

| | 2025 | 2026 |
|---|---|---|
| Qualifying, mean (median)† | +0.35 (+0.35) ± 0.09 | -0.02 (-0.20) ± 0.12 |
| Race, clean laps, tyre-corrected† | +0.10 ± 0.13 (15 weekends) | -0.23 ± 0.09 (16 weekends) |

The first method used qualifying and finishing order, not race laps. They change the picture: Russell's 2025 advantage was mostly over one lap, and Antonelli was clearly faster in the 2026 races. Combining the rows by the rule above (2026 qualifying taken as -0.10, between mean and median) puts Antonelli ahead at the end of 2026 by about 0.12 % (5 to 6 points) with the newcomer setting, and 0.04 % (2 points) with the settled one, each ± 3. **This is a hand calculation, not a target.** Settings must be fixed without looking at this pair.

## 5. Small championships

Only finishing places exist, so only one overall strength can be estimated. Keep the first method's joint model: place = driver-year + team-year + chance, with championships linked by drivers who moved.
- Convert strength to Pace using drivers promoted to F1. Teams promote those they judge best, so this flatters the others. Add a downward correction as a stated assumption; show both results.
- Publish a range (about ± 12 points in F2, more below) and the rank within the championship.
- Give Racecraft, Consistency and Wet the average, marked "not measured". The first method's "average less half the pace deficit" is invented information: drop it, or label it a game-balance choice.

## 6. Specification for the builder

**Data verified.** OpenF1: five races from 2023 to 2026 have complete laps and stints, with every usable lap matched to a stint. Jolpica: laps for 1996, 2003, 2011, 2018 and 2026, none for 1995; pit stops for 2011. Both sources agree on 43 of 44 laps of one race; lap 1 differs by 0.46 s. Traps:
- `starting_grid` returned nothing for the two races tried; use the grid in `f1extra`.
- OpenF1's `overtakes` mixes in pit-stop changes: 322 entries at Spa 2023, about 82 on track†. Build battles from lap start times.
- `st_speed` is often empty. Cancelled races are listed (`is_cancelled`). Session keys are not in date order (Malaysia 2026 is 11731). Map car numbers per session.
- Clean laps are scarce: a median of 12 to 17 per car in dry races, 7 in a mostly wet one, and none for some cars†.

**Minimum download, about 460 requests, 20 minutes at OpenF1's 30 a minute.** Laps and stints per driver and year with a session-key range (tested, returns all sessions): about 90 + 90. `race_control`, `drivers` and `pit` for 93 races: about 280. Do not download `intervals` (3 to 4 MB a race): the gap comes from lap start times.

**Licences.** [OpenF1](https://openf1.org) is CC BY-NC-SA 4.0 and asks others to discuss licensing. [Jolpica](https://docsearch.algolia.com/mcp/docs/repo/jolpica/jolpica-f1) offers free dumps for non-commercial use and paid ones licensed for commercial use. Keeping raw data out of the repository may not be enough: **values derived from it, in a game that is sold, need permission or a legal opinion.** Shipping needs the owner's decision.

### Core, in order of value

**A. Race pace per weekend.** For team-mates i, j, on each lap n that both drove: not laps 1-2, in or out laps; green flag; dry tyres; both over 1.5 s behind the car ahead; under 105 % of the pair's best lap:

`100·(t_i,n - t_j,n)/t_best = g_w + b·(age_i - age_j) + c·(compound_i - compound_j) + e`

Fit robustly (Huber), with b and c shared by all pairs of a season, plus circuit deviations drawn to zero. Keep g_w with at least 8 laps. Its variance is `s_w² + s_e²/n_eff`; estimate both, and use blocks of laps for n_eff because neighbouring laps are not independent.

**B. One Pace model.** For source k (qualifying, race): `g_k,w = (p_i,y - p_j,y) + (o_k,i - o_k,j) + noise_k`, with Student-t noise.
- `p_i,y+1 = p_i,y + growth(experience, age) + step`, with a larger step variance for the first two changes.
- `o_k,i` is a lasting qualifying or race offset that sums to zero over k, drawn to zero.
- Allow correlation between the two sources in one weekend.
- A newcomer starts from junior strength.
- `Pace = 80 - (p_i - mean of the 2026 grid)/0.022`. The 80 is a choice.
- Before 2023 the model runs on qualifying and finishing order.

**C. Racecraft from battles, 2023 on.**
`logit P(pass) = circuit + b1·speed difference + b2·tyre age difference + b3·compound + b4·DRS or 2026 rules + r_attacker - r_defender`
Speed difference is the car-and-driver clean-air pace that day, from A's data, with its error; otherwise from qualifying. One r per driver, normal prior with estimated spread S, errors grouped by race.

**D. Mistakes.** Poisson: `log rate = team-weekend + experience - k_i`, k_i drawn to zero; exposure = green laps. Fit isolated slow laps, accidents and track limits separately. Combine only those that repeat.

**E. Wet.** The Pace model with an extra driver term in wet sessions, drawn to zero with a spread of about 0.1 %.

**Optional:** Jolpica laps for 2018 to 2022 (about 1,200 requests, 2.5 hours if the limit is the 500 an hour reported for Ergast; no compounds); lap-1 gains; wear slope; sprint races.

**Abandon:** Racecraft from finishing places, collisions regardless of fault, lap spread as Consistency, factor 0.8, any inference of TechnicalFeedback, telemetry, and skills that vary by circuit.

### Tests that can fail
Fix every setting on seasons up to 2024, then forecast 2025 and 2026 once. This is not fully blind: the first method and this document already looked at both seasons.

| Skill | If the measure is real, then... | It fails if |
|---|---|---|
| Pace | race gaps in odd weekends predict even ones, and adding them improves next-season forecasts of qualifying gaps and duels over the first method, on the same pairs | no gain in log loss, or slope of real on forecast gap outside 0.7 to 1.3 |
| Racecraft | r from one season predicts battles in the next, against new opponents and after a team change | no gain over the same model without r |
| Consistency | mistakes of one half-season predict the other, beyond team and experience | correlation interval includes zero |
| Wet | wet residual of earlier years improves forecasts of later wet gaps over dry Pace alone | no gain; then publish the average for all |
| TechnicalFeedback | no test exists | already "editorial" |

A failed skill goes back to the average with a label. Two test seasons prove only large effects; "undecided" is an honest result.

## 7. Verdict on the first method

**Keep:** the joint scale across championships, the qualifying model and its forecasts, junior records for newcomers, forward testing, honest errors, the yearly step for settled drivers, the 1 January adjustment for the game's own growth.
**Replace:** race evidence for Pace, Racecraft, the mistake count.
**Throw away:** the 0.8 factor and the filled-in junior skills.

It forecasts well who beats a team-mate, but it does not measure five skills: it measures one-lap Pace, and the rest weakly. A Pace of 80 for the 2026 champion was not a calculation error; the race laps, which separate the two drivers most clearly, were missing.
