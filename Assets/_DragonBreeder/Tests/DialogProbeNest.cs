#if UNITY_EDITOR
using System;
using DragonBreeder.Lobby;
namespace DragonBreeder.Tests
{
    public sealed class DialogProbeNest : NestOperations
    {
        public int calls;
        public NestOperationRequest lastRequest;
        public Action<NestOperationResult> completion;
        public override void Preview(NestOperationRequest request, Action<NestOperationPreview> done) => done(new NestOperationPreview
        { canExecute = true, hasGoldCost = true, goldCost = 100, hasChance = true, chancePercent = 50, quoteId = "ui-test-quote" });
        public override void Execute(NestOperationRequest request, string quoteId, Action<NestOperationResult> done)
        { calls++; lastRequest = request; completion = done; }
    }
}
#endif
