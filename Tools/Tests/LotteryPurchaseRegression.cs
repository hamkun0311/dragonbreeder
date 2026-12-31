if(!EditorApplication.isPlaying||!DragonBreeder.Testing.OfflineUiSession.Enabled)throw new System.Exception("Offline Play required");
int checks=0;void Check(bool ok,string message){checks++;if(!ok)throw new System.Exception(message);}
System.Collections.IEnumerator Verify(){
 var s=DragonBreeder.Testing.OfflineUiSession.Instance;var shop=UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.ShopScreenController>();var p=shop.GetComponent<DragonBreeder.Testing.OfflineShopOperations>();shop.Open();shop.SelectCategory(DragonBreeder.Lobby.ShopCategory.Lottery);s.SetScenario(true,false);s.SetFunds(3000000,100000);
 var feedback=shop.GetComponentsInChildren<DragonBreeder.Lobby.ForgeResultFeedback>(true).First();
 var authoredRect=(RectTransform)feedback.transform;var originalAnchors=(authoredRect.anchorMin,authoredRect.anchorMax,authoredRect.anchoredPosition,authoredRect.sizeDelta);
 bool Running()=>(bool)feedback.GetType().GetField("running",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(feedback);
 foreach(string id in new[]{"lottery_bronze","lottery_silver","lottery_gold"}){
  feedback.Stop();var product=shop.catalog.products.First(x=>x.id==id);var card=shop.content.GetComponentsInChildren<DragonBreeder.Lobby.ShopProductCard>(true).First(c=>c.name==id);Check(card.buyButton.interactable,"Lottery card cannot buy: "+id);
  int wallet=s.Gold;card.buyButton.onClick.Invoke();
  Check(!UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.OperationDialog>(FindObjectsInactive.Include,FindObjectsSortMode.None).Any(d=>d.gameObject.activeInHierarchy),"Lottery opened purchase confirmation/result dialog");
  var receipt=p.Snapshot.pendingResult;Check(receipt!=null&&receipt.productId==id&&shop.HasPendingReceipt,"Purchase did not create lottery receipt");
  Check(s.Gold==wallet-product.referencePrice&&receipt.lotteryPayoutPending&&!Running(),"Prize/effect applied at purchase");
  Check(shop.receiptView.gameObject.activeInHierarchy&&shop.receiptView.lotteryPanel.activeSelf&&!shop.receiptView.scratch.IsRevealed,"Scratch view not opened");Check(!shop.receiptView.revealButton.gameObject.activeSelf,"First ticket eligible for instant reveal");
  string message=shop.screen.transform.Find("Message/MessageText").GetComponent<TMPro.TMP_Text>().text;Check(!message.Contains(receipt.lotteryGold.ToString("N0")),"Prize leaked to Message before scratching");
  Check(message==DragonBreeder.Lobby.ShopScreenController.ShopGreeting,"Purchase overwrote shop greeting");
  int charged=s.Gold;shop.AcknowledgeReceipt(false);Check(p.Snapshot.pendingResult==receipt,"Unrevealed ticket acknowledged");
  shop.DeferReceipt();shop.RecoverPending();Check(shop.receiptView.gameObject.activeSelf&&s.Gold==charged&&!Running(),"Reopen paid/repeated effect before scratching");
  var scratch=shop.receiptView.scratch;var rect=scratch.rectTransform.rect;scratch.ScratchLocalPoint(rect.center);float coverage=scratch.Coverage;
  Check(!scratch.IsRevealed&&s.Gold==charged,"Partial scratch paid early");shop.RecoverPending();Check(scratch.Coverage==coverage,"Recovery reset partial scratch");
  for(int y=0;y<9;y++)for(int x=0;x<13;x++)scratch.ScratchLocalPoint(new Vector2(rect.xMin+(x+.5f)*rect.width/13,rect.yMin+(y+.5f)*rect.height/9));
  int paid=charged+(int)receipt.lotteryGold;
  Check(scratch.IsRevealed&&scratch.Coverage>=.3f&&scratch.Coverage<.6f&&s.Gold==paid&&!receipt.lotteryPayoutPending&&shop.receiptView.CanAcknowledge,"30% scratch payout failed");
  Check(Running()&&feedback.successPixelFx.gameObject.activeSelf,"Profitable ticket success effect missing");
  Check(feedback.GetComponent<Canvas>().overrideSorting&&feedback.GetComponent<Canvas>().sortingOrder>shop.receiptView.GetComponent<Canvas>().sortingOrder,"Success effect hidden behind lottery");
  scratch.Reveal();Check(s.Gold==paid,"Repeated scratch paid again");
  yield return new WaitForSecondsRealtime(.6f);Check(!Running()&&!feedback.GetComponent<Canvas>().overrideSorting,"Effect did not restore sorting");
  shop.DeferReceipt();shop.RecoverPending();Check(s.Gold==paid&&scratch.IsRevealed&&!Running(),"Reopened paid ticket repaid/replayed effect/reset coating");
  yield return null;shop.receiptView.closeButton.onClick.Invoke();Check(!shop.HasPendingReceipt&&p.Snapshot.pendingResult==null&&s.Gold==paid,"Closing ticket changed wallet or kept receipt");
 }
 feedback.Stop();p.LotteryRank=3;int thirdWallet=s.Gold;shop.RequestPurchase("lottery_bronze");shop.receiptView.revealButton.onClick.Invoke();
 Check(s.Gold==thirdWallet-100&&!Running(),"Bronze third prize must pay 400 without profit effect");shop.AcknowledgeReceipt(false);
 var bronzeDefinition=shop.catalog.products.First(x=>x.id=="lottery_bronze");long originalThirdPrize=bronzeDefinition.lotteryGold[2];
 bronzeDefinition.lotteryGold[2]=bronzeDefinition.referencePrice; // controlled equality fixture; CSV stays unchanged
 foreach(int rank in new[]{3,4}){
  feedback.Stop();p.LotteryRank=rank;int wallet=s.Gold;shop.RequestPurchase("lottery_bronze");var receipt=p.Snapshot.pendingResult;
  Check(s.Gold==wallet-500,"Equal/loss purchase paid early");shop.receiptView.revealButton.onClick.Invoke();
  Check(shop.receiptView.scratch.IsRevealed&&s.Gold==wallet-500+receipt.lotteryGold&&!Running(),"Equal/loss payout or effect wrong");
  shop.AcknowledgeReceipt(false);
 }
 bronzeDefinition.lotteryGold[2]=originalThirdPrize;
 feedback.Stop();p.LotteryRank=2;s.SetFunds(500,s.Ruby);shop.RequestPurchase("lottery_bronze");
 Check(s.Gold==0&&!shop.receiptView.againButton.interactable,"Cost-only purchase repeat state wrong");
 shop.receiptView.revealButton.onClick.Invoke();Check(s.Gold==1500&&shop.receiptView.againButton.interactable,"Payout did not refresh repeat availability");shop.AcknowledgeReceipt(false);
 feedback.Stop();s.SetFunds(int.MaxValue,s.Ruby);shop.RequestPurchase("lottery_bronze");shop.receiptView.revealButton.onClick.Invoke();
 Check(s.Gold==int.MaxValue-500&&!shop.receiptView.CanAcknowledge&&p.Snapshot.pendingResult.lotteryPayoutPending&&!Running(),"Cap failure lost payout or played effect");
 Check(shop.receiptView.revealButton.gameObject.activeSelf,"Failed payout has no retry");
 s.SetFunds(1000,s.Ruby);shop.receiptView.revealButton.onClick.Invoke();Check(s.Gold==2500&&shop.receiptView.CanAcknowledge&&Running(),"Payout retry failed or effect missing");shop.AcknowledgeReceipt(false);
 s.SetFunds(0,s.Ruby);var bronze=shop.content.GetComponentsInChildren<DragonBreeder.Lobby.ShopProductCard>(true).First(c=>c.name=="lottery_bronze");bronze.buyButton.onClick.Invoke();Check(!bronze.buyButton.interactable&&p.Snapshot.pendingResult==null,"Insufficient funds bought ticket");
 feedback.Stop();feedback.Play(shop.screen.transform,true);Check(Running()&&!feedback.GetComponent<Canvas>().overrideSorting,"Normal Forge feedback inherited lottery sorting");feedback.Stop();
 Check((authoredRect.anchorMin,authoredRect.anchorMax,authoredRect.anchoredPosition,authoredRect.sizeDelta)==originalAnchors,"Feedback authoring geometry changed");
 UnityEngine.Object.DestroyImmediate(p);shop.Refresh();Check(!bronze.buyButton.interactable&&shop.statusLabel.text.Contains("연결되지"),"Missing provider allowed purchase");
 System.IO.Directory.CreateDirectory("Docs/ShopMenu/20261106_ScratchPayout");
 System.IO.File.WriteAllText("Docs/ShopMenu/20261106_ScratchPayout/play-validation.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=true,checks}));
 if(System.IO.File.Exists("Docs/ShopMenu/20261106_ScratchPayout/play-error.txt"))System.IO.File.Delete("Docs/ShopMenu/20261106_ScratchPayout/play-error.txt");
}
System.Collections.IEnumerator Safe(){var r=Verify();while(true){bool more=false,failed=false;object value=null;try{more=r.MoveNext();if(more)value=r.Current;}catch(System.Exception e){failed=true;System.IO.Directory.CreateDirectory("Docs/ShopMenu/20261106_ScratchPayout");System.IO.File.WriteAllText("Docs/ShopMenu/20261106_ScratchPayout/play-error.txt",e.ToString());Debug.LogException(e);}if(failed||!more)yield break;yield return value;}}
UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.ShopScreenController>().StartCoroutine(Safe());return "Scratch payout regression scheduled";
