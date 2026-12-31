// Run via unity command eval_file in the Editor-only offline UI test session.
if(!EditorApplication.isPlaying||!DragonBreeder.Testing.OfflineUiSession.Enabled)throw new System.Exception("Offline Play Mode required");
int checks=0;void Check(bool ok,string message){checks++;if(!ok)throw new System.Exception(message);}
var service=DragonBreeder.Backend.DragonBreederPlayerDataService.Instance;
var session=DragonBreeder.Testing.OfflineUiSession.Instance;session.ResponseDelay=0;
var nest=UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.NestScreenController>(FindObjectsInactive.Include,FindObjectsSortMode.None).First();
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var refresh=typeof(DragonBreeder.Lobby.NestScreenController).GetMethod("RefreshNestJobs",flags);
var masterField=typeof(DragonBreeder.Backend.DragonBreederPlayerDataService).GetField("localMaster",flags);
var masterBefore=masterField.GetValue(service);
var local=nest.GetComponent<DragonBreeder.Lobby.LocalNestOperations>();if(local==null)local=nest.gameObject.AddComponent<DragonBreeder.Lobby.LocalNestOperations>();
var state=new DragonBreeder.Backend.DragonBreederNest{unlockedHatchSlots=1,jobs=new[]{new DragonBreeder.Backend.DragonBreederNestJob{id="ruby-regression",kind="Hatching",slot=0,completedAtUtc=System.DateTimeOffset.UtcNow.ToUnixTimeSeconds()+700,reward=new DragonBreeder.Backend.DragonBreederDragon{instanceId="pending",grade="D",speciesId="fire",level="1"}}}};
void PublishState()=>service.ApplyOfflineTest(new DragonBreeder.Backend.DragonBreederCommandResult{ok=true,changes=new[]{new DragonBreeder.Backend.DragonBreederDataChange{key=DragonBreeder.Backend.DragonBreederDataKeys.Nest,json=JsonUtility.ToJson(state)}}});
try {
    PublishState();masterField.SetValue(service,null);
    Check(local.TryHatchSkipCost("ruby-regression",out long cost)&&cost==2,"Missing cached capability disabled valid quote");
    masterField.SetValue(service,Newtonsoft.Json.Linq.JObject.Parse("{\"schemaVersion\":1,\"localCapabilities\":{\"nestRubySkip\":false}}"));
    Check(!local.TryHatchSkipCost("ruby-regression",out cost),"Explicit server disable ignored");
    masterField.SetValue(service,Newtonsoft.Json.Linq.JObject.Parse("{\"schemaVersion\":1,\"localCapabilities\":{\"nestRubySkip\":true}}"));
    Check(local.TryHatchSkipCost("ruby-regression",out cost)&&cost==2,"Valid advertised quote rejected");
    Check(!local.TryHatchSkipCost("missing",out cost),"Missing job priced");
    state.jobs[0].completedAtUtc=System.DateTimeOffset.UtcNow.ToUnixTimeSeconds()-1;PublishState();
    Check(!local.TryHatchSkipCost("ruby-regression",out cost),"Completed job priced");
} finally {masterField.SetValue(service,masterBefore);}
Check(DragonBreeder.Lobby.NestHatchingRules.RubyCost(600)==1&&DragonBreeder.Lobby.NestHatchingRules.RubyCost(600.1)==2&&DragonBreeder.Lobby.NestHatchingRules.RubyCost(0)==0,"Ruby boundary formula");

nest.Open();nest.SelectTab(2);
var skip=nest.panels[2].transform.Find("Btn_RubySkip").GetComponent<UnityEngine.UI.Button>();
var rubyLabel=skip.transform.Find("GoldValue").GetComponent<TMPro.TMP_Text>();var goldLabel=nest.operationCostLabels[2];
refresh.Invoke(nest,null);
Check(!skip.interactable&&rubyLabel.text==""&&goldLabel.text=="","Empty selection displays unknown prices");
var job=new DragonBreeder.Testing.OfflineUiSession.TestNestJob{slot=0,label="\uBD80\uD654",grade="D",species="fire",remaining=700};session.Jobs.Add(job);session.Publish("Ruby button regression fixture");
refresh.Invoke(nest,null);
Check(skip.interactable&&rubyLabel.text=="2"&&goldLabel.text=="100","Active hatch button or numeric GD/RB prices failed");
int gold=session.Gold;session.SetFunds(gold,1);refresh.Invoke(nest,null);Check(!skip.interactable&&rubyLabel.text=="2","Insufficient ruby button enabled");
session.SetFunds(gold,10);refresh.Invoke(nest,null);Check(skip.interactable,"Refilled ruby did not enable button");
int ruby=session.Ruby;skip.onClick.Invoke();
var dialog=UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.OperationDialog>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(d=>d.gameObject.activeInHierarchy);
Check(dialog.IsBusy&&session.Ruby==ruby&&job.remaining==700,"Click skipped final confirmation");
dialog.confirmButton.onClick.Invoke();
Check(session.Ruby==ruby-2&&job.remaining==0,"Confirmed skip did not charge correct amount and complete time");
Check(session.Jobs.Contains(job),"Time skip auto-claimed the hatch reward");
dialog.confirmButton.onClick.Invoke();
refresh.Invoke(nest,null);Check(!skip.interactable&&rubyLabel.text=="","Ready job still offers ruby purchase");
job.remaining=700;refresh.Invoke(nest,null);
Check(nest.panels[2].transform.Find("Btn_Execute/Label").gameObject.activeSelf&&skip.transform.Find("Label").gameObject.activeSelf,"Authored action captions missing");
var result=new{passed=true,checks,gold=goldLabel.text,ruby=rubyLabel.text};
System.IO.File.WriteAllText("Docs/NestMenu/20261105_HatchRubyButton/validation.json",Newtonsoft.Json.JsonConvert.SerializeObject(result));
ScreenCapture.CaptureScreenshot("D:/Dev/Game/DragonBreeder/DragonBreeder/Docs/NestMenu/20261105_HatchRubyButton/hatch-costs-play.png");
return result;
