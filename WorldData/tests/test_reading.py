"""The table shapes that broke the first scraper, each in a few lines of real wikitext."""
import sqlite3
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
from worlddata import audit, build, careers, checks, countries, dumps, registry, season, wiki, wikitext  # noqa: E402

PAGE = """
== Entries ==
{| class="wikitable"
! Entrant !! {{Tooltip|No.|Car number}} !! Driver name !! Rounds
|-
| rowspan="2" | {{flagicon|FRA}} [[ART Grand Prix]]
| rowspan="2" | 2
| {{flagicon|GBR}} [[Zak O'Sullivan]]{{efn|A note with a [[link|pipe]].<ref>{{cite web|title=x}}</ref>}}
| 1
|-
| {{flagicon|GBR}} [[Luke Browning]]
| 2
|-
| {{flagicon|ITA}} [[Prema Racing]] || 4 || {{flagicon|BRA}} [[Rafael Câmara]] || All
|}
== Calendar ==
{| class="wikitable"
! Round !! Circuit !! Sprint race !! Feature race
|-
! 1
| {{flagicon|BHR}} [[Bahrain International Circuit]], [[Sakhir]] || 1 March || 2 March
|-
! 2
| {{flagicon|MON}} [[Circuit de Monaco]] || 25 May || 26 May
|}
== Results ==
{| class="wikitable"
! Round !! colspan=1 | Circuit !! Winning driver
|-
| 1 || Sakhir || [[Rafael Câmara]]
|-
| 1 || Sakhir || [[Zak O'Sullivan]]
|-
| 2 || Monaco || [[Luke Browning]]
|-
| 2 || Monaco || Cancelled
|}
=== Drivers' Championship ===
{|
|
{| class="wikitable"
! rowspan=2 | Pos.
! rowspan=2 | Driver
! colspan=2 | [[2024 Sakhir round|BHR]]<br>{{flagicon|BHR}}
! colspan=2 | [[2024 Monaco round|MON]]<br>{{flagicon|MON}}
! rowspan=2 | Points
|-
! SR
! FR
! SR
! FR
|-
! 1
| align="left" | {{flagicon|BRA}} [[Rafael Câmara]]
| style="background:#ffffbf" | '''1'''
| style="background:#dfdfdf" | ''2''<sup>1</sup>
| style="background:#cfcfff" | 15†
| C
! 40
|-
! 2
| {{flagicon|GBR}} [[Zak O'Sullivan]]
| Ret
| 1<sup>1 P</sup>
|
| C
! 25½
|-
! 3
| {{flagicon|GBR}} [[Luke Browning]]
|
|
| 1
| C
! 10
|}
|}
"""


