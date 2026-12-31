using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DragonBreeder.Backend;
using Newtonsoft.Json.Linq;
using PlayFab;
using UnityEditor;
using UnityEngine;

namespace DragonBreeder.Editor
{
    public sealed class DeveloperInventoryWindow : EditorWindow
    {
        [Serializable] private sealed class PendingGrant
        {
            public string accountId, titleId;
            public DeveloperInventoryRequest request;
        }
        private static readonly string[] KindIds = { "equipment", "dragon", "egg", "mineral", "fragment" };
        private static readonly string[] KindNames = { "장비", "드래곤", "순정 알", "광물", "연구 조각" };
        private static readonly string[] Grades = { "D", "C", "B", "A", "S" };
        private static readonly int[] OptionCaps = { 20, 40, 60, 100, int.MaxValue }, OptionSlots = { 2, 3, 4, 6, 8 };
        private static readonly int[] EnhanceCaps = { 10, 20, 30, 50, int.MaxValue }, DragonCaps = { 15, 30, 50, 70, 100 }, SkillCaps = { 2, 4, 6, 8, 11 };
        private const string PlayFabPendingPath = "UserSettings/DragonBreederDeveloperInventory.pending.json";
        private const string DevelopmentPendingPath = "UserSettings/DragonBreederDeveloperInventory.postgres.pending.json";
        private const string CatalogMissingMessage = "개발용 아이템 카탈로그를 먼저 생성하세요.";
        private static string ActivePendingPath => PlayFabLoginService.IsUsingDevelopmentApi ? DevelopmentPendingPath : PlayFabPendingPath;
        [SerializeField] private List<DeveloperInventoryEntry> entries = new List<DeveloperInventoryEntry>();
        [SerializeField] private int kind, grade, itemIndex, quantity = 1, level = 1, enhancement, optionValue = 1, optionCount = 1, skillCount = 1, investedGold;
        [SerializeField] private bool locked;
        [SerializeField] private string status;
        private JObject catalog;
        private readonly Dictionary<string, string> names = new Dictionary<string, string>();
        private PendingGrant pending;
        private string pendingPath;
        private bool sending, rejected;
        private string pendingError;
        private Vector2 scroll;

