var service = DragonBreeder.Backend.DragonBreederPlayerDataService.Instance;
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
object Field(string name) => service == null ? null : service.GetType().GetField(name, flags)?.GetValue(service);
var queue = Field("commands") as System.Collections.IEnumerable;
var tracker = Field("localChanges") as DragonBreeder.Backend.LocalChangeTracker;
return new {
    passed = true, inspectionOnly = true, playing = UnityEditor.EditorApplication.isPlaying,
    servicePresent = service != null,
    ready = service?.IsReady, canUseEconomy = service?.CanUseLocalEconomy,
    loadoutDraft = service?.Data.HasLoadoutDraft,
    flags = new[] {"commandInFlight", "shopCommandsPending", "loadoutCommitPending", "characterEditing", "localRulesReady", "localSaveSending", "localFlushRequested", "pendingLocalRevision"}
        .ToDictionary(name => name, name => Field(name)),
    pendingSnapshot = Field("pendingLocalSave") != null,
    revision = tracker?.Revision, dirty = tracker?.IsDirty, snapshotInFlight = tracker?.InFlight,
    queuedCommands = queue?.Cast<object>().Select(command => command.GetType().GetField("Name").GetValue(command)).ToArray(),
    menus = UnityEngine.Resources.FindObjectsOfTypeAll<DragonBreeder.Lobby.MenuUiRegistry>()
        .Where(registry => registry.gameObject.scene.IsValid()).SelectMany(registry => registry.menus)
        .Select(entry => new {menu = entry.menu.ToString(), active = entry.root != null && entry.root.gameObject.activeInHierarchy,
            loading = entry.loading != null && entry.loading.gameObject.activeInHierarchy,
            buttons = entry.root?.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length,
            disabledButtons = entry.root?.GetComponentsInChildren<UnityEngine.UI.Button>(true).Count(button => !button.interactable)}).ToArray(),
    blockingGroups = UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.CanvasGroup>()
        .Where(group => group.gameObject.scene.IsValid() && group.gameObject.activeInHierarchy && (!group.interactable || !group.blocksRaycasts))
        .Select(group => new {name = group.name, group.interactable, group.blocksRaycasts, group.alpha}).ToArray()
};
