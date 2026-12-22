"""remix/tools/log_triage.py: the run balance lines (RUN_FIGHT_SUMMARY, RUN_SUMMARY) become its "Runs" section, the
signals of a likely bug its "Posibles bugs" section (remix 8.11), and the problem groups stay as they were. Run through
tests/run.py (suite log-triage). The fixtures under fixtures/ (install, bugs, bugs-client-logs) are synthetic logs written
for these tests; they hold no client data."""
import importlib.util
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

HERE = Path(__file__).resolve().parent
TOOL = HERE.parents[1] / 'remix' / 'tools' / 'log_triage.py'
FIXTURE = HERE / 'fixtures' / 'install'

spec = importlib.util.spec_from_file_location('log_triage', TOOL)
triage = importlib.util.module_from_spec(spec)
spec.loader.exec_module(triage)


def collect(root=FIXTURE):
    runs = triage.Runs()
    groups, scanned = triage.collect(root, runs)
    return groups, scanned, runs


class RunLinesTests(unittest.TestCase):
    def test_fights_group_by_run_and_duplicates_count_once(self):
        _, _, runs = collect()
        self.assertEqual([('loot', '1001'), ('loot', '2002'), ('loot', '3003')], list(runs.runs))
        first = runs.runs[('loot', '1001')]
        self.assertEqual([1, 2, 3], [f['round'] for f in first['fights']])
        self.assertEqual('lost', first['summary']['result'])
        self.assertEqual(1, len(runs.runs[('loot', '2002')]['fights']))
        self.assertIsNone(runs.runs[('loot', '2002')]['summary'])
        self.assertEqual([], runs.runs[('loot', '3003')]['fights'])

    def test_a_broken_line_is_reported_not_fatal(self):
        _, _, runs = collect()
        self.assertEqual(1, len(runs.bad))
        self.assertIn('LogOutput.log:', runs.bad[0])

    def test_run_lines_are_not_problem_groups(self):
        groups, _, _ = collect()
        signatures = [g.signature for g in groups.values()]
        self.assertFalse(any('RUN_FIGHT_SUMMARY' in s or 'RUN_SUMMARY' in s for s in signatures), signatures)
        # The existing sections keep working: the warning in the fixture is still a group.
        self.assertTrue(any(g.kind == 'warning' and 'RUN_AFFIX_DISPLAY' in g.signature for g in groups.values()), signatures)

    def test_flags(self):
        flags = triage.fight_flags
        self.assertEqual(['paseo'], flags({'result': 'win', 'turns': 6, 'hpStart': 15, 'hpEnd': 15}))
        self.assertEqual([], flags({'result': 'win', 'turns': 9, 'hpStart': 30, 'hpEnd': 27}))  # exactly 90 %: not a stroll
        self.assertEqual(['muro', 'larga'], flags({'result': 'win', 'turns': 22, 'hpStart': 20, 'hpEnd': 4}))
        self.assertEqual(['muro'], flags({'result': 'win', 'turns': 10, 'hpStart': 30, 'hpEnd': 5}))
        self.assertEqual(['muro'], flags({'result': 'loss', 'turns': 7, 'hpStart': 25, 'hpEnd': 0}))
        self.assertEqual([], flags({'result': 'loss', 'turns': 8, 'hpStart': 25, 'hpEnd': 0}))
        self.assertEqual(['muro'], flags({'result': 'concede', 'turns': 3, 'hpStart': 15, 'hpEnd': 12}))
        self.assertEqual(['larga'], flags({'result': 'loss', 'turns': 21}))
        self.assertEqual([], flags({}))

    def test_flags_from_damage_taken(self):
        # 8.19: the player heals, so a fight is judged by what it cost, not by the Health left at the end.
        flags = triage.fight_flags
        # Ended full but took 25 and healed it all back: not a stroll.
        self.assertEqual([], flags({'result': 'win', 'turns': 9, 'hpStart': 30, 'hpEnd': 30, 'damageTaken': 25, 'healed': 25, 'hpLow': 8}))
        # Took 2 of 30 (and 5 Armor at the start): a stroll, whatever the end.
        self.assertEqual(['paseo'], flags({'result': 'win', 'turns': 9, 'hpStart': 30, 'armorStart': 5, 'hpEnd': 28, 'damageTaken': 2, 'hpLow': 28}))
        # Dropped to 3 and healed back to 26: a wall even though it ended high.
        self.assertEqual(['muro'], flags({'result': 'win', 'turns': 10, 'hpStart': 30, 'hpEnd': 26, 'damageTaken': 40, 'healed': 13, 'hpLow': 3}))
        # Ended at 4 only through Armor lost, the Health never went under 6: not a wall by the old rule's measure.
        self.assertEqual([], flags({'result': 'win', 'turns': 10, 'hpStart': 30, 'hpEnd': 6, 'damageTaken': 30, 'hpLow': 6}))


