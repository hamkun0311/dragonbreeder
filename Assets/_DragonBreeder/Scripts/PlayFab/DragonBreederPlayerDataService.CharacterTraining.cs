using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using DragonBreeder.Lobby;

namespace DragonBreeder.Backend
{
    public sealed partial class DragonBreederPlayerDataService
    {
        private bool characterEditing, characterSnapshotRequested, pendingCharacterSnapshot;
        public event Action CharacterSyncStarted;
        public event Action CharacterSyncResponded;
#if UNITY_EDITOR
        private bool offlineTrainingPending;
#endif
        private readonly List<CharacterSaveWaiter> characterSaves = new List<CharacterSaveWaiter>();
        private sealed class CharacterSaveWaiter
        {
            public long revision;
            public Action<DragonBreederCommandResult> done;
        }
        public bool HasCharacterScreenChanges => Data.HasLoadoutDraft || localBefore.ContainsKey(DragonBreederDataKeys.Characters) || localBefore.ContainsKey(DragonBreederDataKeys.Profile) || localBefore.ContainsKey(DragonBreederDataKeys.Loadout)
#if UNITY_EDITOR
            || offlineTrainingPending
#endif
            ;
        public bool CanTrainCharacter(bool attack, out CharacterTrainingRules.Quote quote)
        {
            quote = null;
            var character = Data.Characters?.entries?.SingleOrDefault(c => c.classId == Data.Profile?.activeClassId);
            bool economyReady = CanUseLocalEconomy;
#if UNITY_EDITOR
            economyReady |= IsReady && !commandInFlight && DragonBreeder.Testing.OfflineUiSession.Enabled;
#endif
            if (!characterEditing || !economyReady || loadoutCommitPending || character == null ||
                !CharacterTrainingRules.TryQuote(attack, attack ? character.attackMasteryLevel : character.hpMasteryLevel, out quote) || Data.Gold < quote.cost) return false;
#if UNITY_EDITOR
            if (DragonBreeder.Testing.OfflineUiSession.Enabled) return true;
#endif
            var rules = localMaster?["characterTraining"];
            return (bool?)localMaster?["localCapabilities"]?["characterTraining"] == true &&
                (long?)rules?["percentPerLevel"] == quote.percent && (long?)rules?["growthBaseGold"] == quote.baseCost &&
                (string)rules?["costGrade"] == quote.costGrade && (string)rules?["costFormula"] == DragonGrowthCost.FormulaVersion &&
                (long?)rules?[attack ? "baseAttack" : "baseHp"] == CharacterTrainingRules.BaseValue(attack);
        }
        public bool TrainCharacter(bool attack)
        {
            if (!CanTrainCharacter(attack, out var quote)) return false;
#if UNITY_EDITOR
            if (DragonBreeder.Testing.OfflineUiSession.Enabled) {
                bool changed = DragonBreeder.Testing.OfflineUiSession.Instance.TrainCharacter(Data.Profile.activeClassId, attack);
                offlineTrainingPending |= changed;
                return changed;
            }
#endif
            var document = JObject.Parse(Data.DocumentJson(DragonBreederDataKeys.Characters));
            var row = (document["entries"] as JArray)?.OfType<JObject>().SingleOrDefault(c => (string)c["classId"] == Data.Profile.activeClassId);
            if (row == null) return false;
            row[attack ? "attackMasteryLevel" : "hpMasteryLevel"] = (quote.level + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return ApplyLocalChanges(new[] {new DragonBreederDataChange {key = DragonBreederDataKeys.Characters, json = document.ToString(Newtonsoft.Json.Formatting.None)}}, -quote.cost);
        }
        public void BeginCharacterEditing() => characterEditing = true;
        public void EndCharacterEditing() => characterEditing = false;

        private Dictionary<string, string> FinalCharacterDocuments()
        {
            var profile = JObject.Parse(Data.DocumentJson(DragonBreederDataKeys.Profile));
            var loadout = JObject.Parse(Data.DocumentJson(DragonBreederDataKeys.Loadout));
            profile["activeClassId"] = Data.Profile.activeClassId;
            foreach (var draft in Data.LoadoutDrafts) {
                var row = ((JArray)loadout["entries"]).OfType<JObject>().Single(c => (string)c["classId"] == draft.classId);
                SetFinalSlots(row, "equipmentIds", draft.equipmentIds);
                SetFinalSlots(row, "dragonIds", draft.dragonIds);
            }
            return new Dictionary<string, string> {
                [DragonBreederDataKeys.Profile] = profile.ToString(Newtonsoft.Json.Formatting.None),
                [DragonBreederDataKeys.Loadout] = loadout.ToString(Newtonsoft.Json.Formatting.None),
                [DragonBreederDataKeys.Characters] = Data.DocumentJson(DragonBreederDataKeys.Characters)
            };
        }

        private static void SetFinalSlots(JObject row, string key, string[] slots)
        {
            var final = NormalizeEmptySlots(slots);
            var current = ((JArray)row[key]).Select(value => string.IsNullOrEmpty((string)value) ? null : (string)value);
            if (!current.SequenceEqual(final)) row[key] = JArray.FromObject(final);
        }

        private void StageFinalCharacterState()
        {
            if (!Data.HasLoadoutDraft && !localBefore.ContainsKey(DragonBreederDataKeys.Characters)) return;
            var changes = FinalCharacterDocuments().Where(p => !JToken.DeepEquals(JToken.Parse(Data.DocumentJson(p.Key)), JToken.Parse(p.Value)))
                .Select(p => new DragonBreederDataChange {key = p.Key, json = p.Value}).ToArray();
            if (changes.Length > 0) {
                if (!localChanges.IsDirty) localBaseGold = Data.Gold;
                foreach (var change in changes)
                    if (!localBefore.ContainsKey(change.key)) localBefore[change.key] = Data.DocumentJson(change.key);
                Data.Apply(new DragonBreederCommandResult {ok = true, changes = changes});
                localChanges.Changed(UnityEngine.Time.unscaledTimeAsDouble);
            }
            Data.ClearLoadoutDraft();
            characterSnapshotRequested |= localBefore.ContainsKey(DragonBreederDataKeys.Profile) ||
                localBefore.ContainsKey(DragonBreederDataKeys.Loadout) || localBefore.ContainsKey(DragonBreederDataKeys.Characters);
        }

        public bool CommitCharacterScreenChanges(Action<DragonBreederCommandResult> complete)
        {
            characterEditing = false;
            if (!IsReady || loadoutCommitPending) return false;
#if UNITY_EDITOR
            if (DragonBreeder.Testing.OfflineUiSession.Enabled) {
                var final = FinalCharacterDocuments();
                bool changed = offlineTrainingPending || final.Any(p => !JToken.DeepEquals(JToken.Parse(Data.DocumentJson(p.Key)), JToken.Parse(p.Value)));
                if (!changed) { Data.ClearLoadoutDraft(); return false; }
                loadoutCommitPending = true;
                LocalSyncStarted?.Invoke(MenuUiKey.Character);
                CharacterSyncStarted?.Invoke();
                Send("DB_SaveCharacterState", new {profileJson = final[DragonBreederDataKeys.Profile], loadoutJson = final[DragonBreederDataKeys.Loadout]}, result => {
                    loadoutCommitPending = false;
                    if (result?.ok == true) {
                        offlineTrainingPending = false;
                        ApplyCurrencyResult(result, DragonBreeder.Lobby.CurrencyFlow.Current);
                        Data.ClearLoadoutDraft();
                    }
                    DataChanged?.Invoke();
                    if (result?.ok == true) { LocalSyncResponded?.Invoke(); CharacterSyncResponded?.Invoke(); }
                    complete?.Invoke(result);
                });
                return true;
            }
#endif
            StageFinalCharacterState();
            if (!characterSnapshotRequested) { FlushLocalChanges(menu: MenuUiKey.Character); return false; }
            loadoutCommitPending = true;
            characterSaves.Add(new CharacterSaveWaiter { revision = localChanges.Revision, done = result => {
                loadoutCommitPending = false;
                DataChanged?.Invoke();
                complete?.Invoke(result);
            }});
            FlushLocalChanges(menu: MenuUiKey.Character);
            return true;
        }
        private void CompleteCharacterSaves(long savedRevision, DragonBreederCommandResult result)
        {
            var completed = characterSaves.Where(w => w.revision <= savedRevision).ToArray();
            foreach (var waiter in completed) { characterSaves.Remove(waiter); waiter.done?.Invoke(result); }
        }

        private long CharacterTrainingSpend(Dictionary<string, string> documents)
        {
            if (!documents.TryGetValue(DragonBreederDataKeys.Characters, out var nextJson)) return 0;
            if (!localBefore.ContainsKey(DragonBreederDataKeys.Characters)) return 0;
            try {
                var before = JObject.Parse(localBefore[DragonBreederDataKeys.Characters]);
                var after = JObject.Parse(nextJson);
                long total = 0;
                foreach (var row in ((JArray)after["entries"]).OfType<JObject>()) {
                    var original = ((JArray)before["entries"]).OfType<JObject>().Single(c => (string)c["classId"] == (string)row["classId"]);
                    foreach (bool attack in new[] {true, false}) {
                        string field = attack ? "attackMasteryLevel" : "hpMasteryLevel";
                        if ((string)original[field] == (string)row[field]) continue;
                        if (!CharacterTrainingRules.TryQuote(attack, (string)original[field], out var quote) || !int.TryParse((string)row[field], out int end) || end < quote.level) return -1;
                        if (!CharacterTrainingRules.TryTotalCost(quote.level, end, out long amount)) return -1;
                        total = checked(total + amount);
                        if (total > int.MaxValue) return -1;
                    }
                }
                return total;
            } catch (Exception e) { UnityEngine.Debug.LogWarning("Invalid character training draft: " + e.Message); return -1; }
        }
    }
}
