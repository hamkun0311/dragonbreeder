using System;
using System.Linq;
using DragonBreeder.Backend;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public static class DragonUsage
    {
        public static bool InLoadout(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            var data = DragonBreederPlayerDataService.Instance?.Data;
            return (data?.ActiveLoadout()?.dragonIds ?? Array.Empty<string>()).Contains(id) ||
                (data?.Loadout?.entries ?? Array.Empty<DragonBreederLoadoutEntry>())
                .Any(e => (e?.dragonIds ?? Array.Empty<string>()).Contains(id));
        }

        public static bool InNest(string id) => !string.IsNullOrEmpty(id) &&
            UnityEngine.Object.FindObjectsByType<NestScreenController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Any(n => n.IsDragonRegistered(id));

        public static bool InQuest(string id, int exceptSlot = -1)
        {
            if (string.IsNullOrEmpty(id)) return false;
            var quest = DragonBreederPlayerDataService.Instance?.Data?.Quest;
            if ((quest?.slots ?? Array.Empty<DragonBreederQuestSlot>()).Any(s => s != null && s.index != exceptSlot && s.dragonId == id)) return true;
            var legacy = quest?.slots?.Length > 0 ? Array.Empty<string>() : quest?.dispatchSlots ?? Array.Empty<string>();
            for (int i = 0; i < legacy.Length; i++)
                if (i != exceptSlot && legacy[i] == id) return true;
            return UnityEngine.Object.FindObjectsByType<QuestScreenController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Any(q => q.IsDragonRegistered(id, exceptSlot));
        }
    }
}
