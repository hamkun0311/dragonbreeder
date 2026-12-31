#if UNITY_EDITOR
using System;
using UnityEngine;

namespace DragonBreeder.Backend
{
    [Serializable]
    public sealed class DeveloperInventoryEntry
    {
        public string kind, itemId, grade;
        public int quantity = 1, level = 1, enhancementLevel, optionValue = 1, optionCount = 1, skillCount = 1, investedGold;
        public bool locked;
    }

    [Serializable]
    public sealed class DeveloperInventoryRequest
    {
        public string requestId;
        public DeveloperInventoryEntry[] entries;
    }

    public sealed partial class DragonBreederPlayerDataService
    {
        public string DeveloperInventoryUnavailableReason
        {
            get
            {
                if (!Application.isPlaying) return "일반 Play Mode에서 로그인한 뒤 사용할 수 있습니다.";
                if (DragonBreeder.Testing.OfflineUiSession.Enabled) return "오프라인 UI 테스트에서는 실제 인벤토리를 변경하지 않습니다. 일반 Play Mode를 사용하세요.";
                if (!PlayFabLoginService.IsLoggedIn || !IsReady || Data.Profile == null || Data.PlayFabId != PlayFabLoginService.PlayerId)
                    return "로그인 및 PlayerData 로딩을 기다리고 있습니다.";
                if (Data.HasLoadoutDraft || loadoutCommitPending) return "캐릭터 화면을 닫아 편성 변경을 먼저 반영하세요.";
                if (HasUnsyncedLocalChanges || localSaveSending || pendingLocalSave != null) return "로컬 변경 데이터를 먼저 저장하세요.";
                if (commandInFlight || commands.Count > 0) return "진행 중인 서버 요청이 끝나면 사용할 수 있습니다.";
                return null;
            }
        }

        // Editor-only entry point. The server checks its own enabled flag and
        // account allowlist, creates IDs, appends pages and journals the grant.
        public void GrantDeveloperInventory(DeveloperInventoryRequest request, Action<DragonBreederCommandResult> complete)
        {
            string unavailable = DeveloperInventoryUnavailableReason;
            if (unavailable != null) { complete?.Invoke(Fail("DEVELOPER_CLIENT_NOT_READY", unavailable)); return; }
            if (request == null || string.IsNullOrEmpty(request.requestId) || request.entries == null || request.entries.Length < 1 || request.entries.Length > 20)
            { complete?.Invoke(Fail("INVALID_DEVELOPER_ENTRIES")); return; }
            var snapshot = JsonUtility.FromJson<DeveloperInventoryRequest>(JsonUtility.ToJson(request));
            Enqueue("DB_GrantDeveloperInventory", snapshot.requestId, snapshot, complete);
        }
    }
}
#endif
