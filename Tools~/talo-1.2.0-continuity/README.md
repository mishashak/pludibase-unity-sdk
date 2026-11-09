# 리틀타운 오프라인 이벤트 재전송 수정

**적용 대상**　Talo Unity SDK 1.2.0을 사용하는 리틀타운 Unity 프로젝트. Pludibase 0.2.0과 함께 사용할 수 있습니다. Talo는 Unity의 Assets에 별도로 설치되므로 Pludibase 패키지 버전만 바꿔서는 수정이 적용되지 않습니다.

## 적용 방법

1. Unity 프로젝트 루트에 `continuity.patch`를 놓습니다. 대상 파일은 `Assets/Talo Game Services/Talo/Runtime/APIs/BaseAPI.cs`입니다. 기존 로컬 변경이 있으면 먼저 보관합니다.
2. 프로젝트 루트에서 아래 두 명령을 순서대로 실행합니다. 첫 명령이 실패하면 중단하고 대상 파일과 패치를 비교합니다. 두 번째 명령까지 성공하면 변경된 C# 파일을 게임 소스 관리에 함께 반영합니다.

   ```powershell
   git apply --check continuity.patch
   git apply continuity.patch
   ```

3. Git 도구를 쓰지 않는 경우 같은 파일의 `Call` 메서드에서 연결 실패 시 호출하는 `PushRequest(uri, method, content, headers, continuityTimestamp)`의 네 번째 인자만 `allHeaders`로 바꿉니다. 동봉한 `BaseAPI.cs`는 순정 1.2.0 기준 비교용 완성본입니다. Unity의 기존 `.meta`는 유지합니다.
4. Unity 컴파일 후 새 Development Build를 만듭니다. Talo를 다시 임포트하거나 업그레이드할 때 해당 줄을 확인합니다. 원복할 때는 같은 루트에서 `git apply -R --check continuity.patch` 성공 후 `git apply -R continuity.patch`를 실행합니다.

## 실기기 합격 기준

CPI 운영 데이터와 구분되는 테스트 환경·계정과 개발 빌드를 사용합니다. 시작 전에 테스트 플레이어·별칭 ID와 이벤트 수를 기록합니다.

| 순서 | 조작 | 확인 사항 |
|---|---|---|
| 1 | 로그인 후 온라인에서 이벤트 한 건 발생 | 일반 `POST /v1/events`가 200이고 테스트 플레이어에게 표시됨 |
| 2 | 비행기 모드에서 튜토리얼·재화 이벤트 발생. 전송 주기가 지난 후 로그 확인 | 연결 실패와 큐 저장을 확인한 뒤 이벤트명·횟수·발생 시각 기록 |
| 3 | 앱을 실행한 상태에서 네트워크 복구 | health-check 성공 후 `[CONTINUITY]` 이벤트 요청 200, 대기 큐가 비워짐 |
| 4 | 별개 이벤트로 2단계를 반복하고 큐 저장 후 앱 강제 종료. 오프라인 재시작 후 재연결 | 저장된 요청이 재전송되고 개발 데이터에서 **원래 플레이어·별칭, 발생 시각, 이벤트 수**가 기록과 일치 |
| 5 | 한 번 더 재연결하고 개발 데이터 포함·제외 상태 비교 | 추가 중복 0건. 개발 데이터 제외 시 테스트 이벤트가 운영 수치에서 제외됨 |

이 수정은 새로 큐에 저장하는 요청에 적용됩니다. 구버전이 이미 버린 이벤트는 복구할 수 없습니다. 구버전 큐에 헤더가 빠진 채 남아 있는 요청도 원래 플레이어를 알아낼 수 없어 소급 보정하지 않습니다. 큐에 저장하기 전에 앱이 종료되는 경우, 설치·첫 실행을 보내는 Acquisition 큐는 이번 수정 범위 밖입니다.

## 수정 근거

정상 요청에서 만든 JSON·플레이어·별칭·개발 빌드 헤더를 재전송 큐에도 넘깁니다. 큐 저장 시 Authorization과 서명은 SDK 기존 로직이 제외하고, 재전송할 때 다시 생성합니다. 이벤트 본문과 전송 API는 그대로 사용합니다.

[김찬영님 재현 보고서 · 2026-11-09](https://shelf.blackstorm.workers.dev/d/talo-offline-retry-loss) · [검증한 Talo 1.2.0 원본](https://github.com/TaloDev/unity/tree/99e23e426afe8fafcd1c9263eaaf100af0231bd7)

