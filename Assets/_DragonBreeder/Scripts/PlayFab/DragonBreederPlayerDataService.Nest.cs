using System;

namespace DragonBreeder.Backend
{
    public sealed partial class DragonBreederPlayerDataService
    {
        internal static bool UsesServerTimedJobs
        {
            get
            {
#if UNITY_EDITOR
                return PlayFabLoginService.IsUsingDevelopmentApi;
#else
                return false;
#endif
            }
        }

        internal static double TimedJobUtc
        {
            get
            {
#if UNITY_EDITOR
                if (UsesServerTimedJobs) return DragonBreederDevApi.UtcNow;
#endif
                return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000d;
            }
        }

        internal void ExecuteTimedCommand(string command, string requestId, object args, Action<DragonBreederCommandResult> complete)
        {
            if (!IsReady || !UsesServerTimedJobs) { complete(Fail("SERVER_TIMED_COMMAND_UNAVAILABLE")); return; }
            Enqueue(command, requestId, args, result =>
            {
                if (result.code == "QUEST_STATE_CONFLICT") LoadSnapshot();
                complete(result);
            });
        }

        public void SkipNestHatching(string jobId, long maximumRuby, Action<DragonBreederCommandResult> complete)
        {
            if (!IsReady || string.IsNullOrEmpty(jobId) || maximumRuby < 1 || maximumRuby > int.MaxValue)
            { complete?.Invoke(Fail("INVALID_NEST_SKIP")); return; }
            string requestId = Guid.NewGuid().ToString("N");
            Enqueue("DB_SkipNestHatching", requestId, new { requestId, jobId, maximumRuby }, complete);
        }
    }
}
