#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using DragonBreeder.Lobby;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DragonBreeder.Testing
{
    // Editor-only, disposable economy. This class never calls PlayFab or a store/ad SDK.
    public sealed class OfflineUiSession : MonoBehaviour
    {
        public const string EnabledKey = "DragonBreeder.OfflineUiTest.Requested";
        public static bool Enabled => UnityEditor.SessionState.GetBool(EnabledKey, false);
        public static OfflineUiSession Instance { get; private set; }
        public static string ForgePriceJson
        {
            get {
                var rules = new JObject();
                foreach (string grade in Grades) {
                    if (!EquipmentEnhancementPrices.TryGet(grade, out int basis, out int increase)) throw new InvalidOperationException("Missing CSV enhancement prices.");
                    rules[grade] = new JObject { ["base"] = basis, ["perLevel"] = increase };
                }
                return new JObject { ["schemaVersion"] = 1, ["enhancementGold"] = rules }.ToString();
            }
        }
        private static int EnhancementCost(string grade, int level)
        {
            if (!EquipmentEnhancementPrices.TryGet(grade, out int basis, out int increase)) throw new InvalidOperationException("Missing CSV enhancement prices.");
            return checked(basis + level * increase);
        }

        public static readonly string[] Grades = { "D", "C", "B", "A", "S" };
        public static readonly string[] Species = { "fire", "ice", "thunder", "gold", "wind", "water", "earth", "dark", "silver", "fog", "time" };
        public string Account { get; private set; }
        public int Gold { get; private set; } = 3000000;
        public int Ruby { get; private set; } = 100000;
        public int Revision { get; private set; }
        public bool Succeed { get; private set; } = true;
        public bool CancelAds { get; private set; }
        public float ResponseDelay = 1.5f;
        public int CommandCount { get; private set; }
        public double AdvancedSeconds { get; private set; }
        public int ChestElevenTickets { get; private set; }
        public double TestUtcSeconds => (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds + AdvancedSeconds;
        public void AddChestElevenTickets(int count) { ChestElevenTickets = checked(ChestElevenTickets + count); }
        public string LastAction { get; private set; } = "테스트 데이터 준비 완료";
        public event Action Changed;
        public readonly List<DragonBreederEquipment> Equipment = new List<DragonBreederEquipment>();
        public readonly List<DragonBreederDragon> Dragons = new List<DragonBreederDragon>();
        public readonly List<TestNestJob> Jobs = new List<TestNestJob>();
        public DragonBreederResources Resources { get; private set; }
        public DragonBreederLoadout Loadout { get; private set; }
        public DragonBreederQuest Quest { get; private set; }
        public DragonBreederCharacters Characters { get; private set; }
        public DragonBreederProfile Profile { get; private set; }
        public DragonBreederProgress Progress { get; private set; }
        public DragonBreederCodexRewards CodexRewards { get; } = new DragonBreederCodexRewards();
        public ResearchCatalog ResearchCatalog { get; private set; }
        public readonly Dictionary<string, int> ResearchLevels = new Dictionary<string, int>();
        public CharacterUiIconCatalog Icons { get; private set; }
        private double questTickSeconds;
        public sealed class TestNestJob { public int slot; public string id = Guid.NewGuid().ToString("N"), label, species, grade; public string[] skillIds; public bool succeeded = true; public double remaining = 60; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() { Instance = null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartSession()
        {
            if (!Enabled || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Lobby_Scene") return;
            new GameObject("Offline UI Test Session (Play Mode only)").AddComponent<OfflineUiSession>();
        }
        void Awake()
        {
            Instance = this; Account = "offline-ui-" + Guid.NewGuid().ToString("N");
            var canvas = FindFirstObjectByType<ForgeScreenController>();
            if (canvas == null) throw new InvalidOperationException("Loaded Lobby UI required");
            Icons = canvas.icons; ResearchCatalog = canvas.GetComponent<ResearchScreenController>().catalog;
            Seed();
            foreach (var p in canvas.screen.GetComponentsInChildren<ForgeEnchantPanel>(true)) p.operations = p.gameObject.AddComponent<OfflineEnchantOperations>();
            foreach (var p in canvas.screen.GetComponentsInChildren<ForgeUpgradePanel>(true)) p.operations = p.gameObject.AddComponent<OfflineUpgradeOperations>();
            foreach (var p in canvas.screen.GetComponentsInChildren<ForgeSellPanel>(true)) p.operations = p.gameObject.AddComponent<OfflineSellOperations>();
            canvas.gameObject.AddComponent<OfflineNestOperations>(); canvas.gameObject.AddComponent<OfflineResearchOperations>();
            canvas.gameObject.AddComponent<OfflineQuestOperations>(); canvas.gameObject.AddComponent<OfflineShopOperations>();
            var records = Result().changes.ToDictionary(c => c.key, c => new PlayFab.ClientModels.UserDataRecord { Value = c.json });
            DragonBreederPlayerDataService.Instance.InitializeOfflineTest(Account, records, Gold, Ruby);
            DragonBreederStartupGate.Hide();
        }
        void Seed()
        {
            Profile = new DragonBreederProfile { schemaVersion = 1, activeClassId = "warrior", createdAtUtc = DateTime.UtcNow.ToString("o") };
            Loadout = new DragonBreederLoadout { schemaVersion = 1, entries = new[] { "warrior", "archer", "wizard", "priest" }.Select(c => new DragonBreederLoadoutEntry { classId = c, equipmentIds = new string[8], dragonIds = new string[3] }).ToArray() };
            foreach (var row in System.IO.File.ReadAllLines("Data/Equipment_Master.csv").Skip(1).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Split(',')))
                for (int n = 0; n < 4; n++) Equipment.Add(new DragonBreederEquipment { instanceId = "test-e-" + Equipment.Count, itemType = row[5], equipmentSlot = row[4], grade = row[2], enhancementLevel = "0", locked = n == 3,
                    options = new[] { new DragonBreederEquipmentOption { id = row[8], value = "1" } } });
            for (int species = 0; species < 7; species++) foreach (string grade in Grades) for (int copy = 0; copy < 3; copy++)
                Dragons.Add(new DragonBreederDragon { instanceId = "test-d-" + Dragons.Count, speciesId = Species[species], grade = grade,
                    level = (grade == "D" ? 5 : copy == 0 ? 5 : copy == 1 ? 35 : 75).ToString(), investedGold = "100", locked = copy == 2 && grade == "S",
                    skillIds = grade == "S" ? Species.Select(s => (s == "thunder" ? "LIGHTNING" : s.ToUpperInvariant()) + "_BASIC").ToArray() : new[] { Species[species].ToUpperInvariant() + "_BASIC" } });
            Resources = new DragonBreederResources { schemaVersion = 1,
                eggs = Grades.Select(g => new DragonBreederResourceStack { grade = g, quantity = 20 }).ToArray(),
                minerals = Grades.Select(g => new DragonBreederResourceStack { grade = g, quantity = 200 }).ToArray(),
                scrollFragments = ResearchCatalog.entries.Select(d => new DragonBreederResourceStack { grade = d.grade, resourceId = d.id, quantity = 500 }).ToArray() };
            foreach (var entry in ResearchCatalog.entries) ResearchLevels[entry.id] = 1;
            Quest = new DragonBreederQuest { schemaVersion = 2, slots = Enumerable.Range(0, 6).Select(i => new DragonBreederQuestSlot { index = i, unlocked = i < 2, unlockCost = QuestRules.UnlockCost(i),
                dragonId = i < 2 ? Dragons[i * 15].instanceId : null, accruedGold = i < 2 ? (i + 1) * 1000 : 0, productionSeconds = i < 2 ? 3600 : 0 }).ToArray() };
            foreach (var slot in Quest.slots) slot.hourlyGold = QuestRules.HourlyGold(Dragons.FirstOrDefault(d => d.instanceId == slot.dragonId));
            Characters = new DragonBreederCharacters { schemaVersion = 1, entries = Loadout.entries.Select(c => new DragonBreederCharacter {classId = c.classId, attackMasteryLevel = "1", hpMasteryLevel = "1"}).ToArray() };
            Progress = new DragonBreederProgress { schemaVersion = 1, unlockedRegionId = "D", codex = Array.Empty<string>(), research = Array.Empty<string>(), pity = Array.Empty<DragonBreederPity>() };
        }
        public bool TrainCharacter(string classId, bool attack)
        {
            var row = Characters.entries.FirstOrDefault(c => c.classId == classId);
            if (row == null || !CharacterTrainingRules.TryQuote(attack, attack ? row.attackMasteryLevel : row.hpMasteryLevel, out var quote) || !Spend(quote.cost)) return false;
            if (attack) row.attackMasteryLevel = (quote.level + 1).ToString();
            else row.hpMasteryLevel = (quote.level + 1).ToString();
            Publish("Character training fixture");
            return true;
        }
        public int Rank(string grade) => Array.IndexOf(Grades, grade);
        public bool Spend(long gold, long ruby = 0)
        { if (gold < 0 || ruby < 0 || gold > Gold || ruby > Ruby) return false; Gold -= (int)gold; Ruby -= (int)ruby; return true; }
        public void AddFunds(long gold, long ruby = 0)
        { Gold = (int)Math.Min(int.MaxValue, (long)Gold + gold); Ruby = (int)Math.Min(int.MaxValue, (long)Ruby + ruby); }
        public void SetFunds(int gold, int ruby) { Gold = Math.Max(0, gold); Ruby = Math.Max(0, ruby); Publish("테스트 재화 변경"); }
        public void SetScenario(bool success, bool cancelAds) { Succeed = success; CancelAds = cancelAds; Publish("테스트 시나리오 변경"); }
        public void Publish(string action)
        {
            LastAction = action; Revision++; Quest.revision = "offline-" + Revision;
            DragonBreederPlayerDataService.Instance.ApplyOfflineTest(Result()); Changed?.Invoke();
        }
        public DragonBreederCommandResult Result()
        {
            // Editor-only provider: emulate the server receipt, never PlayerPrefs.
            var paid = new HashSet<string>(CodexRewards.paidAdultForms);
            var adult = (Progress.codex ?? Array.Empty<string>()).Select(DragonCodexHistory.NormalizeRecord)
                .Concat(Dragons.Where(d => int.TryParse(d.level, out int level) && level <= NestGrowthRules.LevelCap(d.grade)).Select(DragonCodexHistory.FormId))
                .Where(id => id != null && int.Parse(id.Substring(4)) % 3 == 0).Distinct().Where(id => !paid.Contains(id)).ToArray();
            int codexRuby = adult.Length * 5;
            if (Ruby > int.MaxValue - codexRuby) { adult = Array.Empty<string>(); codexRuby = 0; }
            Ruby += codexRuby;
            CodexRewards.paidAdultForms = paid.Concat(adult).Distinct().OrderBy(id => id).ToArray();
            Quest.revision = "offline-" + Revision;
            var changes = new List<DragonBreederDataChange>();
            Action<string, object> doc = (key, value) => changes.Add(new DragonBreederDataChange { key = key, json = JsonUtility.ToJson(value) });
            doc(DragonBreederDataKeys.Profile, Profile); doc(DragonBreederDataKeys.Loadout, Loadout);
            Characters.entries = Loadout.entries.Select(c => Characters.entries.FirstOrDefault(row => row.classId == c.classId) ?? new DragonBreederCharacter {classId = c.classId, attackMasteryLevel = "0", hpMasteryLevel = "0"}).ToArray();
            doc(DragonBreederDataKeys.Characters, Characters);
            doc("DB_Equipment_offline", new DragonBreederEquipmentPage { schemaVersion = 1, items = Equipment.ToArray() });
            doc("DB_Dragons_offline", new DragonBreederDragonPage { schemaVersion = 1, items = Dragons.ToArray() });
            doc(DragonBreederDataKeys.Resources, Resources); doc(DragonBreederDataKeys.Quest, Quest); doc(DragonBreederDataKeys.Progress, Progress);
            doc(DragonBreederDataKeys.CodexRewards, CodexRewards);
            return new DragonBreederCommandResult { ok = true, code = "OFFLINE_TEST", message = "처리가 완료되었습니다.", codexRewardRuby = codexRuby, codexRewardForms = adult, changes = changes.ToArray(), balances = new[] {
                new DragonBreederBalanceChange { code = "GD", value = Gold }, new DragonBreederBalanceChange { code = "RB", value = Ruby } } };
        }
        public DragonBreederCommandResult Command(string name, object parameters)
        {
            CommandCount++; var p = JObject.FromObject(parameters); var item = Equipment.FirstOrDefault(e => e.instanceId == (string)p["instanceId"]);
            var result = new DragonBreederCommandResult { code = "OFFLINE_UNSUPPORTED", message = "테스트 모드에서 지원하지 않는 작업입니다." };
            if (name == "DB_SetEquipmentLocked" && item != null) item.locked = (bool)p["locked"];
            else if (name == "DB_UnlockCharacter")
            {
                string id = (string)p["classId"];
                if (!new[] { "warrior", "archer", "wizard", "priest" }.Contains(id)) return new DragonBreederCommandResult { code = "INVALID_CLASS" };
                if (!Loadout.entries.Any(e => e.classId == id)) {
                    if (!Spend(CharacterUnlockRules.GoldCost)) return new DragonBreederCommandResult { code = "INSUFFICIENT_CURRENCY", message = "골드가 부족합니다." };
                    Loadout.entries = Loadout.entries.Concat(new[] { new DragonBreederLoadoutEntry {
                        classId = id, equipmentIds = new string[8], dragonIds = new string[3] } }).ToArray();
                }
            }
            else if (name == "DB_SaveCharacterState") {
                var documents = p["documents"] as JArray;
                string profile = documents == null ? (string)p["profileJson"] : (string)documents.Single(d => (string)d["key"] == DragonBreederDataKeys.Profile)["json"];
                string loadout = documents == null ? (string)p["loadoutJson"] : (string)documents.Single(d => (string)d["key"] == DragonBreederDataKeys.Loadout)["json"];
                Profile = JsonUtility.FromJson<DragonBreederProfile>(profile);
                Loadout = JsonUtility.FromJson<DragonBreederLoadout>(loadout);
            }
            else if (name == "DB_SetActiveClass" && Loadout.entries.Any(e => e.classId == (string)p["classId"])) Profile.activeClassId = (string)p["classId"];
            else if (name == "DB_SetLoadoutSlot" || name == "DB_SetLoadoutSlots")
            {
                var active = Loadout.entries.Single(e => e.classId == Profile.activeClassId);
                var changes = name == "DB_SetLoadoutSlots" ? p["changes"].Children() : new[] { p }.Cast<JToken>();
                foreach (var change in changes) { var slots = (string)change["kind"] == "equipment" ? active.equipmentIds : active.dragonIds; int index = (int)change["slotIndex"]; if (index < 0 || index >= slots.Length) return result; slots[index] = (string)change["instanceId"]; }
            }
            else if ((name == "DB_EnhanceEquipmentSingle" || name == "DB_EnhanceEquipmentChunk") && item != null && !item.locked)
            {
                int attempts = name.EndsWith("Single", StringComparison.Ordinal) ? 1 : Math.Min(500, (int)p["maxAttempts"]);
                int attempted = 0, succeeded = 0;
                var rows = new List<BatchAttemptResult>();
                for (int i = 0; i < attempts; i++)
                {
                    int level = int.Parse(item.enhancementLevel), rank = Rank(item.grade); int[] caps = { 10, 20, 30, 50, int.MaxValue };
                    int[] optionCaps = { 20, 40, 60, 100, int.MaxValue };
                    var numericOptions = (item.options ?? Array.Empty<DragonBreederEquipmentOption>())
                        .Where(o => o != null && int.TryParse(o.value, out _)).ToArray();
                    if (rank >= 0 && rank < 4 && numericOptions.Length > 0 && numericOptions.All(o => int.Parse(o.value) >= optionCaps[rank])) break;
                    var mineral = Resources.minerals.FirstOrDefault(m => m.grade == item.grade && m.quantity > 0);
                    if (rank < 0 || level >= caps[rank] || mineral == null || !Spend(EnhancementCost(item.grade, level))) break;
                    mineral.quantity--; attempted++;
                    if (Succeed)
                    {
                        item.enhancementLevel = (level + 1).ToString(); succeeded++;
                        foreach (var option in numericOptions)
                            option.value = Math.Min(optionCaps[rank], (long)int.Parse(option.value) + rank + 1).ToString();
                    }
                    rows.Add(new BatchAttemptResult { attempt = attempted, succeeded = Succeed, beforeLevel = level,
                        afterLevel = int.Parse(item.enhancementLevel), goldSpent = EnhancementCost(item.grade, level), materialSpent = 1 });
                }
                Revision++; result = Result(); result.attempted = attempted; result.succeeded = succeeded; result.attemptResults = rows.ToArray(); result.stoppedBy = "CHUNK_LIMIT"; LastAction = "장비 강화 테스트 " + attempted + "회"; return result;
            }
            else return result;
            Revision++; LastAction = name; return Result();
        }
        public void Respond(Action response)
        {
            response = CurrencyFlow.Preserve(response);
            if (ResponseDelay <= 0) { response(); return; }
            StartCoroutine(DelayedResponse(response, ResponseDelay));
        }
        System.Collections.IEnumerator DelayedResponse(Action response, float delay)
        { yield return new WaitForSecondsRealtime(delay); response(); }
        private void Update()
        {
            if (!Enabled || Quest?.slots == null) return;
            questTickSeconds += Time.unscaledDeltaTime;
            if (questTickSeconds < 1) return;
            double elapsed = questTickSeconds;
            questTickSeconds = 0;
            bool changed = AccrueQuest(elapsed);
            foreach (var job in Jobs.Where(j => j.label == "부화" && j.remaining > 0))
            { job.remaining = Math.Max(0, job.remaining - elapsed); changed = true; }
            if (changed) Publish("퀘스트·부화 실시간 진행");
        }
        private bool AccrueQuest(double seconds)
        {
            bool changed = false;
            foreach (var slot in Quest.slots.Where(s => s.unlocked && !string.IsNullOrEmpty(s.dragonId)))
            {
                double elapsed = Math.Min(seconds, Math.Max(0, QuestRules.MaxSeconds - slot.productionSeconds));
                if (elapsed <= 0) continue;
                // Carry fractional gold through production time, including slow D-grade production.
                long before = (long)Math.Floor(slot.hourlyGold * slot.productionSeconds / 3600d);
                slot.productionSeconds += elapsed;
                slot.accruedGold += (long)Math.Floor(slot.hourlyGold * slot.productionSeconds / 3600d) - before;
                changed = true;
            }
            return changed;
        }
        public void AdvanceTime(double seconds)
        {
            if (seconds <= 0) return;
            AdvancedSeconds += seconds;
            AccrueQuest(seconds);
            foreach (var job in Jobs) job.remaining = Math.Max(0, job.remaining - seconds);
            Publish("테스트 시간 +" + seconds + "초");
        }
        public void AddDragon(string species, string grade)
        { Dragons.Add(new DragonBreederDragon { instanceId = "test-new-" + Guid.NewGuid().ToString("N"), speciesId = species, grade = grade, level = "1", investedGold = "0", skillIds = new[] { species.ToUpperInvariant() + "_BASIC" } }); }
        public bool Protected(DragonBreederEquipment item) => item == null || item.locked || Loadout.entries.Any(l => l.equipmentIds.Contains(item.instanceId));
        public bool Protected(DragonBreederDragon item) => item == null || item.locked || Loadout.entries.Any(l => l.dragonIds.Contains(item.instanceId)) || Quest.slots.Any(s => s.dragonId == item.instanceId);
        public void RefillMaterials() { foreach (var s in Resources.eggs.Concat(Resources.minerals).Concat(Resources.scrollFragments)) s.quantity = Math.Max(s.quantity, 500); Publish("테스트 재료 보충"); }
        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
#endif
