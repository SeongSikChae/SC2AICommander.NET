---
출처: R03-R1, R03-R2, R03-R3, R03-R4, R03-R5, R03-R6, R03-R7, R03-R8, R03-R9, R03-R10, R03-R11, R03-R12, R03-R13, R03-R14, R03-R15, R03-R16, R03-R17, R03-R18, R03-R19, R03-R20, R03-R21, R03-R22, R03-R23, R03-R24, D03_01, D03_02, D03_03, D03_04, D03_05, D03_06, D03_07
상태: 끝남
태스크 검토: 끝남(1회차, 2026-12-27)
구현 후 검토: 끝남(1회차, 2026-12-28)
---

# T03_01 SC2 API 클라이언트 구현

## 읽을 것

- 스펙 `R03_SC2_API_클라이언트.md`(요구사항과 "막는 요청" 표, 수용 기준, 전제, 범위 밖)와 계약 `C03_계약.md`
- 요구사항: `R03-R1`~`R03-R24`
- 수용 기준: `R03-A1`~`R03-A34`
- 결정: `D03_01`~`D03_07`, `D02_04`, `D01_01`
- 계약: `C03-E1`, `C03-E2`, `C03-I1`, `C03-I2`, `C01-I1`(메시지 형식), `C02-I1`(시험에서 SC2를 띄우는 법)
- MCP 규칙 `workflow/code-naming.md`, `workflow/ownership-design.md`, `workflow/repository-content.md`
- 시험 도우미 `tests/SC2AICommander.Api.Tests/Sc2Process/LiveSc2.cs`(`LiveSc2`, `LiveConnection`)

## 고칠 파일

프로덕션 `src/SC2AICommander.Api/`(프로젝트 파일은 바꾸지 않는다. 패키지를 더하지 않는다. 네임스페이스는 폴더와 상관없이 `SC2AICommander.Api`)

- `Sc2Client/Sc2ClientOptions.cs` (새 파일): `C03-E1`
- `Sc2Client/Sc2ClientFailure.cs` (새 파일): `C03-E2`
- `Sc2Client/Sc2ClientException.cs` (새 파일): `C03-I2`
- `Sc2Client/Sc2Client.cs` (새 파일): `C03-I1`, 차례 줄과 보내기·받기 흐름
- `Sc2Client/Sc2Connection.cs` (새 파일, `internal`): WebSocket 연결 하나(붙기, 보내기, 메시지 하나 모아 받기, 버리기)
- `Sc2Client/PendingRequest.cs` (새 파일, `internal`): 요청 하나의 상태와 결과
- `Sc2Client/RequestRules.cs` (새 파일, `internal`): 상태로 막는 표와 응답의 오류 뽑기
- `Sc2Client/RequestLog.cs` (새 파일, `internal`): 기록 글 만들기

테스트 `tests/SC2AICommander.Api.Tests/`

- `SC2AICommander.Api.Tests.csproj`: Windows가 아닐 때의 `ItemGroup`에 `Sc2Client\Sc2LiveClientTests.cs`와 `Sc2Client\Sc2ClientLongWaitTests.cs`를 컴파일에서 빼는 항목(둘은 `Sc2Process` 폴더의 `LiveSc2`를 쓴다)
- `Sc2Client/FakeApiServer.cs` (새 파일): 시험용 서버
- `Sc2Client/Sc2ClientConnectTests.cs`, `Sc2ClientProxyTests.cs`, `Sc2ClientRequestTests.cs`, `Sc2ClientDisconnectTests.cs`, `Sc2ClientTimeoutTests.cs`, `Sc2ClientErrorTests.cs`, `Sc2ClientStatusTests.cs`, `Sc2ClientDisposeTests.cs`, `Sc2ClientLogTests.cs` (새 파일): SC2 없이 늘 도는 테스트
- `Sc2Client/Sc2ClientLongWaitTests.cs` (새 파일): 오래 기다리는 테스트(SC2 없음). 환경 변수 `SC2_LIVE_TESTS`가 `1`일 때만 돈다
- `Sc2Client/Sc2LiveClientTests.cs` (새 파일): 실제 SC2 테스트(`D02_04`)

문서(검증 뒤. 내용은 할 일 단계 7)

- `docs/feature/sc2-api/R03_SC2_API_클라이언트/R03_SC2_API_클라이언트.md`
- `docs/feature/sc2-api/R03_SC2_API_클라이언트/C03_계약.md`
- `docs/feature/sc2-api/R03_SC2_API_클라이언트/D03_01`~`D03_07`: "코드" 절
- `docs/feature/sc2-api/R03_SC2_API_클라이언트/V03_01_SC2_API_클라이언트_구현.html` (새 파일): 검증 보고서

## 할 일

SC2 없이 도는 테스트는 단계 2~6에서 시험용 서버와 함께, 검증 방법 표의 클래스·메서드 이름으로 쓴다. 테스트의 네임스페이스는 `SC2AICommander.Api.Tests` 하나다.

### 단계 1: 공개 형식 (`C03-E1`, `C03-E2`, `C03-I2`)

- `Sc2ClientOptions`는 `sealed record`와 `init` 속성. `Timeout`의 기본값(`R03-R11`)은 이 속성 초깃값 한 곳에만 둔다. 이 형식 안에서는 속성 이름 `Timeout`이 `System.Threading.Timeout`을 가리므로 그 형식은 전체 이름으로 쓴다.
- 열거형은 `C03-E2`의 숫자를 명시한다.
- `Sc2ClientException`은 `sealed`, 생성자는 `internal`.

확인: `dotnet build SC2AICommander.NET.slnx`가 경고 0, 오류 0.

### 단계 2: 연결 (`R03-R1`, `R03-R7`, `R03-R8`)

