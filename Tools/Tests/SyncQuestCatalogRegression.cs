if(UnityEngine.Application.isPlaying)throw new System.InvalidOperationException("Edit Mode data-only regression required; no live account commands.");
int checks=0;void Check(bool condition,string message){checks++;if(!condition)throw new System.Exception(message);}
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var preview=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
var previous=DragonBreeder.Backend.DragonBreederPlayerDataService.Instance;
var instance=typeof(DragonBreeder.Backend.DragonBreederPlayerDataService).GetProperty("Instance");
var serviceObject=new UnityEngine.GameObject("Data-only Quest regression");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(serviceObject,preview);
try{
 var s=serviceObject.AddComponent<DragonBreeder.Backend.DragonBreederPlayerDataService>();instance.SetValue(null,s);
 void Field(string key,object value)=>typeof(DragonBreeder.Backend.DragonBreederPlayerDataService).GetField(key,flags).SetValue(s,value);
 Field("<IsLoaded>k__BackingField",true);Field("recoveryComplete",true);Field("localRulesReady",true);
 var records=new System.Collections.Generic.Dictionary<string,PlayFab.ClientModels.UserDataRecord>{
  ["DB_Quest_v1"]=new PlayFab.ClientModels.UserDataRecord{Value="{\"schemaVersion\":1,\"dispatchSlots\":[null,null,null,null,null,null]}"},
  ["DB_Dragons_000"]=new PlayFab.ClientModels.UserDataRecord{Value="{\"schemaVersion\":1,\"items\":[{\"instanceId\":\"regression-fire\",\"speciesId\":\"fire\",\"grade\":\"D\",\"level\":\"1\"},{\"instanceId\":\"regression-ice\",\"speciesId\":\"ice\",\"grade\":\"C\",\"level\":\"35\"}]}"}
 };
 // A null account deliberately disables the display-only PlayerPrefs codex cache.
 s.Data.Replace(null,"",1000000,0,records);
 var q=serviceObject.AddComponent<DragonBreeder.Lobby.LocalQuestOperations>();
 Check(s.Data.Quest.slots==null,"Fixture must remain legacy before an operation");
 Check(q.Snapshot.slots.Length==6&&q.Snapshot.slots[0].unlocked&&!q.Snapshot.slots[1].unlocked,"Legacy slot normalization");
 Check(q.Snapshot.slots[1].unlockCost==3000&&s.Data.Quest.slots==null,"Stable read-only legacy view");
 string Stable()=>UnityEngine.JsonUtility.ToJson(q.Snapshot);Check(Stable()==Stable(),"Legacy view fingerprint must not change on read");
 DragonBreeder.Lobby.QuestQuote Quote(DragonBreeder.Lobby.QuestRequest r){DragonBreeder.Lobby.QuestQuote result=null;q.Preview(r,x=>result=x);return result;}
 DragonBreeder.Lobby.QuestResult Execute(DragonBreeder.Lobby.QuestRequest r,DragonBreeder.Lobby.QuestQuote quote){DragonBreeder.Lobby.QuestResult result=null;q.Execute(r,quote.quoteId,x=>result=x);return result;}
 var assign=new DragonBreeder.Lobby.QuestRequest{action=DragonBreeder.Lobby.QuestAction.Assign,slot=0,dragonId="regression-fire"};var assignQuote=Quote(assign);
 Check(assignQuote.canExecute&&Execute(assign,assignQuote).success,"Assign on a legacy account");
 Check(s.Data.Quest.slots[0].dragonId==assign.dragonId&&s.Data.Quest.dispatchSlots[0]==assign.dragonId&&s.Data.Gold==1000000,"Assignment persisted without spending");
 Check(!Execute(assign,assignQuote).success&&s.Data.Gold==1000000,"Consumed quote cannot execute twice");
 var unlock=new DragonBreeder.Lobby.QuestRequest{action=DragonBreeder.Lobby.QuestAction.Unlock,slot=1};var unlockQuote=Quote(unlock);
 Check(unlockQuote.canExecute&&unlockQuote.goldCost==3000&&Execute(unlock,unlockQuote).success,"Unlock on upgraded legacy account");
 Check(s.Data.Quest.slots[1].unlocked&&s.Data.Gold==997000,"Exact unlock cost");Check(!Quote(unlock).canExecute,"Repeated unlock cannot charge again");
 var replace=new DragonBreeder.Lobby.QuestRequest{action=DragonBreeder.Lobby.QuestAction.Assign,slot=0,dragonId="regression-ice"};Check(Execute(replace,Quote(replace)).success,"Replace assigned dragon");
 var duplicate=new DragonBreeder.Lobby.QuestRequest{action=DragonBreeder.Lobby.QuestAction.Assign,slot=1,dragonId="regression-ice"};Check(!Quote(duplicate).canExecute,"Duplicate dispatch rejected");
 var existing=s.Data.Quest;existing.slots[0].accruedGold=99;existing.slots[0].productionSeconds=42.5;string existingJson=UnityEngine.JsonUtility.ToJson(existing);
 var normalized=DragonBreeder.Lobby.QuestRules.Normalize(UnityEngine.JsonUtility.FromJson<DragonBreeder.Backend.DragonBreederQuest>(existingJson),id=>s.Data.FindDragon(id));
 Check(normalized.slots[0].accruedGold==99&&normalized.slots[0].productionSeconds==42.5&&normalized.slots[1].unlocked,"Existing production and unlocks preserved");
 s.Data.Apply(new DragonBreeder.Backend.DragonBreederCommandResult{ok=true,changes=new[]{new DragonBreeder.Backend.DragonBreederDataChange{key="DB_Quest_v1",json=existingJson}}});
 var controller=serviceObject.AddComponent<DragonBreeder.Lobby.QuestScreenController>();
 controller.screen=new UnityEngine.GameObject("Temporary quest command context");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(controller.screen,preview);
 controller.detailPanel=new UnityEngine.GameObject("Closed detail context");controller.detailPanel.transform.SetParent(controller.screen.transform);controller.detailPanel.SetActive(false);
 var slotPrefab=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/_DragonBreeder/Prefabs/Quest/QuestDispatchSlot.prefab");
 controller.slots=Enumerable.Range(0,6).Select(i=>UnityEngine.Object.Instantiate(slotPrefab,controller.screen.transform).GetComponent<DragonBreeder.Lobby.QuestSlotView>()).ToArray();
 typeof(DragonBreeder.Lobby.QuestScreenController).GetField("service",flags).SetValue(controller,s);
 int walletBeforeRecall=s.Data.Gold;controller.Request(DragonBreeder.Lobby.QuestAction.Recall,0);
 Check(string.IsNullOrEmpty(s.Data.Quest.slots[0].dragonId)&&s.Data.Quest.slots[0].hourlyGold==0&&!controller.IsExecuting,"Recall executes without a confirmation dialog");
 Check(s.Data.Gold==walletBeforeRecall&&s.Data.Quest.slots[0].accruedGold==99&&s.Data.Quest.slots[0].productionSeconds==42.5,"Direct recall preserves wallet, accumulated gold and time");
 string recalled=UnityEngine.JsonUtility.ToJson(s.Data.Quest);controller.Request(DragonBreeder.Lobby.QuestAction.Recall,0);
 Check(UnityEngine.JsonUtility.ToJson(s.Data.Quest)==recalled,"Repeated empty recall is rejected without mutation");
 var oldAssigned=new DragonBreeder.Backend.DragonBreederQuest{schemaVersion=1,dispatchSlots=new[]{(string)null,"regression-ice"}};
 var migrated=DragonBreeder.Lobby.QuestRules.Normalize(oldAssigned,id=>s.Data.FindDragon(id));Check(migrated.slots[1].unlocked&&migrated.slots[1].hourlyGold>0&&migrated.slots[1].accruedGold==0&&migrated.lastAccrualUtc==0,"Legacy ownership preserved without retroactive reward");
 var icons=UnityEditor.AssetDatabase.LoadAssetAtPath<DragonBreeder.Lobby.CharacterUiIconCatalog>("Assets/_DragonBreeder/Prefabs/Character/CharacterUiIconCatalog.asset");
 foreach(var line in System.IO.File.ReadAllLines("Data/Equipment_Master.csv").Skip(1).Where(l=>!string.IsNullOrWhiteSpace(l))){var row=line.Split(',');var sprite=icons.EquipmentFor(row[5],row[2]);Check(sprite!=null&&sprite.name==row[7],"Equipment CSV icon: "+row[0]);}
 foreach(var line in System.IO.File.ReadAllLines("Data/Dragon_Master.csv").Skip(1).Where(l=>!string.IsNullOrWhiteSpace(l))){var row=line.Split(',');var sprite=icons.Dragon(row[1]+"_"+row[3]);Check(sprite!=null&&sprite.name==row[11],"Dragon CSV icon: "+row[0]);}
 foreach(string stage in new[]{"baby","child","adult"})Check(icons.Dragon("thunder_"+stage)==icons.Dragon("lightning_"+stage)&&icons.Dragon("thunder_"+stage)!=null,"Legacy lightning alias: "+stage);
 Check(icons.Dragon("missing_baby")==null&&icons.EquipmentFor("Axe","D")==null,"Unknown IDs must not show unrelated icons");
 var root=new UnityEngine.GameObject("Overlay root",typeof(UnityEngine.RectTransform),typeof(UnityEngine.Canvas));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,preview);
 var parent=new UnityEngine.GameObject("Closed character screen",typeof(UnityEngine.RectTransform));parent.transform.SetParent(root.transform,false);parent.SetActive(false);
 var host=new UnityEngine.GameObject("Existing loading",typeof(UnityEngine.RectTransform),typeof(UnityEngine.Canvas));host.transform.SetParent(parent.transform,false);host.SetActive(false);
 var loading=host.AddComponent<DragonBreeder.Lobby.CharacterLoadoutLoadingOverlay>();var rect=(UnityEngine.RectTransform)host.transform;rect.sizeDelta=new UnityEngine.Vector2(321,654);rect.anchoredPosition=new UnityEngine.Vector2(12,34);var originalRect=UnityEditor.EditorJsonUtility.ToJson(rect);
 var present=typeof(DragonBreeder.Lobby.CharacterLoadoutLoadingOverlay).GetMethod("PresentAtRoot",flags);present.Invoke(loading,null);Check(host.transform.parent==root.transform,"Loading escapes the closed screen without creating another UI");host.SetActive(true);Check(host.activeInHierarchy,"Loading can remain active after screen close");loading.Hide();Check(!host.activeSelf&&host.transform.parent==parent.transform,"Response closes loading and restores authoring parent");
 Check(rect.sizeDelta==new UnityEngine.Vector2(321,654)&&rect.anchoredPosition==new UnityEngine.Vector2(12,34),"Overlay authored geometry restored");
 present.Invoke(loading,null);host.SetActive(true);var timer=(System.Collections.IEnumerator)typeof(DragonBreeder.Lobby.CharacterLoadoutLoadingOverlay).GetMethod("HideAfterTenSeconds",flags).Invoke(loading,null);
 Check(timer.MoveNext()&&timer.Current is UnityEngine.WaitForSecondsRealtime wait&&wait.waitTime==10,"Ten-second timeout uses realtime");Check(!timer.MoveNext()&&!host.activeSelf&&host.transform.parent==parent.transform,"Timeout closes loading and restores the same hierarchy");
 return new{passed=true,checks,liveAccountRequests=0,playerPrefsAccesses=0,playModeEntered=false};
}finally{instance.SetValue(null,previous);UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);}
