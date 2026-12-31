if(!EditorApplication.isPlaying||!DragonBreeder.Testing.OfflineUiSession.Enabled)throw new System.Exception("Offline Play Mode required");
int checks=0;float originalScale=Time.timeScale;
void Check(bool ok,string message){checks++;if(!ok)throw new System.Exception(message);}
bool Near(Vector2 a,Vector2 b)=>Vector2.Distance(a,b)<.001f;
System.Collections.IEnumerator Verify(){
 var session=DragonBreeder.Testing.OfflineUiSession.Instance;session.ResponseDelay=0;
 var service=DragonBreeder.Backend.DragonBreederPlayerDataService.Instance;
 foreach(var open in UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.OperationDialog>(FindObjectsInactive.Include,FindObjectsSortMode.None))
  if(open.gameObject.activeInHierarchy&&open.State==DragonBreeder.Lobby.OperationDialogState.Result)open.confirmButton.onClick.Invoke();
 session.Jobs.Clear();session.Quest.slots[0].accruedGold=1000;session.Quest.slots[1].accruedGold=2000;
 session.SetScenario(true,false);session.SetFunds(3000000,100000);
 var view=UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.CurrencyFeedbackPresenter>();
 view.Synchronize();view.Clear();
 Check(view.goldNumber.Displayed==service.Data.Gold&&view.rubyNumber.Displayed==service.Data.Ruby,"Initial balances did not snap");
 Check(view.goldFrames.Length==12&&view.rubyFrames.Length==12&&!view.sparkTemplate.gameObject.activeSelf&&!view.arrivalTemplate.gameObject.activeSelf,"Authored templates/frames invalid");
 Check(view.GetComponent<Canvas>().overrideSorting&&view.GetComponent<Canvas>().sortingOrder>=3000,"Currency sparkles hidden behind result dialogs");
 Check(!view.goldNumber.viewport.activeSelf&&!view.rubyNumber.viewport.activeSelf,"Counter authoring preview not closed");
 var quest=view.GetComponentInParent<Canvas>().rootCanvas.GetComponent<DragonBreeder.Lobby.QuestScreenController>();quest.Open();Canvas.ForceUpdateCanvases();
 int before=session.Gold,n=view.ConfirmedChanges;long amount=quest.Slot(0).accruedGold;
 var from=DragonBreeder.Lobby.CurrencyFlow.Capture(quest.slots[0].claimButton).normalized;
 var to=DragonBreeder.Lobby.CurrencyFlow.Capture(view.goldAnchor).normalized;
 string randomBefore=JsonUtility.ToJson(UnityEngine.Random.state);
 quest.slots[0].claimButton.onClick.Invoke();
 Check(session.Gold==before+amount&&service.Data.Gold==before+amount,"Effects delayed actual gold grant");
 Check(view.ConfirmedChanges==n+1&&view.ActiveParticles>0,"Confirmed claim did not emit exactly once");
 Check(Near(view.LastFrom,from)&&Near(view.LastTo,to),"Gold acquisition travelled in wrong direction");
 Check(view.goldNumber.Displayed==before&&view.goldNumber.Target==service.Data.Gold,"Gain did not wait for arrival");
 view.goldNumber.Tick(.25f);Check(view.goldNumber.Displayed==before,"Gain number changed before arrival");
 view.goldNumber.Tick(2);Check(view.goldNumber.Displayed==service.Data.Gold&&!view.goldNumber.IsAnimating,"Gold count failed to finish exactly");
 Check(JsonUtility.ToJson(UnityEngine.Random.state)==randomBefore,"Effects changed gameplay random state");
 service.ApplyOfflineTest(session.Result());view.Synchronize();Check(view.ConfirmedChanges==n+1,"Unchanged snapshot repeated a claim effect");
 session.SetScenario(true,true);n=view.ConfirmedChanges;before=session.Gold;quest.Request(DragonBreeder.Lobby.QuestAction.ClaimAd,1);
 Check(session.Gold==before&&view.ConfirmedChanges==n,"Cancelled advertisement emitted currency");
 session.SetScenario(true,false);
 quest.Close();var nest=quest.nest;nest.Open();nest.SelectTab(2);
 session.Jobs.Add(new DragonBreeder.Testing.OfflineUiSession.TestNestJob{slot=0,label="\uBD80\uD654",grade="D",species="fire",remaining=700});session.Publish("Currency FX hatch fixture");
 nest.hatchSlots[0].button.onClick.Invoke();
 var skip=nest.hatchSlots[0].skipButton;
 int rb=session.Ruby;n=view.ConfirmedChanges;
 from=DragonBreeder.Lobby.CurrencyFlow.Capture(view.rubyAnchor).normalized;to=DragonBreeder.Lobby.CurrencyFlow.Capture(skip).normalized;
 Time.timeScale=0;skip.onClick.Invoke();
 Check(!UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.OperationDialog>(FindObjectsInactive.Include,FindObjectsSortMode.None).Any(d=>d.gameObject.activeInHierarchy),"Direct ruby skip opened a dialog");
 Check(session.Ruby==rb-2&&view.rubyNumber.Target==rb-2,"Effect delayed/changed ruby charge");
 Check(view.ConfirmedChanges==n+1&&Near(view.LastFrom,from)&&Near(view.LastTo,to),"Ruby spending direction/context incorrect");
 view.rubyNumber.Tick(.08f);
 Check(view.rubyNumber.viewport.activeSelf&&!view.rubyNumber.label.enabled,"Rolling digit viewport not used");
 view.Tick(.12f);
 Check(view.rubyNumber.Displayed<rb,"Unscaled bank counter not moving while paused");
 Check(view.poolRoot.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i=>i.sprite!=null&&i.sprite.texture==view.rubyFrames[0].texture),"Ruby flow uses wrong color frames");
 ScreenCapture.CaptureScreenshot("D:/Dev/Game/DragonBreeder/DragonBreeder/Docs/CurrencyFeedback/20261105/ruby-spend-play.png");
 yield return new WaitForSecondsRealtime(1);
 Check(view.rubyNumber.Displayed==service.Data.Ruby&&!view.rubyNumber.IsAnimating&&view.ActiveParticles==0,"Unscaled animation did not settle");
 Time.timeScale=originalScale;
 n=view.ConfirmedChanges;
 using(DragonBreeder.Lobby.CurrencyFlow.Use(skip)){session.AddFunds(100);session.Publish("Rapid income");}
 using(DragonBreeder.Lobby.CurrencyFlow.Use(skip)){session.Spend(200);session.Publish("Rapid spend");}
 Check(view.ConfirmedChanges==n+2&&view.goldNumber.Target==service.Data.Gold,"Rapid retarget lost a transaction");
 for(int i=0;i<8;i++)using(DragonBreeder.Lobby.CurrencyFlow.Use(skip)){session.AddFunds(1);session.Publish("Pool stress");}
 Check(view.ActiveParticles<=view.poolLimit&&view.poolRoot.GetComponentsInChildren<UnityEngine.UI.Image>(true).Length<=view.poolLimit,"Particle pool unbounded");
 view.goldNumber.Tick(3);Check(view.goldNumber.Displayed==service.Data.Gold,"Retarget finished at an old balance");
 view.Clear();Check(view.ActiveParticles==0&&view.goldNumber.Displayed==service.Data.Gold&&view.rubyNumber.Displayed==service.Data.Ruby,"Interrupt did not restore actual displayed balance");
 var delayed=DragonBreeder.Lobby.CurrencyFlow.Capture(skip);session.ResponseDelay=.1f;
 using(DragonBreeder.Lobby.CurrencyFlow.Use(delayed))session.Respond(()=>{session.AddFunds(10);session.Publish("Delayed receipt");});
 yield return new WaitForSecondsRealtime(.2f);
 Check(Near(view.LastFrom,delayed.normalized)&&view.goldNumber.Target==service.Data.Gold,"Async response lost its source button");
 session.ResponseDelay=0;
 var result=session.Result();var records=result.changes.ToDictionary(c=>c.key,c=>new PlayFab.ClientModels.UserDataRecord{Value=c.json});n=view.ConfirmedChanges;
 service.InitializeOfflineTest(session.Account,records,session.Gold+321,session.Ruby);
 Check(view.ConfirmedChanges==n&&view.goldNumber.Displayed==service.Data.Gold&&view.ActiveParticles==0,"Reload/recovery replayed a currency award");
 var report=new{passed=true,checks};System.IO.File.WriteAllText("Docs/CurrencyFeedback/20261105/play-validation.json",Newtonsoft.Json.JsonConvert.SerializeObject(report));
}
System.Collections.IEnumerator Safe(){
 var routine=Verify();
 try{while(true){bool more=false,failed=false;object value=null;
  try{more=routine.MoveNext();if(more)value=routine.Current;}catch(System.Exception e){failed=true;System.IO.File.WriteAllText("Docs/CurrencyFeedback/20261105/play-error.txt",e.ToString());Debug.LogException(e);}
  if(failed||!more)yield break;yield return value;
 }}finally{Time.timeScale=originalScale;}
}
UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.CurrencyFeedbackPresenter>().StartCoroutine(Safe());
return "Currency flow verification scheduled in offline game frames.";
