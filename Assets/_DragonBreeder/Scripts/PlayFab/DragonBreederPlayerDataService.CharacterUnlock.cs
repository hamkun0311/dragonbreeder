using System;

namespace DragonBreeder.Backend
{
    public sealed partial class DragonBreederPlayerDataService
    {
        public void UnlockCharacter(int index, Action<DragonBreederCommandResult> complete)
        {
            if (!IsReady || loadoutCommitPending || index < 0 || index >= ClassIds.Length)
            { complete?.Invoke(Fail("CHARACTER_NOT_READY")); return; }
            string requestId = Guid.NewGuid().ToString("N");
            shopCommandsPending++;
            Enqueue("DB_UnlockCharacter", requestId, new { requestId, classId = ClassIds[index] }, result => {
                shopCommandsPending--; complete?.Invoke(result);
            });
        }
    }
}