- 주소는 `UriBuilder("ws", host, port, "sc2api")`로 만든다(IPv6 주소 글도 대괄호를 붙여 준다).
- `ClientWebSocket`의 `Options.Proxy = null`, `Options.KeepAliveInterval = TimeSpan.Zero`. `KeepAliveTimeout`은 건드리지 않는다.
- 받기는 `EndOfMessage`가 올 때까지 늘어나는 버퍼에 모은다. 크기 상한을 두지 않는다.
- 붙은 뒤의 `SendAsync`·`ReceiveAsync`에는 호출하는 쪽의 취소 토큰이나 제한 시간 토큰을 넘기지 않는다. 받기를 취소하면 소켓을 다시 쓸 수 없다(`D03_01`의 전제).
- 버릴 때는 닫기 절차 없이 `Abort`하고 `Dispose`한다(SC2는 닫기 절차를 마치지 않는다. 스펙 "전제"). `Abort`하면 기다리던 받기가 예외로 끝나고 상대가 연결 끝을 본다(진단 실행: 둘 다 10ms 안).

확인: 솔루션 빌드 경고 0, 오류 0.

### 단계 3: 차례 줄, 보내기와 받기 (`R03-R4`~`R03-R6`, `R03-R9`~`R03-R15`, `R03-R19`, `R03-R21`, `R03-R22`, `D03_01`, `D03_02`)

- `SendAsync`는 첫 `await` 전에 요청을 복사(`Clone`)해 차례 줄에 넣는다. 넣은 순서가 부른 순서다. 줄은 넣은 순서대로 꺼내는 큐(읽는 쪽 하나)로 만들고, 잠금을 기다리는 순서에 기대지 않는다.
- 연결 하나에 흐름 둘을 둔다.
  - 보내기 흐름: 줄에서 하나를 꺼내, 이미 끝났거나(시간 초과·취소) 연결이 끊겼거나 닫혔으면 보내지 않는다. 막는지 확인(단계 5)하고, `id`를 1부터 하나씩 늘려 붙여 보낸 뒤 그 `id`의 응답이 올 때까지 다음 것을 꺼내지 않는다. 호출하는 쪽이 이미 그 요청에서 손을 뗐어도 같다.
  - 받기 흐름: 요청이 없을 때도 늘 받기를 걸어 둔다. `Response`로 읽히면 `status`를 먼저 클라이언트의 상태에 넣고(`R03-R19`는 받은 응답 모두다), 그다음 `R03-R9`를 본다. 기다리던 요청의 것이면 결과를 정한다(단계 5). 호출하는 쪽이 손을 뗀 요청의 응답이면 버린다.
- 끊김(`R03-R9`, `R03-R10`: 읽을 수 없는 메시지, 답이 아닌 것, 닫기 프레임, 받기·보내기 예외)이면 끊김 표시를 하고 소켓을 버린 뒤, 보낸 요청과 줄의 요청을 `ConnectionLost`로 끝낸다. 표시와 줄에 넣기는 같은 잠금 안에서 해, 끊긴 뒤에 부른 요청이 줄에 남지 않게 한다.
- `Dispose`는 닫힘 표시를 하고 보낸 요청과 줄의 요청을 `ObjectDisposedException`으로 끝낸 뒤 소켓을 버린다. 늦은 답을 기다리지 않는다.
- 요청마다의 상태는 "줄에 있음 → 보냄"과 "줄에 있음 → 보내지 않고 끝남"이 겹치지 않게 원자적으로 바꾼다(`R03-R15`). 결과는 `TaskCreationOptions.RunContinuationsAsynchronously`인 `TaskCompletionSource`로 한 번만 정한다.
- 기다리기: 부른 때부터 `Stopwatch`로 잰다. 남은 시간과 취소 토큰으로 기다리고, 타이머가 끝났어도 지난 시간이 제한 시간보다 짧으면 다시 기다린다(제한 시간 전에 끝내지 않는다). `Task.WaitAsync`는 50일 이상의 값에 `ArgumentOutOfRangeException`을 던지므로(진단 실행: 49일은 받고 50일과 `TimeSpan.MaxValue`는 예외) 한 번에 넘기는 값을 하루 이하로 자른다. `Timeout.InfiniteTimeSpan`은 시간 없이 기다린다.
- `Timeout.InfiniteTimeSpan`은 -1ms다. `R03-R12`의 판정은 그 값만 빼고 0 이하를 거절한다.

확인: `Sc2ClientRequestTests`, `Sc2ClientDisconnectTests`, `Sc2ClientTimeoutTests`, `Sc2ClientDisposeTests` 통과. 검증 방법 표에 없는 `Sc2ClientTimeoutTests.HugeTimeoutIsAccepted`(클라이언트와 요청의 제한 시간 `TimeSpan.MaxValue`로 연결과 요청이 끝남)도 통과.

### 단계 4: 연결하기 (`R03-R1`~`R03-R3`, `D03_06`)

- `ConnectAsync`: 인자 확인(`R03-R12`) 뒤, 부른 때부터의 제한 시간 하나를 붙기와 ping에 함께 쓴다. 붙기(`ClientWebSocket.ConnectAsync`)는 호출하는 쪽의 취소에 묶은 `CancellationTokenSource`의 토큰으로 부르고 단계 3의 기다리기로 기다리며, 시간이 지나거나 취소되면 그 토큰을 취소하고 소켓을 버린다(`CancelAfter`에 큰 제한 시간을 그대로 넘기지 않는다). ping은 단계 3의 길로 남은 시간을 주어 보낸다.
- 어떻게 끝나든 클라이언트를 돌려주지 못하면 소켓과 두 흐름을 버린 뒤 알린다(`R03-R3`).
- 알리는 것: 붙기 실패, ping의 `ConnectionLost`와 `RequestFailed`(ping에 오류 응답만 온 것. `R03-R2`의 "다른 것")는 `ConnectFailed`, 시간이 지났으면 `Timeout`, 호출하는 쪽이 취소했으면 `OperationCanceledException`. `ConnectAsync`의 예외의 `Status`·`Errors`·`Response`는 `C03-I2`대로다.

