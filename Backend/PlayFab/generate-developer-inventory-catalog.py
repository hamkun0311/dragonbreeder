"""Build the server's inventory catalog and equipment prices from approved data."""
from pathlib import Path
import csv
import json
import re
import sys

root = Path(__file__).resolve().parents[2]
def rows(name):
    with (root / 'Data' / name).open(encoding='utf-8-sig', newline='') as stream:
        return list(csv.DictReader(stream))

equipment = {
    r['itemId']: {'type': r['equipmentType'], 'slot': r['equipSlot'], 'grade': r['grade'], 'option': r['defaultOptionId']}
    for r in rows('Equipment_Master.csv') if r['isEnabled'].upper() == 'TRUE'
}
species = list(dict.fromkeys(r['element'] for r in rows('Dragon_Master.csv') if r['isEnabled'].upper() == 'TRUE'))
skill_ids = {r['element']: r['skillId'] for r in rows('DragonSkill.csv') if r['skillType'] == 'BASIC'}
dragons = {s: skill_ids[s] for s in species}
research = (root / 'Assets/_DragonBreeder/Prefabs/Laboratory/ResearchCatalog.asset').read_text(encoding='utf-8-sig')
fragments = dict(re.findall(r'^  - id: ([A-Za-z0-9_]+)\n.*?^    grade: ([DCBAS])\s*$', research, re.M | re.S))
if not equipment or len(dragons) != 11 or not fragments:
    raise SystemExit('Developer catalog generation failed: missing source records')
catalog = {'equipment': equipment, 'dragons': dragons, 'options': [r['optionId'] for r in rows('EquipmentOption.csv')], 'fragments': fragments}
# Character training uses the same grade base price and quadratic curve as dragon growth.
balance = {r['key']: r['value'] for r in rows('GameBalance.csv')}
training_keys = ['CHARACTER_BASE_ATTACK', 'CHARACTER_BASE_HP', 'CHARACTER_TRAINING_PERCENT_PER_LEVEL', 'CHARACTER_TRAINING_COST_GRADE']
if all(k in balance for k in training_keys):
    grade = balance['CHARACTER_TRAINING_COST_GRADE']
    basis = next(int(r['enhancementBaseGold']) for r in rows('EquipmentGrade.csv') if r['grade'] == grade)
    catalog['characterTraining'] = {'baseAttack': int(balance['CHARACTER_BASE_ATTACK']), 'baseHp': int(balance['CHARACTER_BASE_HP']),
        'percentPerLevel': int(balance['CHARACTER_TRAINING_PERCENT_PER_LEVEL']), 'costGrade': grade, 'growthBaseGold': basis, 'costFormula': 'quadratic-5-0.5-v1'}
else:
    catalog['characterTraining'] = None
sale_rows = rows('GradeSellPrice.csv')
if [r['grade'] for r in sale_rows] != ['D', 'C', 'B', 'A', 'S']:
    raise SystemExit('GradeSellPrice.csv must contain exactly D/C/B/A/S.')
sale_prices = {r['grade']: [int(r['baseSellPrice']), int(r['sellPricePerGrowth'])] for r in sale_rows}
if any(base <= 0 or growth < 0 for base, growth in sale_prices.values()):
    raise SystemExit('GradeSellPrice.csv contains an invalid sale price.')
start = '// BEGIN GENERATED DEVELOPER INVENTORY CATALOG'
end = '// END GENERATED DEVELOPER INVENTORY CATALOG'
section = (
    start + '\nvar DB_DEVELOPER_CATALOG = ' + json.dumps(catalog, ensure_ascii=True, separators=(',', ':')) + ';\n'
    + 'var DB_EQUIPMENT_SELL_PRICES = ' + json.dumps(sale_prices, separators=(',', ':')) + ';\n' + end
)
target = root / 'Backend/PlayFab/dragonbreeder.cloud.js'
original = target.read_text(encoding='utf-8-sig')
pattern = re.escape(start) + r'.*?' + re.escape(end)
updated = re.sub(pattern, lambda _: section, original, flags=re.S) if start in original else original.rstrip() + '\n\n' + section + '\n'
if '--check' in sys.argv:
    if updated != original:
        raise SystemExit('Developer catalog is stale; run this script without --check')
else:
    target.write_text(updated, encoding='utf-8')
print(f'Developer catalog: {len(equipment)} equipment, {len(dragons)} species, {len(fragments)} fragments')
