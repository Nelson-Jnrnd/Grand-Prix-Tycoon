# Every race of every championship

**For the owner.** One calculation now uses all races in the base: 137 championships, Formula One included, 2000 to 2026. A place is worth what the opponents of that race are worth: fifth against strong drivers can count more than a win against weak ones. The car is set apart. It gives each driver a level in each championship and a small gain or loss at each circuit, all on one scale.

**Files** (`python3 -m skills.everywhere`, under three minutes): `data/skills/everywhere.json`, one line for each of 8,714 drivers, and `championships.json`, how strong each championship is by season. 1,000 more drivers of the base have no finish in a race with three classified, so no level.

- `championships`: `level` shown there (80 = a regular Formula One driver of 2026), its `error`, `opponents` = mean level of the field, `mean_place`, seasons and races.
- `circuits`: `gain` in points against the driver's own level, its `error`, races and championships there. `shown_there` adds what was seen only on those weekends, and is not expected again.
- `on_streets`, `on_ovals`: the same for all street circuits or ovals (ovals: American championships).

## How it works
The order of each race is explained by: level of the driver that year, liking for the championship, liking for the circuit, the weekend, and the car of that team and year. All are worked out together, about 300,000 numbers. Drivers who change championship show how the championships compare. Drivers with few races are drawn to the average of those who started in the same championship. Formula One qualifying orders are used too. See `world.py`; the settings are in `world_settings.json`.

**Orders are read from the last place up.** Read from the winner down, a good driver's one bad day weighs far too much, and the model lost to the present method. Turned round, it won. Normal scores of places were in between.

## Where the values of the game use it
- **Drivers of other championships:** wholly. It takes the place of `strength.py`. It is fitted without Formula One there, so that the first seasons of a newcomer do not count twice.
- **Formula One:** a quarter of Pace (`ALL_RACES`). Three quarters stay with the two models of team-mates, who have the same car. Racecraft, Consistency and WetWeather do not change: other championships have neither grids nor weather in the base.

## Tests: seasons and races the model has not seen
Saving = log loss, more is better; ± one standard error.

| Who finishes ahead of the team-mate next season, 2012-2026 | Duels | Present method right, log loss | All races: right, log loss | Saving |
|---|---|---|---|---|
| Other championships | 75,525 | 68.0 %, 0.5967 | 68.4 %, 0.5911 | .0055 ± .0006 |
| Formula One, race | 2,373 | 62.1 %, 0.6424 | 63.8 %, 0.6527 | -.010 ± .009 |
| Formula One, qualifying | 3,136 | 63.8 %, 0.6364 | 63.2 %, 0.6580 | -.022 ± .009 |

So it is better outside Formula One, and not better alone in Formula One. Mixed with the models of team-mates (`test_mix.py`, 4,081 duels):

| Share of all races in Formula One Pace | 0 | .15 | .30 | .50 | 1 |
|---|---|---|---|---|---|
| Saving | 0 | .0021 ± .0019 | .0009 ± .0039 | -.0045 ± .0060 | -.0225 ± .0082 |

A quarter was chosen: no proven gain, no loss. What each part adds (loss in log likelihood when it is taken out):

| Taken out | Hidden races and weekends, of 12,369 | Next season, of 4,093 |
|---|---|---|
| Liking for a circuit | 43.7 ± 4.2 | 3.3 ± 2.6 |
| Liking for a championship | 123.3 ± 9.3 | -2.1 ± 7.1 |
| Form of a weekend | 124.8 ± 7.8 | 4.3 ± 4.3 |

Tests: `python3 -m skills.test_world_f1`, `python3 -m skills.test_mix`, settings `python3 -m skills.test_world tune order 1 4`.

## Limits
- **Circuits differ little.** Few gains are beyond two errors. They are real (see the test) but hidden weekends show them better than the next season does, so use them as a hint.
- **Eras do not compare.** The general level drifts up with the years, because age and time are hard to tell apart. Compare drivers of the same years.
- **A level in Formula 4 describes a teenager.** It is the level then, not now.
- **Error is about the gap to Formula One drivers,** and too small when championships share few drivers.
- **GT and endurance are left out:** the base has only season totals for them, no race orders.
- Retirements are not counted as places. Settings were chosen on seasons to 2024, some of which are also in the tests.
