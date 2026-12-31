// Pure fixtures and inactive preview objects; never reads/writes player state.
if (UnityEditor.EditorApplication.isPlaying) throw new System.Exception("Requires Edit Mode");
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
var validate = typeof(DragonBreeder.Lobby.EquipmentSelectionPopup).GetMethod("ValidateSaleSelection", flags);
var equipment = new System.Collections.Generic.Dictionary<string, DragonBreeder.Backend.DragonBreederEquipment>(System.StringComparer.Ordinal);
var stock = new System.Collections.Generic.Dictionary<string, DragonBreeder.Lobby.ForgeSaleItem>(System.StringComparer.Ordinal);
var selections = new System.Collections.Generic.List<DragonBreeder.Lobby.ForgeSaleItem>();
for (int i = 0; i < 5000; i++)
{
    var owned = new DragonBreeder.Backend.DragonBreederEquipment { instanceId = "fixture-" + i, grade = "D" };
    equipment.Add(owned.instanceId, owned);
    var item = new DragonBreeder.Lobby.ForgeSaleItem { kind = DragonBreeder.Lobby.ForgeSaleItemType.Equipment, instanceId = owned.instanceId, quantity = 1 };
    stock.Add(item.Key, item);
    selections.Add(item.Copy(1));
}
var mineral = new DragonBreeder.Lobby.ForgeSaleItem { kind = DragonBreeder.Lobby.ForgeSaleItemType.Mineral, resourceId = "fixture-mineral", grade = "D", quantity = 100 };
stock.Add(mineral.Key, mineral);
selections.Add(mineral.Copy(7));
int eligibilityChecks = 0;
string busyId = null;
System.Func<DragonBreeder.Backend.DragonBreederEquipment, bool> eligible = item => {
    eligibilityChecks++;
    return item != null && !item.locked && item.instanceId != busyId;
};
System.Func<bool> valid = () => (bool)validate.Invoke(null, new object[] { selections.ToArray(), stock, equipment, eligible });
if (!valid() || eligibilityChecks != 5000) throw new System.Exception("Must validate every equipment item once");
equipment["fixture-4999"].locked = true;
if (valid()) throw new System.Exception("Locked equipment accepted");
equipment["fixture-4999"].locked = false;
busyId = "fixture-4999";
if (valid()) throw new System.Exception("Busy equipment accepted");
busyId = null;
equipment.Remove("fixture-4999");
if (valid()) throw new System.Exception("Unowned equipment accepted");
equipment.Add("fixture-4999", new DragonBreeder.Backend.DragonBreederEquipment { instanceId = "fixture-4999", grade = "D" });
mineral.quantity = 6;
if (valid()) throw new System.Exception("Reduced stock accepted");
mineral.quantity = 100;
selections[5000].quantity = 0;
if (valid()) throw new System.Exception("Zero quantity accepted");
selections[5000].quantity = 7;
if (!valid()) throw new System.Exception("Restored selection rejected");
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
try
{
    var root = new UnityEngine.GameObject("SaleMembershipFixture");
    root.SetActive(false);
    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
    var popup = root.AddComponent<DragonBreeder.Lobby.EquipmentSelectionPopup>();
    var panel = root.AddComponent<DragonBreeder.Lobby.ForgeSellPanel>();
    panel.inventory = popup;
    var ids = (System.Collections.Generic.HashSet<string>)typeof(DragonBreeder.Lobby.EquipmentSelectionPopup)
        .GetField("checkedIds", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(popup);
    foreach (var id in equipment.Keys) ids.Add(id);
    panel.HasRegisteredEquipment("fixture-4999");
    long before = System.GC.GetAllocatedBytesForCurrentThread();
    bool allPresent = true;
    for (int i = 0; i < 10000; i++) allPresent &= panel.HasRegisteredEquipment("fixture-4999");
    long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
    if (!allPresent || panel.HasRegisteredEquipment(null) || panel.HasRegisteredEquipment("missing")) throw new System.Exception("Membership mismatch");
    if (allocated != 0) throw new System.Exception("Membership allocated " + allocated + " bytes");
    return new { passed = true, equipment = equipment.Count, rejectedInvalidCases = 5, membershipChecks = 10000, membershipAllocatedBytes = allocated };
}
finally
{
    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
}
