# WorldData

Real motorsport results, from Formula One down to Formula 4, in one SQLite file: `data/worlddata.sqlite`.
It replaces `DataScrapping/`, which stays in place only because the current app still reads the database it made.

## Use it

Python 3.11 or later, nothing to install. From this folder:

```
python -m worlddata fetch      # reads Wikipedia and Wikidata, only what is not in cache/
python -m worlddata build      # rebuilds data/worlddata.sqlite from the cache, about 45 s, no network
python -m worlddata audit      # measures the database: what is missing, what looks wrong. Writes data/AUDIT.md
python -m worlddata export     # writes the files of the explorer page, explorer/data/
python -m worlddata verify     # compares Formula One with Jolpica, a database kept by other people
python -m unittest discover -s tests
```

`--series f1 f2` works on a few championships. `--refresh-year 2026` reads the pages of a season again.
`fetch --careers` also reads the page of every driver: it gives birth dates, and `audit` compares its career table with the database.
To add a championship, add one line to `series.json`. `not_held` lists the years without a season, so that `audit` does not wait for them.
Optional keys of a line: `pages` gives the exact title of a year whose page has an odd name, `champions` names the page that lists the champions
(with a word of the heading when it lists several championships), `section` finds the championship on the page "2006 Formula Renault seasons" that
Wikipedia uses for a dozen small ones.
`births.json` holds birth dates read in other languages of Wikipedia, for drivers without one in English.
`names.json` holds the spellings of the same driver that no rule could join, each checked by hand.

## Check the database at the end of the research

Run `fetch --careers`, `build`, `audit` and `export`, in that order. `data/AUDIT.md` then answers three questions:

1. What is missing? Each season of `series.json` is expected to have a page, an entry list, final standings, a winner in each race and at least 95 % of the places filled.
2. What cannot be true? Two winners, shared places, impossible ages, dates out of order.
3. What do others say? The season pages are compared with the career tables of driver pages, which other editors keep.

The research is finished when the seasons left in the first list are known to have no page or no table on Wikipedia.

## Explore the database

`explorer/index.html` shows championships, seasons, drivers, teams, circuits and the results of the audit, on a phone too. It is in French.
Run `python -m http.server` in `explorer/` after `export`, or publish the folder as it is.

`fetch --dump` reads the pages from the monthly dump of Wikipedia (dumps.wikimedia.org), which has no speed limit: 500 pages in a few minutes after a first
download of 290 MB. It reads the season pages and the lists of champions, and with `--careers` the pages of the drivers. Wikidata still needs the plain `fetch`.

Wikimedia limits clients that do not say who runs them. Set `WORLDDATA_USER_AGENT` to a name with a contact address to go faster.
Without it, a first `fetch` takes an hour or more, mostly for Wikidata. It can be stopped and started again, and `build` works at any point:
the drivers of the first database fill in until Wikidata has been read.

## How it works

1. `series.json` lists the championships and the titles of their season pages. The first scraper followed Wikipedia categories, which also
   hold pages about single races and cars: they ended up in the database as championships.
2. `wiki.py` reads the source text of 40 pages per request and keeps it in `cache/` with its revision number.
3. `wikitext.py` reads the tables. `season.py` finds the entry list, the calendar, the results grid and the standings.
4. `build.py` gives one identity to each driver, team and circuit: their Wikidata item, whatever the spelling or the redirect.
   A driver with no page is matched by name, country and period, and otherwise kept as a person known by name only.
   A red link says no more than the name it shows.
   A page without an entry list often names the team in its standings: the entries then come from there (`entries_from_standings`).
   A year without a season page still has its champion, from the page of the championship, and what the pages of the drivers say: table `elsewhere`.
5. `checks.py` tests every season: one winner per race, no shared place, the same winners in the two tables that editors fill in separately,
   every driver of the grid in the entry list, the same champion as on the page of the championship. What fails is written in the table `problem`, not hidden.
