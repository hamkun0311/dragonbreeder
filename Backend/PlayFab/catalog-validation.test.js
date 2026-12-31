'use strict';
const fs=require('fs'),path=require('path'),vm=require('vm'),assert=require('node:assert/strict');
const exported={exports:{}};
vm.runInNewContext(fs.readFileSync(path.join(__dirname,'dragonbreeder.cloud.test.js'),'utf8').split('const harness = createHarness();')[0]+'\nmodule.exports=createHarness;', {require,__dirname,module:exported});
const make=exported.exports;let checks=0;
function commit(key,items,oldItems=null){const h=make();h.state.currency.GD=100;const before=oldItems==null?null:JSON.stringify({schemaVersion:1,items:oldItems});if(before)h.state.readOnly[key]=before;const args={requestId:'catalog_commit_00001',expectedGold:100,gold:90,documents:[{key,before,json:JSON.stringify({schemaVersion:1,items})}]};return{h,args,result:h.call('DB_CommitLocalState',args)};}
const equipment={instanceId:'catalog-eq',itemType:'Sword',equipmentSlot:'Weapon',grade:'D'};
const dragon={instanceId:'catalog-dr',speciesId:'fire',grade:'D',level:'1'};
for(const [key,item] of [
 ['DB_Equipment_000',{...equipment,itemType:'Axe'}],
 ['DB_Equipment_000',{...equipment,equipmentSlot:'Offhand'}],
 ['DB_Equipment_000',{...equipment,grade:'SS'}],
 ['DB_Dragons_000',{...dragon,speciesId:'plasma'}],
 ['DB_Dragons_000',{instanceId:'incomplete'}]
]){const{h,result}=commit(key,[item]);assert.equal(result.code,'UNKNOWN_CATALOG_ITEM');assert.equal(h.state.currency.GD,100);assert.equal(h.state.currencyCalls,0);assert.equal(h.state.readOnly[key],undefined);checks++;}
for(const [key,item] of [
 ['DB_Equipment_000',equipment],
 ['DB_Equipment_000',{...equipment,itemType:'arrows',equipmentSlot:'Offhand'}],
 ['DB_Equipment_000',{...equipment,itemType:'Helmet',equipmentSlot:'head'}],
 ['DB_Dragons_000',dragon],
 ['DB_Dragons_000',{...dragon,speciesId:'thunder'}],
 ['DB_Dragons_000',{...dragon,speciesId:'lightning'}]
]){const{h,args,result}=commit(key,[item]);assert.equal(result.ok,true);assert.equal(h.call('DB_CommitLocalState',args).ok,true);assert.equal(h.state.currencyCalls,1);assert.deepEqual(JSON.parse(h.state.readOnly[key]).items,[item]);checks++;}
const legacy={instanceId:'legacy-unmapped',itemType:'RetiredItem',equipmentSlot:'Weapon',grade:'D',custom:'keep'};
{const{h,result}=commit('DB_Equipment_000',[legacy,equipment],[legacy]);assert.equal(result.ok,true);assert.deepEqual(JSON.parse(h.state.readOnly.DB_Equipment_000).items[0],legacy);checks++;}
{const{h,result}=commit('DB_Equipment_000',[{...legacy,custom:'modified'}],[legacy]);assert.equal(result.code,'UNKNOWN_CATALOG_ITEM');assert.equal(h.state.currency.GD,100);checks++;}
for(const speciesId of ['plasma','fire','thunder']){const h=make();h.state.currency.GD=100;const args={requestId:'catalog_nest_00001',expectedGold:100,gold:90,documents:[{key:'DB_Nest_v1',before:null,json:JSON.stringify({schemaVersion:1,jobs:[{id:'job',reward:{...dragon,speciesId}}]})}]};const r=h.call('DB_CommitLocalState',args);if(speciesId==='plasma'){assert.equal(r.code,'UNKNOWN_CATALOG_ITEM');assert.equal(h.state.currency.GD,100);}else assert.equal(r.ok,true);checks++;}
console.log(checks+' catalog validation checks passed: rejects before debit/write, aliases, valid commits/retries, unchanged legacy rows and nest rewards.');
// Every CSV row is accepted by semantic type + grade, including BOOK/ORB IDs.
for(const line of fs.readFileSync(path.join(__dirname,'../../Data/Equipment_Master.csv'),'utf8').trim().split(/\r?\n/).slice(1)){
 const row=line.split(',');const item={instanceId:'csv-'+row[0],itemType:row[5],equipmentSlot:row[4],grade:row[2]};
 assert.equal(commit('DB_Equipment_000',[item]).result.ok,true,row[0]);checks++;
}
console.log(checks+' total catalog checks including every approved equipment row passed.');
for(const species of ['thunder','lightning']){
 const h=make();h.state.title.DB_DeveloperInventory_v1=JSON.stringify({enabled:true,allowedPlayFabIds:['TESTPLAYER'],maxItemsPerRequest:10});
 h.state.readOnly.DB_Profile_v1=JSON.stringify({schemaVersion:1,activeClassId:'warrior'});
 h.state.readOnly.DB_Progress_v1=JSON.stringify({schemaVersion:1,codex:[],pity:[],research:[]});
 const request={requestId:'thunder_alias_grant_'+species,entries:[{kind:'dragon',itemId:species,grade:'S',level:71,quantity:1}]};
 const result=h.call('DB_GrantDeveloperInventory',request);assert.equal(result.ok,true,species);
 const awarded=Object.keys(h.state.readOnly).filter(key=>/^DB_Dragons_/.test(key)).flatMap(key=>JSON.parse(h.state.readOnly[key]).items);
 assert.equal(awarded.length,1);assert.equal(awarded[0].speciesId,'thunder');assert.equal(awarded[0].skillIds[0],'LIGHTNING_BASIC');
 assert.equal(h.call('DB_GrantDeveloperInventory',request).ok,true);assert.ok(JSON.parse(h.state.readOnly.DB_Progress_v1).codex.includes('thunder_adult'));checks++;
}
console.log('Thunder canonical grants and legacy lightning request retries passed.');
