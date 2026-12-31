if (UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode before inspecting authoring state.");
var registries = UnityEngine.Resources.FindObjectsOfTypeAll<DragonBreeder.Lobby.MenuUiRegistry>()
    .Where(r => r.gameObject.scene.IsValid() && r.gameObject.scene.isLoaded).ToArray();
return new {
    scenes = Enumerable.Range(0, UnityEngine.SceneManagement.SceneManager.sceneCount).Select(i => {
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
        return new { scene.path, scene.isDirty };
    }).ToArray(),
    registries = registries.Select(r => new {
        scene = r.gameObject.scene.path,
        menus = r.menus.Select(e => new { menu = e.menu.ToString(), root = e.root != null ? e.root.name : null,
            loading = e.loading != null ? e.loading.name : null }).ToArray()
    }).ToArray()
};
