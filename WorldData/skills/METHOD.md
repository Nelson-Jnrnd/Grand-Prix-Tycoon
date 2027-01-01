# Driver skills from real results

**For the owner.** Each driver is compared with the team-mate, who has the same car. How often and by how much one beats the other, over many seasons and chains of team-mates, gives the skills. Pace is well supported: it forecasts the next season better than the values now in the game. Racecraft is supported but less exact. Consistency is proven only with lap data. Wet weather is not proven. Technical feedback cannot be seen in results, so the game's value stays. The main product uses no lap data and can be sold (check the share-alike terms of Wikipedia). The second one uses lap data that is for non-commercial use only. **A world title also rewards the car, and this method removes the car:** a champion need not have the highest Pace. Errors of Pace are 5 to 7 points, so two drivers three points apart are not clearly different.

**All races of all championships (1 January 2027).** Pace now also uses every race of the 137 championships, by the strength of the opponents: wholly for drivers outside Formula One, a quarter in Formula One. It also gives a level per championship and per circuit. Read `METHOD_WORLD.md`; where the text below speaks of `strength.py`, `world.py` has taken its place. The tests below were made before this change.

**Pace by circuit.** Slow corners, Fast corners and Street circuits split Pace: see `METHOD_FACTORS.md` (theory: `THEORY_FACTORS.md`; verdict: `EVALUATION_FACTORS.md`).

## Use
From `WorldData`, Python 3.11 or later and numpy (`pip install numpy`), with `data/worlddata.sqlite` and `data/f1extra.sqlite` in place:
```
python3 -m skills --game PATH/content/people-starting-data-276                                     # main product, data/skills, 3 min
python3 -m skills --game ... --laps FOLDER --laps-old FOLDER --out OTHER_FOLDER                    # with laps, non-commercial
python3 -m skills.test_pace        python3 -m skills.tune        python3 -m skills.test_forecast   # tests and settings
```
`values20.json`: the 20 drivers on 1 January 2027, that is the forecast of the season less the growth the game itself adds before the average race. `levels20.json`: also errors, the chance of beating the team-mate in 2027, and the gap to the team-mate measured in 2026 alone, in % and points (qualifying and places; race laps in the second product). That gap uses no other season and is not drawn to any average, so it can differ from the forecast. `skills.json`: 1,822 drivers with errors and status. `values_until_Y.json`: forecasts from data to Y only. Field means are 80, 80, 79, 79 by choice. The game uses `skills.json` since 31 December 2026 (DEC-180 of the specifications): its values are fixed by these means, so a new run does not drift.

## What each skill measures

| Skill | Without laps | With laps | How |
|---|---|---|---|
| Pace | measured | measured | Equal-weight mean of two models of the gaps between team-mates (`formula_one.py`, `pace.py`); 1 point = 0.022 % of a lap |
| Racecraft | measured | measured | Finish beyond what start and pace explain. Holds tyre care, strategy and team orders too |
| Consistency | not proven | measured | Accidents and experience; with laps also deleted and slow laps |
| WetWeather | not proven | not proven | Gain in the wet beyond pace, drawn hard to the average |
| TechnicalFeedback | not measurable | not measurable | null; `values20.json` keeps the game's value |

**One factor in Pace is unexplained.** In the second model only 0.77 ± 0.06 of a forecast gap is there the next season (0.84 ± 0.06 with laps). It is fitted, not understood; it is not applied to the gap measured in 2026 alone. The first model has its own factor, 0.8. The errors of the two models are averaged, not divided, because they use the same evidence.

**Drivers never in Formula One** have Pace only, from places in other championships, with a range. It is lowered by 4.5 points (0.10 %), an assumption: teams promote drivers who are better than their record. The other skills are filled with an average, "not measured".

## Tests of Pace
Each season is forecast from earlier ones. Error = mean miss of the season's gap; slope 1 = gaps neither too wide nor too narrow; saving = log loss on duels, against the first model.

| | Without laps | With laps | First model |
|---|---|---|---|
| 2012-2026 qualifying gap (163 pairs): error, slope | 0.195 %, 1.03 | 0.199 %, 1.10 | 0.205 %, 1.07 |
| 2012-2026 race gap (70): error, slope | 0.179 %, 0.80 | 0.176 %, 0.90 | 0.184 %, 0.83 |
| 2012-2026 qualifying duels: saving | .0053 ± .0027 | .0025 ± .0027 | 0 |
| 2012-2026 race duels: saving | .0062 ± .0020 | .0047 ± .0019 | 0 |
| 2025-2026 alone, qualifying gap (22): error, slope | 0.193 %, 0.78 | 0.195 %, 0.88 | 0.199 %, 0.87 |

The game's present rule loses .026 ± .008 and .019 ± .006 to the first model on the same duels. "No gap" misses qualifying by 0.262 %. Without laps, 66 % of qualifying gaps fall inside one standard error and 97 % inside two.

## What lap data taught us
- **A bug had hidden half of it.** Team-mates were sorted as text in one place and as numbers in another, and about half of the race gaps were lost in silence. All 946 are used now; one that finds no pair stops the program.
- **Pace does not improve** overall: laps help race gaps a little and qualifying forecasts not at all.
- **Consistency does.** Independent test: it foretells accidents (z -2.2), deleted laps (-2.9) and scatter of lap times (-2.5). Slow laps add nothing there; they weigh little and are kept.
- **Being lapped looks like a mistake:** a leader coming past explained a third of the apparent slow laps. Such laps are left out.

## What failed
- **Racecraft from battles on track.** It seemed to work (+28 ± 11 in log likelihood), but with both drivers' pace known it falls to +16 ± 11, and it does not foretell finishes. An experiment, not a value.
- **Others:** places gained on lap 1 repeat a little (+7.4 ± 3.4), wet sessions too little (+2.0 ± 1.0); in accidents experience counts, the own record hardly.

## Weak points
- **2025-2026 is not a blind test.** Settings were fitted on seasons to 2024, but earlier rounds had looked at the later ones, and the equal-weight mix was found on the seasons it is scored on.
- **Race gaps are forecast too wide** (slope 0.80 ± 0.11 without laps).
- **New pairs of team-mates** keep less of the forecast gap (0.71 ± 0.11, against 0.80 for pairs that stay): Pace carries less well to a new team.
- **The scales of Racecraft, Consistency and WetWeather are choices.** The Racecraft settings were not searched again; three Pace settings lie at the edge of the range tried.
- **Antonelle and Russel:** in 2026 alone Antonelle was 0.13 ± 0.09 % faster (6 ± 4 points; 8 ± 4 with laps). Russel was well ahead in 2025, so the forecast for 2027 is only 1 point apart (61 % for Antonelle, 73 % with laps). Nothing was tuned on them.

Settings and experiments, failed ones too: `tried/`, code in `experiments/`. Sources: Wikipedia (CC BY-SA 4.0), Wikidata (CC0); with laps also OpenF1 (CC BY-NC-SA) and Jolpica (free use non-commercial). Raw laps are never stored here.
