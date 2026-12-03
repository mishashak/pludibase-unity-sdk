# PludiBase 연동·테스트 가이드 (GamePot 대체 P0 + P1)

> 기준 버전: `com.pludibase.unity` **0.3.0** · PludiBase 백엔드/대시보드 **p1-gamepot-261203**  
> 대상: 게임 클라이언트(Unity) + 게임 서버 개발자 (연결 및 QA 테스트용)

---

## 0. 공통 초기화 (필수)

게임 시작 시(로그인 전) `Configure`를 한 번 호출하고, 로그인 직후 `SetAlias`를 호출합니다.  
(`PludibaseBootstrap` 또는 `PludibaseAuth.SignInWithGoogle/Apple`을 쓰면 `SetAlias`가 자동 호출됩니다.)

```csharp
using Pludibase;
using TaloGameServices;

// 1) 앱 시작 시 (로그인 전)
PludibaseClient.Configure("https://<API_HOST>", "<GAME_ACCESS_KEY>");

// 2) 로그인 직후 (직접 Talo.Players.Identify를 호출하는 경우)
PludibaseClient.SetAlias(Talo.CurrentAlias.id);
```

---

## 1. 인앱결제 (서버검증 + 게임 서버 웹훅 + 지급 확정 + 환불)

### 1-1. 클라이언트: Unity IAP 결제 성공 콜백
```csharp
var result = await PludibasePurchases.Verify(
    Stores.GooglePlay, // 또는 Stores.AppStore, Stores.Steam
    productId,
    purchaseToken,     // Google Play purchaseToken / App Store StoreKit2 transactionId
    amount,
    "TWD");            // 스토어 확정가가 있으면 서버가 자동 덮어씀

if (result.valid)
{
    // 게임 서버에 transactionId를 전달하거나, 서버 웹훅 수신 후 우편함 갱신 요청
}
```

### 1-2. 게임 서버: 웹훅 수신 (HMAC-SHA256 서명 검증)
대시보드 **`관리 → 키 관리 → 결제·환불 웹훅 설정`**에 게임 서버 수신 URL과 16자 이상 시크릿을 등록하면 아래 헤더와 JSON으로 전송됩니다(실패 시 최대 5회 지수 백오프 자동 재시도).

- **요청 헤더**
  - `X-Pludibase-Event`: `purchase.verified` | `purchase.refunded`
  - `X-Pludibase-Timestamp`: Unix epoch 초 (예: `1796280000`) — 5분 이상 차이나면 거부 권장
  - `X-Pludibase-Signature`: `sha256=<HMAC_SHA256_HEX("${timestamp}.${rawBody}", secret)>`
  - `X-Pludibase-Delivery`: 멱등 키(중복 수신 판별용)
- **본문 예시 (`purchase.verified`)**
  ```json
  {
    "event": "purchase.verified",
    "purchaseId": 42,
    "gameId": 2,
    "store": "google_play",
    "transactionId": "GPA.3381-...",
    "productId": "onyx_pack_100",
    "amount": 170,
    "currency": "TWD",
    "status": "verified",
    "playerId": "player-uuid",
    "aliasId": 123,
    "aliasService": "google",
    "aliasIdentifier": "sub-...",
    "createdAt": "2026-12-03T08:00:00.000Z"
  }
  ```

### 1-3. 게임 서버: Pull 조회 및 지급 확정 (`consume`)
웹훅 누락/타임아웃 복구용 Pull API와 지급 확정 API입니다(`Authorization: Bearer <API_KEY>`, scope `read:events`/`write:events` 또는 `*`).

- **단건 조회**: `GET /v1/purchases/{transactionId}`
- **지급 확정(멱등)**: `POST /v1/purchases/{transactionId}/consume`  
  → 상태가 `verified` → `consumed`로 전환되고 `consumedAt`이 기록됩니다.
- **환불 감지**: 매시간 Google Play Voided Purchases API 자동 동기화(대시보드 **`사업 → 수익 → 주문·결제 내역`**에서 수동 즉시 동기화·웹훅 재전송·CSV 다운로드 가능). 환불 감지 시 `purchase.refunded` 웹훅 발송 + 매출 차트 순매출(`netRevenue`) 자동 차감.

---

## 2. 쿠폰 (공용 · 1회용 대량 난수 코드)

### 2-1. 대시보드 설정
**`운영 → 쿠폰`**에서 캠페인 생성(공용 코드 예: `FAIRYTW2026` 또는 1회용 난수 최대 1만 건 생성, 보상 JSON 입력, 기간·1인 한도 설정, 즉시 중지/재개 및 CSV 다운로드).