class ReportTests(unittest.TestCase):
    def test_runs_section(self):
        groups, scanned, runs = collect()
        text = triage.report(groups, scanned, FIXTURE, runs)
        self.assertIn('## Resumen', text)
        self.assertIn('## Detalle', text)
        self.assertLess(text.index('## Resumen'), text.index('## Runs'))
        self.assertLess(text.index('## Runs'), text.index('## Detalle'))
        self.assertIn('### Run loot (semilla 1001): MAGE, Ascensión 2', text)
        # Lines from before 8.19 carry no damage taken: those columns show "-".
        self.assertIn('| 1 | Test Boss A (`test-boss-a`) | victoria | 6 | 15→15+3 | - | - | - | - | 0/10 | 10 | 0 | paseo |', text)
        self.assertIn('| 2 | Test Boss B (`test-boss-b`) | victoria (anomalía `TEST_ANOMALY_1`) | 22 | 20→4 | - | - | - | - | 0/30 | 14 | 1 | muro, larga |', text)
        self.assertIn('| 3 | Test Boss C (`test-boss-c`) | derrota | 7 | 25→0 | - | - | - | - | 31/40 | 17 | 1 | muro |', text)
        self.assertIn('- En el log: 3 pelea(s), 35 turnos, 26.0 min; marcas: paseo x1, muro x2, larga x1.', text)
        self.assertIn('- Resumen de la run: perdida en la ronda 3 (2 jefe(s) vencido(s)), 35 turnos y 26.0 min en 3 pelea(s)', text)
        # A pipe in a name does not break the table; a run without RUN_SUMMARY says so.
        self.assertIn('Test \\| Boss D', text)
        self.assertIn('- Sin RUN_SUMMARY: la run sigue en curso', text)
        self.assertIn('- Resumen de la run: abandonada en la ronda 1', text)
        self.assertIn('Líneas de run ilegibles:', text)

    def test_a_log_without_run_lines(self):
        with tempfile.TemporaryDirectory() as folder:
            log = Path(folder) / 'client' / 'BepInEx' / 'LogOutput.log'
            log.parent.mkdir(parents=True)
            log.write_text('[Info   : SoloStone] RUNMODE open loot adventure=1 mode=2\n', encoding='utf-8')
            groups, scanned, runs = collect(Path(folder))
            text = triage.report(groups, scanned, Path(folder), runs)
        self.assertIn('## Runs', text)
        self.assertIn('Sin líneas RUN_FIGHT_SUMMARY ni RUN_SUMMARY', text)

    def test_main_writes_outside_the_root_only(self):
        with tempfile.TemporaryDirectory() as folder:
            out = Path(folder) / 'triage.md'
            with patch.object(sys, 'argv', ['log_triage.py', '--root', str(FIXTURE), '--out', str(out)]), \
                    patch('builtins.print'):
                triage.main()
            self.assertIn('## Runs', out.read_text(encoding='utf-8'))
            inside = FIXTURE / 'triage.md'
            with patch.object(sys, 'argv', ['log_triage.py', '--root', str(FIXTURE), '--out', str(inside)]):
                with self.assertRaises(SystemExit):
                    triage.main()
            self.assertFalse(inside.exists())


BUGS = HERE / 'fixtures' / 'bugs'
CLIENT_LOGS = HERE / 'fixtures' / 'bugs-client-logs'


def collect_bugs(client_logs=None):
    runs, bugs = triage.Runs(), triage.Bugs()
    groups, scanned = triage.collect(BUGS, runs, bugs, client_logs)
    return groups, scanned, runs, bugs


