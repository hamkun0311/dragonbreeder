using System;
using System.Linq;
using DragonBreeder.Lobby;
using DragonBreeder.Testing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonBreeder.Editor
{
    // Controls exist only in the Editor; no authored UI objects or settings are rebuilt.
    [InitializeOnLoad]
    public sealed class OfflineUiTestWindow : EditorWindow
    {
        const string PreviousStartScene = "DragonBreeder.OfflineUiTest.PreviousStartScene";
        Vector2 scroll;
        static OfflineUiTestWindow()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode || !OfflineUiSession.Enabled) return;
                SessionState.SetBool(OfflineUiSession.EnabledKey, false);
                string path = SessionState.GetString(PreviousStartScene, "");
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                SessionState.EraseString(PreviousStartScene);
            };
        }
        [MenuItem("DragonBreeder/테스트/오프라인 UI 테스트")]
        public static void ShowWindow() { var w = GetWindow<OfflineUiTestWindow>("오프라인 UI 테스트"); w.minSize = new Vector2(380, 560); w.Show(); }
        public static void StartTest()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Stop Play Mode and wait for compilation first.");
            var lobby = SceneManager.GetSceneByPath("Assets/Scenes/Lobby_Scene.unity");
            if (lobby.isLoaded && (SceneManager.GetActiveScene() != lobby || SceneManager.sceneCount != 1))
                throw new InvalidOperationException("열려 있는 Lobby_Scene을 활성 씬으로 두고 다른 씬은 닫아 주세요. 현재 씬의 편집 내용은 자동으로 덮어쓰지 않습니다.");
            if (EditorSettings.enterPlayModeOptionsEnabled && (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableSceneReload) != 0)
                throw new InvalidOperationException("이 테스트는 Reload Scene이 필요합니다. Project Settings > Editor > Enter Play Mode에서 Reload Scene을 켜 주세요.");
            SessionState.SetString(PreviousStartScene, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            EditorSceneManager.playModeStartScene = lobby.isLoaded ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Lobby_Scene.unity");
            SessionState.SetBool(OfflineUiSession.EnabledKey, true);
            EditorApplication.EnterPlaymode();
        }
        void OnInspectorUpdate() { Repaint(); }
        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("CloudScript 없이 메뉴 테스트", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Editor 전용 가상 계정입니다. 실제 로그인·결제·광고·CloudScript를 호출하지 않습니다. Play 종료 시 데이터가 사라집니다.", MessageType.Info);
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.LabelField("1. 아래 버튼으로 테스트를 시작합니다.\n2. Game 뷰에서 기존 메뉴를 조작합니다.\n로비가 열려 있으면 현재 배치를 그대로 사용합니다.", GUILayout.Height(62));
                using (new EditorGUI.DisabledScope(EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode))
                    if (GUILayout.Button("오프라인 테스트 시작", GUILayout.Height(40)))
                        try { StartTest(); } catch (Exception e) { EditorUtility.DisplayDialog("오프라인 UI 테스트", e.Message, "확인"); }
                EditorGUILayout.HelpBox("일반 Play 버튼은 기존 서버 연결 모드입니다. 씬과 프리팹을 저장하거나 재생성하지 않습니다.", MessageType.None);
                EditorGUILayout.EndScrollView(); return;
            }
            var s = OfflineUiSession.Instance;
            if (!OfflineUiSession.Enabled || s == null)
            {
                EditorGUILayout.HelpBox("일반 Play Mode이거나 테스트 준비 중입니다. 일반 Play 중에는 오프라인 모드로 바꾸지 않습니다. 종료 후 테스트 시작 버튼을 사용하세요.", MessageType.Warning);
                EditorGUILayout.EndScrollView(); return;
            }
            EditorGUILayout.LabelField("오프라인 테스트 실행 중", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("골드 " + s.Gold.ToString("N0") + "   /   루비 " + s.Ruby.ToString("N0"));
            EditorGUILayout.LabelField("장비 " + s.Equipment.Count + "   /   드래곤 " + s.Dragons.Count);
            EditorGUILayout.LabelField("이동", EditorStyles.boldLabel);
            string[] buttons = { "Forge", "Nest", "Quest", "Research", "Bestiary", "Shop" }; string[] names = { "대장간", "둥지", "퀘스트", "연구소", "도감", "상점" };
            for (int row = 0; row < 2; row++) { EditorGUILayout.BeginHorizontal(); for (int col = 0; col < 3; col++) { int i = row * 3 + col; if (GUILayout.Button(names[i], GUILayout.Height(28))) OpenMenu(buttons[i]); } EditorGUILayout.EndHorizontal(); }
            EditorGUILayout.Space(); EditorGUILayout.LabelField("시나리오", EditorStyles.boldLabel);
            s.ResponseDelay = EditorGUILayout.Slider("모의 응답 지연 (초)", s.ResponseDelay, 0, 10);
            bool success = EditorGUILayout.Popup("강화·융합·구매 결과", s.Succeed ? 0 : 1, new[] { "성공", "실패" }) == 0;
            bool cancelAds = EditorGUILayout.Toggle("광고 취소 시뮬레이션", s.CancelAds);
            if (success != s.Succeed || cancelAds != s.CancelAds) s.SetScenario(success, cancelAds);
            var shop = FindFirstObjectByType<OfflineShopOperations>();
            if (shop != null) shop.LotteryRank = EditorGUILayout.IntPopup("복권 당첨 등수", shop.LotteryRank, new[] { "1등", "2등", "3등", "4등" }, new[] { 1, 2, 3, 4 });
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("골드 0")) s.SetFunds(0, s.Ruby);
            if (GUILayout.Button("루비 0")) s.SetFunds(s.Gold, 0);
            if (GUILayout.Button("재화 채우기")) s.SetFunds(3000000, 100000);
            EditorGUILayout.EndHorizontal();
            if (GUILayout.Button("알·광석·스크롤 조각 보충")) s.RefillMaterials();
            if (shop != null && GUILayout.Button("광고 일일 횟수 초기화")) shop.ResetDailyLimits();
            EditorGUILayout.Space(); EditorGUILayout.LabelField("퀘스트·부화·교배 시간", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal(); if (GUILayout.Button("+1분")) s.AdvanceTime(60); if (GUILayout.Button("+1시간")) s.AdvanceTime(3600); if (GUILayout.Button("+12시간")) s.AdvanceTime(43200); EditorGUILayout.EndHorizontal();
            foreach (var job in s.Jobs) EditorGUILayout.LabelField(job.label + " · " + job.grade + "등급 · 남은 테스트 시간 " + job.remaining + "초");
            EditorGUILayout.HelpBox("퀘스트 골드와 부화 시간은 실시간으로 진행하며 위 버튼으로 시간을 더할 수 있습니다. 부화는 60초로 단축하고 교배는 즉시 결과를 받는 모의 작업입니다. 실제 밸런스·확률 검증용이 아닙니다. 자동 인챈트/업그레이드는 1회 후 종료합니다.", MessageType.None);
            EditorGUILayout.LabelField("최근 작업: " + s.LastAction, EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();
            if (GUILayout.Button("테스트 종료", GUILayout.Height(34))) EditorApplication.ExitPlaymode();
            EditorGUILayout.LabelField("종료 후 다시 시작하면 초기 데이터로 돌아갑니다.", EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }
        static void OpenMenu(string name)
        {
            var root = FindFirstObjectByType<ForgeScreenController>();
            var button = name == "Shop" ? root?.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Btn_Shop") :
                root?.transform.Find("BottomNavigation/HitboxContainer/Btn_" + name)?.GetComponent<Button>();
            button?.onClick.Invoke();
        }
    }
}
