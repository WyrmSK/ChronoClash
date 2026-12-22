"""remix/tools/playlog.py dashboard: one self-contained HTML from synthetic fights (no client data, no network)."""
import importlib.util
import json
import tempfile
import unittest
from pathlib import Path

TOOL = Path(__file__).resolve().parents[2] / 'remix' / 'tools' / 'playlog.py'
spec = importlib.util.spec_from_file_location('playlog', TOOL)
playlog = importlib.util.module_from_spec(spec)
spec.loader.exec_module(playlog)

FIGHTS = [
    {'seed': 1, 'round': 1, 'bossName': 'Alpha', 'result': 'win', 'turns': 6, 'seconds': 100.0, 'nodeKind': 'Fight', 'time': '2026-01-01T10:00:00Z'},
    {'seed': 1, 'round': 2, 'bossName': 'Beta', 'result': 'loss', 'turns': 10, 'seconds': 200.0, 'nodeKind': 'Boss', 'time': '2026-01-01T10:10:00Z'},
    {'seed': 2, 'round': 1, 'bossName': 'Alpha', 'result': 'win', 'turns': 8, 'seconds': 300.0, 'nodeKind': 'Fight', 'time': '2026-01-02T10:00:00Z'},
]


class DashboardTests(unittest.TestCase):
    def test_counts(self):
        data = playlog.dashboard_data(FIGHTS, 2)
        self.assertEqual((3, 2), (data['total'], data['wins']))
        self.assertEqual([('1', 2, 2), ('2', 1, 0)], [(r['key'], r['fights'], r['wins']) for r in data['rounds']])
        self.assertEqual([('Alpha', 2, 2), ('Beta', 1, 0)], [(r['key'], r['fights'], r['wins']) for r in data['bosses']])
        self.assertEqual(8.0, data['avgTurns'])
        self.assertEqual(200.0, data['avgSeconds'])
        self.assertEqual(2, len(data['last']))
        self.assertEqual('2026-01-02T10:00:00Z', data['last'][0]['time'])

    def test_command_writes_self_contained_html(self):
        with tempfile.TemporaryDirectory() as tmp:
            tmp = Path(tmp)
            (tmp / 'fights.jsonl').write_text('\n'.join(json.dumps(f) for f in FIGHTS) + '\n', encoding='utf-8')
            out = tmp / 'out.html'
            playlog.main(['dashboard', '--dir', str(tmp), '--out', str(out), '--last', '5'])
            text = out.read_text(encoding='utf-8')
        self.assertIn('Alpha', text)
        self.assertIn('100%', text)
        self.assertNotIn('<script', text)
        self.assertNotIn('http://', text)
        self.assertNotIn('https://', text)

    def test_empty(self):
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp) / 'o.html'
            playlog.main(['dashboard', '--dir', tmp, '--out', str(out)])
            self.assertIn('0 peleas', out.read_text(encoding='utf-8'))


if __name__ == '__main__':
    unittest.main()
