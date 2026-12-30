# Driver skills from real results

A driver's skills are read from results against team-mates, who have the same car. Results of all championships are put on one scale, so that a driver who never raced in Formula One gets a value too. It merges two methods written and reviewed separately (A and B below).

## Use

From `WorldData`, Python 3.11 or later, nothing to install (needs `data/worlddata.sqlite` and `data/f1extra.sqlite`):

```
python3 -m skills --game PATH/content/people-starting-data-276 --out data/skills   # skills.json, values20.json, values_until_*.json, 30 s
python3 -m skills.test_forecast                                  # data/skills/test_results.json, one minute on four cores
python3 -m skills.race_pages                                     # rebuilds data/f1extra.sqlite from Wikipedia
```

`skills.json` holds 1,822 drivers: every Formula One driver since 2015, and every driver active in 2024 to 2026 in a championship linked to Formula One by drivers who raced in both. `values_until_2023.json` and the next two hold the forecasts made at the end of those seasons for the season after.

**What a value is.** What is expected of the driver in the coming season, 2027 (for a driver who left Formula One: the season after the last one). The game lets skills grow and fade during a season (PO-276-1), so with `--game` the values are the level on 1 January: the forecast, which describes the average race, less what the game's own rates add by the average of its six race dates, compared with the average of the 20. That is 1.6 points for a driver under 25, 0.3 inside the peak and -0.3 to -0.8 past it. The backtest files hold season averages, because nothing grows there.

## How each skill is found

**Strength in all championships** (`strength.py`). A finishing place is strength of the driver that year + car + race + chance. Strength changes with age and by a small random step. Drivers who change championship tie the scales together.

**Pace** (`formula_one.py`). In % of lap time, the mean of two estimates. The *filter* goes season by season through dry qualifying gaps, and pulls each driver a little towards the average every year. The *joint* estimate solves all seasons at once and also uses who finishes ahead. A newcomer starts from the strength above. One point is the engine's 0.022 % of a lap. Gaps are multiplied by 0.8, because race gaps between team-mates are about 0.64 of qualifying gaps while the engine uses one Pace for both.

**Racecraft.** The finish against the team-mate that start and pace do not explain. One point = 0.0145 of a place score. This scale is a choice: it gives the 20 drivers about the spread they had. The skill also holds tyre care, strategy and team orders.

**Consistency.** Accidents, spins and collisions per start. Experience lowers them smoothly over the first 100 starts, and the driver's own record moves the value a little. The engine's odds give the points. Half is kept, because the engine also reads this skill as lap-to-lap variation, for which no signal was found.

**WetWeather.** What a driver gains in the wet beyond pace, drawn hard to the average.

**TechnicalFeedback.** No estimate: results do not show it. `values20.json` keeps the value of the game.

**Outside Formula One** only Pace is estimated. The three other skills are the average less half of the pace deficit, marked "not measured".

## Tests

Each season from 2012 to 2026 is forecast from earlier seasons only. Accuracy and log loss (lower is better, a coin has 0.693) on the same duels between team-mates:

A and B are the original codes, run separately on the same duels; `test_forecast.py` reruns the filter alone, the joint estimate alone and the present rule.

| | duels | this method | A alone | B alone |
|---|---|---|---|---|
| Race | 2364 | 62.1 % 0.6425 | 61.0 % 0.6483 | 62.2 % 0.6437 |
| Qualifying | 3126 | 63.8 % 0.6364 | 61.9 % 0.6472 | 63.6 % 0.6451 |
| Race, newcomers | 438 | 64.2 % 0.6281 | 62.6 % 0.6413 | 65.3 % 0.6268 |
| Qualifying, newcomers | 600 | 63.8 % 0.6301 | 62.3 % 0.6378 | 63.7 % 0.6360 |

- **Present rule of the game**, on all 2373 and 3136 duels: 58.3 % and 0.6641 in the race, against 62.1 % and 0.6422. In qualifying 58.7 % and 0.6627, against 63.8 % and 0.6362. The gains are 0.022 ± 0.005 and 0.027 ± 0.007.
- **Against A and B** the gain is clear over A (0.006 ± 0.003, 0.011 ± 0.004). Over B it is 0.001 ± 0.004 in the race and 0.009 ± 0.005 in qualifying.
- **Size of the season's qualifying gap:** mean error 0.196 %, against 0.243 % for "no gap". Newcomers 0.269 against 0.326.
- **Spread:** the validator finds a slope of 1.00 (0.78 to 1.21) between real and predicted gaps of settled drivers. For the 28 pairs of 2024 to 2026 the published forecasts give 1.05; values of the end of the season before gave 0.75.
- **More change in the first seasons?** Not supported, not adopted. A larger yearly step (`tune.py early`) gains at most 0.2 in log likelihood on 2006 to 2011 and 1.2 on 2006 to 2018. On 2012 to 2026 that second setting gives 0.6417 (race) and 0.6354 (qualifying), but newcomers get worse: 0.6276 and 0.6292.
- **Junior record:** without it, newcomers lose 0.030 ± 0.017 in the race and 0.045 ± 0.024 in qualifying.
- **Racecraft** lowers the loss by 0.0038 ± 0.0031 once grid and pace are known: weak evidence.
- **Consistency:** experience gains 5.1 ± 3.2 in log likelihood, the own record 1.7 ± 1.5: weak.
- **Wet:** correlation 0.21 with the next season; error lower by 0.010 ± 0.004 %: weak.
- **Outside Formula One:** the stronger team-mate finishes ahead in 68.0 % of 75,525 duels.

