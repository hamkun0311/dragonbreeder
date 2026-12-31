if(UnityEngine.Application.isPlaying)throw new System.InvalidOperationException("Edit Mode only");
int checks=0;void Check(bool ok,string label){checks++;if(!ok)throw new System.Exception(label);}
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;var type=typeof(DragonBreeder.Backend.DragonBreederPlayerDataService);var singleton=type.GetProperty("Instance");var oldService=singleton.GetValue(null);var sessionProperty=typeof(DragonBreeder.Testing.OfflineUiSession).GetProperty("Instance");var oldSession=sessionProperty.GetValue(null);string key=DragonBreeder.Testing.OfflineUiSession.EnabledKey;bool oldOffline=UnityEditor.SessionState.GetBool(key,false);
var scene=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();try{
UnityEditor.SessionState.SetBool(key,true);sessionProperty.SetValue(null,null);
var go=new UnityEngine.GameObject("Local save trigger data fixture");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);var service=go.AddComponent<DragonBreeder.Backend.DragonBreederPlayerDataService>();singleton.SetValue(null,service);
void Field(string name,object value)=>type.GetField(name,flags).SetValue(service,value);
object Get(string name)=>type.GetField(name,flags).GetValue(service);
Field("<IsLoaded>k__BackingField",true);Field("recoveryComplete",true);
service.Data.Replace(null,"",100,0,new System.Collections.Generic.Dictionary<string,PlayFab.ClientModels.UserDataRecord>{["DB_Resources_v1"]=new PlayFab.ClientModels.UserDataRecord{Value="{\"schemaVersion\":1,\"eggs\":[]}"}});
var before=(System.Collections.Generic.Dictionary<string,string>)Get("localBefore");before["DB_Resources_v1"]=null;Field("localBaseGold",100);var tracker=(DragonBreeder.Backend.LocalChangeTracker)Get("localChanges");tracker.Changed(-1000);
int starts=0,responses=0;DragonBreeder.Lobby.MenuUiKey? source=null;service.LocalSyncStarted+=menu=>{starts++;source=menu;};service.LocalSyncResponded+=()=>responses++;
type.GetMethod("RetryPendingLocalSave",flags).Invoke(service,null);Check(Get("pendingLocalSave")==null&&tracker.IsDirty,"Old unsent changes do not start periodic saves");
type.GetMethod("SendNext",flags).Invoke(service,null);Check(Get("pendingLocalSave")==null&&!(bool)Get("localSaveSending"),"An empty command queue never flushes fresh changes");
service.FlushLocalChanges(menu:DragonBreeder.Lobby.MenuUiKey.Nest);var pending=Get("pendingLocalSave");Check(pending!=null&&tracker.IsDirty,"Explicit flush still creates a pending snapshot; unavailable fixture response retains it");
Check(starts==1&&responses==0&&source==DragonBreeder.Lobby.MenuUiKey.Nest,"Menu save starts its own loading and retains it after failure");
var trackerType=tracker.GetType();double retry=(double)trackerType.GetField("nextAttempt",flags).GetValue(tracker);type.GetMethod("RetryPendingLocalSave",flags).Invoke(service,null);Check((double)trackerType.GetField("nextAttempt",flags).GetValue(tracker)==retry,"Retry timer prevents immediate failed-save loops");
trackerType.GetField("nextAttempt",flags).SetValue(tracker,0d);type.GetMethod("RetryPendingLocalSave",flags).Invoke(service,null);Check(object.ReferenceEquals(pending,Get("pendingLocalSave"))&&(double)trackerType.GetField("nextAttempt",flags).GetValue(tracker)>0,"Previously submitted snapshots still retry with the exact same request object");
Check(starts==1&&responses==0,"Failed retries neither dismiss nor restart loading");
Field("localSaveSending",true);tracker.Changed(UnityEngine.Time.unscaledTimeAsDouble);service.FlushLocalChanges();Check((bool)Get("localFlushRequested"),"Explicit close during an older save is retained as a follow-up intent");Field("localSaveSending",false);
tracker.Acknowledge(tracker.Revision);Field("pendingLocalSave",null);before.Clear();
foreach(DragonBreeder.Lobby.MenuUiKey menu in System.Enum.GetValues(typeof(DragonBreeder.Lobby.MenuUiKey)))service.FlushLocalChanges(menu:menu);
Check(starts==1&&responses==0&&Get("requestedLocalSyncMenu")==null,"Every unchanged menu closes without a request or loading");
foreach(DragonBreeder.Lobby.MenuUiKey menu in System.Enum.GetValues(typeof(DragonBreeder.Lobby.MenuUiKey))){
 before["DB_Resources_v1"]="unsaved fixture baseline";tracker.Changed(-1000);service.FlushLocalChanges(menu:menu);
 Check(source==menu&&Get("pendingLocalSave")!=null,"Changed menu identifies the loading owner: "+menu);
 tracker.Acknowledge(tracker.Revision);Field("pendingLocalSave",null);before.Clear();
}
Check(starts==8&&responses==0,"Each changed menu starts once; failed saves never dismiss loading");
return new{passed=true,checks,liveRequests=0,playModeEntered=false,savedAssetsModified=false};
}finally{UnityEditor.SessionState.SetBool(key,oldOffline);sessionProperty.SetValue(null,oldSession);singleton.SetValue(null,oldService);UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);}