확인: `Sc2ClientConnectTests`, `Sc2ClientProxyTests` 통과(`Sc2ClientProxyTests`는 검증 방법 `R03-A34`대로 그 클래스만 돌린다). 검증 방법 표에 없는 `Sc2ClientConnectTests.ErrorAnswerToPingFailsConnect`(ping에 최상위 `error`만 답함 → `ConnectFailed`)도 통과.

### 단계 5: 막기와 오류 (`R03-R16`~`R03-R18`, `R03-R20`, `D03_04`, `D03_05`)

- 막는 표는 `R03-R20`의 표를 상태와 `Request.RequestOneofCase`의 사전 하나로 옮긴다. 판정은 꺼낸 때(보낼 차례)의 클라이언트 상태로 한다.
- 종류별 오류는 `create_game`, `join_game`, `restart_game`, `start_replay`, `map_command`, `replay_info`, `save_map` 응답의 `HasError`로 본다(스펙 "전제"). 열거형의 첫 값을 넣은 것은 `HasError`가 참이고, 이름이 없는 값도 값이 남고 `HasError`가 참이며 `ToString()`이 숫자를 낸다. C# 이름은 일곱 열거형 모두 `.proto`의 이름과 같다(진단 실행).
- 예외에 담는 것은 `C03-I2`대로다.

확인: `Sc2ClientErrorTests`, `Sc2ClientStatusTests` 통과.

### 단계 6: 기록 (`R03-R23`, `R03-R24`, `D03_07`)

- 기록 글의 모양(`C03` 호환 규칙이 열어 둔 것): 한 줄에 `request=<RequestCase> id=<id> requestBytes=<수> elapsedMs=<밀리초, 소수 첫째 자리, InvariantCulture> outcome=<Success|RequestFailed|Timeout|Canceled|ConnectionLost|Closed> status=<Status 이름|none>`. 응답을 받았으면 ` responseBytes=<수> errors=[<오류 글을 "; "로 이음>]`, 내용 기록이 켜졌으면 ` requestContent=<보낸 Request의 ToString()>`과, 응답을 받았으면 ` responseContent=<Response의 ToString()>`. 상태를 한 번도 받지 못했으면 `none`이다.
- `elapsedMs`는 보내기 시작한 때부터 잰다.
- 보낸 요청의 결과를 정하는 데 성공한 한 곳에서만 함수를 부른다(호출하는 쪽의 시간 초과·취소, 받기 흐름, 끊김, 닫기 가운데 하나). 보내지 않은 요청은 부르지 않는다. 함수는 잠금 밖에서 부른다.

확인: `Sc2ClientLogTests` 통과.

### 단계 7: 오래 기다리는 테스트, 실제 SC2 테스트, 검증과 문서 맞춤

- `Sc2ClientLongWaitTests`와 `Sc2LiveClientTests`의 메서드는 처음에 `LiveSc2.RequireLiveTests()`(앞의 것) 또는 `LiveSc2.Begin()`(뒤의 것)을 부른다. 뒤의 것은 `[DoNotParallelize]`와 메서드마다 `[Timeout]`을 두고, SC2는 `live.StartAsync()`로 띄운다.
- 검증 방법대로 확인하고 검증 보고서 `V03_01_SC2_API_클라이언트_구현.html`을 쓴다.
- `R03` 스펙: 통과한 기준의 "최신 검증"에 `V03_01`, 모두 통과한 요구사항의 상태를 `반영. 승인(자동 Opus 5.6 2026-12-27)`, "지금 동작"(클라이언트의 위치, `SC2_LIVE_TESTS`로 켜는 테스트), "파일"(위 "고칠 파일"의 코드·테스트 파일), 번호 대장의 이 태스크 상태.
- `C03`: 통과한 항목의 상태, "코드" 칸.
- `D03_01`~`D03_07`: "코드" 절.
- 이 태스크의 상태.

확인: 저장소 루트에서 `dotnet test SC2AICommander.NET.slnx`가 실패 0(`Sc2LiveClientTests`, `Sc2ClientLongWaitTests`는 건너뜀). `R03-A1`~`R03-A34`의 "최신 검증" 칸이 통과한 것마다 채워져 있고, 채워지지 않은 것은 보고서에 미달·미확인과 이유가 있다.

## 위험

- 설정을 바꾸지 않은 `ClientWebSocket`은, 같은 프로세스에서 그런 연결이 한 번 있은 뒤에 바꾼 `HttpClient.DefaultProxy`를 쓰지 않았다(.NET 10.0.16, 진단 실행). 그래서 프록시 테스트는 다른 연결이 앞서 있던 프로세스에서는 프록시를 쓰는 구현을 잡지 못한다. 대조 연결이 프록시에 오지 않으면 그 테스트를 건너뜀으로 끝내고, 검증은 그 클래스만 돌린다.
- 같은 까닭으로 프록시 테스트가 끝난 뒤에도 기본 설정의 연결이 시험용 프록시를 계속 쓸 수 있다. 시험용 프록시는 끝날 때 `IsBypassed`가 참이 되게 바꾼다(바꾼 뒤 기본 설정의 연결이 바로 붙는 것을 진단 실행으로 확인).
- 시간을 재는 테스트는 바쁜 PC에서 위쪽 한계를 넘을 수 있다. 아래쪽 한계(제한 시간 전에 끝나지 않음)를 넘기면 구현 결함이다. 위쪽만 넘기면 혼자 다시 돌려 판정한다.
- `R03-A12`는 `join_game`이 끝나기 전에 SC2를 죽여야 한다(진단 실행에서 3.4~7초 걸림). 먼저 끝나면 테스트가 실패하므로 드러난다.
- `R03-A20`은 구현이 겹쳐 보내거나 다시 연결하면 SC2가 죽는다(`D03_01`, `D03_02`의 전제). 죽으면 테스트가 실패하고 `LiveSc2`가 남은 프로세스를 정리한다.
- `R03-A8`, `R03-A9`는 .NET의 기본 연결 유지 신호 간격 30초(진단 실행: 30.0초와 60.0초에 PONG)보다 오래 쉬는 것으로 본다. 그보다 긴 간격을 따로 정한 구현은 `R03-A8`의 소스 검색으로만 잡힌다.

