// Edit Mode only: isolated preview objects; no player service, transactions or saved UI edits.
if (UnityEditor.EditorApplication.isPlaying) throw new System.Exception("Requires Edit Mode");
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var popupType = typeof(DragonBreeder.Lobby.EquipmentSelectionPopup);
try
{
    var root = new UnityEngine.GameObject("SalePagingFixture");
    root.SetActive(false);
    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
    var popup = root.AddComponent<DragonBreeder.Lobby.EquipmentSelectionPopup>();
    popupType.GetField("multiSelection", flags).SetValue(popup, true);
    var rows = new System.Collections.Generic.List<DragonBreeder.Lobby.ForgeSaleItem>();
    for (int i = 0; i < 25; i++) rows.Add(new DragonBreeder.Lobby.ForgeSaleItem {
        kind = DragonBreeder.Lobby.ForgeSaleItemType.Mineral, resourceId = "fixture-" + i,
        grade = "D", quantity = 100
    });
    popupType.GetField("saleRows", flags).SetValue(popup, rows);
    popupType.GetField("multiFilteredCount", flags).SetValue(popup, rows.Count);
    var checkedIds = (System.Collections.Generic.HashSet<string>)popupType.GetField("checkedIds", flags).GetValue(popup);
    for (int i = 0; i < 5000; i++) checkedIds.Add("fixture-equipment-" + i);
    var resources = (System.Collections.Generic.Dictionary<string, DragonBreeder.Lobby.ForgeSaleItem>)popupType.GetField("checkedResources", flags).GetValue(popup);
    resources.Add(rows[0].Key, rows[0].Copy(7));
    var beforeSelection = popup.CheckedSaleItems.Select(x => x.Key + ":" + x.quantity).ToArray();
    var cells = (System.Collections.Generic.List<DragonBreeder.Lobby.EquipmentInventoryCellView>)popupType.GetField("cells", flags).GetValue(popup);
    for (int i = 0; i < 12; i++)
    {
        var go = new UnityEngine.GameObject("Cell", typeof(UnityEngine.RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
        go.transform.SetParent(root.transform, false);
        var cell = go.AddComponent<DragonBreeder.Lobby.EquipmentInventoryCellView>();
        cell.button = go.GetComponent<UnityEngine.UI.Button>();
        cell.frame = cell.icon = go.GetComponent<UnityEngine.UI.Image>();
        var text = new UnityEngine.GameObject("Level", typeof(UnityEngine.RectTransform), typeof(TMPro.TextMeshProUGUI));
        text.transform.SetParent(go.transform, false);
        cell.enhancement = text.GetComponent<TMPro.TMP_Text>();
        cell.selectedBadge = new UnityEngine.GameObject("Selected");
        cell.selectedBadge.transform.SetParent(go.transform, false);
        cells.Add(cell);
    }
    var panel = root.AddComponent<DragonBreeder.Lobby.ForgeSellPanel>();
    panel.inventory = popup;
    panel.selectPage = cells[0].button;
    // Leave full-summary fields unset: a page turn must not touch/revalidate the summary.
    var refreshPage = typeof(DragonBreeder.Lobby.ForgeSellPanel).GetMethod("RefreshPage", flags);
    int viewEvents = 0, selectionEvents = 0;
    popup.MultiViewChanged += () => { viewEvents++; refreshPage.Invoke(panel, null); };
    popup.MultiSelectionChanged += () => selectionEvents++;
    popup.ChangeMultiPage(1);
    var page = (System.Collections.Generic.List<DragonBreeder.Lobby.ForgeSaleItem>)popupType.GetField("salePage", flags).GetValue(popup);
    if (popup.MultiPageIndex != 1 || page.Count != 12 || page[0].Key != rows[12].Key) throw new System.Exception("Second page mismatch");
    popup.ChangeMultiPage(1);
    page = (System.Collections.Generic.List<DragonBreeder.Lobby.ForgeSaleItem>)popupType.GetField("salePage", flags).GetValue(popup);
    if (popup.MultiPageIndex != 2 || page.Count != 1 || page[0].Key != rows[24].Key || cells[1].gameObject.activeSelf) throw new System.Exception("Last page mismatch");
    popup.ChangeMultiPage(1);
    if (viewEvents != 2) throw new System.Exception("Last-page boundary emitted an event");
    popup.ChangeMultiPage(-100);
    popup.ChangeMultiPage(-1);
    if (popup.MultiPageIndex != 0 || viewEvents != 3) throw new System.Exception("First-page boundary mismatch");
    for (int i = 0; i < 100; i++) { popup.ChangeMultiPage(1); popup.ChangeMultiPage(-1); }
    if (selectionEvents != 0 || !beforeSelection.SequenceEqual(popup.CheckedSaleItems.Select(x => x.Key + ":" + x.quantity))) throw new System.Exception("Paging changed selection or partial quantities");
    if (!object.ReferenceEquals(rows, popupType.GetField("saleRows", flags).GetValue(popup))) throw new System.Exception("Paging rebuilt inventory");
    return new { passed = true, equipmentSelections = checkedIds.Count, partialMineralQuantity = resources[rows[0].Key].quantity, pageChanges = viewEvents };
}
finally
{
    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
}
