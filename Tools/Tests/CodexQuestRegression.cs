// Disposable Editor-only offline session. Never reads or writes PlayerPrefs.
if(!EditorApplication.isPlaying||!DragonBreeder.Testing.OfflineUiSession.Enabled)throw new System.Exception("Offline test required");
int checks=0;void Check(bool ok,string message){checks++;if(!ok)throw new System.Exception(message);}
var session=DragonBreeder.Testing.OfflineUiSession.Instance;session.ResponseDelay=0;
var service=DragonBreeder.Backend.DragonBreederPlayerDataService.Instance;
var collection=UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.CollectionScreenController>(FindObjectsInactive.Include,FindObjectsSortMode.None).First();
collection.Open();Canvas.ForceUpdateCanvases();
var cards=collection.content.GetComponentsInChildren<DragonBreeder.Lobby.CollectionCardView>(true);
var dark=cards.First(c=>c.name=="DRG_024");
Check(dark.rubyRewardIcon!=null&&dark.rubyRewardIcon.gameObject.activeSelf,"Unpaid adult badge missing");
Check(cards.First(c=>c.name=="DRG_022").rubyRewardIcon.gameObject.activeSelf==false,"Baby has reward badge");
int ruby=session.Ruby;session.AddDragon("dark","S");var dragon=session.Dragons.Last();dragon.level="71";session.Publish("Adult reward fixture");
Check(session.Ruby==ruby+5&&service.Data.Ruby==ruby+5,"Adult did not grant five RB");
Check(service.Data.CodexRewards.paidAdultForms.Contains("DRG_024")&&!dark.rubyRewardIcon.gameObject.activeSelf,"Paid adult badge not hidden");
Check(collection.progressLabel.text.Contains("+5"),"Confirmed reward notice missing");
session.Publish("Repeat adult observation");Check(session.Ruby==ruby+5,"Repeated adult paid twice");
session.Dragons.Remove(dragon);session.Publish("Adult consumed after reward");
Check(service.Data.DiscoveredDragonForms.Contains("DRG_024")&&!dark.rubyRewardIcon.gameObject.activeSelf,"Paid discovery lost after consumption");
var snapshot=session.Result();var records=snapshot.changes.ToDictionary(c=>c.key,c=>new PlayFab.ClientModels.UserDataRecord{Value=c.json});
var reloaded=new DragonBreeder.Backend.DragonBreederPlayerData();reloaded.Replace("offline-reloaded","test",session.Gold,session.Ruby,records);
Check(reloaded.DiscoveredDragonForms.Contains("DRG_024"),"Server receipt fails to preserve discovery on reload");

collection.Close();var quest=collection.quest;quest.Open();Canvas.ForceUpdateCanvases();
Check(quest.screen.transform.Find("TotalGold")==null&&quest.screen.transform.Find("Img_Gold")==null&&quest.totalLabel==null,"Aggregate gold UI remains");
var message=quest.screen.transform.Find("Message/MessageText").GetComponent<TMPro.TMP_Text>();
Check(message.text==DragonBreeder.Lobby.QuestScreenController.DispatchMessage,"Quest instruction differs");
long accumulated=quest.Slot(1).accruedGold;double time=quest.Slot(1).productionSeconds;string other=quest.Slot(0).dragonId;
quest.slots[1].selectButton.onClick.Invoke();
var popup=quest.screen.transform.Find("QuestDragonPopup").GetComponent<DragonBreeder.Lobby.DragonSelectionPopup>();
Check(popup.gameObject.activeInHierarchy&&!quest.detailPanel.activeSelf,"Slot did not open picker directly");
Canvas.ForceUpdateCanvases();
var first=popup.content.GetComponentsInChildren<DragonBreeder.Lobby.EquipmentInventoryCellView>().First(c=>c.gameObject.activeInHierarchy);
first.button.onClick.Invoke();
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var selected=(DragonBreeder.Backend.DragonBreederDragon)typeof(DragonBreeder.Lobby.DragonSelectionPopup).GetField("selected",flags).GetValue(popup);
Check(selected!=null&&popup.equipButton.interactable,"No eligible dragon in picker");
popup.equipButton.onClick.Invoke();
Check(!popup.gameObject.activeSelf&&quest.Slot(1).dragonId==selected.instanceId,"Confirmed selection was not assigned directly");
Check(quest.slots[1].portrait.sprite==quest.Icon(service.Data.FindDragon(selected.instanceId)),"Assigned slot portrait did not refresh");
Check(quest.Slot(1).accruedGold==accumulated&&quest.Slot(1).productionSeconds==time&&quest.Slot(0).dragonId==other,"Assignment reset accumulated state or altered another slot");
Check(message.text==DragonBreeder.Lobby.QuestScreenController.DispatchMessage,"Assignment changed fixed Message");
Check(!quest.CanSelect(0,service.Data.FindDragon(selected.instanceId)),"Duplicate dispatch allowed");
quest.slots[0].selectButton.onClick.Invoke();popup.transform.Find("Close").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
Check(quest.Slot(0).dragonId==other,"Cancelling picker changed dispatch");
quest.Request(DragonBreeder.Lobby.QuestAction.Claim,1);
Check(quest.Slot(1).accruedGold==0&&message.text==DragonBreeder.Lobby.QuestScreenController.DispatchMessage,"Claim did not preserve fixed Message");
var dialog=UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.OperationDialog>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(d=>d.gameObject.activeInHierarchy);
dialog.confirmButton.onClick.Invoke();

