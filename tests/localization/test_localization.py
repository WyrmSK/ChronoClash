"""ChronoClash's own player-facing copy: catalog integrity, referenced keys, custom cards and synced faces.

Run through tests/run.py (suite localization). Standard library only, no client files.
"""
import json
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
CATALOG = ROOT / 'data' / 'localization' / 'zhCN.json'
TREASURES = ROOT / 'remix' / 'treasures' / 'remix-treasures.json'
LOOT = ROOT / 'data' / 'runs' / 'loot-v1.json'


def load_catalog():
    """Keep duplicate JSON keys visible: json.load would silently keep the last one."""
    duplicates = []

    def pairs(items):
        out = {}
        for key, value in items:
            if key in out:
                duplicates.append(key)
            out[key] = value
        return out

    data = json.loads(CATALOG.read_text(encoding='utf-8'), object_pairs_hook=pairs)
    return data, duplicates


class LocalizationCatalogTests(unittest.TestCase):
    def test_catalog_is_a_complete_utf8_resource(self):
        data, duplicates = load_catalog()
        self.assertEqual(data['schemaVersion'], 1)
        self.assertEqual(data['locale'], 'zhCN')
        self.assertEqual(duplicates, [])
        text = data['text']
        self.assertGreater(len(text), 800)
        self.assertTrue(all(isinstance(k, str) and k and isinstance(v, str) and v.strip() for k, v in text.items()))
        braces = re.compile(r'\{([^{}]+)\}')
        for key, value in text.items():
            for token in braces.findall(value):
                self.assertRegex(token, r'^(?:\d+|k:\d+)$', key)
        self.assertTrue(all('\\u' not in value for value in text.values()))

    def test_direct_runtime_keys_exist(self):
        data, _ = load_catalog()
        text = data['text']
        literal = re.compile(r'"((?:run|tip|affix|archetype|card|chrono|option|tracker|bug\.tip|bug\.menu|report\.menu)\.[a-z0-9][a-z0-9_.-]*)"')
        referenced = set()
        for path in (ROOT / 'plugin').rglob('*.cs'):
            for match in literal.finditer(path.read_text(encoding='utf-8')):
                key = match.group(1)
                if not key.endswith('.') and not key.endswith('-'):
                    referenced.add(key)
        self.assertGreater(len(referenced), 250)
        self.assertEqual(sorted(referenced - set(text)), [])
        for cls in ('druid', 'hunter', 'mage', 'paladin', 'priest', 'rogue', 'shaman',
                    'warlock', 'warrior', 'deathknight', 'demonhunter', 'neutral'):
            self.assertIn('tracker.class.' + cls, text)

    def test_each_remix_treasure_has_chinese_text(self):
        source = json.loads(TREASURES.read_text(encoding='utf-8'))
        rows = source['passive'] + source['relics'] + source['bossCards']
        self.assertEqual(len(rows), 10 + 77 + 9)
        for row in rows:
            self.assertIn('zhCN', row['text'], row['id'])
            self.assertTrue(row['text']['zhCN'].strip(), row['id'])
        for row in source['relics']:
            self.assertIn('zhCN', row['title'], row['id'])
            self.assertTrue(row['title']['zhCN'].strip(), row['id'])

    def test_generated_faces_match_source_and_have_zhcn(self):
        source = json.loads(TREASURES.read_text(encoding='utf-8'))
        loot = json.loads(LOOT.read_text(encoding='utf-8'))
        texts = {row['id']: row['text'] for section in ('passive', 'relics', 'bossCards') for row in source[section]}
        titles = {row['id']: row['title'] for row in source['relics']}
        self.assertEqual(len(loot['relicFaces']), 75)
        self.assertEqual(len(loot['bossFaces']), 9)
        for face in loot['relicFaces']:
            self.assertEqual(face['text'], texts[face['id']], face['id'])
            self.assertIn('zhCN', face['text'])
            if 'name' in face:
                self.assertEqual(face['name'], titles[face['id']], face['id'])
                self.assertIn('zhCN', face['name'])
        for face in loot['bossFaces']:
            self.assertEqual(face['text'], texts[face['id']], face['id'])
            self.assertIn('zhCN', face['text'])

    def test_custom_chronicle_companions_and_reinforcements_have_cards(self):
        data, _ = load_catalog()
        text = data['text']
        engine = ROOT / 'engine' / 'SabberStoneCore' / 'src' / 'CardSets' / 'Client' / 'Adventures' / 'DungeonRun'
        chronos = (engine / 'RemixChronos.cs').read_text(encoding='utf-8')
        ids = []
        for line in chronos.splitlines():
            if any(marker in line for marker in ('Actions = new[]', 'Corrupted = new[]', 'Sanctified = new[]')):
                ids += re.findall(r'"([A-Za-z0-9_]+)"', line)
        self.assertEqual(len(ids), 18)
        companions = (engine / 'RemixCompanions.cs').read_text(encoding='utf-8')
        rows = companions[:companions.index('private static readonly Dictionary<string, (CompanionKind Kind, int Form)> Known')]
        ids += re.findall(r'\(\d+,\s*"([A-Za-z0-9_]+)"\)', rows)
        ids += re.findall(r'"(DALA_BOSS_[A-Za-z0-9]+)"', re.search(r'Weakened = new\[\] \{([^}]+)\}', companions).group(1))
        ids += ['DALA_902']
        self.assertEqual(len(ids), 52)
        reinforcements = (engine / 'RemixReinforcements.cs').read_text(encoding='utf-8')
        for call, body in re.findall(r'Of\(\d+, "([^"]+)", \d+, "([^"]+)"', reinforcements):
            ids += [call, body]
        ids += ['TRLA_174', 'TRLA_180']
        self.assertEqual(len(ids), 96)
        self.assertEqual([i for i in ids if f'card.{i}.name' not in text or f'card.{i}.text' not in text], [])

    def test_desktop_launcher_has_zhcn_copy_and_keeps_english_fallback(self):
        page = (ROOT / 'remix' / 'launcher' / 'index.html').read_text(encoding='utf-8')
        dictionary = json.loads(re.search(r'const ZU=(\{.*\});\nconst ZD=', page, re.S).group(1))
        cards = [card for match in re.finditer(r'cards:(\[\{.*?\}\])', page) for card in json.loads(match.group(1))]
        for card in cards:
            self.assertIn(card['n'], dictionary)
            self.assertIn(card['t'], dictionary)
            if card['b']:
                self.assertIn(card['b'], dictionary)
        for phrase in ('Choose your mode', 'Ready to play', 'Fewer relics, fewer offers, tougher bosses from the start. Every pick matters.'):
            self.assertIn(phrase, dictionary)
            self.assertTrue(dictionary[phrase].strip())
        self.assertIn("navigator.language", page)
        self.assertIn("const loc=s=>", page)
        self.assertIn('loc(msg)', page)
        self.assertIn('loc(c.n)', page)
        self.assertIn('loc(c.b||', page)
        self.assertIn('D0.txt=\'开始\'', page)
        self.assertIn('ED.chrono.name=\'疯狂\'', page)
        self.assertIn('"Microsoft YaHei UI"', page)
        # English stays the embedded source and the fallback; a zhCN browser is the only path that swaps it.
        self.assertIn('Choose your mode', page)
        self.assertIn("startsWith('zh')", page)


if __name__ == '__main__':
    unittest.main()
