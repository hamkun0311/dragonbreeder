if (UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Edit Mode authoring only.");
const string scenePath = "Assets/Scenes/Lobby_Scene.unity";
var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
bool opened = !scene.IsValid() || !scene.isLoaded;
if (opened) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
try {
    var registry = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<DragonBreeder.Lobby.MenuUiRegistry>(true)).Single();
    if (registry.menus.Length != 7 || registry.menus.Any(e => e.root == null)) throw new System.Exception("Incomplete menu registry.");
    var source = registry.Find(DragonBreeder.Lobby.MenuUiKey.Character).loading;
    if (source == null) throw new System.Exception("Missing authored loading source.");
    string backup = "Docs/MenuSync/20261110/" + System.DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
    System.IO.Directory.CreateDirectory(backup);
    System.IO.File.Copy(scenePath, backup + "/Lobby.disk.before.unity");
    bool wasDirty = scene.isDirty;
    if (!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, backup + "/Lobby.loaded.before.unity", true)) throw new System.Exception("Scene snapshot failed.");
    int created = 0;
    UnityEditor.Undo.RecordObject(registry, "Connect menu sync loading");
    foreach (var entry in registry.menus) {
        if (entry.loading != null) continue;
        string name = entry.menu + "SyncLoading";
        var existing = entry.root.Find(name);
        if (existing != null) {
            entry.loading = existing.GetComponent<DragonBreeder.Lobby.CharacterLoadoutLoadingOverlay>();
            if (entry.loading == null) throw new System.Exception("Name collision: " + name);
            continue;
        }
        var copy = UnityEngine.Object.Instantiate(source.gameObject, entry.root, true);
        copy.name = name;
        copy.SetActive(false);
        UnityEditor.Undo.RegisterCreatedObjectUndo(copy, "Add menu sync loading");
        entry.loading = copy.GetComponent<DragonBreeder.Lobby.CharacterLoadoutLoadingOverlay>();
        created++;
    }
    if (registry.menus.Select(e => e.loading).Distinct().Count() != 7) throw new System.Exception("Loading objects must be independent.");
    UnityEditor.EditorUtility.SetDirty(registry);
    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
    if (!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene)) throw new System.Exception("Save failed.");
    return new { saved = true, created, wasDirty, backup, menus = registry.menus.Select(e => new {
        menu = e.menu.ToString(), root = e.root.name, loading = e.loading.name,
        directChild = e.loading.transform.parent == e.root
    }).ToArray(), playModeEntered = false };
} finally {
    if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
}