// Exercise the production local provider with the same in-memory test account.
// The old optional TitleData rate must not prevent assignment.
var rulesField=typeof(DragonBreeder.Backend.DragonBreederPlayerDataService).GetField("localRulesReady",flags);
var masterField=typeof(DragonBreeder.Backend.DragonBreederPlayerDataService).GetField("localMaster",flags);
var oldRules=rulesField.GetValue(service);var oldMaster=masterField.GetValue(service);
var local=quest.gameObject.AddComponent<DragonBreeder.Lobby.LocalQuestOperations>();
try{
 rulesField.SetValue(service,true);masterField.SetValue(service,null);
 var candidate=service.Data.DragonItems().First(d=>quest.CanSelect(0,d)&&d.instanceId!=quest.Slot(0).dragonId);
 var request=new DragonBreeder.Lobby.QuestRequest{action=DragonBreeder.Lobby.QuestAction.Assign,slot=0,dragonId=candidate.instanceId};
 DragonBreeder.Lobby.QuestQuote quote=null;local.Preview(request,q=>quote=q);Check(quote.canExecute,"Production provider requires missing quest rate config");
 DragonBreeder.Lobby.QuestResult result=null;local.Execute(request,quote.quoteId,r=>result=r);
 Check(result.success&&service.Data.Quest.slots[0].dragonId==candidate.instanceId,"Production assignment failed");
 Check(service.Data.Quest.slots[0].hourlyGold==DragonBreeder.Lobby.QuestRules.HourlyGold(candidate),"Production rate differs from grade/level preview");
 var change=new DragonBreeder.Backend.DragonBreederDataChange{key="DB_Dragons_000",json=JsonUtility.ToJson(new DragonBreeder.Backend.DragonBreederDragonPage{schemaVersion=1,items=new[]{dragon}})};
 var preserved=(DragonBreeder.Backend.DragonBreederDataChange[])typeof(DragonBreeder.Backend.DragonBreederPlayerDataService).GetMethod("PreserveCodexDiscoveries",flags).Invoke(service,new object[]{new[]{change}});
 Check(preserved.Any(c=>c.key==DragonBreeder.Backend.DragonBreederDataKeys.Progress&&c.json.Contains("DRG_024")),"Local adult discovery is not persisted before consumption");
}finally{rulesField.SetValue(service,oldRules);masterField.SetValue(service,oldMaster);UnityEngine.Object.Destroy(local);}
var report=new{passed=true,checks};
System.IO.File.WriteAllText("Docs/CollectionMenu/20261105_AdultRewardsQuest/offline-validation.json",Newtonsoft.Json.JsonConvert.SerializeObject(report));
ScreenCapture.CaptureScreenshot("D:/Dev/Game/DragonBreeder/DragonBreeder/Docs/CollectionMenu/20261105_AdultRewardsQuest/quest-play.png");
return report;
