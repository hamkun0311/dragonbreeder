if(UnityEngine.Application.isPlaying)throw new System.InvalidOperationException("Edit Mode model-only tests required");
int checks=0;void Check(bool ok,string message){checks++;if(!ok)throw new System.Exception(message);}
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;var statics=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
var serviceType=typeof(DragonBreeder.Backend.DragonBreederPlayerDataService);var instance=serviceType.GetProperty("Instance");var oldService=instance.GetValue(null);
var offlineKey=DragonBreeder.Testing.OfflineUiSession.EnabledKey;bool previousOffline=UnityEditor.SessionState.GetBool(offlineKey,false);UnityEditor.SessionState.SetBool(offlineKey,false);
var sessionProperty=typeof(DragonBreeder.Testing.OfflineUiSession).GetProperty("Instance");var previousSession=sessionProperty.GetValue(null);
var preview=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
try{
 long[] expected={25,32,39,48,57};for(int i=0;i<expected.Length;i++){Check(DragonBreeder.Lobby.CharacterTrainingRules.TryQuote(true,i.ToString(),out var p)&&p.cost==expected[i],"Approved cost curve "+i);}
 Check(DragonBreeder.Lobby.CharacterTrainingRules.TryQuote(true,"100",out var a)&&a.current==200&&DragonBreeder.Lobby.CharacterTrainingRules.TryQuote(false,"100",out var h)&&h.current==2000,"Initial-stat-relative linear 1% growth");
 var go=new UnityEngine.GameObject("Character training data regression");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,preview);var s=go.AddComponent<DragonBreeder.Backend.DragonBreederPlayerDataService>();instance.SetValue(null,s);
 void Field(string key,object value)=>serviceType.GetField(key,flags).SetValue(s,value);
 Field("<IsLoaded>k__BackingField",true);Field("recoveryComplete",true);Field("localRulesReady",true);
 var master=Newtonsoft.Json.Linq.JObject.FromObject(new {schemaVersion=1,localCapabilities=new {characterTraining=true},characterTraining=new {baseAttack=100,baseHp=1000,percentPerLevel=1,costGrade="D",growthBaseGold=20,costFormula="quadratic-5-0.5-v1"}});Field("localMaster",master);
 var records=new System.Collections.Generic.Dictionary<string,PlayFab.ClientModels.UserDataRecord>{["DB_Profile_v1"]=new PlayFab.ClientModels.UserDataRecord{Value="{\"schemaVersion\":1,\"activeClassId\":\"warrior\"}"},["DB_Characters_v1"]=new PlayFab.ClientModels.UserDataRecord{Value="{\"schemaVersion\":1,\"entries\":[{\"classId\":\"warrior\",\"attackMasteryLevel\":\"0\",\"hpMasteryLevel\":\"0\",\"custom\":\"keep\"},{\"classId\":\"archer\",\"attackMasteryLevel\":\"0\",\"hpMasteryLevel\":\"0\"}],\"customRoot\":\"keep\"}"},["DB_Loadout_v1"]=new PlayFab.ClientModels.UserDataRecord{Value="{\"schemaVersion\":1,\"entries\":[{\"classId\":\"warrior\",\"equipmentIds\":[null,null,null,null,null,null,null,null],\"dragonIds\":[null,null,null]},{\"classId\":\"archer\",\"equipmentIds\":[null,null,null,null,null,null,null,null],\"dragonIds\":[null,null,null]}]}"}};
 s.Data.Replace(null,"",100000,0,records);s.BeginCharacterEditing();
 Check(s.CanTrainCharacter(true,out var quote)&&quote.current==100&&quote.next==101&&quote.cost==25,"Attack preview from configured data");
 Check(s.TrainCharacter(true)&&s.TrainCharacter(true)&&s.TrainCharacter(false),"Stage multiple upgrades locally");Check(s.Data.Gold==99918,"Exact cumulative local cost");
 var warrior=s.Data.Characters.entries.Single(c=>c.classId=="warrior");Check(warrior.attackMasteryLevel=="2"&&warrior.hpMasteryLevel=="1","Independent attack/HP levels");Check(s.HasCharacterScreenChanges,"Exit detects training-only changes");
 var document=Newtonsoft.Json.Linq.JObject.Parse(s.Data.DocumentJson("DB_Characters_v1"));Check((string)document["customRoot"]=="keep"&&(string)document["entries"][0]["custom"]=="keep","Unknown existing fields preserved");
 s.FlushLocalChanges();serviceType.GetMethod("SendNext",flags).Invoke(s,null);Check(!(bool)serviceType.GetField("localSaveSending",flags).GetValue(s)&&serviceType.GetField("pendingLocalSave",flags).GetValue(s)==null,"No automatic/server save while the character draft is open");
 // A closed shop must not turn local training expenditure into an authoritative preflush.
 var shopHost=new UnityEngine.GameObject("Hidden shop polling fixture");shopHost.SetActive(false);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(shopHost,preview);
 var shop=shopHost.AddComponent<DragonBreeder.Lobby.ShopScreenController>();var probe=shopHost.AddComponent<DragonBreeder.Lobby.PlayFabShopOperations>();
 var shopScreen=new UnityEngine.GameObject("Shop visibility flag");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(shopScreen,preview);shop.screen=shopScreen;shopScreen.SetActive(false);
 var probeType=probe.GetType();void ProbeField(string name,object value)=>probeType.GetField(name,flags).SetValue(probe,value);
 ProbeField("account",s.Data.PlayFabId);ProbeField("title",PlayFab.PlayFabSettings.staticSettings.TitleId);ProbeField("version","fixture");ProbeField("storageBlocked",true);
 int refreshAttempts=0;probe.Changed+=()=>refreshAttempts++;var poll=probeType.GetMethod("Update",flags);
 poll.Invoke(probe,null);Check(refreshAttempts==0&&serviceType.GetField("pendingLocalSave",flags).GetValue(s)==null&&s.CanTrainCharacter(true,out _),"Hidden shop ignores training balance changes and keeps training available");
 shopScreen.SetActive(true);poll.Invoke(probe,null);Check(refreshAttempts==1,"Opening shop still refreshes changed balances");shopScreen.SetActive(false);
 var pendingType=probeType.GetNestedType("PendingPurchase",System.Reflection.BindingFlags.NonPublic);ProbeField("pending",System.Activator.CreateInstance(pendingType,true));
 poll.Invoke(probe,null);Check(refreshAttempts==2,"Hidden shop still attempts recovery of an actual pending purchase");
 // Keep requests queued in memory; invoke their completion without any network or currency result.
 typeof(DragonBreeder.Backend.DragonBreederPlayerData).GetProperty("PlayFabId").SetValue(s.Data,DragonBreeder.Backend.PlayFabLoginService.PlayerId);
 var queue=serviceType.GetField("commands",flags).GetValue(s);int readyNotifications=0;System.Action observe=()=>{if(s.CanTrainCharacter(true,out _))readyNotifications++;};s.DataChanged+=observe;
 foreach(bool success in new[]{true,false}){
  Field("commandInFlight",true);s.ShopCommand("DB_ShopState",null,new{},null);
  Check(!s.CanTrainCharacter(true,out _),"Queued shop request holds the local currency lock");
  var queued=((System.Collections.IEnumerable)queue).Cast<object>().Single();queue.GetType().GetMethod("Clear").Invoke(queue,null);Field("commandInFlight",false);
  ((System.Action<DragonBreeder.Backend.DragonBreederCommandResult>)queued.GetType().GetField("Complete").GetValue(queued))(new DragonBreeder.Backend.DragonBreederCommandResult{ok=success});
  Check(s.CanTrainCharacter(true,out _),"Shop completion releases training lock on success or failure");
 }
 s.DataChanged-=observe;typeof(DragonBreeder.Backend.DragonBreederPlayerData).GetProperty("PlayFabId").SetValue(s.Data,null);Check(readyNotifications==2,"Training UI is notified after releasing each shop lock");
 Check(s.PreviewActiveClass(1)&&s.TrainCharacter(true),"Stage another owned class in the same session");Check(s.Data.Characters.entries.Single(c=>c.classId=="archer").attackMasteryLevel=="1"&&s.Data.Characters.entries.Single(c=>c.classId=="warrior").attackMasteryLevel=="2","Class progress does not overwrite another class");
 var docs=new System.Collections.Generic.Dictionary<string,string>{["DB_Characters_v1"]=s.Data.DocumentJson("DB_Characters_v1")};long spend=(long)serviceType.GetMethod("CharacterTrainingSpend",flags).Invoke(s,new object[]{docs});Check(spend==107&&s.Data.Gold==99893,"Server snapshot training-cost proof matches both classes");
 string before=s.Data.DocumentJson("DB_Characters_v1");master["characterTraining"]["percentPerLevel"]=999;Check(!s.TrainCharacter(true)&&s.Data.DocumentJson("DB_Characters_v1")==before,"Mismatched server rules reject before spending");master["characterTraining"]["percentPerLevel"]=1;
 s.Data.Apply(new DragonBreeder.Backend.DragonBreederCommandResult{ok=true,balances=new[]{new DragonBreeder.Backend.DragonBreederBalanceChange{code="GD",value=0}}});Check(!s.TrainCharacter(true)&&s.Data.DocumentJson("DB_Characters_v1")==before,"Insufficient funds reject without progress");
 Check(!DragonBreeder.Lobby.CharacterTrainingRules.TryQuote(true,"-1",out _)&&!DragonBreeder.Lobby.CharacterTrainingRules.TryQuote(true,int.MaxValue.ToString(),out _),"Invalid/overflow levels rejected");
 var tracker=(DragonBreeder.Backend.LocalChangeTracker)serviceType.GetField("localChanges",flags).GetValue(s);var waiters=(System.Collections.IList)serviceType.GetField("characterSaves",flags).GetValue(s);var waiterType=serviceType.GetNestedType("CharacterSaveWaiter",System.Reflection.BindingFlags.NonPublic);var waiter=System.Activator.CreateInstance(waiterType,true);int completions=0;
 waiterType.GetField("revision").SetValue(waiter,tracker.Revision);waiterType.GetField("done").SetValue(waiter,(System.Action<DragonBreeder.Backend.DragonBreederCommandResult>)(_=>completions++));waiters.Add(waiter);
 var complete=serviceType.GetMethod("CompleteCharacterSaves",flags);var ok=new DragonBreeder.Backend.DragonBreederCommandResult{ok=true};complete.Invoke(s,new object[]{tracker.Revision-1,ok});Check(completions==0,"An older response cannot close a newer save");complete.Invoke(s,new object[]{tracker.Revision,ok});complete.Invoke(s,new object[]{tracker.Revision,ok});Check(completions==1,"Matching response completes loading exactly once");
 var sample=new UnityEngine.GameObject("Offline training data fixture");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sample,preview);
 var session=sample.AddComponent<DragonBreeder.Testing.OfflineUiSession>();sessionProperty.SetValue(null,session);
 typeof(DragonBreeder.Testing.OfflineUiSession).GetProperty("Icons").SetValue(session,UnityEditor.AssetDatabase.LoadAssetAtPath<DragonBreeder.Lobby.CharacterUiIconCatalog>("Assets/_DragonBreeder/Prefabs/Character/CharacterUiIconCatalog.asset"));
 typeof(DragonBreeder.Testing.OfflineUiSession).GetProperty("ResearchCatalog").SetValue(session,UnityEditor.AssetDatabase.LoadAssetAtPath<DragonBreeder.Lobby.ResearchCatalog>("Assets/_DragonBreeder/Prefabs/Laboratory/ResearchCatalog.asset"));
 typeof(DragonBreeder.Testing.OfflineUiSession).GetMethod("Seed",flags).Invoke(session,null);session.ResponseDelay=0;
 var offlineHost=new UnityEngine.GameObject("Offline training service fixture");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(offlineHost,preview);
 var offline=offlineHost.AddComponent<DragonBreeder.Backend.DragonBreederPlayerDataService>();instance.SetValue(null,offline);UnityEditor.SessionState.SetBool(offlineKey,true);
 var receipt=session.Result();var fixtureRecords=receipt.changes.ToDictionary(x=>x.key,x=>new PlayFab.ClientModels.UserDataRecord{Value=x.json});offline.InitializeOfflineTest(null,fixtureRecords,session.Gold,session.Ruby);offline.BeginCharacterEditing();int syncStarts=0,syncResponses=0;offline.CharacterSyncStarted+=()=>syncStarts++;offline.CharacterSyncResponded+=()=>syncResponses++;int wallet=session.Gold;
 Check(offline.TrainCharacter(true)&&session.Gold==wallet-32,"Offline training uses approved cost");session.Publish("Unrelated fixture update");Check(offline.Data.Characters.entries.Single(c=>c.classId=="warrior").attackMasteryLevel=="2","Offline publication preserves upgraded level");
 Check(offline.PreviewActiveClass(1)&&offline.TrainCharacter(false),"Offline class change and independent HP training");Check(offline.Data.Characters.entries.Single(c=>c.classId=="archer").hpMasteryLevel=="2"&&offline.Data.Characters.entries.Single(c=>c.classId=="warrior").attackMasteryLevel=="2","Offline class progress remains independent");
 int saved=0;wallet=session.Gold;Check(offline.CommitCharacterScreenChanges(r=>{Check(r.ok,"Offline combined acknowledgment");saved++;})&&saved==1&&!offline.HasCharacterScreenChanges&&session.Gold==wallet,"Combined training/loadout close does not spend again");
 offline.BeginCharacterEditing();Check(offline.TrainCharacter(true),"Offline training-only edit");wallet=session.Gold;saved=0;Check(offline.CommitCharacterScreenChanges(r=>{Check(r.ok,"Offline training-only acknowledgment");saved++;})&&saved==1&&!offline.HasCharacterScreenChanges&&session.Gold==wallet,"Training-only close completes once");
 Check(syncStarts==2&&syncResponses==2,"Training/loadout saves each notify presentation start and response");
 Check(session.CommandCount==2 && session.LastAction=="DB_SaveCharacterState","Training and loadout each close uses one final snapshot command");
 offline.BeginCharacterEditing();offline.PreviewActiveClass(0);
 var gloves=session.Equipment.Where(e=>DragonBreeder.Lobby.CharacterUiIconCatalog.CanonicalEquipmentSlot(e.equipmentSlot)=="Gloves").Take(2).ToArray();
 for(int i=0;i<20;i++)offline.Data.StageLoadoutSlot("equipment",2,i%2==0?gloves[0].instanceId:null);
 offline.Data.StageLoadoutSlot("equipment",2,gloves[1].instanceId);offline.PreviewActiveClass(1);offline.Data.StageLoadoutSlot("equipment",2,gloves[0].instanceId);offline.PreviewActiveClass(0);
 int calls=session.CommandCount;wallet=session.Gold;saved=0;Check(offline.CommitCharacterScreenChanges(r=>{Check(r.ok,"Final snapshot acknowledgment");saved++;})&&saved==1&&session.CommandCount==calls+1,"Repeated toggles and class switching collapse to one request");
 Check(session.Profile.activeClassId=="warrior"&&session.Loadout.entries.Single(e=>e.classId=="warrior").equipmentIds[2]==gloves[1].instanceId&&session.Loadout.entries.Single(e=>e.classId=="archer").equipmentIds[2]==gloves[0].instanceId&&session.Gold==wallet,"Only final slots and final active class are saved without spending");
 offline.BeginCharacterEditing();offline.Data.StageLoadoutSlot("equipment",2,null);offline.Data.StageLoadoutSlot("equipment",2,gloves[1].instanceId);calls=session.CommandCount;
 Check(!offline.CommitCharacterScreenChanges(null)&&session.CommandCount==calls&&!offline.Data.HasLoadoutDraft,"Returning to the saved state sends nothing");
 offline.BeginCharacterEditing();offline.PreviewActiveClass(1);sessionProperty.SetValue(null,null);saved=0;Check(offline.CommitCharacterScreenChanges(r=>{Check(!r.ok,"Unavailable fixture is an explicit failure");saved++;})&&saved==1&&offline.HasCharacterScreenChanges,"Failed snapshot keeps the local draft");
 sessionProperty.SetValue(null,session);Check(offline.CommitCharacterScreenChanges(null)&&!offline.HasCharacterScreenChanges&&session.Profile.activeClassId=="archer","Retained final state can be retried");
 offline.BeginCharacterEditing();offline.PreviewActiveClass(0);calls=session.CommandCount;int startsBeforeFlush=syncStarts,responsesBeforeFlush=syncResponses;offline.FlushLocalChanges(true,true);
 Check(session.CommandCount==calls+1&&session.Profile.activeClassId=="warrior"&&!offline.HasUnsyncedLocalChanges,"Lifecycle/authoritative preflush also submits one final snapshot");
 Check(syncStarts==startsBeforeFlush+1&&syncResponses==responsesBeforeFlush+1,"Lifecycle/preflush snapshot notifies loading even outside the screen-close path");
 return new{passed=true,checks,liveAccountRequests=0,productionValuesChanged=false,playModeEntered=false};
}finally{UnityEditor.SessionState.SetBool(offlineKey,previousOffline);sessionProperty.SetValue(null,previousSession);instance.SetValue(null,oldService);UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);}
