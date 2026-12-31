"""Package the complete Classic CloudScript revision, including CSV-derived shop data."""
import hashlib
import csv as csv_reader
import json
from pathlib import Path
import sys

base = Path(__file__).resolve().parent
root = base.parent.parent
csv = (root / 'Data/ShopItem.csv').read_text(encoding='utf-8-sig').replace('\r\n', '\n')
table = json.loads((base / 'shop-items.generated.json').read_text(encoding='utf-8-sig'))
if not table.get('valid') or table.get('version') != hashlib.sha256(csv.encode('utf-8')).hexdigest():
    raise SystemExit('ShopItem.csv changed. Run DragonBreeder.Editor.ShopItemBuildData.Sync in Unity first.')
rows = list(csv_reader.DictReader((root / 'Data/ShopRewardRules.csv').read_text(encoding='utf-8-sig').splitlines()))
if [r['grade'] for r in rows] != ['D', 'C', 'B', 'A', 'S']:
    raise SystemExit('ShopRewardRules.csv must contain exactly D/C/B/A/S.')
if any(int(r['initialEquipmentOptionValue']) != 1 or int(r['mineralBundleQuantity']) != 10 or int(r['scrollFragmentBundleQuantity']) != 10 for r in rows):
    raise SystemExit('Shop reward rules differ from the approved 1% / 10 / 10 values.')
rules = {'initialOptionByGrade': {r['grade']: int(r['initialEquipmentOptionValue']) for r in rows}, 'mineralQuantity': 10, 'scrollFragmentQuantity': 10}
equipment_rows = csv_reader.DictReader((root / 'Data/Equipment_Master.csv').read_text(encoding='utf-8-sig').splitlines())
rules['equipmentNames'] = {r['itemId']: r['itemName'] for r in equipment_rows if r['isEnabled'].upper() == 'TRUE'}
bundle = (base / 'dragonbreeder.cloud.js').read_text(encoding='utf-8-sig') + '\nvar DB_SHOP_TABLE = ' + json.dumps(table, ensure_ascii=False, separators=(',', ':')) + ';\nvar DB_SHOP_REWARD_RULES = ' + json.dumps(rules, ensure_ascii=False, separators=(',', ':')) + ';\n' + (base / 'shop.cloud.js').read_text(encoding='utf-8-sig')
target = base / 'dragonbreeder.deploy.js'
if '--check' in sys.argv:
    if not target.exists() or target.read_text(encoding='utf-8') != bundle:
        raise SystemExit('Stale dragonbreeder.deploy.js; run build-shop-deployment.py.')
else:
    target.write_text(bundle, encoding='utf-8', newline='\n')
print('Shop deployment bundle verified: ' + table['version'])