6. `audit.py` looks at the whole database once it is built, and `careers.py` compares it with the pages of the drivers.

On 30 December 2026, the champion was the same on both pages for all 790 seasons where both name one. On 26 December 2026, 11,013 of the 11,056 Formula One results since 2000 were the same in Jolpica. The 43 others are mostly drivers who
retired but were classified, which the two sources write differently.

## The tables

`series`, `season` (with the page and revision it comes from), `driver`, `team`, `circuit`, `entry`, `race`, `result`, `standing`, `elsewhere`, `problem`,
`coverage`, `difference` and `compared` (written by `audit`), and the view `career`: one line per driver and season with starts, wins, podiums, poles, fastest laps, retirements, place and points.

- `result.position` is empty when the driver has no place. `status` is `finished`, `Ret`, `DNS`, `DSQ`, `NC`, `DNQ`, `WD`, `C` (cancelled) and so on.
- `race.date_exact = 0` means that the page gives only the days of the meeting, not the day of this race.
- `race.exhibition = 1` marks a race that did not count for the championship. The view `career` leaves it out.
- `standing.class` is 2 for the second class of a championship, as in British Formula 3.
- `elsewhere` holds seasons that have no page here: GT, endurance, touring cars, and missing years of the championships of the base (`series_id` is then filled).
  It gives totals for a season, not races, and only for drivers who have a page. Do not add it to `career` for the same year and championship.
- Where a grid gives the place within each class, the season has the note `places_by_class` in `problem`: compare such places only inside one `standing.class`.
- `driver.born_from` says whether a birth date comes from the page of the driver, from Wikidata, from the first scraper or from Wikipedia in another language. The page wins: Wikidata was wrong for 10 of 779 drivers.
- `result.team_id` is empty when the page does not say which team, for example in championships that run all the cars themselves.

## Limits

- Some small championships have no season page for part of their years, or a page without results. `data/AUDIT.md` names them.
- Two drivers of a small championship who share a name, a country and a period cannot be told apart without a page of their own.
- Results come from the results grid of each season. There are no lap times, grid positions or gaps.
- Sprint races of Formula One are not counted as races.
- Poles and fastest laps follow the bold and italic marks of the grid, which editors apply with less care than positions.

## Rights

Wikipedia text is under CC BY-SA 4.0 and Wikidata is under CC0. `season.page` and `season.revision` keep the source of each season, for attribution.
Jolpica is only compared with, never copied. No photo is taken.

## Driver skills

`skills/` turns the results into the driver skills of the game: Pace, Racecraft, Consistency and WetWeather, each with a standard error and a status (measured, not proven). TechnicalFeedback cannot be seen in results and keeps the game's value. The values are in `data/skills/`; `values20.json` holds the 20 drivers on 1 January 2027.
A driver is compared with the team-mate, so the car is removed: a world champion need not have the highest Pace. Errors of Pace are 5 to 7 points, so three points between two drivers are not a clear difference.

This part needs numpy (`pip install numpy`); the rest of `WorldData` does not. After a new build of the database, run from `WorldData`:

```
python3 -m skills --game PATH/content/people-starting-data-276
```

These values use no lap times. The option `--laps` adds them, from OpenF1 and Jolpica: for non-commercial use only, so neither the laps nor the values made with them belong in this repository.
Read `skills/METHOD.md` for the method and its tests. `skills/METHOD_WORLD.md` describes the use of every race of every championship, and the level of 8,714 drivers by championship and by circuit (`python3 -m skills.everywhere`, `data/skills/everywhere.json`). `skills/VALIDATION.md` describes the first version of the method. `skills/THEORY.md` says how each skill should ideally be measured, and `skills/EVALUATION.md` is the verdict of the evaluator.

Pace is also split into Slow corners, Fast corners and Street circuits, so that speed depends on the circuit. These are estimates, not measurements: read `skills/METHOD_FACTORS.md`. The game uses the version `game` of `data/skills/factors20.json`.