### 2-2. 게임 클라이언트 / 게임 서버 호출
```csharp
// playerId 생략 시 PludibaseClient.CurrentAliasId 자동 사용
// (게임 서버에서 직접 호출할 때는 playerId를 넘겨도 됨)
var res = await PludibaseCoupons.Redeem("FAIRYTW2026", playerId: Talo.CurrentPlayer.id);
if (res.redeemed)
{
    // res.campaignId, res.code, res.rawJson 내 rewardPayload 파싱 후 우편함 지급
}
```
- **직접 REST 호출**: `POST /v1/coupons/redeem` `{ "code": "FAIRYTW2026", "playerId": "..." }`
- **실패 에러코드(`errorCode`)**: `COUPON_NOT_FOUND`(404), `COUPON_DISABLED`(400), `COUPON_NOT_STARTED`(400), `COUPON_EXPIRED`(400), `COUPON_EXHAUSTED`(409), `COUPON_ALREADY_REDEEMED`(409)

---

## 3. FCM 푸시 알림 & 수신 동의

### 3-1. 대시보드 설정
1. **`관리 → 키 관리 → Firebase (FCM 푸시)`**에 Firebase 콘솔에서 발급한 서비스 계정 JSON 등록.
2. **`운영 → 푸시 알림`**에서 즉시/예약 발송, OS·언어/로케일·특정 플레이어 타겟팅, 단일 토큰 QA 테스트 발송, 발송 결과 및 만료(`UNREGISTERED`) 토큰 자동 정리 내역 확인.

### 3-2. 클라이언트 호출
```csharp
// 1) FCM 토큰 발급/갱신 시 등록
await PludibasePush.RegisterToken(
    token: fcmToken,
    platform: "android",     // "android" | "ios" | "web"
    locale: "zh-TW",
    timezone: "Asia/Taipei", // 야간(21:00~08:00) 자동 제외 기준 시간대
    pushEnabled: true,
    marketingEnabled: userAgreedMarketing,
    nightPushEnabled: userAgreedNight);

// 2) 인게임 환경설정에서 푸시 ON/OFF 변경 시
await PludibasePush.UpdatePreferences(
    pushEnabled: true,
    marketingEnabled: false,
    nightPushEnabled: false);

// 3) 로그아웃 시
await PludibasePush.UnregisterToken(fcmToken);
```

---

## 4. 로그인 전(초반) 이벤트 & 퍼널 분석

이미 연동된 `PludibaseAcquisition.Track`은 **로그인 전**부터 설치 단위로 이벤트를 수집합니다.

```csharp
PludibaseAcquisition.Track("patch_download_start", new Dictionary<string, string> { { "size_mb", "420" } });
PludibaseAcquisition.Track("patch_download_complete");
```
- 대시보드 **`이벤트 로그 → 커스텀 퍼널`**에서 **`설치 (로그인 전 포함)`** 모드로 전환해 `first_open → patch_download_complete → login_success` 구간 이탈률 조회.
- **`관리 → 설정 → 내보내기`**에서 **`설치·초반 이벤트`** CSV 다운로드 가능.

---

## 5. 회원 탈퇴 · 소셜 연동 해제 (Google/Apple/Firebase/게스트 공통)

```csharp
// 특정 소셜 별칭만 연동 해제 (마지막 남은 1개 별칭은 해제 불가 -> 400)
await PludibasePlayers.UnlinkAlias(Talo.CurrentPlayer.id, aliasIdToRemove);

// 회원 탈퇴 (플레이어 + 연결된 모든 별칭/데이터 삭제)
await PludibasePlayers.DeletePlayer(Talo.CurrentPlayer.id);
PludibaseClient.ClearAlias();
```

---

## 6. QA 테스트 체크리스트 (연동 확인용)

| 항목 | 확인 내용 | 확인 위치 |
|---|---|---|
| 결제 검증 + 웹훅 | Google Play 테스트 결제 → `Verify` 200 + 게임 서버 웹훅 서명 검증 통과 + `consume` 호출 | 대시보드 `사업 → 수익 → 주문·결제 내역` |
| 환불 동기화 | 테스트 주문 환불 → `Google Play 환불 동기화` 클릭 → `refunded` 전환 + `purchase.refunded` 웹훅 수신 | `주문·결제 내역` / `수익화` 순매출 |
| 쿠폰 | 공용 코드 1회 사용 성공 → 동일 유저 재사용 시 `409 COUPON_ALREADY_REDEEMED` → 즉시 중지 시 `400 COUPON_DISABLED` | 대시보드 `운영 → 쿠폰` |
| FCM 푸시 | `RegisterToken` 후 대시보드 `단일 기기 테스트 발송` 수신 확인 → `UpdatePreferences(marketingEnabled:false)` 후 마케팅 푸시 제외 확인 | 대시보드 `운영 → 푸시 알림` |
| 로그인 전 퍼널 | 로그인 전 `PludibaseAcquisition.Track` 전송 → 커스텀 퍼널 `설치 (로그인 전 포함)` 집계 확인 | `이벤트 로그 → 커스텀 퍼널` |
| 탈퇴·연동 해제 | 테스트 계정 `UnlinkAlias` / `DeletePlayer` 204 확인 | `운영 → 플레이어` |
