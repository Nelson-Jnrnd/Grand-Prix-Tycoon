"""The table shapes that broke the first scraper, each in a few lines of real wikitext."""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
from worlddata import checks, countries, registry, season, wikitext  # noqa: E402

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


if __name__ == "__main__":
    unittest.main()
