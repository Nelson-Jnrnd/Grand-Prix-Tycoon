# Final verdict (step 3, 31 December 2026)

> The two changes asked for in section 3 were made afterwards: `levels20.json` now gives the gap to the team-mate measured in 2026 alone (Antonelle 6 ± 4 points ahead), and METHOD.md has the sentence. No value changed.

**The values: accepted.** `values20.json` of the main product (no lap data) can go into the game as it is.
**The package: refused by the letter, on one point of explanation.** One field and one sentence are missing (section 3). Neither changes a value. No criterion was moved. The step 2 verdict is kept in `VERDICT_step2.md`.

I reran both products from a copy of the code: all 26 files of each are identical to the delivered ones.

## 1. The must-fix list

| | Item | Result |
|---|---|---|
| 1 | Order of team-mates, alarm | **Done.** 946 of 946 gaps used (956 before: laps where a leader came past are now left out). Alonso 80 weekends, Hamilton 107, Stroll 83 instead of 0. I put the error back: the program stops with "434 of 946 race gaps belong to no pair" |
| 2 | Pace = mean of the two methods | **Done.** Slope intervals hold 1, spread 6.8, saves 0.006 in both duel tests |
| 3 | Racecraft of the first method | **Done.** Finish z 3.8, lap 1 z 3.3; without Verstappen 3.1 and 3.6 |
| 4 | Labels | **Done** in every file: WetWeather "not proven" in both products, Consistency "not proven" without laps |
| 5 | METHOD.md rewritten | **Done, but** it no longer says that a title also rewards the car (required, section 3) |

## 2. Both products against the criteria, and what round two gained

| 2012-2026, my bench | **Main, no laps** | With laps | First method | Present rule |
|---|---|---|---|---|
| Qualifying gap error % (≤ 0.175) | **0.167** | 0.171 | 0.171 | 0.192 |
| its slope, interval | 0.87, 0.70-1.03 | 0.95, 0.73-1.16 | 0.95, 0.76-1.14 | 0.76, 0.51-0.99 |
| Race pace gap error % (≤ 0.155) | 0.150 | **0.148** | 0.152 | 0.141 |
| its slope, interval | 0.93, 0.57-1.28 | 1.07, 0.67-1.51 | 1.07, 0.63-1.53 | 1.14, 0.67-1.61 |
| Duels foretold, qualifying / race % | 65.6 / 61.5 | 65.1 / 61.7 | 65.8 / 62.1 | 60.3 / 60.3 |
| Log loss saved on the first method, qualifying | **.006 ± .003** | .002 ± .003 | 0 | |
| the same, race | **.007 ± .002** | .004 ± .002 | 0 | |
| Spread of Pace, regular drivers (4.5-7) | 6.8 | 6.6 | 5.6 | |
| Face validity (14 of 16 needed) | 15 | 15 | 15 | |

| Skill | Main product | With laps | Real gain of round two |
|---|---|---|---|
| **Pace** | **Pass, "better"** | **Pass, "better"** (race duels only) | Small: gap error 0.171 → 0.167 %, log loss -.006; the *number* of duels foretold does not rise. The first method had already saved .022 and .009 on the present rule. On 2025-2026 alone nothing is proven (-.007 ± .014 and +.009 ± .009). The 20 values move by 3 points at most (Norris 87 → 90) |
| **Racecraft** | **Pass** | **Pass** | None in the values: same measure. Gained: proof on real race pace, and proof that battles on track do no better |
| **Consistency** | **Not proven** (accidents z -1.9, nothing else) | **Pass:** accidents -2.1, deleted laps -2.2, scatter -2.2 | None in the main product; real with laps. Slow laps keep the wrong sign (+1.5; +1.95 on 2024-2026): better dropped |
| **WetWeather** | **Not proven** | **Not proven** | None, except an honest label |
| **TechnicalFeedback** | **Not measurable** | **Not measurable** | None possible |

Other tests: 76 % and 99 % of qualifying gaps inside one and two errors; odd against even races 0.88 (Pace), 0.88 (Racecraft); other championships 66.1, 69.4, 66.8 % (first method 66.6, 69.5, 67.5).

**In one sentence:** for the game's 20 drivers round two changed only Pace, by little and for the better; its main gain is knowing what is proven and what is not.

## 3. The open points

**Antonelle and Russel, level of 2026.** I asked for "the level driven in 2026" with Antonelle at least 4 above. Delivered: 1.3 *below* without laps, 1.5 above with laps. **The criterion fails in both products.** Who is wrong?
- **The label, first.** The field holds an estimate of ability that mixes in 2025, not the season as driven. I tested it on the 40 team-mate pairs of half-seasons 2023 and 2026: fitted on one half, it misses the other half by 0.140 %; the plain gap of the season misses by 0.128 % and carries nearly all the information (weights 0.73 against 0.14). As a description of a season it leans too much on earlier years.
- **My criterion, partly.** It gave no margin of error. The corrected race laps say Antonelle was ahead in 2026 by 0.15 ± 0.15 %, qualifying by 0.20 ± 0.15 %: together **8 ± 5 points**. In 2025 Russel was ahead by 12 ± 2. "At least 4" is the likely side, not a certainty.
- **Not the forecast.** 81 against 80 for 2027, with a 61 % chance (73 % with laps), meets my criterion and agrees with what past team-mates did after two opposite seasons.

**Verstaan at 100.8.** Same field, on a wider scale than the values (the forecast factor is not applied). It never enters the game: his value is 97 and no value exceeds 97. But a level above 100 on a 0-100 scale will confuse; the change below removes it.

**Race gap slope 0.80.** On my bench 0.93; on the builder's larger sample (70 pairs, newcomers included) 0.80 ± 0.11. Both pass (0.75-1.25). Race gaps are probably forecast somewhat too wide: a limit to know, not a reason to refuse.

**The two exact changes that turn this into "accepted"**
1. In `levels20.json` and `skills.json`, replace the "Pace in 2026" level by **the gap to the team-mate measured in 2026 alone**, in points, with its error: dry qualifying in the main product (Antonelle about +9 ± 7), qualifying and race laps in the other (about +8 ± 5). If the blended level stays anywhere, call it "estimated ability, earlier seasons included", and never show it as the season.
2. In METHOD.md and beside the values, one sentence: **a world title also rewards the car, the starts and reliability; Pace compares only drivers of the same car.**

Optional: drop slow laps from Consistency (product with laps).

## 4. What the owner must know
- **± 5 to 7 points.** Two drivers three points apart are not clearly different. Hadjari and Antonelle carry ± 7.
- **Only two of five skills are measured** in the version that can be sold: Pace and Racecraft. Consistency and WetWeather are careful guesses, TechnicalFeedback is the game's own value.
- **Racecraft** contains tyre care, strategy and team orders. Hamilton 87 and Russel 76 rest on it; EA's game rates Russell's racecraft 94.
- **Opinion disagrees** on Lawson (6th for two 2026 rankings; here 74 in Pace), Hamilton (4th; here 79) and Bearman (9th; here 87, third). The method compares with the team-mate, opinion also counts results.
- **No blind test exists.** Both models and the mix were found on seasons that also score them. The first true test is 2027: keep the forecasts and run the bench at the end of that season.
- **Other championships:** the order inside a championship is useful, the number is ± 20. Racecraft, Consistency and WetWeather there are averages.
- **Licences:** the main product uses Wikipedia (CC BY-SA) and Wikidata (CC0); have the share-alike terms checked before selling. The version with laps uses non-commercial data and must not be sold without permission.
