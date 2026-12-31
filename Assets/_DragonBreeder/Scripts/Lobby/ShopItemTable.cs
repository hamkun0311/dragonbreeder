using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    // CSV owns product rules. ShopCatalog remains the editable artwork assignment asset.
    // These client definitions never authorize a production purchase or reward.
    public static class ShopItemTable
    {
        public const string SourcePath = "Data/ShopItem.csv";
        public const string ResourcePath = "Data/ShopItem";
        private const string Columns = "itemId,category,itemName,priceCurrency,price,rewardType,rewardGold,rewardRuby,drawCount,chestElevenTicketCount,firstPurchaseMultiplier,dailyLimit,accountPurchaseLimit,durationDays,dailyRuby,totalRuby,guaranteedMinGrade,guaranteedMinCount,lotteryGold1,lotteryGold2,lotteryGold3,lotteryGold4,description";
        [Serializable] public sealed class Data
        {
            public int schemaVersion = 1;
            public bool valid = true;
            public string version;
            public ShopProduct[] products;
        }
        public static bool TryLoad(out Data data, out string error)
        {
            try
            {
#if UNITY_EDITOR
                string text = System.IO.File.ReadAllText(SourcePath, Encoding.UTF8);
#else
                string text = Resources.Load<TextAsset>(ResourcePath)?.text;
#endif
                return TryParse(text, out data, out error);
            }
            catch (Exception e) { data = null; error = "ShopItem.csv: " + e.Message; return false; }
        }
        public static bool TryParse(string text, out Data data, out string error)
        {
            data = null; error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(text)) throw new FormatException("상품 데이터가 없습니다.");
                text = text.TrimStart('\uFEFF');
                var rows = ReadCsv(text);
                if (rows.Count < 2) throw new FormatException("상품 행이 없습니다.");
                var header = rows[0];
                if (header.Distinct(StringComparer.Ordinal).Count() != header.Length) throw new FormatException("중복 열 이름입니다.");
                var indexes = header.Select((name, index) => (name, index)).ToDictionary(x => x.name, x => x.index);
                foreach (string name in Columns.Split(',')) if (!indexes.ContainsKey(name)) throw new FormatException("필수 열 누락: " + name);
                var items = new List<ShopProduct>(); var ids = new HashSet<string>(StringComparer.Ordinal);
                for (int rowIndex = 1; rowIndex < rows.Count; rowIndex++)
                {
                    var row = rows[rowIndex];
                    if (row.Length != header.Length) throw new FormatException((rowIndex + 1) + "행 열 개수가 다릅니다.");
                    string Field(string name) => row[indexes[name]].Trim();
                    long Number(string name, long blank = 0)
                    {
                        string value = Field(name); if (value.Length == 0) return blank;
                        if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long number) || number < 0 || number > int.MaxValue)
                            throw new FormatException((rowIndex + 1) + "행 " + name + " 값이 잘못되었습니다.");
                        return number;
                    }
                    T Choice<T>(string name) where T : struct, Enum
                    {
                        string value = Field(name);
                        if (!Enum.TryParse(value, false, out T choice) || !Enum.IsDefined(typeof(T), choice) || choice.ToString() != value)
                            throw new FormatException((rowIndex + 1) + "행 " + name + " 값이 잘못되었습니다.");
                        return choice;
                    }
                    var p = new ShopProduct
                    {
                        id = Field("itemId"), displayName = Field("itemName"), description = row[indexes["description"]],
                        category = Choice<ShopCategory>("category"), priceCurrency = Choice<ShopCurrency>("priceCurrency"),
                        referencePrice = Number("price"), rewardType = Choice<ShopRewardType>("rewardType"),
                        rewardGold = Number("rewardGold"), rewardRuby = Number("rewardRuby"), totalRuby = Number("totalRuby"),
                        drawCount = (int)Number("drawCount"), chestElevenTicketCount = (int)Number("chestElevenTicketCount"),
                        firstPurchaseMultiplier = (int)Number("firstPurchaseMultiplier", 1), dailyLimit = (int)Number("dailyLimit", -1),
                        accountPurchaseLimit = (int)Number("accountPurchaseLimit", -1), durationDays = (int)Number("durationDays"),
                        dailyRuby = (int)Number("dailyRuby"), guaranteedMinGrade = Field("guaranteedMinGrade"),
                        guaranteedMinCount = (int)Number("guaranteedMinCount"),
                        lotteryGold = Enumerable.Range(1, 4).Select(i => Number("lotteryGold" + i)).ToArray()
                    };
                    if (string.IsNullOrEmpty(p.id) || p.id.Any(c => !(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_')) || !ids.Add(p.id) || string.IsNullOrEmpty(p.displayName))
                        throw new FormatException((rowIndex + 1) + "행 상품 ID/이름이 비어 있거나 중복/잘못된 형식입니다.");
                    Validate(p);
                    p.oneTime = p.accountPurchaseLimit == 1;
                    p.rubyPage = p.category == ShopCategory.Currency && p.rewardRuby > 0;
                    p.referenceCashPrice = p.priceCurrency == ShopCurrency.Cash ? "₩" + p.referencePrice.ToString("N0", CultureInfo.InvariantCulture) : "";
                    items.Add(p);
                }
                using (var hash = SHA256.Create()) data = new Data { version = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n")))).Replace("-", "").ToLowerInvariant(), products = items.ToArray() };
                return true;
            }
            catch (Exception e) { error = "ShopItem.csv: " + e.Message; return false; }
        }
        private static void Validate(ShopProduct p)
        {
            void Require(bool valid, string reason) { if (!valid) throw new FormatException(p.id + ": " + reason); }
            Require(p.firstPurchaseMultiplier >= 1, "첫 구매 배율은 1 이상이어야 합니다.");
            Require(p.firstPurchaseMultiplier == 1 || p.priceCurrency == ShopCurrency.Cash && p.rewardType == ShopRewardType.Currency, "첫 구매 배율은 현금 재화 상품에만 설정합니다.");
            Require(p.priceCurrency != ShopCurrency.Advertisement || p.referencePrice == 0 && p.dailyLimit >= 0, "광고 상품은 가격 0과 일일 제한이 필요합니다.");
            Require(p.priceCurrency == ShopCurrency.Advertisement || p.referencePrice > 0, "구매 가격은 0보다 커야 합니다.");
            Require(p.category != ShopCategory.Currency || p.rewardType == ShopRewardType.Currency && (p.rewardGold > 0 ^ p.rewardRuby > 0), "재화 상품은 골드/루비 중 한 종류를 지급해야 합니다.");
            Require(p.category != ShopCategory.Chest || p.rewardType == ShopRewardType.Draw, "만물상자 보상 유형이 다릅니다.");
            Require(p.category != ShopCategory.Lottery || p.rewardType == ShopRewardType.Lottery, "복권 보상 유형이 다릅니다.");
            Require(p.rewardType != ShopRewardType.Lottery || p.category == ShopCategory.Lottery && p.lotteryGold.All(x => x > 0), "복권은 네 등수의 지급량이 필요합니다.");
            Require(p.rewardType != ShopRewardType.Draw || p.category == ShopCategory.Chest && p.drawCount >= 1 && p.drawCount <= 11, "추첨 수는 1~11이어야 합니다.");
            Require(p.rewardType != ShopRewardType.Draw && p.rewardType != ShopRewardType.Lottery || p.rewardGold == 0 && p.rewardRuby == 0 && p.chestElevenTicketCount == 0, "추첨/복권의 지급량은 전용 열로 설정합니다.");
            Require(p.rewardType == ShopRewardType.Draw || p.drawCount == 0, "추첨 외 상품에 drawCount를 설정할 수 없습니다. 이용권은 별도 열을 사용하세요.");
            Require(p.guaranteedMinCount <= p.drawCount && (p.guaranteedMinCount == 0 ? p.guaranteedMinGrade == "" : new[] { "D", "C", "B", "A", "S" }.Contains(p.guaranteedMinGrade)), "최소 등급 보장 설정이 잘못되었습니다.");
            Require(p.rewardType != ShopRewardType.Pass || p.durationDays > 0 && p.dailyRuby > 0, "패스 기간과 일별 루비가 필요합니다.");
            Require(p.rewardType == ShopRewardType.Pass || p.dailyRuby == 0 && p.durationDays == 0, "패스 외 상품에 일별 지급/기간을 설정할 수 없습니다.");
            Require(p.chestElevenTicketCount == 0 || p.rewardType == ShopRewardType.Package, "이용권은 패키지 보상으로 설정합니다.");
            Require(p.rewardType != ShopRewardType.Currency || p.rewardGold > 0 ^ p.rewardRuby > 0, "재화 보상은 한 종류를 지급해야 합니다.");
            Require(p.rewardRuby + (long)p.durationDays * p.dailyRuby == p.totalRuby, "즉시/일별 루비와 총 루비가 일치하지 않습니다.");
            Require(p.rewardGold * p.firstPurchaseMultiplier <= int.MaxValue && p.rewardRuby * p.firstPurchaseMultiplier <= int.MaxValue, "보상 배율이 재화 상한을 초과합니다.");
        }
        public static List<string[]> ReadCsv(string text)
        {
            var rows = new List<string[]>(); var cells = new List<string>(); var cell = new StringBuilder();
            bool quoted = false, closed = false;
            void EndCell() { cells.Add(cell.ToString()); cell.Clear(); closed = false; }
            void EndRow() { EndCell(); if (cells.Any(c => c.Length > 0)) rows.Add(cells.ToArray()); cells.Clear(); }
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; } else { quoted = false; closed = true; } }
                    else cell.Append(c);
                }
                else if (c == ',') EndCell();
                else if (c == '\r' || c == '\n') { if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++; EndRow(); }
                else if (closed) throw new FormatException("따옴표 뒤에 구분자가 필요합니다.");
                else if (c == '"') { if (cell.Length != 0) throw new FormatException("잘못된 따옴표입니다."); quoted = true; }
                else cell.Append(c);
            }
            if (quoted) throw new FormatException("닫히지 않은 따옴표입니다.");
            if (cell.Length > 0 || cells.Count > 0 || closed) EndRow();
            return rows;
        }
        public static ShopCatalog CreateRuntimeCatalog(ShopCatalog artwork, out string error)
        {
            var result = ScriptableObject.CreateInstance<ShopCatalog>(); result.name = "ShopItem CSV (runtime)"; result.hideFlags = HideFlags.DontSave;
            if (!TryLoad(out var table, out error)) return result;
            foreach (var p in table.products)
            {
                var original = artwork?.products?.FirstOrDefault(x => x.id == p.id);
                p.icon = original?.icon ?? artwork?.products?.FirstOrDefault(x => x.category == p.category && (p.category != ShopCategory.Currency || x.rubyPage == p.rubyPage))?.icon;
            }
            result.products = table.products; return result;
        }
    }
}
