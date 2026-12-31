using System;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public enum NestOperationKind { Growth, Breeding, Hatching, Fusion }

    [Serializable]
    public sealed class NestOperationRequest
    {
        public NestOperationKind kind;
        public bool automatic;
        public int maxAttempts = 1;
        public string[] dragonIds;
        public string eggGrade;
        public int eggQuantity;
        public int hatchSlot;
        public string Key => kind + ":" + automatic + ":" + maxAttempts + ":" + string.Join(",", dragonIds ?? Array.Empty<string>()) + ":" + eggGrade + ":" + eggQuantity + ":" + hatchSlot;
    }

    [Serializable]
    public sealed class NestOperationPreview
    {
        public bool canExecute, hasGoldCost, hasChance;
        public long goldCost, totalGoldCost;
        public int maxAttempts;
        public double chancePercent;
        public string quoteId, details, consumption, risk;
    }

    [Serializable]
    public sealed class NestOperationResult
    {
        public bool ok, hasOutcome, succeeded;
        public bool jobStarted;
        public string dragonId;
        public string title, details;
        public int attempted;
        public string stoppedBy;
        public DragonBreeder.Backend.BatchAttemptResult[] attemptResults;
    }

    // Attach an authoritative provider to Canvas_Lobby when the nest APIs exist.
    // Execute must revalidate the quote and apply returned PlayerData before its
    // callback. Timed jobs return their start/claim state, never a fabricated hatch.
    public abstract class NestOperations : MonoBehaviour
    {
        public abstract void Preview(NestOperationRequest request, Action<NestOperationPreview> complete);
        public abstract void Execute(NestOperationRequest request, string quoteId, Action<NestOperationResult> complete);
        public virtual NestJobView[] Jobs(NestOperationKind kind) => Array.Empty<NestJobView>();
        public virtual int UnlockedHatchSlots => 1;
        public virtual bool CanUnlockHatchSlot(int slot) => false;
        public virtual void UnlockHatchSlot(int slot, Action<NestOperationResult> complete) =>
            complete(new NestOperationResult { details = "부화 슬롯을 해금할 수 없습니다." });
        public virtual void Claim(string jobId, Action<NestOperationResult> complete) =>
            complete(new NestOperationResult { details = "작업 결과를 확인할 수 없습니다." });
        public virtual bool TryHatchSkipCost(string jobId, out long ruby) { ruby = 0; return false; }
        public virtual void SkipHatching(string jobId, long maximumRuby, Action<NestOperationResult> complete) =>
            complete(new NestOperationResult { details = "부화 시간 단축 비용을 확인할 수 없습니다." });
    }

    [Serializable]
    public sealed class NestJobView
    {
        public string id;
        public int slot;
        public string eggGrade;
        public NestOperationKind kind;
        public double remainingSeconds;
    }
}
