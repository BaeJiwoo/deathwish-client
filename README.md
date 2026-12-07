# DeathWish Unity Client

[게임 서버](https://github.com/BaeJiwoo/deathwish-server) · **Unity 클라이언트** · [게임 에셋](https://github.com/BaeJiwoo/deathwish-assets)

DeathWish 게임 서버에 접속해 방 입장, 3인칭 이동, 점프와 레이캐스트를 확인하는 Unity PC 클라이언트입니다. 클라이언트는 입력을 전송하고 서버 스냅숏을 화면에 표시합니다. 이동·충돌·명중 판정은 게임 서버에서 처리합니다.

## AR 조준·보행·사격 테스트

![원격 Bob의 AR 사격과 이동 중 반동을 보여 주는 Unity 테스트](docs/media/shooter-aim-walk.gif)

로컬 TCP 서버에 접속한 Unity에서 원격 Bob을 촬영했습니다. Bob은 에셋 저장소의 AR 소총을 오른손으로 쥐고 왼손으로 앞부분을 받칩니다. 제자리에서 시선을 옮기거나 옆으로 이동해도 총구는 카메라 방향을 따릅니다. 좌클릭하면 ShooterPack의 `idle aiming.fbx` 상체 자세에 짧은 반동을 합성합니다. 같은 방의 다른 플레이어에게도 발사가 보이고, 하체는 서버의 보행 주기로 `walk forward.fbx`를 계속 재생합니다.

## 빠른 실행

혼자 플레이하려면 [Atrium 9봇 개인전](docs/Testing.md#atrium-9봇-개인전)을 따라 하세요. 봇 9명과 싸우면서 전투 HUD에서 본인의 처치·사망·어시스트를 확인할 수 있습니다.

1. **서버** 저장소 루트에서 .NET 10 SDK로 일반 서버를 실행하고 `Listening on` 로그를 확인합니다.

   ```powershell
   $env:SERVER_ROOM_COUNT = '2'
   dotnet run --project src/DeathWish.Server -- 127.0.0.1 17779
   ```

2. Unity Hub에서 클라이언트 프로젝트를 **6000.3.11f1**로 열고 [MainMenu](Assets/DeathWish/Scenes/MainMenu.unity)에서 **Play**를 누릅니다. Windows 빌드에는 `MainMenu`, `SyncTestScene` 순서로 두 씬을 포함합니다.
3. Bob이 보이는 메인 화면에서 **매치 시작**에서 캐릭터를 고른 뒤 **선택 확정 · 입장**을 누릅니다. 기본 접속 주소는 `127.0.0.1:17779`입니다. 다른 서버를 쓰면 먼저 **옵션**에서 서버 주소와 포트를 바꾸고 **적용**을 누릅니다. 서버가 빈자리가 있는 방에 배정하면 바로 이동하고 사격할 수 있습니다.

| 조작 | 확인할 결과 |
| --- | --- |
| WASD / 마우스 이동 | 카메라 방향 기준 이동 / 시점 회전 |
| 왼쪽 Shift + WASD | 키를 누르는 동안 해당 방향으로 달리기 |
| 왼쪽 Ctrl | 누르고 있으면 앉기. WASD로 앉아서 이동하며 머리 위 공간이 확보되면 키를 뗐을 때 일어남 |
| 왼쪽 Alt | 이동 방향으로 한 번 대시. 정지 상태에서는 바라보는 방향으로 대시 |
| C | 1인칭 ↔ 3인칭 전환. 선택한 시점 저장 |
| V | 3인칭에서 좌우 어깨 전환. 기본 오른쪽 어깨 시점에서는 캐릭터가 화면 왼쪽에 보입니다. |
| Space | 지면에서 점프 |
| 마우스 좌클릭 / 우클릭 유지 | 사격 / 조준 확대 |
| Esc → **옵션** | 음량과 어깨 카메라의 측면 간격·높이·거리를 조정하고 적용 |
| Esc → **계속하기** / **메인 화면으로** / **게임 종료** | 조작 재개 / 방에서 나가 메인으로 복귀 / 클라이언트 종료 |

## 저장소 구조

| 경로 | 역할 |
| --- | --- |
| [Scenes](Assets/DeathWish/Scenes) | 시작 화면 `MainMenu`와 매치 화면 `SyncTestScene` |
| [Scripts](Assets/DeathWish/Scripts) | `Match`는 접속·입력·시점, `Characters`는 Bob과 무기 자세, `Combat`은 사격·방벽·소리, `Rendering`은 후처리 |
| [Scripts/UI](Assets/DeathWish/Scripts/UI) · [HUD](Assets/DeathWish/HUD) | 메뉴 코드는 `UI/Menu`, HUD 코드는 `UI/HUD`. HUD 프리팹과 스프라이트는 `HUD`에서 편집 |
| [Animation/Resources](Assets/DeathWish/Animation/Resources) | Bob의 대기·이동 클립 34개와 조준 포즈 |
| [Resources](Assets/DeathWish/Resources) | 맵, 캐릭터·무기 모델, 재질·셰이더, 전투 사운드 |
| [Plugins](Assets/DeathWish/Plugins) | 서버 설치기가 갱신하는 네트워크·프로토콜 DLL |
| [Editor](Assets/Editor) · [Samples/Legacy](Samples/Legacy) | Unity 빌드·리플레이 도구와 이전 접속·이동 테스트 소스 |
| [Packages](Packages) · [ProjectSettings](ProjectSettings) | uGUI 의존성, 에디터 버전, 입력 및 빌드 설정 |
| [테스트 가이드](docs/Testing.md) | MockClient와 동시 접속, 점프·레이캐스트 확인, DLL 갱신과 문제 해결 |
| [개발 규칙](AGENTS.md) · [개발 기록](docs/devlog/README.md) | 씬·연동 파일 변경 규칙과 날짜별 작업 내역 |
