# 전술 부대 전투 멀티플레이

타이틀에서 **멀티플레이 → 방 생성**을 누른 뒤 왼쪽 대기실에서 방 코드를 복사한다. 방은 호스트와 상대 1자리로 시작한다. **방 설정 → 플레이어 자리**에서 호스트는 전체 자리를 최대 4개까지 늘릴 수 있다. 빈 상대 자리에는 AI1, AI2, AI3이 들어가며 게스트가 참가하면 해당 자리의 AI를 교체한다. 게스트는 **멀티플레이 → 방 참가**에서 코드를 입력하고 **준비 완료**를 누른다. 입장한 게스트가 모두 준비되면 호스트가 **게임 시작**을 누른다. 시작할 때 남은 AI도 전투에 참가한다.

각 진영은 자신의 왕과 마을회관을 가진다. 마을회관을 잃거나 게스트가 전투 도중 나가면 해당 진영이 탈락하며, 마지막까지 마을회관을 지킨 진영이 승리한다.

닉네임은 타이틀의 **설정 → 일반**에서 저장하며 팀 색은 대기실에서 고른다. 플레이어와 AI는 서로 다른 색을 사용한다. 호스트는 맵 가로 길이(96–220칸), 자원 원천 수, 시련 수, 맵 시드, 마을회관 체력(250–6,000 HP), 초반 보호 시간(0–30분)을 조절할 수 있다. 게스트의 로비에도 현재 맵 설정이 표시된다. 시드는 방을 만들 때 무작위로 정해지며, 32비트 정수로 입력하거나 **새 시드 생성**으로 바꿀 수 있다. 기본 맵은 136 × 88칸, 기본 원천은 120곳, 기본 시련은 4곳이다. 원천은 최소 24곳이며 상한은 맵 크기에 따라 85–300곳이다. 시련은 0곳부터 작은 맵에서 최대 4곳, 큰 맵에서 최대 6곳이다. 같은 프로토콜 버전(47)을 사용한다.

## 절차적 맵

숲과 광맥은 로비에서 한 원천으로 센다. 전투에서는 구성원마다 개별 채집 지점이 된다. 나무 계열은 단일 나무(1), 나무 뭉치(5), 작은 숲(13), 큰 숲(27)이다. 바위·구리·철·미네랄은 단일 지점(1)과 광맥(4)을 생성한다. 시드별 밀집 구역과 여러 군락 형태를 사용하고, 회관 후보 구역의 시작용 나무와 바위도 전체 원천 수에 넣는다. 중앙을 가로지르는 강은 세 여울에서 건널 수 있다. 작은 숲과 큰 숲의 나무 사이를 걸어 들어가면 수풀과 같은 은신 판정이 적용된다.

본섬에 시드별로 방향과 크기가 다른 반도를 더하고 만을 깎아 해안선을 만든다. 모든 육지는 중앙과 이어지고, 외해와 끊긴 물 구멍은 메운다. 내륙의 수풀과 중앙 강은 해안과 별도 난수열로 배치한다. 섬 외곽은 이동과 건설이 차단된 바다이며 미니맵에도 같은 해안선이 표시된다. 자원과 시련은 각자의 시드 난수열을 사용한다. 간격을 크게 설정해 자리를 확보하기 어려우면 12종을 유지한 뒤 남는 원천을 단일 지점 위주로 채운다. 별도 난수로 정하는 마을회관은 외곽 후보 구역에서 선택되며, 팀마다 시작용 나무와 바위 및 건설 공간이 확보된다.

시작 버튼을 누르면 플레이어는 로딩 화면으로 이동한다. 호스트가 먼저 생성한 뒤 시드, 배치 설정, 팀별 회관 칸과 SHA-256 해시를 보낸다. 게스트는 맵을 재생성하고 해시를 대조한다. 비교에 실패하면 호스트의 압축 맵을 받아 한 번 복구한다. 모든 게스트가 맵과 초기 전투 상태를 확인하면 서버 시각을 기준으로 시작한다. 로딩 중 연결이 끊어지거나 제한 시간이 넘으면 해당 경기를 중단한다.

### Inspector 설정

`Main` 씬의 `신들의전쟁` 컴포넌트에 있는 **지도 배치**에서 조절한다. 온라인 경기는 호스트의 값을 사용한다.

