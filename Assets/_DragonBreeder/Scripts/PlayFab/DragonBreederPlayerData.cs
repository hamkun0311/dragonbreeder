using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonBreeder.Backend
{
    public static class DragonBreederDataKeys
    {
        public const string Profile = "DB_Profile_v1";
        public const string Characters = "DB_Characters_v1";
        public const string Loadout = "DB_Loadout_v1";
        public const string Resources = "DB_Resources_v1";
        public const string Progress = "DB_Progress_v1";
        public const string Quest = "DB_Quest_v1";
        public const string Nest = "DB_Nest_v1";
        public const string CodexRewards = "DB_CodexRewards_v1";
        public const string DragonsPrefix = "DB_Dragons_";
        public const string EquipmentPrefix = "DB_Equipment_";
    }

    [Serializable]
    public sealed class DragonBreederProfile
    {
        public int schemaVersion;
        public string createdAtUtc;
        public string activeClassId;
    }

    [Serializable]
    public sealed class DragonBreederCharacter
    {
        public string classId;
        public string attackMasteryLevel;
        public string hpMasteryLevel;
    }

    [Serializable]
    public sealed class DragonBreederCharacters
    {
        public int schemaVersion;
        public DragonBreederCharacter[] entries;
    }

    [Serializable]
    public sealed class DragonBreederDragon
    {
        public string instanceId;
        public string speciesId;
        public string grade;
        public string level;
        public string[] skillIds;
        public DragonBreederDragonSkillValue[] skillValues;
        public string investedGold;
        public bool locked;
    }

    [Serializable]
    public sealed class DragonBreederDragonSkillValue
    {
        public string id;
        // Value at baseLevel. Missing/zero baseLevel means Lv.1 for older records.
        public string basePercent;
        public int baseLevel;
    }

    [Serializable]
    public sealed class DragonBreederDragonPage
    {
        public int schemaVersion;
        public DragonBreederDragon[] items;
    }

    [Serializable]
    public sealed class DragonBreederNest
    {
        public int schemaVersion = 1;
        public DragonBreederNestJob[] jobs = Array.Empty<DragonBreederNestJob>();
        public int unlockedHatchSlots = 1;
    }

    [Serializable]
    public sealed class DragonBreederNestJob
    {
        public string id, kind;
        public int slot;
        public long completedAtUtc;
        public bool succeeded;
        public DragonBreederDragon reward;
    }

    [Serializable]
    public sealed class DragonBreederEquipmentOption
    {
        public string id;
        public string value;
    }

    [Serializable]
    public sealed class DragonBreederEquipment
    {
        public string instanceId;
        public string itemType;
        public string equipmentSlot;
        public string grade;
        public string enhancementLevel;
        public DragonBreederEquipmentOption[] options;
        public bool locked;
    }

    [Serializable]
    public sealed class DragonBreederEquipmentPage
    {
        public int schemaVersion;
        public DragonBreederEquipment[] items;
    }

    [Serializable]
    public sealed class DragonBreederResourceStack
    {
        public string grade;
        public string resourceId;
        public int quantity;
    }

    [Serializable]
    public sealed class DragonBreederResources
    {
        public int schemaVersion;
        public DragonBreederResourceStack[] eggs;
        public DragonBreederResourceStack[] minerals;
        public DragonBreederResourceStack[] scrollFragments;
    }

    [Serializable]
    public sealed class DragonBreederPity
    {
        public string system;
        public string grade;
        public int failures;
    }

    [Serializable]
    public sealed class DragonBreederProgress
    {
        public int schemaVersion;
        public string unlockedRegionId;
        public string[] research;
        public string[] codex;
        public DragonBreederPity[] pity;
    }

    [Serializable]
    public sealed class DragonBreederCodexRewards
    {
        public int schemaVersion = 1;
        public string[] paidAdultForms = Array.Empty<string>();
    }

    [Serializable]
    public sealed class DragonBreederQuest
    {
        public double lastAccrualUtc;
        public int schemaVersion;
        public string[] dispatchSlots;
        public DragonBreederQuestSlot[] slots;
        public string revision;
    }

    [Serializable]
    public sealed class DragonBreederQuestSlot
    {
        public int index;
        public bool unlocked;
        public string dragonId;
        public long accruedGold;
        public double productionSeconds;
        public long hourlyGold;
        public long unlockCost;
    }

    [Serializable]
    public sealed class DragonBreederLoadoutEntry
    {
        public string classId;
        public string[] equipmentIds;
        public string[] dragonIds;
    }

    [Serializable]
    public sealed class DragonBreederLoadout
    {
        public int schemaVersion;
        public DragonBreederLoadoutEntry[] entries;
    }

    [Serializable]
    public sealed class DragonBreederDataChange
    {
        public string key;
        public string json;
    }

    [Serializable]
    public sealed class DragonBreederBalanceChange
    {
        public string code;
        public int value;
    }

    [Serializable]
    public sealed class BatchAttemptResult
    {
        public int attempt, beforeLevel, afterLevel;
        public bool succeeded;
        public long goldSpent;
        public int materialSpent;
    }

    [Serializable]
    public sealed class DragonGrowthPlan
    {
        public int startLevel, maxLevel, maxAttempts;
        public long goldCost, totalGoldCost;
        public int materialPerAttempt;
        public string materialKind, materialGrade, materialResourceId, ruleKey;
    }

    [Serializable]
    public sealed class DragonBreederCommandResult
    {
        // JsonUtility materializes null nested classes as empty objects. In server
        // replies null means "no pending receipt" and must stay null for purchase/recovery.
        public static DragonBreederCommandResult ParseServerJson(string json) =>
            Newtonsoft.Json.JsonConvert.DeserializeObject<DragonBreederCommandResult>(json);

        public bool ok;
        public bool reloadRequired;
        public string code;
        public string message;
        public double retryAfterSeconds;
        public string displayName;
        public long? saleGold;
        public int attempted;
        public int succeeded;
        public string stoppedBy;
        public BatchAttemptResult[] attemptResults;
        public DragonGrowthPlan growthPlan;
        public int codexRewardRuby;
        public string[] codexRewardForms;
        public DragonBreeder.Lobby.ShopState shopState;
        public DragonBreeder.Lobby.ShopQuote shopQuote;
        public DragonBreeder.Lobby.ShopPurchaseResult shopResult;
        public bool shopRequestFound;
        public string dragonId;
        public bool nestSucceeded;
        public DragonBreederDataChange[] changes;
        public DragonBreederBalanceChange[] balances;
    }

    public sealed class DragonBreederPlayerData
    {
        public IReadOnlyDictionary<string, string> DocumentSnapshot() => new Dictionary<string, string>(documents);
        public string DocumentJson(string key) => documents.TryGetValue(key, out var json) ? json : null;
        private readonly Dictionary<string, string> documents = new Dictionary<string, string>();
        private readonly Dictionary<string, DragonBreederLoadoutEntry> loadoutDrafts = new Dictionary<string, DragonBreederLoadoutEntry>();
        private string activeClassDraft;
        private readonly DragonCodexHistory codexHistory = new DragonCodexHistory();
        public IReadOnlyCollection<string> DiscoveredDragonForms => codexHistory.Entries;

        public string PlayFabId { get; private set; }
        public string DisplayName { get; private set; }
        public int Gold { get; private set; }
        public int Ruby { get; private set; }
        public DragonBreederProfile ServerProfile => Read<DragonBreederProfile>(DragonBreederDataKeys.Profile);
        public DragonBreederProfile Profile
        {
            get
            {
                DragonBreederProfile profile = ServerProfile;
                if (profile != null && activeClassDraft != null) profile.activeClassId = activeClassDraft;
                return profile;
            }
        }
        public DragonBreederCharacters Characters => Read<DragonBreederCharacters>(DragonBreederDataKeys.Characters);
        public DragonBreederLoadout Loadout => Read<DragonBreederLoadout>(DragonBreederDataKeys.Loadout);
        public DragonBreederResources Resources => Read<DragonBreederResources>(DragonBreederDataKeys.Resources);
        public DragonBreederProgress Progress => Read<DragonBreederProgress>(DragonBreederDataKeys.Progress);
        public DragonBreederCodexRewards CodexRewards => Read<DragonBreederCodexRewards>(DragonBreederDataKeys.CodexRewards);
        public DragonBreederQuest Quest => Read<DragonBreederQuest>(DragonBreederDataKeys.Quest);
        public bool HasProfile => Profile != null;
        public bool HasProfileDocument => documents.ContainsKey(DragonBreederDataKeys.Profile);

        public void SetDisplayName(string displayName)
        {
            DisplayName = displayName;
        }

        public void Replace(string playFabId, string displayName, int gold, int ruby,
            Dictionary<string, PlayFab.ClientModels.UserDataRecord> readOnlyData)
        {
            ObserveCodex();
            if (PlayFabId != playFabId) ClearLoadoutDraft();
            documents.Clear();
            PlayFabId = playFabId;
            DisplayName = displayName;
            Gold = gold;
            Ruby = ruby;
            foreach (KeyValuePair<string, PlayFab.ClientModels.UserDataRecord> entry in readOnlyData ??
                new Dictionary<string, PlayFab.ClientModels.UserDataRecord>())
            {
                if (entry.Key.StartsWith("DB_", StringComparison.Ordinal) && entry.Value != null)
                    documents[entry.Key] = entry.Value.Value;
            }
            ObserveCodex();
        }

        public void Apply(DragonBreederCommandResult result)
        {
            if (result == null || !result.ok) return;
            ObserveCodex();
            if (!string.IsNullOrEmpty(result.displayName)) DisplayName = result.displayName;
            if (result.changes != null)
            {
                foreach (DragonBreederDataChange change in result.changes)
                {
                    if (change != null && !string.IsNullOrEmpty(change.key))
                        documents[change.key] = change.json;
                }
            }
            if (result.balances != null)
            {
                foreach (DragonBreederBalanceChange balance in result.balances)
                {
                    if (balance == null) continue;
                    if (balance.code == "GD") Gold = balance.value;
                    if (balance.code == "RB") Ruby = balance.value;
                }
            }
            ObserveCodex();
        }

        private void ObserveCodex() => codexHistory.Observe(PlayFabId,
            System.Linq.Enumerable.Concat(Progress?.codex ?? Array.Empty<string>(), CodexRewards?.paidAdultForms ?? Array.Empty<string>()), DragonItems());

        public T Read<T>(string key) where T : class
        {
            if (!documents.TryGetValue(key, out string json) || string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<T>(json); }
            catch (Exception exception)
            {
                Debug.LogError($"Invalid PlayerData document {key}: {exception.Message}");
                return null;
            }
        }

        public DragonBreederDragon FindDragon(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return null;
            foreach (KeyValuePair<string, string> entry in documents)
            {
                if (!entry.Key.StartsWith(DragonBreederDataKeys.DragonsPrefix, StringComparison.Ordinal)) continue;
                DragonBreederDragonPage page = Read<DragonBreederDragonPage>(entry.Key);
                if (page?.items == null) continue;
                foreach (DragonBreederDragon dragon in page.items)
                    if (dragon != null && dragon.instanceId == instanceId) return dragon;
            }
            return null;
        }

        public DragonBreederEquipment FindEquipment(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return null;
            foreach (KeyValuePair<string, string> entry in documents)
            {
                if (!entry.Key.StartsWith(DragonBreederDataKeys.EquipmentPrefix,
                        StringComparison.Ordinal)) continue;
                DragonBreederEquipmentPage page = Read<DragonBreederEquipmentPage>(entry.Key);
                if (page?.items == null) continue;
                foreach (DragonBreederEquipment equipment in page.items)
                    if (equipment != null && equipment.instanceId == instanceId) return equipment;
            }
            return null;
        }

        public string FindEquipmentPageKey(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return null;
            foreach (KeyValuePair<string, string> entry in documents)
            {
                if (!entry.Key.StartsWith(DragonBreederDataKeys.EquipmentPrefix,
                        StringComparison.Ordinal)) continue;
                DragonBreederEquipmentPage page = Read<DragonBreederEquipmentPage>(entry.Key);
                if (page?.items == null) continue;
                foreach (DragonBreederEquipment equipment in page.items)
                    if (equipment != null && equipment.instanceId == instanceId) return entry.Key;
            }
            return null;
        }

        public string FindDragonPageKey(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return null;
            foreach (KeyValuePair<string, string> entry in documents)
            {
                if (!entry.Key.StartsWith(DragonBreederDataKeys.DragonsPrefix, StringComparison.Ordinal)) continue;
                DragonBreederDragonPage page = Read<DragonBreederDragonPage>(entry.Key);
                if (page?.items == null) continue;
                foreach (DragonBreederDragon dragon in page.items)
                    if (dragon != null && dragon.instanceId == instanceId) return entry.Key;
            }
            return null;
        }

        public IEnumerable<DragonBreederDragon> DragonItems()
        {
            foreach (KeyValuePair<string, string> entry in documents)
            {
                if (!entry.Key.StartsWith(DragonBreederDataKeys.DragonsPrefix, StringComparison.Ordinal)) continue;
                DragonBreederDragonPage page = Read<DragonBreederDragonPage>(entry.Key);
                if (page?.items == null) continue;
                foreach (DragonBreederDragon dragon in page.items)
                    if (dragon != null) yield return dragon;
            }
        }

        public IEnumerable<DragonBreederEquipment> EquipmentItems()
        {
            foreach (KeyValuePair<string, string> entry in documents)
            {
                if (!entry.Key.StartsWith(DragonBreederDataKeys.EquipmentPrefix, StringComparison.Ordinal)) continue;
                DragonBreederEquipmentPage page = Read<DragonBreederEquipmentPage>(entry.Key);
                if (page?.items == null) continue;
                foreach (DragonBreederEquipment equipment in page.items)
                    if (equipment != null) yield return equipment;
            }
        }

        public DragonBreederLoadoutEntry ServerLoadout(string classId)
        {
            foreach (DragonBreederLoadoutEntry entry in Loadout?.entries ?? Array.Empty<DragonBreederLoadoutEntry>())
                if (entry != null && entry.classId == classId) return entry;
            return null;
        }

        public DragonBreederLoadoutEntry ServerActiveLoadout() => ServerLoadout(ServerProfile?.activeClassId);

        public DragonBreederLoadoutEntry ActiveLoadout()
        {
            string classId = Profile?.activeClassId;
            if (classId == null) return null;
            return loadoutDrafts.TryGetValue(classId, out var draft) ? draft : ServerLoadout(classId);
        }

        public bool HasLoadoutDraft => loadoutDrafts.Count > 0 ||
            (activeClassDraft != null && activeClassDraft != ServerProfile?.activeClassId);
        public IEnumerable<DragonBreederLoadoutEntry> LoadoutDrafts => loadoutDrafts.Values;

        public bool StageActiveClass(string classId)
        {
            bool owned = false;
            foreach (DragonBreederCharacter character in Characters?.entries ?? Array.Empty<DragonBreederCharacter>())
                if (character != null && character.classId == classId) owned = true;
            if (!owned || ServerLoadout(classId) == null || ServerProfile == null) return false;
            activeClassDraft = classId;
            return true;
        }

        public bool StageLoadoutSlot(string kind, int index, string instanceId)
        {
            DragonBreederLoadoutEntry current = ActiveLoadout();
            if (current?.equipmentIds == null || current.dragonIds == null) return false;
            string[] slots = kind == "equipment" ? current.equipmentIds :
                kind == "dragon" ? current.dragonIds : null;
            if (slots == null || index < 0 || index >= slots.Length) return false;
            if (!loadoutDrafts.TryGetValue(current.classId, out var loadoutDraft))
                loadoutDrafts[current.classId] = loadoutDraft = new DragonBreederLoadoutEntry
                {
                    classId = current.classId,
                    equipmentIds = (string[])current.equipmentIds.Clone(),
                    dragonIds = (string[])current.dragonIds.Clone()
                };
            slots = kind == "equipment" ? loadoutDraft.equipmentIds : loadoutDraft.dragonIds;
            if (!string.IsNullOrEmpty(instanceId))
                for (int i = 0; i < slots.Length; i++)
                    if (i != index && slots[i] == instanceId) slots[i] = null;
            slots[index] = instanceId;
            return true;
        }

        public void ClearLoadoutDraft()
        {
            loadoutDrafts.Clear();
            activeClassDraft = null;
        }
    }
}
