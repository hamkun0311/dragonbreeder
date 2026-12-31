if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Edit Mode required");
const string folder="Docs/ShopMenu/20261107_Revision";
const string prefabPath="Assets/_DragonBreeder/Prefabs/Shop/ShopReceiptView.prefab";
const string questPath="Assets/_DragonBreeder/Prefabs/Quest/QuestDispatchSlot.prefab";
System.IO.Directory.CreateDirectory(folder);
var active=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
if(!System.IO.File.Exists(folder+"/CurrentScene.before.unity"))UnityEditor.SceneManagement.EditorSceneManager.SaveScene(active,folder+"/CurrentScene.before.unity",true);
foreach(var asset in new[]{prefabPath,questPath}){
 string backup=folder+"/"+System.IO.Path.GetFileName(asset)+".before";
 if(!System.IO.File.Exists(backup))System.IO.File.Copy(asset,backup);
}
var lobby=UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scenes/Lobby_Scene.unity");
bool opened=!lobby.isLoaded;
if(opened)lobby=UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Lobby_Scene.unity",UnityEditor.SceneManagement.OpenSceneMode.Additive);
if(!System.IO.File.Exists(folder+"/Lobby.before.unity"))UnityEditor.SceneManagement.EditorSceneManager.SaveScene(lobby,folder+"/Lobby.before.unity",true);
string Key(Transform t,Transform root){var path=t.name;while(t.parent!=null&&t!=root){t=t.parent;path=t.name+"/"+path;}return path;}
string Geometry(RectTransform r)=>string.Join("|",r.anchorMin.x,r.anchorMin.y,r.anchorMax.x,r.anchorMax.y,r.anchoredPosition3D.x,r.anchoredPosition3D.y,r.anchoredPosition3D.z,r.sizeDelta.x,r.sizeDelta.y,r.pivot.x,r.pivot.y,r.localScale.x,r.localScale.y,r.localScale.z,r.localRotation.x,r.localRotation.y,r.localRotation.z,r.localRotation.w);
System.Collections.Generic.Dictionary<string,string> Rects(GameObject root)=>root.GetComponentsInChildren<RectTransform>(true).ToDictionary(r=>Key(r,root.transform),Geometry);
void Preserve(System.Collections.Generic.Dictionary<string,string> before,GameObject root){var after=Rects(root);foreach(var pair in before)if(!after.TryGetValue(pair.Key,out var value)||value!=pair.Value)throw new System.Exception("Unrequested geometry change: "+pair.Key);}
void CopyRect(RectTransform src,RectTransform dst){dst.anchorMin=src.anchorMin;dst.anchorMax=src.anchorMax;dst.pivot=src.pivot;dst.anchoredPosition3D=src.anchoredPosition3D;dst.sizeDelta=src.sizeDelta;dst.localRotation=src.localRotation;dst.localScale=src.localScale;}
void Style(DragonBreeder.Lobby.ShopReceiptView view,bool scene){
 var parchment=view.transform.Find("Parchment").GetComponent<RectTransform>();
 var background=view.transform.Find("LotteryBackground");
 if(background==null){var go=new GameObject("LotteryBackground",typeof(RectTransform),typeof(CanvasRenderer),typeof(UnityEngine.UI.Image));background=go.transform;background.SetParent(view.transform,false);}
 var image=background.GetComponent<UnityEngine.UI.Image>();image.sprite=null;image.color=new Color(.35f,.35f,.35f,1);image.raycastTarget=false;
 CopyRect(parchment,(RectTransform)background);background.SetSiblingIndex(parchment.GetSiblingIndex()+1);
 var probability=view.lotteryPanel.transform.Find("ProbabilityText")?.GetComponent<TMPro.TMP_Text>();
 if(probability==null){var go=UnityEngine.Object.Instantiate(view.lotteryHint.gameObject,view.lotteryPanel.transform,false);go.name="ProbabilityText";probability=go.GetComponent<TMPro.TMP_Text>();
  var rect=probability.rectTransform;rect.anchorMin=new Vector2(0,1);rect.anchorMax=new Vector2(1,1);rect.pivot=new Vector2(.5f,0);rect.anchoredPosition=new Vector2(0,12);rect.sizeDelta=new Vector2(0,60);rect.localRotation=Quaternion.identity;rect.localScale=Vector3.one;
 }
 probability.text=DragonBreeder.Lobby.LocalLottery.ProbabilityText;probability.color=Color.white;probability.raycastTarget=false;probability.alignment=TMPro.TextAlignmentOptions.Center;
 probability.enableAutoSizing=true;probability.fontSize=28;probability.fontSizeMax=28;probability.fontSizeMin=18;
 view.lotteryProbability=probability;view.lotteryBackground=background.gameObject;view.lotteryTextColor=Color.white;
 EditorUtility.SetDirty(view);EditorUtility.SetDirty(probability);EditorUtility.SetDirty(image);
 if(scene){PrefabUtility.RecordPrefabInstancePropertyModifications(view);PrefabUtility.RecordPrefabInstancePropertyModifications(probability);PrefabUtility.RecordPrefabInstancePropertyModifications(image);PrefabUtility.RecordPrefabInstancePropertyModifications(background.GetComponent<RectTransform>());}
}
var roots=lobby.GetRootGameObjects();var sceneRects=roots.ToDictionary(r=>r.GetInstanceID(),Rects);
var prefab=PrefabUtility.LoadPrefabContents(prefabPath);
try {var before=Rects(prefab);Style(prefab.GetComponent<DragonBreeder.Lobby.ShopReceiptView>(),false);Preserve(before,prefab);PrefabUtility.SaveAsPrefabAsset(prefab,prefabPath);}finally{PrefabUtility.UnloadPrefabContents(prefab);}
var quest=PrefabUtility.LoadPrefabContents(questPath);
try {var slot=quest.GetComponent<DragonBreeder.Lobby.QuestSlotView>();if(slot!=null&&slot.timer!=null){slot.timer.text="시간당 골드 0";EditorUtility.SetDirty(slot.timer);}PrefabUtility.SaveAsPrefabAsset(quest,questPath);}finally{PrefabUtility.UnloadPrefabContents(quest);}
foreach(var root in roots){
 foreach(var view in root.GetComponentsInChildren<DragonBreeder.Lobby.ShopReceiptView>(true))Style(view,true);
 foreach(var shop in root.GetComponentsInChildren<DragonBreeder.Lobby.ShopScreenController>(true)){var text=shop.screen.transform.Find("Message/MessageText")?.GetComponent<TMPro.TMP_Text>();if(text!=null){text.text=DragonBreeder.Lobby.ShopScreenController.ShopGreeting;EditorUtility.SetDirty(text);}}
 foreach(var slot in root.GetComponentsInChildren<DragonBreeder.Lobby.QuestSlotView>(true))if(slot.timer!=null){slot.timer.text="시간당 골드 0";EditorUtility.SetDirty(slot.timer);PrefabUtility.RecordPrefabInstancePropertyModifications(slot.timer);}
 foreach(var character in root.GetComponentsInChildren<DragonBreeder.Lobby.CharacterScreenController>(true))foreach(var text in character.panel.GetComponentsInChildren<TMPro.TMP_Text>(true))if(text.name.StartsWith("CardState_")&&text.text.Contains("가격")){text.text="5,000 골드\n해금";EditorUtility.SetDirty(text);}
 Preserve(sceneRects[root.GetInstanceID()],root);
}
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(lobby);UnityEditor.SceneManagement.EditorSceneManager.SaveScene(lobby);
AssetDatabase.SaveAssets();
System.IO.File.WriteAllText(folder+"/authoring-validation.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=true,existingRectTransformsPreserved=true,savedScene=lobby.path}));
if(opened)UnityEditor.SceneManagement.EditorSceneManager.CloseScene(lobby,true);
UnityEngine.SceneManagement.SceneManager.SetActiveScene(active);
return "Saved editable probability label, gray lottery background, greeting, hourly placeholder and character price labels; existing RectTransforms preserved";
