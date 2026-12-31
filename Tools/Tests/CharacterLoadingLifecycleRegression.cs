if(UnityEngine.Application.isPlaying)throw new System.InvalidOperationException("Edit Mode only");
int checks=0;void Check(bool ok,string label){checks++;if(!ok)throw new System.Exception(label);}
var scene=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
try{
var root=new UnityEngine.GameObject("Temporary lifecycle root",typeof(UnityEngine.RectTransform),typeof(UnityEngine.Canvas));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
var parent=new UnityEngine.GameObject("Authored parent",typeof(UnityEngine.RectTransform));parent.transform.SetParent(root.transform,false);
var go=new UnityEngine.GameObject("Overlay lifecycle fixture",typeof(UnityEngine.RectTransform));go.transform.SetParent(parent.transform,false);go.SetActive(false);
var rect=(UnityEngine.RectTransform)go.transform;rect.anchorMin=new UnityEngine.Vector2(.2f,.3f);rect.anchorMax=new UnityEngine.Vector2(.7f,.8f);rect.pivot=new UnityEngine.Vector2(.4f,.6f);rect.sizeDelta=new UnityEngine.Vector2(222,333);rect.anchoredPosition3D=new UnityEngine.Vector3(14,25,6);rect.localScale=new UnityEngine.Vector3(.8f,.9f,1);rect.localRotation=UnityEngine.Quaternion.Euler(0,0,12);
var overlay=go.AddComponent<DragonBreeder.Lobby.CharacterLoadoutLoadingOverlay>();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var type=overlay.GetType();type.GetMethod("PresentAtRoot",flags).Invoke(overlay,null);Check(rect.parent==root.transform,"Present uses root");
type.GetMethod("OnDisable",flags).Invoke(overlay,null);Check(rect.parent==root.transform,"Disable callback does not reparent during activation propagation");
var canvas=go.AddComponent<UnityEngine.Canvas>();canvas.overrideSorting=true;type.GetField("presentationCanvas",flags).SetValue(overlay,canvas);type.GetField("sortingOverridden",flags).SetValue(overlay,true);type.GetField("authoredOverrideSorting",flags).SetValue(overlay,false);
overlay.Hide();Check(!canvas.overrideSorting,"Temporary sorting priority restores the authored false value");Check(rect.parent==parent.transform,"Hide restores after activation completes");Check(rect.anchorMin==new UnityEngine.Vector2(.2f,.3f)&&rect.anchorMax==new UnityEngine.Vector2(.7f,.8f)&&rect.pivot==new UnityEngine.Vector2(.4f,.6f),"Authored anchors and pivot preserved");Check(rect.sizeDelta==new UnityEngine.Vector2(222,333)&&rect.anchoredPosition3D==new UnityEngine.Vector3(14,25,6),"Authored size and position preserved");Check(rect.localScale==new UnityEngine.Vector3(.8f,.9f,1)&&UnityEngine.Quaternion.Angle(rect.localRotation,UnityEngine.Quaternion.Euler(0,0,12))<.01f,"Authored scale and rotation preserved");overlay.Hide();Check(rect.parent==parent.transform,"Repeated completion safe");
var deferred=(System.Collections.IEnumerator)type.GetMethod("RestoreAfterDisable",flags).Invoke(overlay,null);Check(deferred.MoveNext()&&deferred.Current==null,"External disable restoration yields past lifecycle callback");deferred.MoveNext();
return new{passed=true,checks,playModeEntered=false,screenshots=false,savedAssetsModified=false};
}finally{UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);}