| 항목 | 기본값 | 효과 |
| --- | ---: | --- |
| 자원 중앙 가중치 | 3 | 값이 클수록 중앙 쪽 자원 원천 후보를 더 자주 선택 |
| 시련 중앙 가중치 | 6 | 값이 클수록 중앙 쪽 시련 후보를 더 자주 선택 |
| 자원 간격 | 3칸 | 서로 다른 원천에 속한 개별 채집 지점 사이의 최소 거리 |
| 자원과 시련 간격 | 4칸 | 채집 지점과 시련 사이의 최소 거리 |
| 시련 간격 | 10칸 | 시련 사이의 최소 거리 |
| 회관 간격 | 24칸 | 마을회관 사이의 최소 거리 |
| 지도 동기화 제한 초 | 40초 | 맵 생성과 참가자 확인에 허용하는 시간 |

### 확인 방법

1. Unity의 **DivineWar → Validation → Procedural Map**을 실행한다. 시드 재현, 회관 난수 분리, 시련 수 변경, 압축 맵 복구, 손상 검출, 씬의 바다·채집원·회관 배치를 검사한다. **Procedural Map Seed Sweep**은 맵 크기 5개, 시드 100개, 자원 간격 3개의 조합에서 원천 수, 해안, 접근 가능성, 복구 데이터를 검사한다.
2. `Main`을 Play Mode에서 실행한다. 미니맵 해안선과 전장 해안선을 비교하고 바다 쪽으로 이동하거나 건설을 시도한다. 회관 주변에서 나무와 바위를 채집하고 빈 칸에 건물을 배치한다.
3. 호스트와 게스트로 방을 열고 너비, 시드, 원천 수, 시련 수를 바꾼다. 게스트에 같은 값이 표시되고 편집할 수 없는지 확인한다. 같은 시드와 설정으로 두 경기를 열어 지형과 자원·시련이 재현되는지 비교한다. 회관 배정에는 별도 난수가 사용되므로 동일한 회관 배치가 우연히 나올 수 있다.
4. 2인과 4인 방에서 모두 맵 준비 전에는 조작할 수 없고, 준비가 끝난 뒤 조작이 열리는지 확인한다. 로딩 중 게스트를 종료하면 호스트와 남은 게스트에게 중단이 표시되는지 확인한다. 자동 Relay 스모크 테스트는 참가자 간 최종 맵 해시도 비교한다.

## 전용 서버

전용 서버는 기본 2인으로 실행한다. 실행 환경에 `DIVINEWAR_DEDICATED_PLAYERS=3` 또는 `4`를 설정하면 해당 인원으로 방을 연다. 서버는 UGS 비공개 세션을 만들고 로그에 참가 코드를 출력한다. 참가자는 Windows 또는 Linux 타이틀 화면에서 같은 코드를 입력하고 직업을 고른다. 서버와 각 플레이어가 세션 슬롯을 하나씩 사용한다. 설정한 인원이 모두 **준비 완료**를 누르면 서버가 진영을 배정하고 명령을 검증해 전장 상태를 전송한다. 경기 종료 또는 서버 연결 중단 뒤에는 새 방을 연다.

## Unity Cloud 설정

1. 저장소의 `ProjectSettings/ProjectSettings.asset`에 기록된 Cloud Project ID와 같은 프로젝트를 Unity Dashboard에서 선택한다.
2. UGS 기본 환경인 `production`에서 Authentication 익명 로그인 및 Multiplayer의 Lobby·Relay 사용 상태를 확인한다.
3. 서버와 플레이어는 같은 환경과 프로토콜 버전을 사용해야 한다. 개발 빌드와 Editor에서 별도 환경을 사용하려면 Dashboard에 환경을 생성한 뒤 서버와 두 플레이어를 모두 같은 `DIVINEWAR_UGS_ENVIRONMENT` 값으로 실행한다. 운영 빌드는 기본 환경을 사용한다. 서버는 컴파일 시 `DIVINEWAR_DEDICATED`로 구분한다. 각 서버 인스턴스에 별도의 인증 프로필 또는 서비스 계정을 위한 OS 사용자 디렉터리를 사용한다.

## 빌드 및 배포