class Reading(unittest.TestCase):
    def setUp(self):
        self.data = season.parse(PAGE, 2024)

    def result(self, name, column):
        return next(r for r in self.data["results"] if r["name"] == name and r["column"] == column)

    def test_two_drivers_share_one_car_and_one_team(self):
        first, second, third = self.data["entries"]
        self.assertEqual((first["team"], first["number"], first["rounds"]), ("ART Grand Prix", "2", [1]))
        self.assertEqual((second["name"], second["team_page"], second["number"], second["rounds"]), ("Luke Browning", "ART Grand Prix", "2", [2]))
        self.assertEqual(third["rounds"], [1, 2])

    def test_a_round_of_two_races(self):
        self.assertEqual([(r["round"], r["code"], r["session"]) for r in self.data["races"]], [(1, "BHR", "SR"), (1, "BHR", "FR"), (2, "MON", "SR"), (2, "MON", "FR")])

    def test_a_raised_number_is_not_part_of_the_position(self):
        self.assertEqual(self.result("Zak O'Sullivan", 3)["position"], 1)
        self.assertTrue(self.result("Zak O'Sullivan", 3)["pole"])

    def test_bold_is_pole_and_italic_is_fastest_lap(self):
        self.assertEqual((self.result("Rafael Câmara", 2)["pole"], self.result("Rafael Câmara", 2)["fastest_lap"]), (True, False))
        self.assertEqual((self.result("Rafael Câmara", 3)["pole"], self.result("Rafael Câmara", 3)["fastest_lap"]), (False, True))

    def test_classified_without_finishing_keeps_the_position(self):
        self.assertEqual(self.result("Rafael Câmara", 4)["position"], 15)

    def test_an_empty_cell_is_an_absence_not_a_result(self):
        self.assertFalse([r for r in self.data["results"] if r["name"] == "Luke Browning" and r["column"] == 2])

    def test_points_and_dates(self):
        self.assertEqual([s["points"] for s in self.data["standings"]], [40, 25.5, 10])
        self.assertEqual(self.data["calendar"][1]["dates"], ["2024-05-25", "2024-05-26"])

    def test_a_good_page_has_no_problem_although_a_race_was_cancelled(self):
        self.assertEqual(checks.check(self.data, True), [])

    def test_a_second_winner_is_an_error(self):
        self.result("Rafael Câmara", 3)["position"] = 1
        self.assertIn(("error", "winners", "round 1 BHR FR: 2 winners"), checks.check(self.data, True))

    def test_the_two_tables_of_winners_are_compared(self):
        self.data["winners"][0] = {"name": "Someone Else", "page": None}
        self.assertEqual([p[1] for p in checks.check(self.data, True)], ["winner_differs"])


