#if UNITY_EDITOR
using System;
using DragonBreeder.Lobby;
namespace DragonBreeder.Tests
{
    public sealed class DialogProbeUpgrade : ForgeUpgradeOperations
    {
        public int calls;
        public Action<ForgeUpgradeResult> completion;
        public override void Preview(string main, string one, string two, Action<ForgeUpgradePreview> done) => done(new ForgeUpgradePreview
        { canManual = true, canAutomatic = true, hasChance = true, chancePercent = 50, hasGoldCost = true, goldCost = 100 });
        public override void Execute(bool automatic, string main, string one, string two, Action<ForgeUpgradeResult> done)
        { calls++; completion = done; }
    }
}
#endif
