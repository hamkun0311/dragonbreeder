using System;
using System.Linq;
using DragonBreeder.Lobby;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DragonBreeder.Editor
{
    public sealed class MenuUiAuthoringWindow : EditorWindow
    {
        MenuUiKey menu=MenuUiKey.Forge;
        int state;
        static readonly string[] States={"01_Confirmation","02_Quantity","03_Processing","04_MessageResult","05_Success","06_Failure"};
        [MenuItem("DragonBreeder/UI/메뉴별 UI 편집")]
        public static void Open()=>GetWindow<MenuUiAuthoringWindow>("메뉴별 UI 편집");
        void OnGUI()
        {
            if(Application.isPlaying){EditorGUILayout.HelpBox("Play Mode를 종료한 뒤 저장된 UI를 편집하세요.",MessageType.Info);return;}
            menu=(MenuUiKey)EditorGUILayout.EnumPopup("메뉴",menu);
            var registry=UnityEngine.Object.FindObjectsByType<MenuUiRegistry>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault();
            var entry=registry!=null?registry.Find(menu):null;
            if(entry==null){EditorGUILayout.HelpBox("현재 열린 Lobby 씬의 기존 메뉴 하위 UI를 사용합니다. 씬을 다시 열거나 UI를 재생성하지 않습니다.",MessageType.Info);return;}
            EditorGUILayout.HelpBox("색상·폰트·크기는 실제 TMP/Image에서 수정하세요. 상태별 모양은 VisualStates, 반복 셀은 Templates, 탭 문구는 TabTextTemplates에 있습니다.",MessageType.None);
            Select("메뉴 하이라키",entry.root);
            Select("반복 셀 템플릿",entry.root.Find("Templates"));
            Select("탭 문구",entry.root.Find("TabTextTemplates"));
            Select("확인/수량/처리/결과 패널",entry.dialog);
            if(entry.dialog!=null){
                state=EditorGUILayout.Popup("패널 상태",state,States);
                if(GUILayout.Button("선택한 패널 상태 열기"))Show(entry.dialog,state);
                if(GUILayout.Button("패널 미리보기 닫기")){Undo.RecordObject(entry.dialog.gameObject,"Close menu UI preview");entry.dialog.gameObject.SetActive(false);EditorSceneManager.MarkSceneDirty(entry.dialog.gameObject.scene);}
            }
            Select("장비 선택",entry.equipment);Select("인챈트 재료 선택",entry.enchantEquipment);Select("업그레이드 재료 선택",entry.upgradeEquipment);
            Select("드래곤/알 선택",entry.dragon);Select("로딩",entry.loading);Select("성공/실패 효과",entry.feedback);
            if(menu==MenuUiKey.Shop)Select("복권 스크래치",registry.GetComponentInParent<Canvas>().rootCanvas.GetComponentInChildren<ShopScreenController>(true)?.receiptView);
        }
        static void Select(string label,UnityEngine.Object target)
        {
            if(target==null)return;
            if(GUILayout.Button(label)){Selection.activeObject=target is Component c?c.gameObject:target;EditorGUIUtility.PingObject(Selection.activeObject);}
        }
        internal static void Show(OperationDialog dialog,int state)
        {
            Undo.RecordObject(dialog.gameObject,"Preview menu dialog");dialog.gameObject.SetActive(true);
            var layouts=new SerializedObject(dialog).FindProperty("layouts");GameObject selected=null;
            for(int i=0;i<layouts.arraySize;i++){
                var panel=(GameObject)layouts.GetArrayElementAtIndex(i).FindPropertyRelative("panel").objectReferenceValue;
                Undo.RecordObject(panel,"Preview menu dialog state");panel.SetActive(i==state);if(i==state)selected=panel;}
            EditorSceneManager.MarkSceneDirty(dialog.gameObject.scene);Selection.activeGameObject=selected;
        }
    }
}
