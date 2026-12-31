using System;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    [Serializable]
    public sealed class ResearchState
    {
        public string id, revision, currentEffect, nextEffect, notice;
        public int level, requiredFragments;
        public long goldCost;
        public bool hasQuote, canResearch, maxLevel;
    }

    public sealed class ResearchResult
    {
        public bool success;
        public string message;
    }

    // An authoritative provider must apply returned player data and update Snapshot
    // before completion. It owns cost/level validation and idempotent execution.
    // Progress.research is opaque legacy data: the UI never guesses its encoding.
    public abstract class ResearchOperations : MonoBehaviour
    {
        public abstract ResearchState[] Snapshot { get; }
        public event Action Changed;
        protected void NotifyChanged() => Changed?.Invoke();
        public abstract void Execute(string scrollId, string revision, Action<ResearchResult> completion);
    }
}
