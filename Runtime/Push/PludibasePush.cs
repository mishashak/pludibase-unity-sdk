using System;
using System.Text;
using System.Threading.Tasks;

namespace Pludibase
{
    /// <summary>
    /// FCM 푸시 기기 토큰 등록·수신 동의 변경·해제 API (<c>/v1/push/*</c>).
    /// <c>playerId</c>를 생략하면 <see cref="PludibaseClient.CurrentAliasId"/>(<c>x-talo-alias</c>)를 자동 사용한다.
    /// </summary>
    public static class PludibasePush
    {
        /// <summary>FCM 기기 토큰 및 수신 동의 초기값 등록/갱신.</summary>
        public static async Task<string> RegisterToken(
            string token,
            string platform = "android",
            string playerId = null,
            string locale = null,
            string timezone = null,
            bool? pushEnabled = null,
            bool? marketingEnabled = null,
            bool? nightPushEnabled = null,
            int? aliasId = null)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new PludibaseException("FCM token은 필수입니다.");
            }
            var hasAlias = (aliasId ?? PludibaseClient.CurrentAliasId).HasValue;
            if (string.IsNullOrWhiteSpace(playerId) && !hasAlias)
            {
                throw new PludibaseException("playerId 또는 PludibaseClient.SetAlias 설정이 필요합니다.");
            }

            var sb = new StringBuilder("{");
            sb.Append("\"token\":").Append(Quote(token.Trim()));
            sb.Append(",\"platform\":").Append(Quote(string.IsNullOrWhiteSpace(platform) ? "android" : platform.Trim().ToLowerInvariant()));
            if (!string.IsNullOrWhiteSpace(playerId)) sb.Append(",\"playerId\":").Append(Quote(playerId.Trim()));
            if (!string.IsNullOrWhiteSpace(locale)) sb.Append(",\"locale\":").Append(Quote(locale.Trim()));
            if (!string.IsNullOrWhiteSpace(timezone)) sb.Append(",\"timezone\":").Append(Quote(timezone.Trim()));
            if (pushEnabled.HasValue) sb.Append(",\"pushEnabled\":").Append(pushEnabled.Value ? "true" : "false");
            if (marketingEnabled.HasValue) sb.Append(",\"marketingEnabled\":").Append(marketingEnabled.Value ? "true" : "false");
            if (nightPushEnabled.HasValue) sb.Append(",\"nightPushEnabled\":").Append(nightPushEnabled.Value ? "true" : "false");
            sb.Append('}');

            return await PludibaseHttp.Send("PUT", "/v1/push/token", sb.ToString(), aliasId);
        }

        /// <summary>인게임 설정 화면에서 일반/마케팅/야간 푸시 수신 동의를 갱신.</summary>
        public static async Task<string> UpdatePreferences(
            bool? pushEnabled = null,
            bool? marketingEnabled = null,
            bool? nightPushEnabled = null,
            string playerId = null,
            string token = null,
            int? aliasId = null)
        {
            var hasAlias = (aliasId ?? PludibaseClient.CurrentAliasId).HasValue;
            if (string.IsNullOrWhiteSpace(playerId) && !hasAlias)
            {
                throw new PludibaseException("playerId 또는 PludibaseClient.SetAlias 설정이 필요합니다.");
            }

            var sb = new StringBuilder("{");
            var first = true;
            void Field(string name, string rawValue)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(name).Append("\":").Append(rawValue);
            }

            if (!string.IsNullOrWhiteSpace(playerId)) Field("playerId", Quote(playerId.Trim()));
            if (!string.IsNullOrWhiteSpace(token)) Field("token", Quote(token.Trim()));
            if (pushEnabled.HasValue) Field("pushEnabled", pushEnabled.Value ? "true" : "false");
            if (marketingEnabled.HasValue) Field("marketingEnabled", marketingEnabled.Value ? "true" : "false");
            if (nightPushEnabled.HasValue) Field("nightPushEnabled", nightPushEnabled.Value ? "true" : "false");
            sb.Append('}');

            return await PludibaseHttp.Send("PUT", "/v1/push/preferences", sb.ToString(), aliasId);
        }

        /// <summary>로그아웃·기기 해제 시 토큰 비활성화.</summary>
        public static async Task UnregisterToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new PludibaseException("token은 필수입니다.");
            }
            await PludibaseHttp.Send(
                "DELETE",
                "/v1/push/token?token=" + Uri.EscapeDataString(token.Trim()),
                null);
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
}
