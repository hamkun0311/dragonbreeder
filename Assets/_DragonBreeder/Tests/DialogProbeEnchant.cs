#if UNITY_EDITOR
using System;
using DragonBreeder.Lobby;
namespace DragonBreeder.Tests
{
    // Explicit Play Mode UI test only; never calls a server or ships in a player.
    public sealed class DialogProbeEnchant : ForgeEnchantOperations
    {
        public int calls;
        public Action<ForgeEnchantExecutionResult> completion;
        public override void Preview(string main, string material, Action<ForgeEnchantPreview> done) => done(new ForgeEnchantPreview
        { canManual = true, canAutomatic = true, canGuaranteed = true, hasChance = true, chancePercent = 50, hasGoldCost = true, goldCost = 100, hasRubyCost = true, rubyCost = 1 });
        public override void Execute(ForgeEnchantMode mode, string main, string material, Action<ForgeEnchantExecutionResult> done)
        { calls++; completion = done; }
    }
}
#endif