## 검증 방법

모두 저장소 루트에서 PowerShell로 실행한다. 표의 표기는 다음과 같다.

- `T <필터>`: `dotnet test tests/SC2AICommander.Api.Tests/SC2AICommander.Api.Tests.csproj --filter "<필터>" --logger "console;verbosity=detailed"`
- `L <필터>`: `$env:SC2_LIVE_TESTS='1'; <T <필터>>; Remove-Item Env:SC2_LIVE_TESTS`
- 테스트 이름 `클래스.메서드`의 필터는 `FullyQualifiedName~클래스.메서드`다. 같은 클래스의 행은 `FullyQualifiedName~클래스`로 한 번에 돌리고 메서드마다 판정해도 된다(`Sc2ClientProxyTests`는 그 클래스만 돌린다).
- 기대 결과의 "통과 N"은 그 메서드의 자료 행을 포함해 "통과"로 나온 것이 N개이고 실패·건너뜀이 0이라는 뜻이다. 필터에 맞는 테스트가 없어도 끝 코드는 0이므로 끝 코드만으로 판정하지 않는다.
- 전제 `S`(실제 SC2를 띄움): 1) `query session`의 `>` 줄 상태가 `Active`다 2) `Get-Process SC2_x64`가 아무것도 내지 않는다 3) `New-Item -ItemType File (Join-Path ([IO.Path]::GetTempPath()) 'sc2-shared-use.lock') -ErrorAction Stop`이 성공했을 때만 돌리고, 끝나면 그 파일을 지운다. 파일이 이미 있으면 다른 작업이 SC2를 쓰는 것이므로 돌리지 않는다 4) SC2가 설치되어 있고 `ExecuteInfo.txt`가 있다. 갖출 수 없으면 미확인이다. 건너뜀으로 나온 결과는 통과가 아니다(`D02_04`).

**시험용 서버 `FakeApiServer`**(표의 "서버"): `127.0.0.1`의 빈 포트에서 `TcpListener`로 듣고 WebSocket 악수와 프레임 읽기·쓰기를 직접 한다. 받은 연결 수, 악수의 요청 줄, 클라이언트가 보낸 프레임 모두(opcode와 길이), 모은 `Request`와 그 길이, 클라이언트 쪽 TCP 연결이 끝난 것(읽기 끝 또는 재설정)을 기록하고 내준다. 응답마다 언제 무엇을 보낼지 테스트가 정하며, 조각 크기를 정해 나눠 보내기, 임의의 바이트 보내기, 악수를 미루거나 하지 않기, TCP 연결을 끊고 계속 듣기를 할 수 있다. PING 프레임은 보내지 않는다. 따로 적지 않으면 연결의 ping에는 같은 `id`의 ping 응답을 바로 답하고, 다른 요청에는 같은 `id`, 같은 종류의 응답을 답한다. 따로 적지 않으면 모든 응답(연결의 ping 포함)의 `status`는 그 행이 정한 상태이고, 정하지 않은 행은 `Launched`다. 클라이언트의 `id`는 연결의 ping이 1이다.

**`R03-A8`의 소스 검색**:

```powershell
Select-String -Path src/SC2AICommander.Api/Sc2Client/*.cs -CaseSensitive -Pattern 'KeepAlive', 'Proxy'
```

