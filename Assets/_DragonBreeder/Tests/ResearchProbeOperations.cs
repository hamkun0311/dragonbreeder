#if UNITY_EDITOR
using System;
using DragonBreeder.Lobby;
namespace DragonBreeder.Tests
{
    // In-memory UI probe; never added to a saved scene or built into players.
    public sealed class ResearchProbeOperations : ResearchOperations
    {
        public ResearchState[] state;
        public int calls;
        public int snapshotReads;
        public string lastId, lastRevision;
        public Action<ResearchResult> completion;
        public override ResearchState[] Snapshot { get { snapshotReads++; return state; } }
        public override void Execute(string id, string revision, Action<ResearchResult> done)
        { calls++; lastId = id; lastRevision = revision; completion = done; }
        public void Publish() => NotifyChanged();
    }
}
#endif
