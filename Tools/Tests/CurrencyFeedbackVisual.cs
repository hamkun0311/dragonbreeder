if(!EditorApplication.isPlaying||!DragonBreeder.Testing.OfflineUiSession.Enabled)throw new System.Exception("Offline required");
var view=UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.CurrencyFeedbackPresenter>();
var session=DragonBreeder.Testing.OfflineUiSession.Instance;
System.Collections.IEnumerator Capture(){
 float travel=view.travelSeconds,low=view.minimumCountSeconds,high=view.maximumCountSeconds,interval=view.emissionInterval;
 try{
  foreach(var d in UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.OperationDialog>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(d.gameObject.activeInHierarchy&&d.State==DragonBreeder.Lobby.OperationDialogState.Result)d.confirmButton.onClick.Invoke();
  session.SetFunds(3000000,100000);view.Synchronize();view.Clear();view.travelSeconds=3;view.emissionInterval=.08f;view.minimumCountSeconds=view.maximumCountSeconds=3;
  var quest=view.GetComponentInParent<Canvas>().rootCanvas.GetComponent<DragonBreeder.Lobby.QuestScreenController>();quest.nest.Close();quest.Open();session.Quest.slots[0].accruedGold=40000;session.Publish("Currency visual fixture");
  Canvas.ForceUpdateCanvases();quest.slots[0].claimButton.onClick.Invoke();view.Tick(1.4f);
  ScreenCapture.CaptureScreenshot("D:/Dev/Game/DragonBreeder/DragonBreeder/Docs/CurrencyFeedback/20261105/gold-flow-play.png");yield return new WaitForSecondsRealtime(4);
  foreach(var d in UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.OperationDialog>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(d.gameObject.activeInHierarchy&&d.State==DragonBreeder.Lobby.OperationDialogState.Result)d.confirmButton.onClick.Invoke();
  quest.Close();quest.nest.Open();quest.nest.SelectTab(2);session.Jobs.Clear();session.Jobs.Add(new DragonBreeder.Testing.OfflineUiSession.TestNestJob{slot=0,label="부화",grade="D",species="fire",remaining=700});session.Publish("Ruby visual fixture");
  var skip=quest.nest.panels[2].transform.Find("Btn_RubySkip").GetComponent<UnityEngine.UI.Button>();skip.onClick.Invoke();var dialog=UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.OperationDialog>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(d=>d.gameObject.activeInHierarchy);dialog.confirmButton.onClick.Invoke();view.Tick(1.4f);view.rubyNumber.Tick(.22f);
  ScreenCapture.CaptureScreenshot("D:/Dev/Game/DragonBreeder/DragonBreeder/Docs/CurrencyFeedback/20261105/ruby-flow-play.png");yield return new WaitForSecondsRealtime(4);
 }finally{view.travelSeconds=travel;view.minimumCountSeconds=low;view.maximumCountSeconds=high;view.emissionInterval=interval;view.Clear();}
}
view.StartCoroutine(Capture());return "Capturing actual offline claims at slowed presentation speed";
