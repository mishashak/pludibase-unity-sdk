using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Pludibase
{
    /// <summary>
    /// 인앱결제(IAP) 서버검증·주문 조회·지급 확정 API.
    /// 결제 창은 Unity IAP(또는 스토어 플러그인)가 띄우고, 구매 성공 콜백에서 받은 구매 토큰을
    /// <see cref="Verify"/>로 넘기면 백엔드가 스토어(Google Play / App Store / Steam)에 직접 검증한 뒤
    /// 매출을 기록하고 게임 서버 웹훅(<c>purchase.verified</c>)을 발송한다.
    /// </summary>
    public static class PludibasePurchases
    {
        /// <param name="store">Stores.GooglePlay / Stores.AppStore / Stores.Steam.</param>
        /// <param name="productId">스토어에 등록한 상품 ID.</param>
        /// <param name="purchaseToken">Google Play는 purchase token, App Store는 서명된 트랜잭션, Steam은 transid.</param>
        /// <param name="amount">결제 금액(참고값). Google Play/App Store는 백엔드가 스토어 확정가로 덮어쓴다.</param>
        /// <param name="currency">통화 ISO 코드(예: TWD, KRW, USD).</param>
        /// <param name="aliasId">선택. 생략 시 <see cref="PludibaseClient.CurrentAliasId"/> 사용.</param>
        public static async Task<PurchaseResult> Verify(
            string store,
            string productId,
            string purchaseToken,
            double amount,
            string currency,
            int? aliasId = null)
        {
            if (string.IsNullOrEmpty(store) || string.IsNullOrEmpty(productId) || string.IsNullOrEmpty(purchaseToken))
            {
                throw new PludibaseException("store, productId, purchaseToken은 모두 필수입니다.");
            }
            if (!(aliasId ?? PludibaseClient.CurrentAliasId).HasValue)
            {
                throw new PludibaseException(
                    "결제 검증에는 플레이어 별칭이 필요합니다. 로그인 후 PludibaseClient.SetAlias(Talo.CurrentAlias.id)를 호출하세요.");
            }

            var body = JsonUtility.ToJson(new VerifyBody
            {
                store = store,
                productId = productId,
                purchaseToken = purchaseToken,
                amount = amount,
                currency = currency
            });

            var text = await PludibaseHttp.Post("/v1/purchases/verify", body, aliasId);
            return JsonUtility.FromJson<PurchaseResult>(text);
        }

        /// <summary>단건 주문 상태 조회 (<c>GET /v1/purchases/:transactionId</c>).</summary>
        public static async Task<string> GetPurchaseRaw(string transactionId)
        {
            if (string.IsNullOrWhiteSpace(transactionId))
            {
                throw new PludibaseException("transactionId는 필수입니다.");
            }
            return await PludibaseHttp.Get("/v1/purchases/" + Uri.EscapeDataString(transactionId.Trim()));
        }

        /// <summary>
        /// 지급 확정 처리 (<c>POST /v1/purchases/:transactionId/consume</c>).
        /// 실서비스에서는 게임 서버가 아이템 지급 완료 후 서버-투-서버로 호출하는 것을 권장한다.
        /// </summary>
        public static async Task<string> ConsumeRaw(string transactionId)
        {
            if (string.IsNullOrWhiteSpace(transactionId))
            {
                throw new PludibaseException("transactionId는 필수입니다.");
            }
            return await PludibaseHttp.Post(
                "/v1/purchases/" + Uri.EscapeDataString(transactionId.Trim()) + "/consume",
                "{}");
        }

        [Serializable]
        class VerifyBody
        {
            public string store;
            public string productId;
            public string purchaseToken;
            public double amount;
            public string currency;
        }
    }

    /// <summary>서버검증 결과. valid=false면 결제를 지급하지 않는다.</summary>
    [Serializable]
    public class PurchaseResult
    {
        public bool valid;
        public string transactionId;
        public string product;
        public double amount;
        public string currency;
        public string amountSource; // store / client
        public string store;
        public string status; // verified / consumed / refunded / revoked
        public bool alreadyProcessed;
        public string consumedAt;
        public string refundedAt;
        public string webhookStatus; // pending / delivered / failed / skipped
    }
}
