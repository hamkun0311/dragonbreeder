#if UNITY_EDITOR
using System;
using DragonBreeder.Lobby;
namespace DragonBreeder.Tests
{
    public sealed class DialogProbeSell : ForgeSellOperations
    {
        public int calls;
        public Action<ForgeSellResult> completion;
        public override void Preview(string[] ids, Action<ForgeSellPreview> done) => done(new ForgeSellPreview { canSell = true, hasGold = true, totalGold = 200 });
        public override void Execute(string[] ids, Action<ForgeSellResult> done) { calls++; completion = done; }
        public override void PreviewItems(ForgeSaleItem[] items, Action<ForgeSellPreview> done) => Preview(Array.Empty<string>(), done);
        public override void ExecuteItems(ForgeSaleItem[] items, Action<ForgeSellResult> done) { calls++; completion = done; }
    }
}
#endif
