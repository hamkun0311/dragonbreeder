using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public sealed partial class EquipmentSelectionPopup
    {
        private ForgeSaleItemType saleItemType = ForgeSaleItemType.All;
        private int saleEquipmentSlot = -1;
        private List<ForgeSaleItem> salePage = new List<ForgeSaleItem>();
        private List<ForgeSaleItem> saleRows = new List<ForgeSaleItem>();
        private Dictionary<string, DragonBreederEquipment> saleEquipmentById =
            new Dictionary<string, DragonBreederEquipment>(StringComparer.Ordinal);
        private readonly Dictionary<string, ForgeSaleItem> checkedResources =
            new Dictionary<string, ForgeSaleItem>(StringComparer.Ordinal);

        private void BindSaleResourceFilters()
        {
            var egg = transform.Find("Category_8")?.GetComponent<UnityEngine.UI.Button>();
            var mineral = transform.Find("Category_9")?.GetComponent<UnityEngine.UI.Button>();
            if (egg != null) egg.onClick.AddListener(() => SetSaleItemType((int)ForgeSaleItemType.Egg));
            if (mineral != null) mineral.onClick.AddListener(() => SetSaleItemType((int)ForgeSaleItemType.Mineral));
        }

        public ForgeSaleItem[] CheckedSaleItems => checkedIds.OrderBy(id => id, StringComparer.Ordinal)
            .Select(id => new ForgeSaleItem { kind = ForgeSaleItemType.Equipment, instanceId = id, quantity = 1 })
            .Concat(checkedResources.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Value.Copy(pair.Value.quantity)))
            .ToArray();

        // Item-type buttons: 0 all, 1 equipment, 2 minerals, 3 eggs.
        // The existing equipment-slot buttons still narrow the equipment list.
        public void SetSaleItemType(int type)
        {
            if (!multiSelection || !Enum.IsDefined(typeof(ForgeSaleItemType), type)) return;
            saleItemType = (ForgeSaleItemType)type;
            saleEquipmentSlot = -1;
            multiPage = 0;
            Populate();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        // New stock never silently increases a selected quantity.
        public void SetResourceSaleQuantity(int type, string resourceId, string grade, int quantity)
        {
            if (!multiSelection || type != (int)ForgeSaleItemType.Mineral && type != (int)ForgeSaleItemType.Egg) return;
            var key = new ForgeSaleItem { kind = (ForgeSaleItemType)type, resourceId = resourceId, grade = grade }.Key;
            ForgeSaleItem stock = SaleStock().FirstOrDefault(item => item.Key == key);
            if (stock == null) return;
            quantity = Mathf.Clamp(quantity, 0, stock.quantity);
            if (quantity == 0) checkedResources.Remove(key);
            else checkedResources[key] = stock.Copy(quantity);
            PopulateSelection();
            MultiSelectionChanged?.Invoke();
        }

        public bool IsSaleSelectionCurrent() => IsSaleSelectionCurrent(CheckedSaleItems);

        internal bool IsSaleSelectionCurrent(ForgeSaleItem[] items)
        {
            var equipment = (DragonBreederPlayerDataService.Instance?.Data?.EquipmentItems() ?? Enumerable.Empty<DragonBreederEquipment>())
                .Where(item => item != null && !string.IsNullOrEmpty(item.instanceId))
                .GroupBy(item => item.instanceId, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            var stock = SaleStock(equipment.Values).ToDictionary(item => item.Key, StringComparer.Ordinal);
            return ValidateSaleSelection(items, stock, equipment, CanCheck);
        }

        private static bool ValidateSaleSelection(ForgeSaleItem[] items,
            Dictionary<string, ForgeSaleItem> stock, Dictionary<string, DragonBreederEquipment> equipment,
            Func<DragonBreederEquipment, bool> canSelect)
        {
            return items.All(item => item != null && item.quantity > 0 && stock.TryGetValue(item.Key, out var current) &&
                item.quantity <= current.quantity && (current.kind != ForgeSaleItemType.Equipment ||
                    equipment.TryGetValue(current.instanceId, out var owned) && canSelect(owned)));
        }

        private int ResourceQuantity(ForgeSaleItemType kind, string grade, string resourceId)
        {
            if (!isActiveAndEnabled || !multiSelection) return 0;
            var resources = DragonBreederPlayerDataService.Instance?.Data?.Resources;
            var stacks = (kind == ForgeSaleItemType.Egg ? resources?.eggs : resources?.minerals) ?? Array.Empty<DragonBreederResourceStack>();
            return (int)Math.Min(int.MaxValue, stacks.Where(s => s != null && s.quantity > 0 && s.grade == grade &&
                (s.resourceId ?? "") == (resourceId ?? "")).Sum(s => (long)s.quantity));
        }

        private List<ForgeSaleItem> SaleStock(IEnumerable<DragonBreederEquipment> equipment = null)
        {
            var data = DragonBreederPlayerDataService.Instance?.Data;
            var stock = (equipment ?? data?.EquipmentItems() ?? Enumerable.Empty<DragonBreederEquipment>())
                .Where(item => item != null && !string.IsNullOrEmpty(item.instanceId))
                .Select(item => new ForgeSaleItem { kind = ForgeSaleItemType.Equipment,
                    instanceId = item.instanceId, grade = item.grade, quantity = 1 }).ToList();
            AddResourceStock(stock, data?.Resources?.minerals, ForgeSaleItemType.Mineral);
            AddResourceStock(stock, data?.Resources?.eggs, ForgeSaleItemType.Egg);
            return stock;
        }

        private static void AddResourceStock(List<ForgeSaleItem> stock, DragonBreederResourceStack[] stacks, ForgeSaleItemType kind)
        {
            // The resource document owns stacks. Preserve resourceId as well as
            // grade so different materials cannot be mistaken for the same stock.
            foreach (var group in (stacks ?? Array.Empty<DragonBreederResourceStack>())
                .Where(stack => stack != null && stack.quantity > 0)
                .Select(stack => new ForgeSaleItem { kind = kind, resourceId = stack.resourceId,
                    grade = stack.grade, quantity = stack.quantity }).GroupBy(item => item.Key))
            {
                var row = group.First();
                row.quantity = (int)Math.Min(int.MaxValue, group.Sum(item => (long)item.quantity));
                stock.Add(row);
            }
        }

        private bool CanCheckSale(ForgeSaleItem item) => item != null && item.quantity > 0 &&
            (item.kind != ForgeSaleItemType.Equipment ||
                CanCheck(DragonBreederPlayerDataService.Instance?.Data?.FindEquipment(item.instanceId)));

        private bool IsSaleChecked(ForgeSaleItem item) => item.kind == ForgeSaleItemType.Equipment
            ? checkedIds.Contains(item.instanceId) : checkedResources.ContainsKey(item.Key);

        private void SetSaleChecked(ForgeSaleItem item, bool value)
        {
            if (item.kind == ForgeSaleItemType.Equipment)
            {
                if (value) checkedIds.Add(item.instanceId);
                else checkedIds.Remove(item.instanceId);
            }
            else if (value)
            {
                if (!checkedResources.ContainsKey(item.Key)) checkedResources[item.Key] = item.Copy(item.quantity);
            }
            else checkedResources.Remove(item.Key);
        }

        private void PopulateSaleInventory()
        {
            virtualGrid?.Restore();
            var data = DragonBreederPlayerDataService.Instance?.Data;
            var stock = SaleStock();
            saleEquipmentById = (data?.EquipmentItems() ?? Enumerable.Empty<DragonBreederEquipment>()).Where(item => item != null && !string.IsNullOrEmpty(item.instanceId)).GroupBy(item => item.instanceId, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            DragonBreederEquipment Equipment(string id) => id != null && saleEquipmentById.TryGetValue(id, out var item) ? item : null;
            var byKey = stock.ToDictionary(item => item.Key, StringComparer.Ordinal);
            bool changed = checkedIds.RemoveWhere(id => !CanCheck(Equipment(id))) > 0;
            foreach (var key in checkedResources.Keys.ToArray())
            {
                if (!byKey.TryGetValue(key, out var current)) { checkedResources.Remove(key); changed = true; }
                else if (checkedResources[key].quantity > current.quantity)
                {
                    checkedResources[key].quantity = current.quantity;
                    changed = true;
                }
            }
            var filtered = stock.Where(item => saleItemType == ForgeSaleItemType.All || item.kind == saleItemType);
            if (saleItemType == ForgeSaleItemType.Equipment && saleEquipmentSlot >= 0)
                filtered = filtered.Where(item => string.Equals(CharacterUiIconCatalog.CanonicalEquipmentSlot(
                    Equipment(item.instanceId)?.equipmentSlot), SlotIds[saleEquipmentSlot], StringComparison.OrdinalIgnoreCase));
            Func<ForgeSaleItem, int> value = item => item.kind == ForgeSaleItemType.Equipment
                ? Level(Equipment(item.instanceId)) : item.quantity;
            var ordered = sortByLevel
                ? filtered.OrderByDescending(value).ThenByDescending(item => Rank(item.grade))
                : filtered.OrderByDescending(item => Rank(item.grade)).ThenByDescending(value);
            saleRows = ordered.ThenBy(item => item.kind).ThenBy(item => item.Key, StringComparer.Ordinal).ToList();
            multiFilteredCount = saleRows.Count;
            multiPage = Mathf.Clamp(multiPage, 0, MultiPageCount - 1);
            visibleItems.Clear();
            if (title != null) title.text = "판매 아이템 선택";
            if (sortLabel != null) sortLabel.text = sortByLevel ? "수량·강화순" : "등급순";
            for (int i = 0; i < categoryBackgrounds.Length; i++)
                if (categoryBackgrounds[i] != null) AuthoredGraphicStates.Apply(categoryBackgrounds[i],
                    saleItemType == ForgeSaleItemType.Equipment && saleEquipmentSlot == i ? "Selected" : null);
            foreach (var entry in new[] { (name: "Category_8", type: ForgeSaleItemType.Egg), (name: "Category_9", type: ForgeSaleItemType.Mineral) })
            {
                var bg = transform.Find(entry.name)?.GetComponent<UnityEngine.UI.Image>();
                if (bg != null) AuthoredGraphicStates.Apply(bg, saleItemType == entry.type ? "Selected" : null);
            }
            RenderSalePage();
            if (changed) MultiSelectionChanged?.Invoke();
            MultiViewChanged?.Invoke();
        }

        // Data/filter/sort changes rebuild saleRows; paging only rebinds its visible slice.
        private void RenderSalePage()
        {
            salePage = saleRows.Skip(multiPage * SalePageSize).Take(SalePageSize).ToList();
            DragonBreederEquipment Equipment(string id) => id != null && saleEquipmentById.TryGetValue(id, out var item) ? item : null;
            if (emptyLabel != null)
            {
                emptyLabel.text = "보유한 판매 아이템이 없습니다";
                emptyLabel.gameObject.SetActive(salePage.Count == 0);
            }
            while (cells.Count < salePage.Count) cells.Add(Instantiate(cellPrefab, content));
            for (int i = 0; i < cells.Count; i++)
            {
                var cell = cells[i];
                cell.gameObject.SetActive(i < salePage.Count);
                if (i >= salePage.Count) continue;
                var item = salePage[i];
                bool available = CanCheckSale(item);
                cell.button.onClick.RemoveAllListeners();
                cell.button.interactable = available;
                var group = cell.GetComponent<CanvasGroup>();
                if (group == null) group = cell.gameObject.AddComponent<CanvasGroup>();
                group.alpha = available ? 1 : 0.35f;
                if (item.kind == ForgeSaleItemType.Equipment)
                {
                    var equipment = Equipment(item.instanceId);
                    cell.Set(Frame(item.grade), Icon(equipment), "+" + Level(equipment), false,
                        equipment.locked || !available, item.grade);
                }
                else cell.SetSaleResource(Frame(item.grade), item, icons == null ? null : item.kind == ForgeSaleItemType.Egg ? icons.EggFor(item.grade) : icons.MineralFor(item.grade));
                cell.button.onClick.AddListener(() =>
                {
                    // Re-resolve inventory because a cell can outlive a data update.
                    var current = SaleStock().FirstOrDefault(row => row.Key == item.Key);
                    if (!CanCheckSale(current)) { Populate(); return; }
                    if (current.kind == ForgeSaleItemType.Mineral || current.kind == ForgeSaleItemType.Egg)
                    {
                        string key = current.Key;
                        int initial = checkedResources.TryGetValue(key, out var chosen) ? chosen.quantity : 1;
                        OperationDialog.GetOrCreate(this)?.TryShowQuantitySelection(this, current.grade + (current.kind == ForgeSaleItemType.Egg ? "등급 순정 알" : "등급 광물"), initial,
                            () => ResourceQuantity(current.kind, current.grade, current.resourceId),
                            quantity => SetResourceSaleQuantity((int)current.kind, current.resourceId, current.grade, quantity), current.kind == ForgeSaleItemType.Egg,
                            icons == null ? null : current.kind == ForgeSaleItemType.Egg ? icons.EggFor(current.grade) : icons.MineralFor(current.grade));
                        return;
                    }
                    SetSaleChecked(current, !IsSaleChecked(current));
                    selected = current.kind == ForgeSaleItemType.Equipment ?
                        DragonBreederPlayerDataService.Instance?.Data?.FindEquipment(current.instanceId) : null;
                    PopulateSelection();
                    MultiSelectionChanged?.Invoke();
                });
            }
            PopulateSaleSelection();
        }

        private void PopulateSaleSelection()
        {
            for (int i = 0; i < salePage.Count && i < cells.Count; i++)
            {
                var item = salePage[i];
                cells[i].SetSaleIndicators(IsSaleChecked(item),
                    item.kind == ForgeSaleItemType.Equipment && IsEquipped(item.instanceId));
                if (item.kind != ForgeSaleItemType.Equipment)
                    cells[i].SetSaleQuantity(checkedResources.TryGetValue(item.Key, out var chosen) ? chosen.quantity : 0, item.quantity);
            }
        }
    }
}