class PossibleBugsTests(unittest.TestCase):
    def test_bug_marks_with_their_block_and_the_lines_before(self):
        _, _, _, bugs = collect_bugs()
        self.assertEqual([1, 2], [mark[1] for mark in bugs.marks])
        where, number, summary, block, context = bugs.marks[0]
        self.assertTrue(where.endswith('LogOutput.log:13'), where)
        self.assertEqual('match run:test1 turn 9', summary)
        self.assertEqual('BUG_MARK #1 match run:test1 turn 9', block[0])
        self.assertIn('  hero power: engine TEST_HP(Test Power)#4 cost 2 ready; client TEST_HP#4 EXHAUSTED=0, input DISABLED, valid option yes', block)
        self.assertFalse(any('BUG_MARK end' in line for line in block))
        self.assertEqual(triage.CONTEXT_LINES, len(context))
        self.assertIn('CAST card=TEST_005#30(Test Spell)', context[-1])
        self.assertEqual('outside a match (scene ADVENTURE)', bugs.marks[1][2])
        self.assertEqual(['BUG_MARK #2 outside a match (scene ADVENTURE)', '  scene: ADVENTURE', '  run: loot: Active, step 4, round 2'], bugs.marks[1][3])

    def test_saves_are_never_read(self):
        _, scanned, _, bugs = collect_bugs()
        self.assertFalse(any(mark[1] == 99 for mark in bugs.marks))
        self.assertFalse(any('saves' in Path(path).parts for path, _ in scanned))
        self.assertFalse(any('NeverRead' in text for text in bugs.assets))

    def test_resync_grouped_by_card(self):
        _, _, _, bugs = collect_bugs()
        self.assertEqual(['TEST_002', 'TEST_003'], list(bugs.resync))
        self.assertEqual(2, bugs.resync['TEST_002']['count'])
        self.assertEqual('Test Wolf', bugs.resync['TEST_002']['name'])
        self.assertEqual('run:test1 turno 6: registrado 1/1, motor 1/3', bugs.resync['TEST_002']['samples'][0])

    def test_stuck_turns_need_mana_options_and_a_long_wait(self):
        _, _, _, bugs = collect_bugs()
        self.assertEqual(3, bugs.turn_ends)
        self.assertEqual([7], [t['turn'] for t in bugs.turns])
        self.assertTrue(triage.stuck_turn({'mana': 1, 'options': 1, 'idle': 20.0}))
        self.assertFalse(triage.stuck_turn({'mana': 0, 'options': 3, 'idle': 60.0}))
        self.assertFalse(triage.stuck_turn({'mana': 3, 'options': 0, 'idle': 60.0}))
        self.assertFalse(triage.stuck_turn({'mana': 3, 'options': 3, 'idle': 19.9}))

    def test_watchdog_fx_gaps_and_assets(self):
        _, _, _, bugs = collect_bugs()
        self.assertEqual(1, len(bugs.watchdog))
        self.assertIn('HERO_POWER_INPUT_RELEASE', bugs.watchdog[0][1])
        self.assertEqual({('SpellManager.CreateSpell', 'TEST_004', 'Assets/Test/Fx.prefab', 'spell did not load'): 1}, dict(bugs.fx))
        self.assertEqual(["Asset 'TestCard_Fx.prefab' is missing from asset bundles"], list(bugs.assets))
        self.assertEqual(2, bugs.assets["Asset 'TestCard_Fx.prefab' is missing from asset bundles"]['count'])
        _, _, _, more = collect_bugs(CLIENT_LOGS)
        self.assertIn("Asset 'OtherTest_Portrait.png' is missing from asset bundles", more.assets)
        self.assertEqual(2, len(more.assets))

    def test_bug_marks_are_not_problem_groups(self):
        groups, _, _, _ = collect_bugs()
        self.assertFalse(any('BUG_MARK' in g.signature for g in groups.values()))
        self.assertTrue(any(g.kind == 'exception' and 'InvalidOperationException: test failure' in g.signature for g in groups.values()),
                        [g.signature for g in groups.values()])

    def test_the_section(self):
        groups, scanned, runs, bugs = collect_bugs(CLIENT_LOGS)
        text = triage.report(groups, scanned, BUGS, runs, bugs)
        self.assertLess(text.index('## Resumen'), text.index('## Posibles bugs'))
        self.assertLess(text.index('## Posibles bugs'), text.index('## Runs'))
        for heading in ('### Marcas de bug (F10)', '### Poder de héroe trabado y vigía de hechizos', '### RESYNC (motor y cliente no coinciden), por carta',
                        '### Turnos con input posiblemente trabado', '### Excepciones', '### Efectos que nunca corrieron (FX_GAP)',
                        '### Assets que faltan (Asset.log del cliente)'):
            self.assertIn(heading, text)
        self.assertIn('#### Marca #1: match run:test1 turn 9', text)
        self.assertIn('| `TEST_002` | Test Wolf | 2 |', text)
        self.assertIn('| run:test1 | 7 | 4/7 | 3 | 31.2 s | 40.0 s |', text)
        self.assertIn('InvalidOperationException: test failure @ NativeMatch.ResolveTask', text.split('### Excepciones')[1].split('###')[0])

    def test_an_empty_log_says_so(self):
        groups, scanned, runs = collect()
        text = triage.report(groups, scanned, FIXTURE, runs, triage.Bugs())
        self.assertIn('Ninguna marca BUG_MARK en el log del plugin.', text)
        self.assertIn('Sin líneas PLAYER_TURN_END', text)
        self.assertIn('No se leyó ningún Asset.log', text)

    def test_main_refuses_an_out_inside_the_client_logs(self):
        with tempfile.TemporaryDirectory() as folder:
            out = Path(folder) / 'triage.md'
            with patch.object(sys, 'argv', ['log_triage.py', '--root', str(BUGS), '--out', str(out), '--client-logs', str(CLIENT_LOGS)]), \
                    patch('builtins.print'):
                triage.main()
            self.assertIn("OtherTest_Portrait.png", out.read_text(encoding='utf-8'))
        inside = CLIENT_LOGS / 'triage.md'
        with patch.object(sys, 'argv', ['log_triage.py', '--root', str(BUGS), '--out', str(inside), '--client-logs', str(CLIENT_LOGS)]):
            with self.assertRaises(SystemExit):
                triage.main()
        self.assertFalse(inside.exists())


if __name__ == '__main__':
    unittest.main()
