using System;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Pludibase
{
    /// <summary>
    /// 쿠폰 사용 API (<c>POST /v1/coupons/redeem</c>).
    /// <c>playerId</c>를 직접 넘기거나, 로그인 후 <see cref="PludibaseClient.CurrentAliasId"/>가 설정되어 있으면 생략할 수 있다.
    /// 보상 페이로드는 게임별 자유 JSON이므로 <see cref="CouponRedeemResult.rawJson"/>에서 파싱해 지급한다.
    /// </summary>
    public static class PludibaseCoupons
    {
        public static async Task<CouponRedeemResult> Redeem(
            string code,
            string playerId = null,
            int? aliasId = null)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                throw new PludibaseException("쿠폰 코드는 필수입니다.");
            }

            var hasAlias = (aliasId ?? PludibaseClient.CurrentAliasId).HasValue;
            if (string.IsNullOrWhiteSpace(playerId) && !hasAlias)
            {
                throw new PludibaseException("playerId 또는 PludibaseClient.SetAlias 설정이 필요합니다.");
            }

            var sb = new StringBuilder("{\"code\":");
            sb.Append(Quote(code.Trim()));
            if (!string.IsNullOrWhiteSpace(playerId))
            {
                sb.Append(",\"playerId\":").Append(Quote(playerId.Trim()));
            }
            sb.Append('}');

            var raw = await PludibaseHttp.Post("/v1/coupons/redeem", sb.ToString(), aliasId);
            var parsed = JsonUtility.FromJson<CouponRedeemResult>(raw) ?? new CouponRedeemResult();
            parsed.rawJson = raw;
            return parsed;
        }

        private static string Quote(string value)
        {
            var sb = new StringBuilder("\"", (value?.Length ?? 0) + 2);
            foreach (var c in value ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }
    }

    [Serializable]
    public class CouponRedeemResult
    {
        public bool redeemed;
        public int redemptionId;
        public int campaignId;
        public string campaignName;
        public string code;
        public string playerId;
        public string redeemedAt;
        [NonSerialized]
        public string rawJson;
    }
}
