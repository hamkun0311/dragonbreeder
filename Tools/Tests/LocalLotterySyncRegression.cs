if(!EditorApplication.isPlaying||!DragonBreeder.Testing.OfflineUiSession.Enabled)throw new System.Exception("Offline Play required");
var session=DragonBreeder.Testing.OfflineUiSession.Instance;
var service=DragonBreeder.Backend.DragonBreederPlayerDataService.Instance;
var shop=UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.ShopScreenController>();
DragonBreeder.Lobby.ShopItemTable.TryLoad(out var table,out var error);if(table==null)throw new System.Exception(error);
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var readyField=service.GetType().GetField("localRulesReady",flags);bool oldReady=(bool)readyField.GetValue(service);
float oldDelay=session.ResponseDelay;int checks=0;
void Check(bool ok,string reason){checks++;if(!ok)throw new System.Exception(reason);}
try {
 readyField.SetValue(service,true);session.ResponseDelay=0;session.SetFunds(100000,1000);
 var engine=new DragonBreeder.Lobby.LocalLottery(table.products,table.version,()=>service.Data.DocumentJson(DragonBreeder.Lobby.LocalLottery.DocumentKey),()=>service.Data.Gold,()=>service.CanUseLocalEconomy,
  (json,delta)=>service.ApplyLocalChanges(new[]{new DragonBreeder.Backend.DragonBreederDataChange{key=DragonBreeder.Lobby.LocalLottery.DocumentKey,json=json}},delta),()=>.99d);
 shop.Open();shop.SelectCategory(DragonBreeder.Lobby.ShopCategory.Lottery);
 int beforeCommands=session.CommandCount;
 var q=engine.Preview("lottery_bronze");var r=engine.Execute("lottery_bronze",q.quoteId,"local_sync_request_001");
 Check(r.success&&service.Data.Gold==99500,"Purchase must reflect cost only");
 Check(service.HasUnsyncedLocalChanges,"Local receipt not marked dirty");
 Check(session.CommandCount==beforeCommands,"Purchase made a command/RPC");
 Check(engine.Reveal(r.transactionId).newlyPaid&&service.Data.Gold==99600,"Scratch payout not reflected locally");
 Check(engine.Acknowledge(r.transactionId)&&engine.Recover().result==null,"Local acknowledgment/recovery failed");
 Check(session.CommandCount==beforeCommands,"Ack/recovery made a command/RPC");
 // The offline command simulator intentionally rejects this new sync command.
 // Observe its payload/trigger; backend tests cover successful commit/recovery.
 shop.SelectCategory(DragonBreeder.Lobby.ShopCategory.Currency);
 Check(session.CommandCount==beforeCommands+1,"Category change did not flush");
 var pending=service.GetType().GetField("pendingLocalSave",flags).GetValue(service);
 var payload=Newtonsoft.Json.Linq.JObject.FromObject(pending);
 Check((int)payload["expectedGold"]==100000&&(int)payload["gold"]==99600,"Sync wallet snapshot wrong");
 Check(payload["documents"].Any(d=>(string)d["key"]==DragonBreeder.Lobby.LocalLottery.DocumentKey),"Receipt missing from sync");
 string originalId=(string)payload["requestId"];
 shop.Close();Check(session.CommandCount==beforeCommands+2,"Menu close did not retry pending flush");
 pending=service.GetType().GetField("pendingLocalSave",flags).GetValue(service);
 Check((string)Newtonsoft.Json.Linq.JObject.FromObject(pending)["requestId"]==originalId,"Sync retry changed transaction ID");
 Check(service.HasUnsyncedLocalChanges,"Failed save discarded dirty data");
 System.IO.Directory.CreateDirectory("Docs/ShopMenu/20261106_LocalLottery");
 System.IO.File.WriteAllText("Docs/ShopMenu/20261106_LocalLottery/sync-trigger-validation.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=true,checks}));
 return new{passed=true,checks};
} finally {readyField.SetValue(service,oldReady);session.ResponseDelay=oldDelay;}
