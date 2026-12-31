if(!EditorApplication.isPlaying||!DragonBreeder.Testing.OfflineUiSession.Enabled)throw new System.Exception("Offline required");
var n=UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.NestScreenController>();
System.Collections.IEnumerator Capture(){
 foreach(var d in UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.OperationDialog>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(d.gameObject.activeInHierarchy&&d.State==DragonBreeder.Lobby.OperationDialogState.Result)d.confirmButton.onClick.Invoke();
 var s=DragonBreeder.Testing.OfflineUiSession.Instance;var p=n.GetComponent<DragonBreeder.Testing.OfflineNestOperations>();if(p.UnlockedHatchSlots==1)p.UnlockHatchSlot(1,x=>{});n.Open();n.SelectTab(2);
 if(!s.Jobs.Any(j=>j.slot==0))s.Jobs.Add(new DragonBreeder.Testing.OfflineUiSession.TestNestJob{slot=0,label="부화",grade="D",species="fire",remaining=60});else s.Jobs.First(j=>j.slot==0).remaining=60;s.Publish("Slot menu visual fixture");n.hatchSlots[0].button.onClick.Invoke();yield return new WaitForSecondsRealtime(1.2f);
 ScreenCapture.CaptureScreenshot("D:/Dev/Game/DragonBreeder/DragonBreeder/Docs/NestMenu/20261106_SlotActions/slot-actions-play.png");yield return new WaitForSecondsRealtime(.2f);n.hatchSlots[1].button.onClick.Invoke();Canvas.ForceUpdateCanvases();
 var close=(RectTransform)n.hatchEggClose.transform;var body=(RectTransform)close.parent;var corners=new Vector3[4];close.GetWorldCorners(corners);bool inside=corners.All(v=>RectTransformUtility.RectangleContainsScreenPoint(body,RectTransformUtility.WorldToScreenPoint(null,v)));if(!inside)throw new System.Exception("Picker close outside panel");
 ScreenCapture.CaptureScreenshot("D:/Dev/Game/DragonBreeder/DragonBreeder/Docs/NestMenu/20261106_SlotActions/egg-picker-play.png");yield return new WaitForSecondsRealtime(.2f);n.hatchEggClose.onClick.Invoke();System.IO.File.WriteAllText("Docs/NestMenu/20261106_SlotActions/visual-validation.json","{\"pickerCloseInsidePanel\":true}");
}
n.StartCoroutine(Capture());return "Slot menu captures scheduled";