GitHub Actions에 GameCI의 `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`를 등록한다. GitHub의 `production` 환경에는 Required reviewers를 설정한다. [GameCI 라이선스 설정](https://game.ci/docs/github/activation/)

| 실행 시점 | 결과 |
| --- | --- |
| main 대상 PR | Unity 컴파일과 Main 씬의 전투 규칙·직렬화 검사를 실행한다. 결과는 `battle-validation`에 기록한다. 포크 PR은 저장소 라이선스를 사용할 수 없어 이 검사가 제한된다. |
| main에 반영 또는 수동 실행 | Linux 서버, Linux와 Windows x64 클라이언트를 빌드한다. Linux 네이티브, Windows 네이티브, Linux·Windows 혼합 조합에서 전용 서버 접속을 검사한다. 혼합 검사의 Windows 실행 파일은 Wine으로 실행한다. |
| main에서 production 선택 | 같은 커밋의 개발 검사와 환경 승인을 거쳐 운영용 서버 tar.gz와 Windows ZIP, Linux tar.gz를 생성한다. |
| Deploy dedicated server 수동 실행 | 선택한 환경에 성공한 빌드의 서버를 설치하고 새 방 등록을 검증한다. 호스트와 배포 키 준비는 [전용 서버 배포 안내](../Ops/README.md)를 따른다. |

## 로컬 실행

Unity 6000.6.3f1의 Linux 및 Windows Build Support가 필요하다. 다른 에디터가 사용 중인 프로젝트는 별도 체크아웃에서 빌드한다.

```bash
"$UNITY_EDITOR" -batchmode -nographics -quit -projectPath "$PWD" -buildTarget StandaloneLinux64 -executeMethod DivineWarBuild.ValidateAndBuildDevelopment
"$UNITY_EDITOR" -batchmode -nographics -quit -projectPath "$PWD" -buildTarget StandaloneLinux64 -executeMethod DivineWarBuild.ServerDevelopment
"$UNITY_EDITOR" -batchmode -nographics -quit -projectPath "$PWD" -buildTarget StandaloneWindows64 -executeMethod DivineWarBuild.WindowsDevelopment
./Builds/server/development/DivineWarServer.x86_64 -batchmode -nographics -logFile -
```

운영자는 서버 로그의 `[DivineWar] JOIN_CODE=` 뒤에 표시되는 코드만 두 참가자에게 전달한다. Windows 사용자는 배포 ZIP 전체를 풀고 `DivineWar.exe`를 실행한다. Linux 사용자는 패키지를 풀고 `DivineWar.x86_64`를 실행한다. 두 사람 모두 타이틀에서 직업을 고르고 코드를 입력한 뒤 참가한다.

## 자동 검증

```bash
bash .github/scripts/relay-smoke.sh Builds/development/DivineWar.x86_64 --offline-only
bash .github/scripts/relay-smoke.sh Builds/development/DivineWar.x86_64 Builds/server/development/DivineWarServer.x86_64
xvfb-run -a bash .github/scripts/relay-smoke.sh Builds/development/DivineWar.x86_64 Builds/server/development/DivineWarServer.x86_64 --windows-peer Builds/windows/development/DivineWar.exe
```

온라인 검사는 서버와 플레이어 두 개를 실행한다. 서로 다른 인증 ID와 팀 배정, 양 팀 명령의 서버 처리, 양쪽에서 받은 상태, 두 번째 방 입장까지 검증한다. Windows 네이티브 CI는 같은 서버 코드를 Windows 테스트 프로세스로 빌드해 PowerShell로 실행한다. 실제 UGS 환경에서 검사가 성공해야 운영 빌드로 진행할 수 있다.

UGS 관리 권한을 준비하는 동안에는 `DivineWarBuild.LocalValidationLinux`와 `DivineWarBuild.LocalValidationWindows`로 별도의 로컬 검사용 실행 파일을 만들 수 있다. 위 명령의 경로를 `Builds/qa/` 아래로 바꾸면 전용 서버와 클라이언트가 같은 컴퓨터에서 두 경기를 실행한다. 이 검사는 팀 배정, 전투 명령, 전장 상태 전송과 재입장을 다룬다. UGS 인증과 Relay 연결은 일반 개발 빌드로 별도 검증한다.
