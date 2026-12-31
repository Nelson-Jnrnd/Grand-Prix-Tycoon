"""The split of Pace by circuit: sums, neutral ratings, the average of the six circuits, the limit of 8 points. Needs numpy."""
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT))
from skills import factors  # noqa: E402

NAMES = set(factors.RATINGS)


def load(name):
    return json.loads((ROOT / 'data' / 'skills' / name).read_text(encoding='utf-8'))


class Split(unittest.TestCase):
    def setUp(self):
        self.people = load('factors.json')['drivers'] + list(load('factors20_details.json').values())

    def swing(self, ratings):
        v = factors.circuits(ratings).values()
        return max(v) - min(v)

    def test_weights_sum_to_one(self):
        self.assertEqual(len(factors.GAME), 6)
        for w in [*factors.GAME.values(), *(w for _, w in factors.CIRCUITS.values())]:
            self.assertEqual(set(w), NAMES)
            self.assertAlmostEqual(sum(w.values()), 1, places=9)
            self.assertGreaterEqual(min(w.values()), 0)

    def test_equal_ratings_give_pace_everywhere(self):
        for pace in (0., 63.5, 100.):
            for value in factors.circuits(dict.fromkeys(NAMES, pace)).values():
                self.assertAlmostEqual(value, pace, places=9)

    def test_mean_of_the_six_is_pace(self):
        self.assertAlmostEqual(sum(factors.circuits(factors.ratings(80., -5., 12.)).values()) / 6, 80., places=9)
        for p in self.people:
            for version in ('measured', 'game'):
                self.assertAlmostEqual(sum(factors.circuits(p[version]).values()) / 6, p['Pace'], delta=.011)      # ratings have two decimals
        whole = load('factors20.json')
        for version in ('measured', 'game'):
            for r in whole[version].values():
                self.assertLess(abs(sum(factors.circuits(r).values()) / 6 - r['Pace']), 1)

    def test_no_one_above_the_limit(self):
        self.assertEqual(factors.TOP, 8)
        self.assertAlmostEqual(factors.swing(*factors.for_game(200, 9., 40., 1.5)), 8, places=9)
        for ratings in [p['game'] for p in self.people] + list(load('factors20.json')['game'].values()):
            self.assertLessEqual(self.swing(ratings), 8.011)

    def test_little_evidence_is_flat_and_measured_merges_the_corners(self):
        for p in self.people:
            self.assertEqual(p['measured']['SlowCorners'], p['measured']['FastCorners'])
            if p['dry_qualifyings_against_team_mates'] < factors.FLAT:
                self.assertEqual(self.swing(dict.fromkeys(NAMES, p['Pace'])), self.swing(p['game']))


if __name__ == '__main__':
    unittest.main()
