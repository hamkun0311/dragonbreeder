using System;
using System.IO;
using System.Text;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using DragonBreeder.Lobby;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DragonBreeder.Editor
{
    [InitializeOnLoad]
    public sealed class ShopItemBuildData : IPreprocessBuildWithReport
    {
        public const string Target = "Assets/_DragonBreeder/Resources/Data/ShopItem.csv";
        public const string ServerTarget = "Backend/PlayFab/shop-items.generated.json";
        public const string DeployTarget = "Backend/PlayFab/dragonbreeder.deploy.js";
        private static double nextCheck;
        private static string lastAttempt;
        public int callbackOrder => 0;
        static ShopItemBuildData() { EditorApplication.delayCall += Check; EditorApplication.update += Check; }
        public void OnPreprocessBuild(BuildReport report) { if (!Sync(out string error)) throw new BuildFailedException(error); }
        private static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.timeSinceStartup < nextCheck) return;
            nextCheck = EditorApplication.timeSinceStartup + 2;
            try
            {
                string csv = File.Exists(ShopItemTable.SourcePath) ? File.ReadAllText(ShopItemTable.SourcePath, Encoding.UTF8) : "";
                string signature = csv + Stamp("Data/ShopRewardRules.csv") + Stamp("Data/Equipment_Master.csv") + Stamp("Backend/PlayFab/dragonbreeder.cloud.js") + Stamp("Backend/PlayFab/shop.cloud.js");
                if (lastAttempt == signature && File.Exists(Target) && File.Exists(ServerTarget) && File.Exists(DeployTarget)) return;
                lastAttempt = signature;
                if (!Sync(out string error)) Debug.LogError(error);
            }
            catch (Exception e) { Debug.LogError("ShopItem.csv 생성 실패: " + e.Message); }
        }
        public static bool Sync(out string error)
        {
            if (!ShopItemTable.TryLoad(out var table, out error))
            {
                // Never leave valid-looking old prices in a player build after an invalid CSV edit.
                if (WriteIfChanged(Target, "INVALID_SHOP_ITEM_DATA")) AssetDatabase.ImportAsset(Target);
                WriteIfChanged(ServerTarget, "{\"schemaVersion\":1,\"valid\":false,\"products\":[]}");
                WriteIfChanged(DeployTarget, "throw new Error('INVALID_SHOP_ITEM_DATA');\n");
                return false;
            }
            string csv = File.ReadAllText(ShopItemTable.SourcePath, Encoding.UTF8).TrimStart('\uFEFF');
            bool changed = WriteIfChanged(Target, csv);
            WriteIfChanged(ServerTarget, JsonUtility.ToJson(table, true) + "\n");
            string server = "Backend/PlayFab/dragonbreeder.cloud.js", shop = "Backend/PlayFab/shop.cloud.js";
            if (!File.Exists(server) || !File.Exists(shop)) { error = "상점 서버 소스가 없습니다."; return false; }
            string rewards;
            try { rewards = RewardRules(); }
            catch (Exception e) {
                error = "상점 보상 규칙 생성 실패: " + e.Message;
                WriteIfChanged(DeployTarget, "throw new Error('INVALID_SHOP_REWARD_DATA');\n");
                return false;
            }
            WriteIfChanged(DeployTarget, File.ReadAllText(server, Encoding.UTF8).Replace("\r\n", "\n") +
                "\nvar DB_SHOP_TABLE = " + JsonUtility.ToJson(table) + ";\nvar DB_SHOP_REWARD_RULES = " + rewards + ";\n" + File.ReadAllText(shop, Encoding.UTF8).Replace("\r\n", "\n"));
            if (changed) AssetDatabase.ImportAsset(Target);
            return true;
        }
        private static string RewardRules()
        {
            var rows = ShopItemTable.ReadCsv(File.ReadAllText("Data/ShopRewardRules.csv", Encoding.UTF8));
            if (rows.Count != 6 || string.Join(",", rows[0]) != "grade,initialEquipmentOptionValue,mineralBundleQuantity,scrollFragmentBundleQuantity")
                throw new InvalidDataException("ShopRewardRules.csv 헤더/행 수를 확인해 주세요.");
            var options = new JObject(); string[] grades = { "D", "C", "B", "A", "S" };
            for (int i = 0; i < grades.Length; i++) {
                var row = rows[i + 1];
                if (row.Length != 4 || row[0] != grades[i] || row[1] != "1" || row[2] != "10" || row[3] != "10")
                    throw new InvalidDataException("승인된 상자 보상은 옵션 1%/광석 10개/스크롤 10개입니다.");
                options[grades[i]] = int.Parse(row[1], System.Globalization.CultureInfo.InvariantCulture);
            }
            var equipment = ShopItemTable.ReadCsv(File.ReadAllText("Data/Equipment_Master.csv", Encoding.UTF8));
            int id = Array.IndexOf(equipment[0], "itemId"), name = Array.IndexOf(equipment[0], "itemName"), enabled = Array.IndexOf(equipment[0], "isEnabled");
            if (id < 0 || name < 0 || enabled < 0) throw new InvalidDataException("장비 마스터 헤더가 올바르지 않습니다.");
            var names = new JObject();
            foreach (var row in equipment.Skip(1)) if (string.Equals(row[enabled], "TRUE", StringComparison.OrdinalIgnoreCase)) names[row[id]] = row[name];
            return new JObject { ["initialOptionByGrade"] = options, ["mineralQuantity"] = 10, ["scrollFragmentQuantity"] = 10, ["equipmentNames"] = names }.ToString(Formatting.None);
        }
        private static string Stamp(string path) => File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks.ToString() : "missing";
        private static bool WriteIfChanged(string path, string value)
        {
            if (File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == value) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, value, new UTF8Encoding(false)); return true;
        }
    }
}
