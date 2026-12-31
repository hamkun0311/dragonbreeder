var scenes = new System.Collections.Generic.List<object>();
for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++) {
    var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
    scenes.Add(new { path = scene.path, loaded = scene.isLoaded, dirty = scene.isDirty });
}
var registries = UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.MenuUiRegistry>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
var shops = registries.Select(r => r.Find(DragonBreeder.Lobby.MenuUiKey.Shop)).Where(e => e != null).Select(e => new {
    dialogAssigned = e.dialog != null, loadingAssigned = e.loading != null,
    dialogState = e.dialog == null ? "missing" : e.dialog.State.ToString()
}).ToArray();
var report = new { passed = true, playing = UnityEditor.EditorApplication.isPlaying, scenes, shops };
System.IO.File.WriteAllText("Docs/ShopMenu/20261110_SingleLoading/editor-state.json", Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented));
return report;
