if(!EditorApplication.isPlaying||!DragonBreeder.Testing.OfflineUiSession.Enabled)throw new System.Exception("Offline Play required");
var shop=UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.ShopScreenController>();
int checks=0;void Check(bool ok,string reason){checks++;if(!ok)throw new System.Exception(reason);}
var expected=new[]{("lottery_bronze",new long[]{5000,1500,400,100}),("lottery_silver",new long[]{30000,10000,2500,500}),("lottery_gold",new long[]{150000,40000,10000,3000})};
foreach(var row in expected)Check(shop.catalog.products.First(p=>p.id==row.Item1).lotteryGold.SequenceEqual(row.Item2),"Wrong runtime prizes: "+row.Item1);
var bins=new int[4];for(int i=0;i<10000;i++)bins[DragonBreeder.Lobby.LocalLottery.Rank((i+.5)/10000d)-1]++;
Check(bins.SequenceEqual(new[]{100,500,3000,6400}),"Probability allocation is not 1/5/30/64 percent");
shop.Open();var message=shop.screen.transform.Find("Message/MessageText").GetComponent<TMPro.TMP_Text>();
Check(message.text=="두근두근! 대박의 기운이 느껴져요!","Chest greeting wrong");
foreach(var category in new[]{DragonBreeder.Lobby.ShopCategory.Chest,DragonBreeder.Lobby.ShopCategory.Lottery,DragonBreeder.Lobby.ShopCategory.Currency,DragonBreeder.Lobby.ShopCategory.Special}){
 shop.SelectCategory(category);Check(!shop.infoRow.activeSelf&&!shop.infoButton.gameObject.activeSelf,"Probability button reappeared");
}
shop.SelectCategory(DragonBreeder.Lobby.ShopCategory.Lottery);
Check(message.text=="두근두근! 대박의 기운이 느껴져요!","Lottery greeting wrong");
shop.infoButton.onClick.Invoke();Check(!UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.OperationDialog>(FindObjectsInactive.Include,FindObjectsSortMode.None).Any(d=>d.gameObject.activeInHierarchy),"Removed info action opened detail dialog");
shop.Refresh();Check(message.text=="두근두근! 대박의 기운이 느껴져요!","Refresh overwrote greeting");
System.IO.Directory.CreateDirectory("Docs/ShopMenu/20261107_BalanceProbability");
System.IO.File.WriteAllText("Docs/ShopMenu/20261107_BalanceProbability/ui-validation.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=true,checks}));
return new{passed=true,checks};
