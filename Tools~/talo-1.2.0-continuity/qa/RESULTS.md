# Unity 재현 결과

2026-11-09 · Windows Unity Editor 6000.3.16f1 · Talo Unity 1.2.0 원본 99e23e426afe8fafcd1c9263eaaf100af0231bd7

| 시험 | 수정 전 | 수정 후 |
|---|---|---|
| 연결 실패 후 실행 중 재전송 | HTTP 400, 요청 소실 | HTTP 200, 원래 플레이어·별칭, 개발 플래그 1 |
| 연결 실패 후 디스크 큐를 새 ContinuityManager로 읽어 재전송 | HTTP 400, 요청 소실 | HTTP 200, 원래 플레이어·별칭, 개발 플래그 1 |

네 건 모두 UnityWebRequest로 닫힌 로컬 포트에 POST해 응답 코드 0을 일으킨 뒤, 같은 주소에서 HTTP 수신기를 열었다. 수신기는 JSON Content-Type이 있으면 200, 없으면 400을 반환했다. SDK의 BaseAPI, 요청 인코더, ContinuityManager, ContinuityAPI와 Unity JSON 직렬화를 사용했다. 재전송 직전 현재 플레이어·별칭을 변경했고, 전송 본문과 원 요청 시각 범위, 최종 디스크 큐가 비었는지까지 단언문으로 검사했다. 수정본은 두 경우 모두 통과했다.

인증·헬스체크·큐 파일 암호화는 테스트 대역을 사용했다. 두 번째 시나리오는 파일 재로딩을 검증하며 Android 프로세스 강제 종료와 실제 CPI 백엔드 수집 결과는 적용 안내의 실기기 항목에서 확인한다.

```text
PROBE PASS reopen=False status=400 originalPlayer= dev= queue=empty
PROBE PASS reopen=True status=400 originalPlayer= dev= queue=empty
PROBE PASS reopen=False status=200 originalPlayer=original-player dev=1 queue=empty
PROBE PASS reopen=True status=200 originalPlayer=original-player dev=1 queue=empty
```

## 재실행

Talo 공식 저장소를 위 커밋으로 체크아웃하고 Windows PowerShell 7에서 아래 명령을 실행한다. 임시 디렉터리에 매번 새 Unity 프로젝트 두 개를 생성하며 Unity Editor 라이선스가 필요하다.

```powershell
./qa/Run.ps1 -SourceRoot 'D:/src/talo-unity' -Editor 'C:/Program Files/Unity/Hub/Editor/6000.3.16f1/Editor/Unity.exe'
```

