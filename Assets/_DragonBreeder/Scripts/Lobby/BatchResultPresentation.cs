using System;
using System.Text;
using DragonBreeder.Backend;

namespace DragonBreeder.Lobby
{
    public static class BatchResultPresentation
    {
        public static string Format(BatchAttemptResult[] results, int attempted, string stopReason)
        {
            if (results == null || results.Length != attempted || attempted < 1)
                return "회차별 결과를 확인할 수 없습니다. 보유 내역을 확인해 주세요.";
            var text = new StringBuilder();
            text.Append("진행 ").Append(attempted).Append("회\n");
            for (int i = 0; i < results.Length; i++)
            {
                var row = results[i];
                if (row == null || row.attempt != i + 1)
                    return "회차별 결과를 확인할 수 없습니다. 보유 내역을 확인해 주세요.";
                text.Append(row.attempt).Append("회 · ").Append(row.succeeded ? "성공" : "실패")
                    .Append(" · ").Append(row.beforeLevel).Append(" → ").Append(row.afterLevel)
                    .Append(" · 골드 ").Append(row.goldSpent.ToString("N0"));
                if (row.materialSpent > 0) text.Append(" · 재료 ").Append(row.materialSpent);
                text.Append('\n');
            }
            string reason = stopReason switch
            {
                "MAX_LEVEL" => "상한 도달", "NO_GOLD" => "골드 부족", "NO_MINERALS" => "광물 부족",
                "NO_MATERIALS" => "재료 부족", "CHUNK_LIMIT" => "요청 횟수 완료", _ => null
            };
            if (reason != null) text.Append("종료: ").Append(reason);
            return text.ToString();
        }
    }
}