| 수용 기준 | 종류 | 대상 | 전제 | 순서 | 기대 결과 |
| --- | --- | --- | --- | --- | --- |
| `R03-A1` | 실행 | `Sc2LiveClientTests.PingAndAvailableMapsAnswer` | `S` | `L`. 띄운 SC2에 연결해 `Ping`, `AvailableMaps`를 보냄 | 응답의 `ResponseCase`가 저마다 `Ping`, `AvailableMaps`. `baseBuild`가 띄운 `Sc2Process.BaseBuild`와 같음. 통과 1 |
| `R03-A2` | 실행 | `Sc2LiveClientTests.StatusIsKnownRightAfterConnect` | `S` | `L`. 연결해 아무것도 보내기 전에 `Status`를 읽음 → 그 클라이언트로 `AcropolisLE` 게임(컴퓨터 상대, `Raw`)을 만들고 참가 → 닫고 새로 연결해 보내기 전에 `Status`를 읽음 | 첫 번째 `Launched`, 두 번째 `InGame`. 통과 1 |
| `R03-A3` | 단위 테스트 | `Sc2ClientConnectTests.UnansweredConnectFailsBeforeTimeout` | 없음 | `T`. 제한 시간 30초로 연결. 행 5개: 듣는 프로그램이 없는 포트 / 서버가 ping을 받은 뒤 TCP를 끊음 / `id`가 다른 ping 응답 / 같은 `id`의 오류 없는 `available_maps` 응답 / 바이트 `FF FF FF FF` | 5행 모두 `Sc2ClientException`의 `ConnectFailed`이고 걸린 시간 10초 미만. 뒤의 4행은 서버가 받은 연결 1개. 통과 5 |
| `R03-A3` | 실행 | `Sc2LiveClientTests.SecondConnectionFails` | `S` | `L`. `LiveConnection`을 붙여 둔 채 제한 시간 30초로 `Sc2Client.ConnectAsync` | `ConnectFailed`, 10초 미만. 붙여 둔 연결의 ping은 계속 답함. 통과 1 |
| `R03-A4` | 단위 테스트 | `Sc2ClientConnectTests.FailedConnectLeavesNoConnection` | 없음 | `T`. 행 3개: `id`가 다른 ping 응답(실패, 서버는 연결을 끊지 않음) / 답하지 않고 제한 2초 / 답하지 않고, 서버가 ping을 받은 뒤 취소 | 차례로 `ConnectFailed`, `Timeout`, `OperationCanceledException`이고, 셋 모두 호출이 끝난 뒤 1초 안에 서버가 클라이언트 쪽 연결 끝을 봄(가비지 수집을 부르지 않음). 통과 3 |
| `R03-A5` | 단위 테스트 | `Sc2ClientRequestTests.ResultsMatchTheirRequests` | 없음 | `T`. 상태 `InGame`. 서버가 요청의 표식(`step.count`, `observation.game_loop`, `replay_info.replay_path`)을 응답의 값에 되돌려 넣어 요청마다 다른 내용을 답함. 세 종류를 섞은 요청 20개를 하나씩 기다리며 보낸 뒤, 다시 20개를 겹쳐 부름 | 서버가 받은 `id` 41개(연결 ping 포함)가 모두 다름. 요청마다 결과가 서버가 그 요청에 보낸 `Response`와 `Equals`. 통과 1 |
| `R03-A6` | 단위 테스트 | `Sc2ClientRequestTests.CallerRequestIsNotChanged` | 없음 | `T`. 행 2개: `id`를 넣지 않은 `Request` / `Id = 12345`인 `Request`. 같은 객체를 두 번 겹쳐 부르고, 서버가 첫 응답을 미루는 동안과 두 결과를 받은 뒤에 그 객체를 보내기 전의 `Clone()`과 견줌 | 두 때 모두 `Equals`이고 `HasId`가 그대로. 서버가 받은 두 `id`가 서로 다르고, 두 결과가 저마다 그 `id`의 응답. 통과 2 |
| `R03-A7` | 단위 테스트 | `Sc2ClientRequestTests.QueuedRequestsAreSentOneAtATimeInCallOrder`, `Sc2ClientRequestTests.NextRequestWaitsForTheLateAnswer` | 없음 | `T`. 1. 서로 다른 표식의 요청 10개를 호출마다 다른 스레드에서, 앞 호출이 `Task`를 돌려준 뒤 다음을 부름. 서버는 요청을 받고 200ms 뒤에 답함 2. 행 2개: 첫 요청이 시간 초과(1초) / 취소. 둘째 요청을 부르고, 첫 요청이 끝난 뒤 500ms를 기다렸다가 늦은 답을 보냄 | 1. 서버가 답을 보내기 전에 다음 요청의 프레임이 오지 않음. 받은 표식 순서가 부른 순서. 통과 1 2. 늦은 답을 보내기 전에는 둘째 요청이 오지 않고, 보낸 뒤에 옴. 통과 2 |
| `R03-A8` | 실행 | `Sc2ClientLongWaitTests.IdleAndWaitingClientSendsNoFrames`, 위 `R03-A8`의 소스 검색 | 없음(SC2를 쓰지 않음) | 1. `L`: 클라이언트 둘을 함께. 하나는 연결한 뒤 65초 동안 아무것도 부르지 않고, 하나는 요청 하나를 부르고 서버가 65초 뒤에 답함 2. 소스 검색 | 1. 연결의 ping 뒤에 서버가 받은 프레임이 앞의 것은 0개, 뒤의 것은 그 요청 하나(데이터 프레임)뿐. 통과 1 2. 주석 줄을 빼면 `KeepAlive`가 든 줄은 `KeepAliveInterval = TimeSpan.Zero` 하나, `Proxy`가 든 줄은 `Proxy = null` 하나 |
| `R03-A9` | 실행 | `Sc2LiveClientTests.IdleClientStaysConnected` | `S` | `L`. 연결해 65초 쉰 뒤 `Ping`, `AvailableMaps`, `Ping`을 차례로 보냄 | 셋 모두 예외 없이 같은 종류의 응답. 통과 1 |
| `R03-A10` | 단위 테스트 | `Sc2ClientRequestTests.LargeFragmentedResponseIsReturnedWhole` | 없음 | `T`. 상태 `InGame`. `save_replay`에 난수 32MiB의 `data`를 답함. 조각 크기 1, 1, 125, 126, 65535 뒤로 65536씩, 마지막에 길이 0인 끝 조각 | 결과가 서버가 보낸 `Response`와 `Equals`. 통과 1 |
| `R03-A11` | 단위 테스트 | `Sc2ClientDisconnectTests.ForeignMessageDropsTheConnection` | 없음 | `T`. 클라이언트 제한 10초. 행 4개: 기다리는 `ping`에 `id`+100의 응답 / 같은 `id`의 오류 없는 `available_maps` 응답 / `FF FF FF FF` / 요청이 없을 때 서버가 연결 ping의 `id`+1인 ping 응답을 보내고 500ms 뒤 `ping`을 부름. 행마다 이어서 `ping`을 한 번 더 부름 | 4행 모두 두 호출이 `ConnectionLost`(응답을 돌려받지 않음). 두 번째 호출 동안 서버가 받는 요청이 늘지 않음. 통과 4 |
| `R03-A12` | 실행 | `Sc2LiveClientTests.KilledSc2EndsAllRequests` | `S` | `L`. 연결해 게임을 만들고, `join_game`(제한 60초)과 `ping`(제한 60초)을 잇달아 부름. 1초 뒤 둘 다 끝나지 않은 것을 확인하고 SC2 프로세스를 `Kill`. 그 뒤 `ping`을 부름 | 앞의 두 요청이 죽인 때부터 10초 안에, 뒤의 요청이 1초 안에 `ConnectionLost`. 통과 1 |
| `R03-A13` | 단위 테스트 | `Sc2ClientDisconnectTests.DroppedConnectionIsNotReopened` | 없음 | `T`. 연결 뒤 서버가 TCP를 끊고 계속 들음. `ping`을 부르고 5초 뒤 다시 부름 | 두 호출 모두 `ConnectionLost`. 서버가 받은 연결 1개. 통과 1 |
| `R03-A14` | 단위 테스트 | `Sc2ClientTimeoutTests.SilentServerEndsWithTimeoutAtTheLimit` | 없음 | `T`. 부른 때부터 잼. 행 7개: (1) 악수하지 않는 서버에 제한 2초로 연결 (2) 악수를 1.5초 미루고 ping에 답하지 않는 서버에 제한 2초로 연결 (3) 클라이언트 2초, 답하지 않는 요청 (4) 클라이언트 5초, 요청 1초 (5) 클라이언트 1초, 요청 4초 (6) 앞 요청(제한 없음)을 미루고 2초 요청을 부른 뒤 1.5초에 앞 요청에 답하고 둘째에는 답하지 않음 (7) 앞 요청(제한 없음)을 미룬 채 1초 요청 | 모두 `Sc2ClientException`의 `Timeout`. 걸린 시간이 차례로 [2, 3), [2, 3), [2, 3), [1, 2), [4, 5), [2, 3), [1, 2)초. (7)의 요청은 서버에 오지 않음. 통과 7 |
| `R03-A15` | 실행 | `Sc2ClientLongWaitTests.DefaultTimeoutIsTwoMinutes` | 없음(SC2를 쓰지 않음) | `L`. `new Sc2ClientOptions().Timeout`을 읽음. `options` 없이 (가) ping에 답하지 않는 서버에 연결 (나) 연결한 뒤 답하지 않는 요청을 제한 시간 없이 부름. (가)와 (나)는 함께 돌림 | 속성 값 120초. 두 호출 모두 `Timeout`이고 걸린 시간 [120, 125)초. 통과 1 |
| `R03-A16` | 단위 테스트 | `Sc2ClientTimeoutTests.NonPositiveTimeoutIsRejectedWithoutSending` | 없음 | `T`. 행 6개: `Sc2ClientOptions.Timeout`이 0, -2ms, -1초인 연결 / 연결한 클라이언트에 요청 제한 0, -2ms, -1초. (-1ms는 `Timeout.InfiniteTimeSpan`이라 넣지 않음) | 모두 `ArgumentOutOfRangeException`. 연결 행은 500ms 뒤에도 서버가 받은 연결 0개. 요청 행은 뒤이어 보낸 `ping`만 서버에 옴. 통과 6 |
| `R03-A17` | 단위 테스트, 실행 | `Sc2ClientTimeoutTests.InfiniteRequestTimeoutOutlivesClientTimeout`, `Sc2ClientLongWaitTests.InfiniteTimeoutOutlivesTwoMinutes` | 없음(SC2를 쓰지 않음) | 1. `T`: 클라이언트 1초, 요청 `Timeout.InfiniteTimeSpan`, 서버가 3초 뒤 답함 2. `L`: 셋을 함께. (가) 클라이언트 제한 없음, 연결의 ping에 125초 뒤 답함 (나) 클라이언트 제한 없음, 요청(제한 시간 없이)에 125초 뒤 답함 (다) 클라이언트 기본값, 요청 `Timeout.InfiniteTimeSpan`에 125초 뒤 답함 | 1. 그 응답이 결과. 통과 1 2. (가)는 클라이언트를 돌려받고 (나)(다)는 그 응답이 결과. 통과 1 |
| `R03-A18` | 단위 테스트 | `Sc2ClientTimeoutTests.CancellationEndsTheWait` | 없음 | `T`. 제한 30초. 행 3개: 서버가 연결의 ping을 받은 뒤 취소 / 서버가 요청을 받은 뒤 취소 / 앞 요청을 미룬 채 부른 요청을 500ms 뒤 취소 | 모두 취소한 때부터 1초 안에 `OperationCanceledException`(파생 형 포함). 통과 3 |
| `R03-A19` | 단위 테스트 | `Sc2ClientTimeoutTests.LateAnswerIsDroppedAndConnectionReused` | 없음 | `T`. 행 2개: 첫 요청이 시간 초과(1초) / 취소. 끝난 뒤 서버가 늦은 답을 보내고, 다른 표식의 둘째 요청을 부름 | 둘째 요청이 첫 연결로 오고 서버가 받은 연결 1개. 결과가 둘째 요청에 보낸 응답. 통과 2 |
| `R03-A20` | 실행 | `Sc2LiveClientTests.CanceledRealtimeObservationKeepsSc2Alive` | `S` | `L`. `realtime = true`인 게임을 만들고 참가. 관측으로 루프 L을 얻고, `game_loop` L+224의 관측을 취소 토큰으로 부름. 1초 뒤 아직 끝나지 않은 것을 확인하고 취소, 바로 `ping`을 부름. `ping` 뒤 5초를 기다려 다시 `ping` | 관측은 `OperationCanceledException`. 두 `ping` 모두 ping 응답. SC2 프로세스가 끝나지 않음. 통과 1 |
| `R03-A21` | 단위 테스트 | `Sc2ClientTimeoutTests.UnsentRequestIsNeverSent` | 없음 | `T`. 행 3개: 기다리는 요청이 없을 때 이미 취소된 토큰 / 앞 요청을 미룬 채 부른 요청을 취소 / 앞 요청을 미룬 채 부른 요청이 1초에 시간 초과. 그 뒤 앞 요청(있으면)에 답하고 다른 표식의 요청을 부름 | 차례로 `OperationCanceledException`, `OperationCanceledException`, `Timeout`. 그 표식은 서버에 오지 않고, 마지막 요청은 자기 응답. 통과 3 |
| `R03-A22` | 단위 테스트 | `Sc2ClientErrorTests.RejectedRequestReportsSc2Error` | 없음 | `T`. 상태 `Launched`. `join_game`에 내용 없이 `error` ["first", "second"], `status` `init_game`인 응답을 답함. 이어서 `ping` | `RequestFailed`. `Errors`가 ["first", "second"], `Response`가 보낸 것과 `Equals`, 예외의 `Status`와 클라이언트의 `Status`가 `InitGame`. `ping`은 자기 응답. 통과 1 |
| `R03-A22` | 실행 | `Sc2LiveClientTests.RejectedRequestIsReported` | `S` | `L`. 게임 없이, 포트를 주지 않은 `join_game`(`Raw`)을 보낸 뒤 `ping` | `RequestFailed`. `Errors`가 `Response.Error`와 순서까지 같고 1개 이상이며 "CreateGame"이 든 글이 있음. 예외의 `Status`, `Response.Status`, 클라이언트의 `Status`가 `Launched`. `ping`은 ping 응답. 통과 1 |
| `R03-A23` | 단위 테스트 | `Sc2ClientErrorTests.TypeErrorFailsTheRequest` | 없음 | `T`. 행 7개: 종류(연결 때의 상태) `create_game`(`InGame`), `join_game`(`Launched`), `restart_game`(`Ended`), `start_replay`(`Launched`), `replay_info`(`Launched`), `save_map`(`Launched`), `map_command`(`InGame`). 행마다 종류별 `error`를 바꿔 여러 번 보냄: 열거형의 첫 값 / 이름이 없는 값 9999 / 값이 둘 이상인 열거형은 마지막 값. `error_details`가 있는 종류는 첫 값과 마지막 값에 "detail-text"를 넣고 9999에는 넣지 않음. 행마다 한 번은 최상위 `error` ["top1", "top2"]도 함께 넣음 | 모두 `RequestFailed`. `Errors[0]`에 그 값의 이름(9999는 "9999")과, 넣었으면 "detail-text"가 있음. 최상위 `error`를 넣은 경우 `Errors[1..]`가 ["top1", "top2"], 아니면 `Errors` 1개. `Response`가 보낸 것과 `Equals`, 예외의 `Status`가 응답의 것. 통과 7 |
| `R03-A24` | 단위 테스트 | `Sc2ClientErrorTests.WarningIsReturnedWithTheResponse` | 없음 | `T`. 상태 `Launched`. `ping`과 `create_game`(종류별 오류 없음)에 내용과 최상위 `error` ["warn"]을 함께 답함 | 두 호출 모두 예외 없이 결과가 오고 `Error`가 ["warn"]. 통과 1 |
| `R03-A25` | 실행 | `Sc2LiveClientTests.StatusFollowsGameFlow` | `S` | `L`. `create_game` → `join_game` → `leave_game` → `create_game` → `join_game`(`AcropolisLE`, 컴퓨터 상대, `Raw`). 게임 중에 `start_replay`(`replay_data`는 i번째 바이트가 `(byte)(i*7)`인 4096바이트, `observed_player_id` 1, `Raw`) | 다섯 요청마다 직후의 `Status`가 그 응답의 `status`와 같음(`InitGame`, `InGame`, `Launched`, `InitGame`, `InGame`). `start_replay`는 `RequestFailed`이고 예외의 `Status`와 클라이언트의 `Status`가 `Launched`. 통과 1 |
| `R03-A26` | 단위 테스트 | `Sc2ClientStatusTests.StatusFollowsFailedAndLateResponses` | 없음 | `T`. 상태 `InGame`. 1. 요청에 내용 없이 `error`와 `status` `ended`를 답함 2. 요청이 1초에 시간 초과한 뒤 서버가 `status` `in_replay`인 늦은 답을 보내고, 다른 호출 없이 `Status`를 2초까지 읽음 | 1. 클라이언트의 `Status`가 `Ended` 2. `InReplay`가 됨. 통과 1 |
| `R03-A27` | 단위 테스트 | `Sc2ClientStatusTests.BlockedPairsAreNotSent` | 없음 | `T`. 행 7개(상태마다, 연결의 ping이 그 상태를 답함). `Request.Descriptor`의 oneof 필드 22개를 빠짐없이 돌며 그 필드만 채운 요청을 보내고, 서버는 같은 상태로 답함. 그리고 빈 `Request` 하나(서버는 최상위 `error`로 답함). 기대 표는 `R03-R20`의 표를 테스트에 따로 옮겨 적음 | 표의 짝은 `NotAllowedInStatus`이고 예외의 `Status`가 그 상태이며 서버에 오지 않음. 그 밖의 짝은 서버에 옴(빈 요청은 `RequestFailed`). 7행의 `NotAllowedInStatus` 합계 44(`D03_04` 전제의 수). 통과 7 |
| `R03-A28` | 단위 테스트 | `Sc2ClientStatusTests.BlockingUsesTheStatusAtSendTime` | 없음 | `T`. 앞 요청 A를 미룬 채 B를 부름. 행 4개: (1) `Launched`에서 B=`step`, A의 답 `in_game` (2) `InGame`에서 B=`step`, A의 답 `launched` (3) `InGame`에서 A가 1초에 시간 초과, B=`step`, 늦은 답 `launched` (4) `Launched`에서 A가 시간 초과, B=`step`, 늦은 답 `in_game` | (1)(4) B가 서버에 오고 결과를 받음. (2)(3) B가 `NotAllowedInStatus`, `Status` `Launched`, 서버에 오지 않음. 통과 4 |
| `R03-A29` | 단위 테스트 | `Sc2ClientDisposeTests.DisposeEndsWaitingRequests` | 없음 | `T`. 서버가 답하지 않는 요청 하나와 그 뒤의 요청 하나를 부르고, 서버가 앞의 것을 받은 뒤 `Dispose` | 두 요청이 `Dispose`부터 1초 안에 `ObjectDisposedException`. 서버가 1초 안에 클라이언트 쪽 연결 끝을 봄. 통과 1 |
| `R03-A30` | 실행 | `Sc2LiveClientTests.DisposedClientLeavesSc2Connectable` | `S` | `L`. 연결해 `ping`, `Dispose`, 새로 `ConnectAsync`해 `ping` | 새 연결이 되고 ping 응답을 받음. SC2 프로세스가 끝나지 않음. 통과 1 |
| `R03-A31` | 단위 테스트 | `Sc2ClientDisposeTests.DisposedClientRejectsRequests` | 없음 | `T`. 행 2개: 연결한 클라이언트를 `Dispose` / 서버가 끊어 `ConnectionLost`를 받은 클라이언트를 `Dispose`. 그 뒤 `ping`을 부르고 `Dispose`를 다시 부름 | 2행 모두 `ObjectDisposedException`이고 두 번째 `Dispose`는 예외 없음. 통과 2 |
| `R03-A32` | 단위 테스트 | `Sc2ClientLogTests.EachSentRequestIsLoggedOnce` | 없음 | `T`. `Log`가 글을 모음. 상태 `InGame`. 연결 → 300ms 뒤 답하는 성공 → `RequestFailed`(최상위 `error` 2개, `status` `ended`. 다른 응답은 모두 `in_game`) → 1초 시간 초과(뒤에 늦은 답) → 취소 → 앞 요청을 1초 미뤘다가 답하고, 차례를 기다린 요청은 받은 뒤 100ms에 답함 → 막힌 `join_game` → 차례를 기다리다 시간 초과한 요청과 취소한 요청 → 서버가 TCP를 끊는 요청. 다른 클라이언트로 연결 → 보낸 요청과 차례를 기다리는 요청이 있을 때 `Dispose`. 마지막에 1초 더 기다림 | 글 수가 서버가 받은 요청 수와 같음(보내지 않은 요청의 글이 없음). 글마다 `request`, `id`, `requestBytes`, `status`가 서버가 받고 보낸 값(응답이 없는 글은 그때 마지막으로 보낸 응답의 상태)과 같고, 응답을 받은 글은 `responseBytes`와 `errors`의 글도 같음. `outcome`이 여섯 값(`Success`, `RequestFailed`, `Timeout`, `Canceled`, `ConnectionLost`, `Closed`)으로 그 요청의 끝난 까닭과 같음. 연결의 ping 글 2개. 300ms 요청의 `elapsedMs`는 [300, 2300), 차례를 기다린 요청은 900 미만. 통과 1 |
| `R03-A33` | 단위 테스트 | `Sc2ClientLogTests.ContentIsLoggedOnlyWhenEnabled` | 없음 | `T`. 서버의 ping 응답에 `game_version` "marker-version"과 `data_version`, `data_build`, `base_build`. `create_game`(`local_map.map_path` "marker-map", 참가자 둘, `random_seed`, `realtime`)을 성공, 종류별 오류, 시간 초과(1초)로 한 번씩. 행 2개: `LogContent = true` / `LogContent`를 정하지 않음 | 켠 행: 글마다 `requestContent`가 서버가 받은 `Request.ToString()`과, 응답을 받은 글의 `responseContent`가 보낸 `Response.ToString()`과 같음. 정하지 않은 행: 어느 글에도 `requestContent`, `responseContent`, "marker-map", "marker-version"이 없음. 통과 2 |
| `R03-A34` | 단위 테스트 | `Sc2ClientProxyTests.ConnectsDirectlyWhenAProxyIsSet` | 없음. 이 클래스만 돌린다 | `T FullyQualifiedName~Sc2ClientProxyTests`. `IsBypassed`가 늘 거짓이고 두 번째 `TcpListener`를 가리키는 `IWebProxy`를 `HttpClient.DefaultProxy`와 `WebRequest.DefaultWebProxy`에 넣음. 대조로 설정을 바꾸지 않은 `new ClientWebSocket()`을 서버에 붙여 본 뒤(2초), `Sc2Client.ConnectAsync`로 서버에 연결 | 대조 연결은 프록시 쪽에 옴(오지 않으면 건너뜀이고 통과가 아님). 클라이언트는 연결에 성공하고, 서버가 받은 요청 줄이 `GET /sc2api HTTP/1.1`이며, 프록시 쪽에 새 연결이 없음. 통과 1, 건너뜀 0 |

