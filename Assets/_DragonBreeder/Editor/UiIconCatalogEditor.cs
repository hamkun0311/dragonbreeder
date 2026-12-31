using DragonBreeder.Lobby;
using UnityEditor;
using UnityEngine;

namespace DragonBreeder.Editor
{
    [CustomEditor(typeof(UiIconCatalog))]
    public sealed class UiIconCatalogEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox("각 항목의 이미지에 Sprite를 넣으면 UI가 아이콘으로 바뀝니다. 빈 항목은 짧은 임시 표시를 사용합니다. 공통 폰트나 버튼 프리팹은 수정하지 않습니다.", MessageType.Info);
            var entries = serializedObject.FindProperty("entries");
            for (int i = 0; i < entries.arraySize; i++)
            {
                var item = entries.GetArrayElementAtIndex(i);
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(item.FindPropertyRelative("description").stringValue + " · " + item.FindPropertyRelative("key").enumDisplayNames[item.FindPropertyRelative("key").enumValueIndex], EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(item.FindPropertyRelative("sprite"), new GUIContent("이미지"));
                EditorGUILayout.PropertyField(item.FindPropertyRelative("fallback"), new GUIContent("이미지가 없을 때"));
                EditorGUILayout.EndVertical();
            }
            serializedObject.ApplyModifiedProperties();
        }
    }
}
