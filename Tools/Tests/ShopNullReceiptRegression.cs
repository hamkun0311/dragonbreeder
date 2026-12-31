// Same wire shape as DB_ShopState/DB_ShopRecover, including explicit JSON nulls.
const string emptyWire = @"{""ok"":true,""shopState"":{""ready"":true,""revision"":""server-revision"",""pendingResult"":null},""shopResult"":null}";
var legacy = JsonUtility.FromJson<DragonBreeder.Backend.DragonBreederCommandResult>(emptyWire);
int checks = 0;
void Check(bool value, string message) { checks++; if (!value) throw new System.Exception(message); }
var parsed = DragonBreeder.Backend.DragonBreederCommandResult.ParseServerJson(emptyWire);
Check(parsed.ok && parsed.shopState.ready && parsed.shopState.revision == "server-revision", "Shop state lost");
Check(parsed.shopState.pendingResult == null, "Explicit null pending receipt became a blocking object");
Check(parsed.shopResult == null, "Acknowledged/no-result recovery became an empty receipt");
Check(parsed.shopQuote == null, "Omitted quote became executable data");
var omitted = DragonBreeder.Backend.DragonBreederCommandResult.ParseServerJson(@"{""ok"":true}");
Check(omitted.shopState == null && omitted.shopResult == null && omitted.growthPlan == null, "Omitted optional results must stay absent");
var pending = new DragonBreeder.Lobby.ShopPurchaseResult { success = true, transactionId = "real-receipt", productId = "lottery_bronze", kind = DragonBreeder.Lobby.ShopResultKind.Lottery, lotteryRank = 2, lotteryGold = 2000 };
var wire = Newtonsoft.Json.JsonConvert.SerializeObject(new { ok = true,
    shopState = new { ready = true, revision = "r", pendingResult = pending }, shopResult = pending,
    balances = new[] { new { code = "GD", value = 3817 } }, changes = new[] { new { key = "DB_Shop_v1", json = "{}" } } });
var actual = DragonBreeder.Backend.DragonBreederCommandResult.ParseServerJson(wire);
Check(actual.shopState.pendingResult.success && actual.shopState.pendingResult.transactionId == "real-receipt", "Genuine unseen receipt discarded");
Check(actual.shopResult.kind == DragonBreeder.Lobby.ShopResultKind.Lottery && actual.shopResult.lotteryGold == 2000, "Lottery outcome changed");
Check(actual.balances[0].value == 3817 && actual.changes[0].key == "DB_Shop_v1", "Currency/document response changed");
Check(actual.shopResult.rewards.Length == 0, "Default reward collection lost");
var quote = DragonBreeder.Backend.DragonBreederCommandResult.ParseServerJson(@"{""ok"":true,""shopQuote"":{""canExecute"":true,""quoteId"":""q"",""currency"":1,""price"":20}}");
Check(quote.shopQuote.canExecute && quote.shopQuote.currency == DragonBreeder.Lobby.ShopCurrency.Ruby && quote.shopQuote.price == 20, "Quote enum/amount broken");
var failure = DragonBreeder.Backend.DragonBreederCommandResult.ParseServerJson(@"{""ok"":false,""code"":""TRANSACTION_PENDING"",""shopState"":null,""shopResult"":null}");
Check(!failure.ok && failure.code == "TRANSACTION_PENDING" && failure.shopState == null && failure.shopResult == null, "Error response changed");
bool invalidRejected = false;
try { DragonBreeder.Backend.DragonBreederCommandResult.ParseServerJson("not-json"); } catch (Newtonsoft.Json.JsonException) { invalidRejected = true; }
Check(invalidRejected, "Malformed server response accepted");
// Ordinary server commands use this same boundary; confirm enhancement arrays and numeric strings.
var batch = DragonBreeder.Backend.DragonBreederCommandResult.ParseServerJson(@"{""ok"":true,""attempted"":1,""succeeded"":1,""attemptResults"":[{""attempt"":1,""beforeLevel"":0,""afterLevel"":1,""succeeded"":true,""goldSpent"":100}],""balances"":[{""code"":""GD"",""value"":2147483647}]}");
Check(batch.attempted == 1 && batch.attemptResults[0].succeeded && batch.balances[0].value == int.MaxValue, "Existing command deserialization regressed");
System.IO.Directory.CreateDirectory("Docs/ShopMenu/20261106_NullReceipt");
System.IO.File.WriteAllText("Docs/ShopMenu/20261106_NullReceipt/parser-validation.json", Newtonsoft.Json.JsonConvert.SerializeObject(new { passed = true, checks, legacyPendingObjectCreated = legacy.shopState.pendingResult != null, legacyResultObjectCreated = legacy.shopResult != null }));
return new { passed = true, checks };