## 원칙 점검

- 적용 규칙
  - `workflow/spec-driven.md`·`spec-driven-documents.md`: 승인 항목만 구현, 문서 맞춤.
  - `workflow/code-naming.md`: 식별자는 영어.
  - `workflow/ownership-design.md`: 소켓과 차례 줄의 주인은 클라이언트 하나이고 `Dispose`로 해제한다. 함께 바꾸는 상태(끊김, 닫힘, 줄에 넣기, 지금 상태)는 한 클래스 안의 잠금이나 원자적 연산으로만 바꾼다. 호출하는 쪽의 `Request`는 복사해 쓴다.
  - `workflow/repository-content.md`: 테스트와 문서에 이 PC의 경로를 쓰지 않는다(맵은 `AppContext.BaseDirectory` 아래, 임시 폴더는 `Path.GetTempPath()`).
  - `dotnet/project-creation.md`: 있는 MSTest 프로젝트에 더한다. 새 프로젝트와 패키지는 없다(`foundation/R01-R10`).
  - `dotnet/rid-specific-runtime.md`: 클라이언트에는 OS 전용 코드가 없어 `SC2AICommander.Api`에 둔다(`D01_01`, `foundation/R01-R11`).
  - `git/commit-message.md`, `git/github-issue.md`: 커밋 제목에 `[sc2-api/T03_01] #7`.
- 충돌
  - `workflow/ownership-design.md` 원칙 5는 예상할 수 있는 실패를 반환값으로 돌려주라고 한다. 승인된 `C03-I1`·`C03-I2`대로 예외로 알린다(`D03_05`).