**Standard errors** follow these tests. A forecast gap between settled drivers misses by 0.205 % beyond measurement noise, 1.21 times what the models claim (1.29 before 2012), so their errors are multiplied by 1.25. For a pair with a newcomer the miss is 0.33 %. This gives about ± 12 points to the best drivers of other championships, and 18 or more in Formula 4.

## The 20 drivers of the game

| Driver | Old P R C W T | New P R C W | Standard error |
|---|---|---|---|
| Max Verstaan | 90 92 86 89 86 | 95 96 81 85 | 5 6 5 3 |
| Landon Norris | 82 86 83 85 79 | 87 79 85 81 | 6 5 5 3 |
| Oliver Bearmann | 84 77 76 78 73 | 86 78 74 78 | 6 5 7 4 |
| Oscar Piaster | 79 79 81 76 80 | 85 78 83 76 | 6 5 6 3 |
| Carl Leclear | 89 82 82 81 78 | 84 80 79 77 | 5 6 6 3 |
| Fernando Alonzo | 77 81 83 80 90 | 84 84 85 82 | 6 6 5 3 |
| Carlos Sainzo | 84 78 79 80 77 | 82 76 77 80 | 5 6 6 3 |
| Isack Hadjari | 83 77 72 77 71 | 82 75 74 76 | 6 4 7 4 |
| Andrea Antonelle | 86 83 77 82 74 | 80 78 75 78 | 6 4 7 4 |
| George Russel | 81 79 86 78 81 | 80 76 83 79 | 6 5 5 3 |
| Pierre Gaslin | 76 78 77 82 75 | 80 78 82 79 | 5 5 5 3 |
| Lewis Hamiltonne | 83 85 81 81 77 | 79 87 85 82 | 5 6 5 3 |
| Alex Albonn | 77 83 77 79 72 | 77 85 76 80 | 5 6 6 3 |
| Gabriel Bortole | 83 74 70 78 69 | 77 75 72 76 | 6 4 8 4 |
| Esteban Oconne | 77 79 83 78 76 | 76 83 84 79 | 5 6 5 3 |
| Nico Hulkenbergg | 73 80 79 76 84 | 76 83 79 83 | 6 6 6 3 |
| Franco Colante | 73 73 78 74 75 | 74 78 73 76 | 6 5 7 4 |
| Liam Lawsen | 79 76 72 75 72 | 74 78 75 78 | 5 5 7 4 |
| Yuki Tsunodo | 77 78 72 75 70 | 71 74 79 77 | 5 5 6 3 |
| Lance Stroller | 73 73 78 76 78 | 70 80 79 78 | 6 6 6 3 |

Means: old 80.3 79.7 78.6 79.0, new 80.0 80.0 79.0 79.0. Spreads: old 4.9 4.5 4.5 3.6, new 5.8 5.0 4.2 2.5.

**Antonelle and Russel.** Russel led qualifying 21 to 3 in 2025 (median dry gap 0.37 %) and races 17 to 3; Antonelle led 13 to 10 in 2026 (0.20 %) and races 15 to 6. The two seasons nearly cancel, so the forecast for the average of 2027 is 81 for Antonelle and 80 for Russel, and both start at 80. A world title also rewards the car, which this method leaves out.

## Weak points

- **The settings were not chosen blind.** The authors saw the results of 2012 to 2026 while building. With the three main pace settings found on earlier seasons only (`tune.py`, `test_results_blind.json`) the losses are 0.6431 and 0.6421: still better than the present rule, by 0.021 in both.
- **Thin links.** Drivers of different teams are compared through chains of team-mates. Bearmann and Hadjari owe their rank to very few pairs.
- **Other championships.** The step to Formula One pace is learned from those who were promoted, which probably flatters the others. Under the weakest newcomer it is a guess.
- **Collisions** count as a mistake whoever caused them.
- **Verstaan's 95 and 96** stand on ± 5. The 2025 backtest file has a Pace of 98 for the same driver, on that season's field; nothing is cut.
- **Choices, not measurements:** the averages (80, 80, 79, 79), the factor 0.8, the Racecraft scale, half of the Consistency conversion, half of the pace deficit outside Formula One.

Sources: Wikipedia (CC BY-SA 4.0) and Wikidata (CC0). The page and revision of each race are in `f1extra.sqlite`.