class Pieces(unittest.TestCase):
    def test_rounds(self):
        self.assertEqual(season.rounds_of("1–2, 5", 8), [1, 2, 5])
        self.assertEqual(season.rounds_of("All", 3), [1, 2, 3])
        self.assertEqual(season.rounds_of("1, 5, NC", 8), [1, 5])
        self.assertEqual(season.rounds_of("7, 11 16", 18), [7, 11, 16])
        self.assertEqual(season.rounds_of("2–3A, 6", 18), [2, 3, 6])
        self.assertIsNone(season.rounds_of("Selected events", 8))

    def test_names_compare_without_accents(self):
        self.assertEqual(season.key("Nico Hülkenberg"), season.key("NICO HULKENBERG"))

    def test_an_unclosed_table_does_not_swallow_the_next_section(self):
        found = wikitext.tables("== A ==\n{| class=x\n! a\n|-\n| 1\n== B ==\n{|\n! b\n|-\n| 2\n|}\n")
        self.assertEqual([(t.heading, len(t.rows)) for t in found], [("A", 2), ("B", 2)])

    def test_a_small_table_inside_a_cell_gives_its_words_to_the_cell(self):
        found = wikitext.tables("{| class=x\n! Team !! Driver\n|-\n|\n{|\n| {{flagicon|NLD}}\n| KCL [[MP Motorsport]]\n|}\n| [[A B]]\n|}\n")
        self.assertEqual(found[0].rows[1][0].text, "KCL MP Motorsport")
        self.assertEqual(found[0].rows[1][0].flag, "NLD")

    def test_the_flags_editors_use(self):
        self.assertEqual({countries.code(f) for f in ("GBR", "UK", "Great Britain", "England")}, {"GB"})

    def test_split_seasons_are_named_after_their_last_year(self):
        fe = next(s for s in registry.load() if s["id"] == "fe")
        self.assertIn("2014–15 Formula E Championship", registry.titles(fe, 2015))

    def test_a_season_before_new_year_belongs_to_the_year_before(self):
        table = "{|\n! Round !! Circuit !! Date\n|-\n| 1 || Dubai || 18 November\n|-\n| 2 || Yas Marina || 27 January\n|}\n"
        self.assertEqual([c["dates"] for c in season.parse(table, 2017)["calendar"]], [["2016-11-18"], ["2017-01-27"]])

    def test_a_race_that_is_not_in_the_calendar_does_not_count(self):
        races = [{"round": i, "code": c} for i, c in enumerate(("STP", "THE", "LBH"), 1)]
        calendar = [{"round": 1, "circuit": "Streets of St. Petersburg", "place": None}, {"round": 2, "circuit": "Streets of Long Beach", "place": None}]
        season._mark_exhibitions(races, calendar)
        self.assertEqual([r["round"] for r in races], [1, 0, 2])

    def test_standings_that_head_the_drivers_column_name(self):
        table = "== Drivers' Championship ==\n{|\n! Rank !! Name !! SUZ !! MOT !! Points\n" + "".join(f"|-\n| {i} || [[Driver {i}]] || {i} || {i} || {9 - i}\n" for i in range(1, 5)) + "|}\n"
        found = season.parse(table, 2000)
        self.assertEqual((len(found["standings"]), [r["code"] for r in found["races"]]), (4, ["SUZ", "MOT"]))

    def test_the_audit_sees_what_is_missing(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder) / "base.sqlite"
            db = sqlite3.connect(target)
            db.executescript(build.SCHEMA + """
                INSERT INTO series VALUES ('gp3', 'GP3 Series', 3, 'Europe');
                INSERT INTO season VALUES ('gp3-2010', 'gp3', 2010, 1, 'p', 1, 'd');
                INSERT INTO driver (id, name, born) VALUES (1, 'A', '1990-01-01'), (2, 'B', '1901-01-01');
                INSERT INTO entry (season_id, driver_id) VALUES ('gp3-2010', 1);
                INSERT INTO race VALUES (1, 'gp3-2010', 1, 1, 'BAR', NULL, NULL, '2010-05-08', 1, 0, 0), (2, 'gp3-2010', 2, 2, 'IST', NULL, NULL, '2010-05-01', 1, 0, 0);
                INSERT INTO result VALUES (1, 1, NULL, 1, 'finished', 0, 0), (1, 2, NULL, 6, 'finished', 0, 0);""")
            db.commit()
            audit.run(target, wiki.Cache(folder))
            told = {i: (g, e) for i, g, e in db.execute("SELECT item, got, expected FROM coverage WHERE year = 2010")}
            kinds = {r[0] for r in db.execute("SELECT kind FROM problem")}
            db.close()
        self.assertEqual([told[i] for i in ("season", "standings", "entries", "results", "places")], [(1, 1), (0, 1), (1, 1), (1, 2), (2, 6)])
        self.assertEqual(kinds, {"age", "date_order", "missing_places"})

    def test_the_birth_date_of_a_driver_page(self):
        self.assertEqual(build.born_on_page("| birth_date = {{Birth date and age|df=yes|1975|9|20}}"), "1975-09-20")
        self.assertIsNone(build.born_on_page("{{Birth date and age|1975|9}}"))
        self.assertEqual(build.born_on_page("'''A B''' (born 4 June 1990 in [[Metz]]) is a driver"), "1990-06-04")
        self.assertEqual(build.born_on_page("'''A B''' (born June 4, 1990) is a driver"), "1990-06-04")
        self.assertIsNone(build.born_on_page("'''A B''' (born 1990) is a driver"))

    def test_the_list_of_champions(self):
        table = ("== Champions ==\n{|\n! Season !! Champion !! Second !! Team Champion\n|-\n| 2005 || {{flagicon|GBR}} [[A Bee]] || {{flagicon|FRA}} C Dee || T\n"
                 "|-\n| 2006 || colspan=3 | Not held\n|-\n| 2015–16 || [[E Eff]] || G Aitch || T\n|-\n| 2016 || [[I Jay]] || K Ell || T\n|}\n")
        found, idle = careers.champions(table)
        self.assertEqual({y: [(p, d["name"]) for p, d, _ in rows] for y, rows in found.items()},
                         {2005: [(1, "A Bee"), (2, "C Dee")], 2015: [(1, "E Eff"), (2, "G Aitch")], 2016: [(1, "I Jay"), (2, "K Ell")]})
        self.assertEqual(idle, {2006})

    def test_the_champion_is_compared(self):
        parsed = season.parse(PAGE, 2024)
        winner = next(s for s in parsed["standings"] if s["position"] == 1)
        kinds = lambda name: {k for _, k, _ in checks.check(parsed, True, [(1, {"name": name, "page": None}, None)])}
        self.assertNotIn("champion_differs", kinds(winner["name"].upper()))
        self.assertIn("champion_differs", kinds("Somebody Else"))

    def test_one_section_of_a_shared_page(self):
        table = lambda who: "{|\n! Pos !! Driver !! Team !! Points\n" + "".join(f"|-\n| {i} || [[Driver {who}{i}]] || Team {i} || {9 - i}\n" for i in range(1, 6)) + "|}\n"
        text = "===2006 [[Formula Renault 2.0 Italia]] season===\n" + table("I") + "===2006 [[Formula Renault 2.0 Brazil]] season===\n" + table("B") \
            + "====2006 Brazil Winter Series====\n" + table("W")
        with tempfile.TemporaryDirectory() as folder:
            cache = wiki.Cache(folder)
            cache.put("page", "2006 Formula Renault seasons", {"title": "2006 Formula Renault seasons", "text": text})
            found = season.parse(registry.find_page(cache, {"id": "br", "titles": [], "section": "Brazil"}, 2006)["text"], 2006)
        self.assertEqual([s["name"] for s in found["standings"]], [f"Driver B{i}" for i in range(1, 6)])
        self.assertEqual((found["entries"][0]["team"], found["entries_listed"]), ("Team 1", False))

    def test_a_block_of_the_dump(self):
        block = ("<page><title>A &amp; B</title><id>7</id><revision><id>9</id><timestamp>2026-12-01T00:00:00Z</timestamp>"
                 '<text bytes="3">#REDIRECT [[c_d#x]]</text></revision></page>')
        page = dumps.pages_of(block, {"A & B"})["A & B"]
        self.assertEqual((page["revid"], dumps.leads(page)), (9, "C d"))

    def test_a_career_beyond_the_base(self):
        table = ("{|\n! Season !! Series !! Team !! Races !! Wins !! Position\n|-\n| 2024 || [[2024 Formula 2 Championship|FIA Formula 2]] || A || 28 || 2 || 5th\n"
                 "|-\n| 2025 || GT Masters || B || 6 || 0 || 9th\n|}\n")
        rows = careers.elsewhere(table, {"formula 2 championship": {2024: "f2"}}, {"f2-2024"}, 2026)
        self.assertEqual([(y, s, title, team) for y, s, title, team, _ in rows], [(2025, None, "GT Masters", "B")])

    def test_a_long_career_is_one_driver_and_a_red_link_no_other(self):
        person = lambda page: {"name": "A Bee", "page": page, "flag": "USA"}
        with tempfile.TemporaryDirectory() as folder:
            cache = wiki.Cache(folder)
            cache.put("page", "A Bee", {"title": "A Bee", "text": ""})
            cache.put("page", "A Bee (racing driver)", {"missing": True})
            people = build.People(cache)
            people.learn(person("A Bee"), 2002)
            self.assertEqual({people.identify(person(p), y) for p, y in (("A Bee", 2002), (None, 2020), ("A Bee (racing driver)", 2010))}, {("page", "A Bee")})

    def test_a_career_table(self):
        table = ("{|\n! Season !! Series !! Team !! Races !! Wins !! Points !! Position\n|-\n| 2024 || [[2024 Formula 2 Championship|FIA Formula 2]] || A || 28 || 2 || 170½ || 5th\n"
                 "|-\n| rowspan=2 | 2023 || [[2023 GP3 Series|GP3]] || B || 6 || 0 || 1 || 9th\n|-\n| [[2023 GP3 Series|GP3]] || C || 2 || 0 || 1 || 9th\n|}\n")
        told = careers.read(table, {"formula 2 championship": {2024: "f2"}, "gp3 series": {2023: "gp3"}})
        self.assertEqual(told, {("f2", 2024): {"races": 28, "wins": 2, "points": 170.5, "position": 5}})


if __name__ == "__main__":
    unittest.main()
