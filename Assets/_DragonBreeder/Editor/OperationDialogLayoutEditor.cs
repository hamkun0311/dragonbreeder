using System;
using System.IO;
using System.Linq;
using DragonBreeder.Lobby;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DragonBreeder.Editor
{
    public static class OperationDialogLayoutEditor
    {
        public const string Path = "Assets/_DragonBreeder/Resources/UI/OperationDialogEditable.prefab";
        private static readonly string[] Names = { "01_Confirmation", "02_Quantity", "03_Processing", "04_MessageResult", "05_Success", "06_Failure" };

        [MenuItem("DragonBreeder/UI/공용 패널 편집/최종 확인")]
        public static void Confirmation() => Open(0);
        [MenuItem("DragonBreeder/UI/공용 패널 편집/판매 수량")]
        public static void Quantity() => Open(1);
        [MenuItem("DragonBreeder/UI/공용 패널 편집/처리 중")]
        public static void Processing() => Open(2);
        [MenuItem("DragonBreeder/UI/공용 패널 편집/일반 결과 및 오류")]
        public static void Message() => Open(3);
        [MenuItem("DragonBreeder/UI/공용 패널 편집/장비 성공")]
        public static void Success() => Open(4);
        [MenuItem("DragonBreeder/UI/공용 패널 편집/장비 실패")]
        public static void Failure() => Open(5);

        public static void Open(int index)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var dialog = EnsureSceneInstance();
            var root = dialog.gameObject;
            Undo.RecordObject(root, "Show shared dialog authoring preview");
            root.SetActive(true);
            var serialized = new SerializedObject(dialog);
            var layouts = serialized.FindProperty("layouts");
            GameObject selected = null;
            for (int i = 0; i < Names.Length; i++)
            {
                var panel = (GameObject)layouts.GetArrayElementAtIndex(i).FindPropertyRelative("panel").objectReferenceValue;
                // Visibility is also the saved preview choice. Runtime chooses the current state.
                Undo.RecordObject(panel, "Preview shared dialog layout");
                panel.SetActive(i == index);
                PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
                if (i == index) selected = panel;
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(root);
            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = selected;
            EditorGUIUtility.PingObject(Selection.activeGameObject);
            SceneView.RepaintAll();
        }

        [MenuItem("DragonBreeder/UI/공용 패널 편집/하이라키에서 선택")]
        public static void SelectSceneInstance()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Selection.activeGameObject = EnsureSceneInstance().gameObject;
            EditorGUIUtility.PingObject(Selection.activeGameObject);
        }

        public static OperationDialog EnsureSceneInstance()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null)
            {
                if (stage.scene.isDirty) throw new InvalidOperationException("열린 프리팹의 편집을 저장한 뒤 로비 씬으로 돌아와 주세요.");
                StageUtility.GoToMainStage();
            }
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scenes/Lobby_Scene.unity");
            if (!scene.isLoaded) throw new InvalidOperationException("현재 Lobby_Scene을 열어 주세요. 메뉴는 씬을 다시 열거나 교체하지 않습니다.");
            var forge = Object.FindObjectsByType<ForgeScreenController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(controller => controller.gameObject.scene == scene);
            var canvas = forge != null ? forge.GetComponentInParent<Canvas>()?.rootCanvas : null;
            if (canvas == null) throw new InvalidOperationException("Loaded Lobby Canvas required.");
            var registry = canvas.GetComponentInChildren<MenuUiRegistry>(true);
            var owner = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<MenuUiOwner>(true) : null;
            var menuDialog = registry != null ? registry.Find(owner != null ? owner.menu : MenuUiKey.Forge)?.dialog : null;
            if (menuDialog != null) return menuDialog;
            if (registry != null && registry.Find(MenuUiKey.Forge)?.dialog != null) return registry.Find(MenuUiKey.Forge).dialog;
            var existing = canvas.GetComponentsInChildren<OperationDialog>(true).FirstOrDefault();
            if (existing != null) return existing; // Never rebuild an authored instance or its overrides.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            if (prefab == null) throw new InvalidOperationException("편집용 공용 패널 프리팹이 없습니다: " + Path);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
            instance.name = "SharedOperationDialog";
            Undo.RegisterCreatedObjectUndo(instance, "Add editable shared operation dialog");
            instance.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            EditorSceneManager.MarkSceneDirty(scene);
            return instance.GetComponent<OperationDialog>();
        }

        public static void EnsureCreated()
        {
            if (File.Exists(Path)) return; // Never regenerate user edits.
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
            var source = AssetDatabase.LoadAssetAtPath<OperationDialog>(OperationDialogBuilder.PrefabPath);
            var preview = EditorSceneManager.NewPreviewScene();
            var copies = new OperationDialog[6];
            try
            {
                var views = new OperationDialog.Layout[6];
                for (int i = 0; i < copies.Length; i++)
                {
                    var go = Object.Instantiate(source.gameObject);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, preview);
                    go.SetActive(false);
                    copies[i] = go.GetComponent<OperationDialog>();
                    copies[i].CreateAuthoringContent(i);
                    views[i] = copies[i].CaptureAuthoringLayout();
                    views[i].panel.name = Names[i];
                    if (i > 0) views[i].panel.transform.SetParent(copies[0].transform, false);
                    FillExample(views[i], i);
                }
                copies[0].name = "OperationDialogEditable";
                copies[0].SetAuthoringLayouts(views, copies[1], copies[2], copies[4], copies[5]);
                copies[0].gameObject.SetActive(true);
                PrefabUtility.SaveAsPrefabAsset(copies[0].gameObject, Path);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            AssetDatabase.SaveAssets();
        }

        private static void FillExample(OperationDialog.Layout view, int mode)
        {
            view.title.text = new[] { "최종 확인", "판매 수량", "강화 중", "처리 결과", "성공", "실패" }[mode];
            view.state.text = mode == 1 ? "광물" : mode == 2 ? "처리 중" : "최종 확인";
            view.details.text = mode == 3 ? "결과 또는 오류 안내가 표시됩니다." : "대상 장비 / 선택한 판매 목록\n실제 내용은 실행 중에 표시됩니다.";
            view.consumption.text = "소모 / 획득\n1,000";
            view.risk.text = "진행 전 확인\n작업에 따른 소모 및 실패 위험 안내";
            view.notice.text = mode == 0 ? "진행할 내용을 확인해 주세요." : "";
            view.confirmText.text = mode >= 3 ? "닫기" : mode == 1 ? "선택" : "진행";
            view.cancel.gameObject.SetActive(mode < 2);
            view.confirm.gameObject.SetActive(mode != 2);
            view.consumption.gameObject.SetActive(mode == 0);
            view.risk.gameObject.SetActive(mode == 0);
            view.scroll.gameObject.SetActive(mode == 0 || mode == 3);
            if (mode >= 3) view.confirm.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -360);
            if (mode >= 4)
            {
                view.state.gameObject.SetActive(false);
                var frame = view.panel.transform.Find("ResultItemSlot").GetComponent<Image>();
                var frameSource = "Assets/_DragonBreeder/Art/UI/Common/Slots/slot_A.png";
                if (frameSource != null) frame.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(frameSource);
                var icon = frame.transform.Find("ItemIcon").GetComponent<Image>();
                icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_DragonBreeder/Art/UI/Character/Icon/Sword.png");
                icon.enabled = icon.sprite != null;
            }
            if (mode == 1)
            {
                var quantity = view.panel.transform.Find("QuantitySelection");
                quantity.Find("QuantityInput").GetComponent<TMP_InputField>().SetTextWithoutNotify("1");
                quantity.Find("Owned").GetComponent<TMP_Text>().text = "보유 100";
                UiIconSlot.Inline(quantity.Find("Owned").GetComponent<TMP_Text>(), UiIconKey.Inventory, "100", "보유");
                UiIconSlot.Inline(view.state, UiIconKey.Mineral, "", "광물");
                UiIconSlot.Button(view.confirm, view.confirmText, UiIconKey.Confirm, "선택");
                UiIconSlot.Button(view.cancel, view.cancelText, UiIconKey.Cancel, "취소");
                foreach (var slot in view.panel.GetComponentsInChildren<UiIconSlot>(true)) slot.preserveIconLayout = true;
            }
            if (mode == 2)
            {
                var frames = AssetDatabase.LoadAllAssetsAtPath("Assets/_DragonBreeder/Art/UI/Forge/Animation/upgrade.png").OfType<Sprite>().ToArray();
                if (frames.Length > 0) view.panel.transform.Find("ProcessingAnimation").GetComponent<Image>().sprite = frames[0];
            }
        }
    }
}
