if (UnityEditor.EditorApplication.isPlaying) throw new System.Exception("Edit Mode only");
int checks = 0;
void Check(bool value, string message) { checks++; if (!value) throw new System.Exception(message); }
void Rejected(System.Action action, string message) {
    bool rejected = false;
    try { action(); } catch (System.IO.InvalidDataException) { rejected = true; }
    Check(rejected, message);
}
var payload = new {
    requestId = "shop_checkpoint_0001", expectedGold = 100000, gold = 99500, characterTrainingGold = 0,
    documents = new[] { new { key = "DB_LocalLottery_v1", before = (string)null, json = "{\"schemaVersion\":2,\"pendingResult\":{\"transactionId\":\"same-draw\",\"lotteryGold\":400}}" } }
};
var text = DragonBreeder.Backend.ShopLocalCheckpointStore.Encode("test-player", "test-title", false, payload);
var root = DragonBreeder.Backend.ShopLocalCheckpointStore.Decode(text, "test-player", "test-title");
Check((string)root["payload"]["requestId"] == payload.requestId, "Request ID changed");
var plain = DragonBreeder.Backend.ShopLocalCheckpointStore.ToParameters(root["payload"]);
Check(plain is System.Collections.Generic.Dictionary<string, object>, "Replay parameters are serializer-specific JSON tokens");
Check(Newtonsoft.Json.Linq.JToken.DeepEquals(Newtonsoft.Json.Linq.JToken.FromObject(plain), root["payload"]), "Replay payload changed");
Rejected(() => DragonBreeder.Backend.ShopLocalCheckpointStore.Decode(text, "other-player", "test-title"), "Account mismatch accepted");
Rejected(() => DragonBreeder.Backend.ShopLocalCheckpointStore.Decode(text, "test-player", "other-title"), "Title mismatch accepted");
Rejected(() => DragonBreeder.Backend.ShopLocalCheckpointStore.Decode(text.Replace("99500", "99999"), "test-player", "test-title"), "Corruption accepted");
Rejected(() => DragonBreeder.Backend.ShopLocalCheckpointStore.Encode("test-player", "test-title", false, new {
    requestId = "shop_checkpoint_0002", expectedGold = 0, gold = -1, characterTrainingGold = 0, payload.documents
}), "Negative wallet accepted");
Rejected(() => DragonBreeder.Backend.ShopLocalCheckpointStore.Encode("test-player", "test-title", false, new {
    requestId = "shop_checkpoint_0002", expectedGold = 0, gold = 0, characterTrainingGold = 0,
    documents = new[] { new { key = "DB_ShopAccount_v1", before = (string)null, json = "{}" } }
}), "Server-owned entitlement document accepted");
var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dragonbreeder-shop-checkpoint-" + System.Guid.NewGuid().ToString("N") + ".json");
try {
    DragonBreeder.Backend.ShopLocalCheckpointStore.WriteAtomic(path, text);
    Check(System.IO.File.ReadAllText(path) == text, "Initial checkpoint write changed payload");
    var next = DragonBreeder.Backend.ShopLocalCheckpointStore.Encode("test-player", "test-title", false, new {
        requestId = "shop_checkpoint_0002", expectedGold = 100000, gold = 99900, characterTrainingGold = 0, payload.documents
    });
    DragonBreeder.Backend.ShopLocalCheckpointStore.WriteAtomic(path, next);
    Check((string)DragonBreeder.Backend.ShopLocalCheckpointStore.Decode(System.IO.File.ReadAllText(path), "test-player", "test-title")["payload"]["requestId"] == "shop_checkpoint_0002", "Atomic replacement retained old snapshot");
    Check(!System.IO.File.Exists(path + ".tmp"), "Temporary checkpoint was not moved");
} finally {
    if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
    if (System.IO.File.Exists(path + ".tmp")) System.IO.File.Delete(path + ".tmp");
}
var report = new { passed = true, checks };
System.IO.File.WriteAllText("Docs/ShopMenu/20261110_ActionSync/checkpoint-validation.json", Newtonsoft.Json.JsonConvert.SerializeObject(report));
return report;
