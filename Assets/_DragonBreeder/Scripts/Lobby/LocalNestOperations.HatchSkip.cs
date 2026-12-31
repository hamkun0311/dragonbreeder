using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using DragonBreeder.Backend;

namespace DragonBreeder.Lobby
{
    public sealed partial class LocalNestOperations
    {
        public override bool TryHatchSkipCost(string jobId, out long ruby)
        {
            ruby = 0;
            if (S?.IsReady != true) return false;
            var job = Jobs(NestOperationKind.Hatching).FirstOrDefault(j => j.id == jobId);
            if (job == null || job.remainingSeconds <= 0) return false;
            var capability = S.LocalMaster?["localCapabilities"]?["nestRubySkip"];
            if (capability?.Type == JTokenType.Boolean && !(bool)capability) return false;
            // This approved fixed-price quote does not depend on cached capability
            // presence. An explicit server disable is still respected; the
            // existing server command validates and charges RB.
            long cost = NestHatchingRules.RubyCost(job.remainingSeconds);
            if (cost < 1 || cost > int.MaxValue) return false;
            ruby = (long)cost; return true;
        }

        public override void SkipHatching(string jobId, long maximumRuby, Action<NestOperationResult> complete)
        {
            if (!TryHatchSkipCost(jobId, out long ruby) || maximumRuby < ruby || S.Data.Ruby < ruby)
            { complete(new NestOperationResult { details = "시간 단축 비용 또는 보유 루비를 확인해 주세요." }); return; }
            // Queueing first commits local Nest changes. RB is charged only by the
            // server journal, and the reward remains unclaimed until explicit claim.
            S.SkipNestHatching(jobId, maximumRuby, result => complete(new NestOperationResult {
                ok = result?.ok == true, jobStarted = result?.ok == true,
                details = result?.ok == true ? "" : "부화 시간을 단축하지 못했습니다. 작업 상태와 보유 루비를 확인해 주세요."
            }));
        }
    }
}
