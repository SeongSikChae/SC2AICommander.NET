# SC2 API proto 원본

`s2clientprotocol/*.proto` 10개와 `PROTOCOL_LICENSE`는 Blizzard s2client-proto의 고정 커밋에서 고치지 않고 가져온 원본이다. 손으로 고치지 않는다. 빌드할 때 `Grpc.Tools`가 이 proto로 C# 메시지 형식(네임스페이스 `SC2APIProtocol`)을 만들며, 생성 파일은 `obj/`에만 있고 저장소에 두지 않는다.

## 원본

- 원본 저장소: `https://github.com/Blizzard/s2client-proto`
- 고정 커밋: `7212ae512d15aa93a708e025d3ab9af4a9c4138f`
- 게임 버전: `5.0.16.97563.0` (고정 커밋 `s2clientprotocol/build.py`의 `game_version()` 값)
- 라이선스: `PROTOCOL_LICENSE`(MIT)

## 갱신 순서

새 커밋 `<새 커밋>`으로 바꿀 때 아래 차례대로 한다.

1. 새 커밋의 `.proto` 10개와 `PROTOCOL_LICENSE`를 받아 지금 파일과 비교한다.
   - 받기: `https://raw.githubusercontent.com/Blizzard/s2client-proto/<새 커밋>/s2clientprotocol/<이름>.proto`(이름: `common`, `data`, `debug`, `error`, `query`, `raw`, `sc2api`, `score`, `spatial`, `ui`), `https://raw.githubusercontent.com/Blizzard/s2client-proto/<새 커밋>/PROTOCOL_LICENSE`. 저장소 밖의 빈 폴더에 받는다.
   - 비교: 받은 파일과 `src/SC2AICommander.Api/Protos/` 아래 지금 파일의 SHA-256을 구해 파일마다 같은지 본다(PowerShell `Get-FileHash -Algorithm SHA256`).
2. 비교 결과(`.proto`·라이선스가 같은지, 다르면 무엇이 다른지)를 `docs/feature/sc2-api/R01_프로토콜_코드_생성/D01_02_proto_원본과_버전_고정.md`의 전제에 적고, 그 문서와 같은 폴더 스펙 `R01_프로토콜_코드_생성.md`의 `R01-R1`·지금 동작을 새 커밋으로 고치는 스펙 작업을 해 승인을 받는다.
3. `.proto` 10개와 `PROTOCOL_LICENSE`를 받은 파일로 바꾼다. 내용과 줄바꿈을 고치지 않는다. 바꾼 뒤 SHA-256이 받은 파일과 같은지 본다.
4. 이 문서의 고정 커밋과 게임 버전을 고친다. 게임 버전은 새 커밋 `s2clientprotocol/build.py`의 `game_version()` 값이다.
5. 솔루션 빌드와 테스트를 돌린다(저장소 루트에서 `dotnet build SC2AICommander.NET.slnx`, `dotnet test SC2AICommander.NET.slnx`).
