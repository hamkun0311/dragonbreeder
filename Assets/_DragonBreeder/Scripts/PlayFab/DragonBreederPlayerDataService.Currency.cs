namespace DragonBreeder.Backend
{
    public sealed partial class DragonBreederPlayerDataService
    {
        private void ApplyCurrencyResult(DragonBreederCommandResult result, DragonBreeder.Lobby.CurrencyFlow.Origin origin)
        {
            int gold = playerData.Gold, ruby = playerData.Ruby;
            playerData.Apply(result);
            DragonBreeder.Lobby.CurrencyFlow.Notify(gold, ruby, playerData.Gold, playerData.Ruby, origin,
                result?.codexRewardRuby > 0 ? result.codexRewardForms : null);
        }
    }
}
