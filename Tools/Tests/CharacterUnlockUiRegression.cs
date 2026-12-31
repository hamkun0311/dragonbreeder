if(!EditorApplication.isPlaying||!DragonBreeder.Testing.OfflineUiSession.Enabled)throw new System.Exception("Offline Play required");
int checks=0;void Check(bool ok,string reason){checks++;if(!ok)throw new System.Exception(reason);}
System.Collections.IEnumerator Verify(){
 var session=DragonBreeder.Testing.OfflineUiSession.Instance;var service=DragonBreeder.Backend.DragonBreederPlayerDataService.Instance;
 var character=UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.CharacterScreenController>();
 var shop=UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.ShopScreenController>();if(shop.HasPendingReceipt){shop.Open();shop.AcknowledgeReceipt(false);}shop.Close();UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.QuestScreenController>().Close();
 session.ResponseDelay=0;session.Loadout.entries=session.Loadout.entries.Where(e=>e.classId=="warrior").ToArray();session.Profile.activeClassId="warrior";service.Data.ClearLoadoutDraft();session.SetFunds(4999,1000);session.Publish("Character unlock fixture");
 character.Open();
 UnityEngine.UI.Button Card(int i)=>character.panel.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b=>b.name=="Card_"+i);
 TMPro.TMP_Text Price(int i)=>character.panel.GetComponentsInChildren<TMPro.TMP_Text>(true).First(t=>t.name=="CardState_"+i);
 for(int i=1;i<4;i++)Check(Price(i).text.Contains("5,000")&&!Card(i).interactable,"Unowned class price/insufficient-funds state wrong");
 int count=session.CommandCount;Card(1).onClick.Invoke();Check(session.Gold==4999&&session.CommandCount==count,"Insufficient unlock executed");
 session.SetFunds(10000,1000);Check(Card(1).interactable&&Card(2).interactable&&Card(3).interactable,"Funded class cards disabled");
 Card(1).onClick.Invoke();yield return null;
 var dialog=UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.OperationDialog>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(d=>d.gameObject.activeInHierarchy);
 Check(dialog.consumptionLabel.text.Contains("5,000")&&dialog.confirmButton.interactable,"Unlock confirmation cost wrong");dialog.confirmButton.onClick.Invoke();
 Check(session.Gold==5000&&service.Data.Characters.entries.Any(c=>c.classId=="archer"),"Character not unlocked for 5000");
 Check(service.Data.ActiveLoadout().classId=="archer"&&service.Data.ServerLoadout("archer").equipmentIds.Length==8&&service.Data.ServerLoadout("archer").dragonIds.Length==3,"Unlocked character not selectable with usable loadout");
 count=session.CommandCount;Card(1).onClick.Invoke();Check(session.Gold==5000&&session.CommandCount==count,"Owned class charged again");dialog.Cancel();
 character.Close();yield return null;Check(!service.IsLoadoutCommitPending&&!service.Data.HasLoadoutDraft&&session.Profile.activeClassId=="archer","Selected unlocked class not saved on close");
 character.Open();Card(2).onClick.Invoke();yield return null;dialog.confirmButton.onClick.Invoke();Check(session.Gold==0&&service.Data.Characters.entries.Any(c=>c.classId=="wizard"),"Second class has different price");
 Check(!Card(3).interactable&&Price(3).text.Contains("5,000"),"Remaining unowned class not gated by fixed price");dialog.Cancel();character.Close();yield return null;
 System.IO.File.WriteAllText("Docs/ShopMenu/20261107_Revision/character-ui-validation.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=true,checks}));
}
System.Collections.IEnumerator Safe(){var e=Verify();while(true){bool more=false,failed=false;object value=null;try{more=e.MoveNext();if(more)value=e.Current;}catch(System.Exception ex){failed=true;System.IO.File.WriteAllText("Docs/ShopMenu/20261107_Revision/character-ui-error.txt",ex.ToString());Debug.LogException(ex);}if(failed||!more)yield break;yield return value;}}
UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.CharacterScreenController>().StartCoroutine(Safe());return "Character unlock UI regression scheduled";