        [MenuItem("DragonBreeder/테스트/실제 PlayerData 아이템 추가")]
        public static void ShowWindow()
        {
            var window = GetWindow<DeveloperInventoryWindow>("실제 인벤토리 테스트");
            window.minSize = new Vector2(460, 540); window.Show();
        }
        private void OnEnable() { LoadCatalog(); LoadPending(); }
        private void OnInspectorUpdate() { Repaint(); }
        private void LoadCatalog()
        {
            try
            {
                string source = File.ReadAllText("Backend/PlayFab/dragonbreeder.cloud.js");
                var match = Regex.Match(source, @"^var DB_DEVELOPER_CATALOG = ([^\r\n]+);\r?$", RegexOptions.Multiline);
                if (!match.Success) throw new InvalidOperationException(CatalogMissingMessage);
                catalog = JObject.Parse(match.Groups[1].Value);
                if (!(catalog["equipment"] is JObject) || !(catalog["dragons"] is JObject) || !(catalog["fragments"] is JObject))
                    throw new InvalidDataException("개발용 아이템 카탈로그 형식을 확인하세요.");
                names.Clear();
                foreach (var line in File.ReadAllLines("Data/Equipment_Master.csv").Skip(1)) {
                    var fields = line.Split(','); if (fields.Length > 3) names[fields[0]] = fields[3];
                }
                foreach (var line in File.ReadAllLines("Data/Dragon_Master.csv").Skip(1)) {
                    var fields = line.Split(','); if (fields.Length > 5 && fields[3] == "baby") names[fields[1]] = fields[5] + " (" + fields[2] + ")";
                }
                var research = AssetDatabase.LoadAssetAtPath<DragonBreeder.Lobby.ResearchCatalog>("Assets/_DragonBreeder/Prefabs/Laboratory/ResearchCatalog.asset");
                if (research != null) foreach (var entry in research.entries) names[entry.id] = entry.displayName;
                if (status == CatalogMissingMessage) status = null;
            }
            catch (Exception e) { catalog = null; status = e.Message; }
        }
        private void LoadPending()
        {
            pendingPath = ActivePendingPath;
            pending = null; pendingError = null; rejected = false;
            if (!File.Exists(pendingPath)) return;
            try {
                pending = JsonUtility.FromJson<PendingGrant>(File.ReadAllText(pendingPath));
                if (pending?.request?.entries == null || pending.request.entries.Length < 1 || pending.request.entries.Length > 20 || pending.request.entries.Any(e => e == null) ||
                    string.IsNullOrEmpty(pending.request.requestId) || string.IsNullOrEmpty(pending.accountId) || string.IsNullOrEmpty(pending.titleId))
                    throw new InvalidDataException("보류 요청 파일을 읽을 수 없습니다.");
            } catch (Exception e) { pending = null; pendingError = e.Message + "\n" + pendingPath; }
        }
        private string[] Choices()
        {
            if (catalog == null) return Array.Empty<string>();
            var group = catalog[kind == 0 ? "equipment" : kind == 1 ? "dragons" : "fragments"] as JObject;
            if (kind == 2 || kind == 3) return new[] { "" };
            return group.Properties().Where(p => kind == 0 ? (string)p.Value["grade"] == Grades[grade] : kind == 4 ? (string)p.Value == Grades[grade] : true).Select(p => p.Name).ToArray();
        }
        private string Display(string id) => names.TryGetValue(id, out string name) ? name : id;
        private DeveloperInventoryEntry Draft(string id) => new DeveloperInventoryEntry {
            kind = KindIds[kind], itemId = id, grade = Grades[grade], quantity = quantity,
            level = level, enhancementLevel = enhancement, optionValue = optionValue, optionCount = optionCount,
            skillCount = skillCount, investedGold = investedGold, locked = locked
        };
        private void OnGUI()
        {
            if (!sending && pendingPath != ActivePendingPath) LoadPending();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("실제 PlayerData 인벤토리", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("현재 로그인 계정에 아이템을 추가합니다. 기존 아이템과 골드·루비는 유지됩니다. 서버에서 허용된 테스트 계정만 사용할 수 있습니다.", MessageType.Info);
            var service = DragonBreederPlayerDataService.Instance;
            EditorGUILayout.LabelField("계정", service?.Data?.DisplayName ?? "로그인 전");
            EditorGUILayout.SelectableLabel(service?.Data?.PlayFabId ?? "", GUILayout.Height(20));
            string unavailable = service == null ? "일반 Play Mode에서 로비에 로그인하세요." : service.DeveloperInventoryUnavailableReason;
            if (unavailable != null) EditorGUILayout.HelpBox(unavailable, MessageType.Info);
            using (new EditorGUI.DisabledScope(service == null || !Application.isPlaying || DragonBreeder.Testing.OfflineUiSession.Enabled || sending)) {
                if (GUILayout.Button("로컬 변경 데이터 저장")) service.FlushLocalChanges();
            }
            if (pendingError != null) {
                EditorGUILayout.HelpBox(pendingError, MessageType.Error);
            } else if (pending != null) {
                DrawPending(service, unavailable);
            } else {
                using (new EditorGUI.DisabledScope(sending || catalog == null)) {
                    kind = EditorGUILayout.Popup("종류", kind, KindNames);
                    grade = EditorGUILayout.Popup("등급", grade, Grades);
                    var choices = Choices(); itemIndex = Mathf.Clamp(itemIndex, 0, Math.Max(0, choices.Length - 1));
                    if (kind != 2 && kind != 3 && choices.Length > 0) itemIndex = EditorGUILayout.Popup("아이템", itemIndex, choices.Select(id => Display(id) + " / " + id).ToArray());
                    quantity = Mathf.Clamp(EditorGUILayout.IntField("수량", quantity), 1, 500);
                    if (kind == 0) {
                        enhancement = Mathf.Clamp(EditorGUILayout.IntField("강화 단계", enhancement), 0, EnhanceCaps[grade]);
                        optionCount = EditorGUILayout.IntSlider("옵션 수", optionCount, 1, OptionSlots[grade]);
                        optionValue = Mathf.Clamp(EditorGUILayout.IntField("옵션 값 (테스트 지정)", optionValue), 1, OptionCaps[grade]);
                    }
                    if (kind == 1) {
                        level = Mathf.Clamp(EditorGUILayout.IntField("레벨", level), 1, DragonCaps[grade]);
                        skillCount = EditorGUILayout.IntSlider("스킬 수", skillCount, 1, SkillCaps[grade]);
                        investedGold = Mathf.Max(0, EditorGUILayout.IntField("누적 육성 골드 (테스트 지정)", investedGold));
                    }
                    if (kind < 2) locked = EditorGUILayout.Toggle("잠금", locked);
                    using (new EditorGUI.DisabledScope(choices.Length == 0 || entries.Count >= 20)) {
                        if (GUILayout.Button("추가 목록에 담기")) entries.Add(Draft(choices[itemIndex]));
                    }
                    DrawEntries();
                    EditorGUILayout.LabelField("합계", entries.Sum(e => (long)e.quantity).ToString("N0") + "개 / " + entries.Count + "항목");
                    using (new EditorGUI.DisabledScope(unavailable != null || entries.Count == 0 || entries.Sum(e => (long)e.quantity) > 500)) {
                        if (GUILayout.Button("현재 계정의 서버 인벤토리에 추가", GUILayout.Height(34))) StartGrant(service);
                    }
                }
            }
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.None);
            if (GUILayout.Button("카탈로그 새로 읽기")) LoadCatalog();
            EditorGUILayout.EndScrollView();
        }
        private void DrawEntries()
        {
            for (int i = 0; i < entries.Count; i++) {
                var e = entries[i];
                using (new EditorGUILayout.HorizontalScope()) {
                    using (new EditorGUILayout.VerticalScope()) {
                        EditorGUILayout.LabelField(e.grade + " / " + (string.IsNullOrEmpty(e.itemId) ? KindNames[Array.IndexOf(KindIds, e.kind)] : Display(e.itemId)) + " × " + e.quantity);
                        if (e.kind == "equipment") EditorGUILayout.LabelField("+" + e.enhancementLevel + "강 · 옵션 " + e.optionCount + "개 / 값 " + e.optionValue + (e.locked ? " · 잠금" : ""), EditorStyles.miniLabel);
                        if (e.kind == "dragon") EditorGUILayout.LabelField("Lv." + e.level + " · 스킬 " + e.skillCount + "개 · 육성 골드 " + e.investedGold + (e.locked ? " · 잠금" : ""), EditorStyles.miniLabel);
                    }
                    if (GUILayout.Button("제거", GUILayout.Width(48))) { entries.RemoveAt(i); break; }
                }
            }
        }
        private void DrawPending(DragonBreederPlayerDataService service, string unavailable)
        {
            EditorGUILayout.LabelField("보류 요청", pending.request.requestId);
            EditorGUILayout.LabelField("요청 계정", pending.accountId);
            EditorGUILayout.LabelField("요청 수량", pending.request.entries.Sum(e => (long)e.quantity).ToString("N0"));
            bool sameAccount = service?.Data?.PlayFabId == pending.accountId && PlayFabSettings.staticSettings.TitleId == pending.titleId;
            if (!sameAccount) EditorGUILayout.HelpBox("요청을 만든 계정과 타이틀로 로그인해야 재시도할 수 있습니다.", MessageType.Info);
            using (new EditorGUI.DisabledScope(sending || unavailable != null || !sameAccount)) {
                if (GUILayout.Button("같은 요청 ID로 재시도", GUILayout.Height(32))) SendPending(service);
            }
            using (new EditorGUI.DisabledScope(sending || !rejected)) {
                if (GUILayout.Button("거절된 요청을 목록으로 되돌리기")) {
                    try { entries = pending.request.entries.ToList(); DeletePending(); rejected = false; }
                    catch (Exception e) { status = e.Message; }
                }
            }
        }
        private void StartGrant(DragonBreederPlayerDataService service)
        {
            if (File.Exists(pendingPath)) { LoadPending(); return; }
            var request = new DeveloperInventoryRequest { requestId = Guid.NewGuid().ToString("N"), entries = entries.ToArray() };
            var record = new PendingGrant { accountId = service.Data.PlayFabId, titleId = PlayFabSettings.staticSettings.TitleId, request = request };
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(pendingPath));
                using (var stream = new FileStream(pendingPath, FileMode.CreateNew, FileAccess.Write))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(JsonUtility.ToJson(record, true));
                pending = record; rejected = false; SendPending(service);
            } catch (Exception e) { status = e.Message; LoadPending(); }
        }
        private void SendPending(DragonBreederPlayerDataService service)
        {
            if (sending || pending == null || service.DeveloperInventoryUnavailableReason != null ||
                service.Data.PlayFabId != pending.accountId || PlayFabSettings.staticSettings.TitleId != pending.titleId) return;
            sending = true; rejected = false; status = "서버에 아이템을 추가하고 있습니다.";
            string requestId = pending.request.requestId;
            service.GrantDeveloperInventory(pending.request, result => {
                sending = false;
                if (this == null || pending?.request?.requestId != requestId) return;
                if (result?.ok == true) {
                    status = result.reloadRequired ? "이미 처리된 요청입니다. 최신 인벤토리를 불러옵니다." : result.message;
                    try { DeletePending(); entries.Clear(); }
                    catch (Exception e) { status = "서버는 요청을 처리했습니다. 보류 요청 파일은 유지했습니다.\n" + e.Message; }
                } else {
                    status = ErrorText(result?.code) + "\n" + result?.code;
                    rejected = IsDefiniteRejection(result?.code);
                }
                Repaint();
            });
        }
        private void DeletePending()
        {
            var stored = JsonUtility.FromJson<PendingGrant>(File.ReadAllText(pendingPath));
            if (stored?.request?.requestId != pending?.request?.requestId || stored?.accountId != pending?.accountId || stored?.titleId != pending?.titleId)
                throw new InvalidOperationException("보류 요청 파일이 변경되어 유지했습니다.");
            File.Delete(pendingPath); pending = null; pendingError = null;
        }
        private static bool IsDefiniteRejection(string code) => code == "DEVELOPER_GRANT_DISABLED" || code == "DEVELOPER_ACCOUNT_NOT_ALLOWED" ||
            code == "DEVELOPER_GRANT_LIMIT" || code == "DEVELOPER_REQUEST_TOO_LARGE" || code == "PROFILE_MISSING" ||
            code == "INVENTORY_CAPACITY_EXCEEDED" || code == "RESOURCE_QUANTITY_OUT_OF_RANGE" || code == "INVENTORY_DOCUMENT_TOO_LARGE" ||
            code != null && (code.StartsWith("INVALID_DEVELOPER_") || code == "INVALID_REQUEST_ID");
        private static string ErrorText(string code) => code == "DEVELOPER_GRANT_DISABLED" ? "서버의 개발용 아이템 지급 기능을 켜야 합니다." :
            code == "DEVELOPER_ACCOUNT_NOT_ALLOWED" ? "현재 계정 ID를 서버의 테스트 계정 목록에 등록하세요." :
            code == "INVENTORY_CAPACITY_EXCEEDED" ? "장비와 알의 합계가 인벤토리 500칸을 초과합니다." :
            code == "DEVELOPER_GRANT_LIMIT" ? "서버에 설정된 요청당 지급 수량을 초과했습니다." :
            "요청을 완료하지 못했습니다. 처리 여부가 불명확하면 같은 요청 ID로 재시도하세요.";
    }
}
