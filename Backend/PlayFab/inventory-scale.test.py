"""Local-only 500-item paging checks; requires dotnet, node and Unity's Newtonsoft package."""
import json
import subprocess
import tempfile
from pathlib import Path
from xml.sax.saxutils import escape

root = Path(__file__).resolve().parents[2]
dll = next((root / 'Library/PackageCache').glob('com.unity.nuget.newtonsoft-json@*/Runtime/Newtonsoft.Json.dll'))
with tempfile.TemporaryDirectory(prefix='dragon-inventory-') as folder:
    work = Path(folder)
    source = root / 'Assets/_DragonBreeder/Scripts/PlayFab'
    (work / 'Check.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net9.0</TargetFramework></PropertyGroup><ItemGroup>' +
        f'<Reference Include="Newtonsoft.Json"><HintPath>{escape(str(dll))}</HintPath></Reference>' +
        ''.join(f'<Compile Include="{escape(str(source / name))}" />' for name in ['InventoryPagePlanner.cs', 'LocalChangeTracker.cs']) + '</ItemGroup></Project>', encoding='utf-8')
    (work / 'Program.cs').write_text(r'''
using System; using System.Linq; using System.Text; using System.Collections.Generic; using System.IO; using Newtonsoft.Json; using Newtonsoft.Json.Linq; using DragonBreeder.Backend;
namespace DragonBreeder.Backend {
public sealed class DragonBreederDataChange { public string key,json; }
public static class DragonBreederDataKeys { public const string EquipmentPrefix="DB_Equipment_", DragonsPrefix="DB_Dragons_", Resources="DB_Resources_v1"; }
}
class Program {
 static void Assert(bool value) { if(!value) throw new Exception("Inventory check failed"); }
 static void Main(string[] args) {
  var items=new JArray(Enumerable.Range(0,500).Select(i=>new JObject { ["instanceId"]="dev_"+i.ToString("D32"), ["grade"]="S", ["options"]=new JArray(Enumerable.Range(0,8).Select(n=>new JObject { ["id"]="옵션😀"+n, ["value"]="123456789" })) }));
  string original=new JObject { ["schemaVersion"]=1,["items"]=items }.ToString(Formatting.None);
  var current=new Dictionary<string,string>{{"DB_Equipment_000",original}};
  var plan=InventoryPagePlanner.Plan(current,Array.Empty<DragonBreederDataChange>());
  Assert(plan.Count>1 && plan.Values.All(v=>Encoding.UTF8.GetByteCount(v)<=8192));
  Assert(plan.Values.Sum(v=>((JArray)JObject.Parse(v)["items"]).Count)==500);
  var all=plan.SelectMany(p=>JObject.Parse(p.Value)["items"]).Select(i=>(string)i["instanceId"]).ToArray(); Assert(all.Distinct().Count()==500);
  Assert(InventoryPagePlanner.Plan(plan,Array.Empty<DragonBreederDataChange>()).Count==0);
  var first=JObject.Parse(plan["DB_Equipment_000"]); first["items"][0]["grade"]="A";
  var delta=InventoryPagePlanner.Plan(plan,new[]{new DragonBreederDataChange{key="DB_Equipment_000",json=first.ToString(Formatting.None)}}); Assert(delta.Count==1);
  bool rejected=false; try { InventoryPagePlanner.Plan(plan,new[]{new DragonBreederDataChange{key="DB_Resources_v1",json="{\"eggs\":[{\"quantity\":1}]}"}}); } catch(InvalidOperationException){rejected=true;} Assert(rejected);
  var tracker=new LocalChangeTracker(); tracker.Changed(0); Assert(tracker.TryBegin(3,false,out var sent)); tracker.Changed(3.5); tracker.Complete(sent,false,4); tracker.Acknowledge(sent); Assert(tracker.IsDirty);
  Assert(tracker.TryBegin(7,false,out var next)); tracker.Complete(next,true,7); Assert(!tracker.IsDirty);
  File.WriteAllText(args[0],JsonConvert.SerializeObject(plan));
  Console.WriteLine("PASS: 500 items, Unicode byte budgets, stable pages, single-page delta, 501-slot rejection, in-flight edits.");
 }
}''', encoding='utf-8')
    payload = work / 'pages.json'
    subprocess.run(['dotnet', 'run', '--project', str(work), '--', str(payload)], check=True, cwd=root)
    test = (root / 'Backend/PlayFab/dragonbreeder.cloud.test.js').read_text(encoding='utf-8')
    header = test.split('const harness = createHarness();')[0].replace('__dirname', json.dumps(str(root / 'Backend/PlayFab')))
    script = header + '\nconst pages = ' + payload.read_text(encoding='utf-8') + r''';
const h=createHarness(); h.state.currency.GD=100;
const documents=Object.entries(pages).map(([key,json])=>({key,before:null,json}));
const args={requestId:'scale500_00000001',expectedGold:100,gold:90,documents};
h.state.failNextReadOnlyWrite=true;
assert.strictEqual(h.call('DB_CommitLocalState',args).ok,false);
assert.strictEqual(h.state.currency.GD,90);
assert.strictEqual(h.call('DB_CommitLocalState',args).ok,true);
assert.strictEqual(h.call('DB_CommitLocalState',args).ok,true);
assert.strictEqual(h.state.currencyCalls,1);
assert(Object.values(h.state.internal).every(v=>Buffer.byteLength(v,'utf8')<=8192));
assert.strictEqual(Object.values(h.state.readOnly).reduce((n,v)=>n+JSON.parse(v).items.length,0),500);
const chunks=h.context.dbUtf8Chunks('가😀'.repeat(10000),6000);
assert.strictEqual(chunks.join(''),'가😀'.repeat(10000));
assert(chunks.every(v=>Buffer.byteLength(v,'utf8')<=6000));
console.log('PASS: 500-item persistence, sharded recovery, Unicode shards, duplicate retries charge once.');
'''
    file = work / 'server.cjs'
    file.write_text(script, encoding='utf-8')
    subprocess.run(['node', str(file)], check=True, cwd=root)
