if(!EditorApplication.isPlaying||!DragonBreeder.Testing.OfflineUiSession.Enabled)throw new System.Exception("Offline Play required");
int checks=0;void Check(bool value,string message){checks++;if(!value)throw new System.Exception(message);}
System.Collections.IEnumerator Verify(){
 var s=DragonBreeder.Testing.OfflineUiSession.Instance;var service=DragonBreeder.Backend.DragonBreederPlayerDataService.Instance;var q=UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.QuestScreenController>();q.Open();s.SetScenario(true,false);
 bool DialogOpen()=>UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.OperationDialog>(FindObjectsInactive.Include,FindObjectsSortMode.None).Any(d=>d.gameObject.activeInHierarchy);
 int wallet=s.Gold;long cost=DragonBreeder.Lobby.QuestRules.UnlockCost(2);q.slots[2].unlockButton.onClick.Invoke();
 Check(s.Quest.slots[2].unlocked&&s.Gold==wallet-cost,"Unlock did not execute directly with exact cost");Check(!DialogOpen()&&!q.detailPanel.activeSelf,"Unlock opened a detail/confirmation/result screen");
 q.slots[2].unlockButton.onClick.Invoke();Check(s.Gold==wallet-cost,"Repeated unlock charged twice");
 wallet=s.Gold;long reward=s.Quest.slots[0].accruedGold;q.slots[0].claimButton.onClick.Invoke();Check(s.Gold==wallet+reward&&s.Quest.slots[0].accruedGold==0&&s.Quest.slots[0].productionSeconds==0,"Direct normal claim amount/reset incorrect");Check(!DialogOpen(),"Normal claim opened result screen");
 q.slots[0].claimButton.onClick.Invoke();Check(s.Gold==wallet+reward,"Empty repeated claim granted twice");
 s.SetScenario(true,true);wallet=s.Gold;reward=s.Quest.slots[1].accruedGold;double seconds=s.Quest.slots[1].productionSeconds;q.slots[1].adButton.onClick.Invoke();Check(s.Gold==wallet&&s.Quest.slots[1].accruedGold==reward&&s.Quest.slots[1].productionSeconds==seconds,"Cancelled ad changed rewards/time");Check(!DialogOpen()&&!string.IsNullOrEmpty(q.statusLabel.text),"Cancelled ad opened screen or hid reason");
 s.SetScenario(true,false);q.slots[1].adButton.onClick.Invoke();Check(s.Gold==wallet+DragonBreeder.Lobby.QuestRules.AdGold(reward)&&s.Quest.slots[1].accruedGold==0,"Direct ad claim reward incorrect");Check(!DialogOpen(),"Ad claim opened result screen");
 var slot=s.Quest.slots[0];slot.hourlyGold=50;slot.productionSeconds=0;slot.accruedGold=0;s.Publish("Fractional production fixture");wallet=s.Gold;
 for(int i=0;i<72;i++)s.AdvanceTime(1);Check(slot.accruedGold==1,"Slow production lost fractional gold");Check(s.Gold==wallet,"Production directly increased wallet before claim");
 slot.productionSeconds=DragonBreeder.Lobby.QuestRules.MaxSeconds-1;slot.accruedGold=10;slot.hourlyGold=3600;s.AdvanceTime(10);Check(slot.productionSeconds==DragonBreeder.Lobby.QuestRules.MaxSeconds&&slot.accruedGold==11,"12-hour cap exceeded");s.AdvanceTime(10);Check(slot.accruedGold==11,"Full slot continued producing");
 var empty=s.Quest.slots[2];empty.hourlyGold=3600;empty.productionSeconds=0;empty.accruedGold=5;s.AdvanceTime(10);Check(empty.accruedGold==5&&empty.productionSeconds==0,"Empty slot produced gold");
 slot.hourlyGold=3600;slot.productionSeconds=DragonBreeder.Lobby.QuestRules.MaxSeconds*.5;slot.accruedGold=100;s.Publish("Gauge fixture");q.Refresh();Check(q.slots[0].timer.text=="초당 골드 1","Per-second rate not displayed");Check(q.slots.All(v=>v.progress.fillMethod==UnityEngine.UI.Image.FillMethod.Vertical&&v.progress.fillOrigin==0),"Gauge not filled bottom-to-top");Check(Math.Abs(q.slots[0].progress.fillAmount-.5f)<.001,"Gauge not based on 12-hour production");
 Check(q.slots.All(v=>((RectTransform)v.progress.transform.parent).anchoredPosition.x>120),"Gauge not on slot right");
 slot.productionSeconds=0;slot.accruedGold=0;s.Publish("Real clock fixture");yield return new WaitForSecondsRealtime(1.5f);
 Check(slot.productionSeconds>=1&&slot.accruedGold>=1,"Test session did not accrue in real time");Check(service.Data.Quest.slots[0].accruedGold==slot.accruedGold,"Live production not published to UI model");
 Check(q.screen.transform.Find("Message/MessageText").GetComponent<TMPro.TMP_Text>().text==DragonBreeder.Lobby.QuestScreenController.DispatchMessage,"Fixed Message changed");
 ScreenCapture.CaptureScreenshot("D:/Dev/Game/DragonBreeder/DragonBreeder/Docs/QuestMenu/20261106_DirectActions/quest-play.png");
 System.IO.File.WriteAllText("Docs/QuestMenu/20261106_DirectActions/play-validation.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=true,checks}));
}
System.Collections.IEnumerator Safe(){var routine=Verify();while(true){bool more=false,failed=false;object value=null;try{more=routine.MoveNext();if(more)value=routine.Current;}catch(System.Exception e){failed=true;System.IO.File.WriteAllText("Docs/QuestMenu/20261106_DirectActions/play-error.txt",e.ToString());Debug.LogException(e);}if(failed||!more)yield break;yield return value;}}
UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.QuestScreenController>().StartCoroutine(Safe());return "Quest verification scheduled";
