# Unity 이관 작업 인계

콘솔 정식판의 M27 태그는 커밋 `79cf9ec7ccacd00260860445c7116af3dcb64238`을 가리킨다. Unity 저장소에서는 이 커밋의 이력과 Git LFS 원본을 보존한다. 실제 플레이를 대조할 때에는 콘솔 출시 ZIP을 사용한다. [M27 정식판](https://github.com/chuaknoel/TeamRpg/releases/tag/M27) · [최종 QA 기록](https://github.com/chuaknoel/TeamRpg/blob/M27/docs/release/M27_WINDOWS.md)

## 작업 위치

로컬 `TeamRpg-Unity`는 `test` 통합용이다. 같은 상위 폴더의 `TeamRpg-Unity-worktrees` 아래에 다음 역할 폴더를 둔다. 각 담당자는 자기 폴더에서 커밋하고 `chuaknoel/TeamRpg-Unity:test`로 PR을 연다.

| 작업 브랜치 | 역할 폴더 | 담당 | 맡은 범위 |
| --- | --- | --- | --- |
| `management/unity-intake` | `management` | PM | 작업 배정, 소유권 조정, 인수와 승격 |
| `design/system/unity-intake` | `design-system` | 시스템 기획 | 전투·성장·경제 규칙 및 입력별 기대 결과 |
| `design/content/unity-intake` | `design-content` | 콘텐츠 기획 | 장별 분기, 주민 의뢰, 대사와 이름 공개 범위 |
| `feature/core/unity-rules` | `core-rules` | 게임 규칙 | 전투·성장·인벤토리 상태 계산과 입출력 분리 |
| `feature/core/unity-save` | `core-save` | 저장 | 슬롯·백업·기존 저장 읽기 및 프로필 호환 |
| `feature/content/unity-story` | `content-story` | 콘텐츠 개발 | 장·의뢰 데이터 로딩, 선택과 후속 결과 연결 |
| `feature/client/unity-scenes` | `client-scenes` | 장면 개발 | 부팅·타이틀·정착지·현장의 전환과 복귀 |
| `feature/client/unity-ui` | `client-ui` | UI·입력 | 선택지, Esc 복귀, 읽은 대사, 키보드 탐색 |
| `feature/assets/unity-art` | `assets-art` | 그래픽 | 초상·배경의 자산 ID, 가져오기와 대체 표시 |
| `feature/assets/unity-audio` | `assets-audio` | 오디오 | 환경음 ID, 재생·음소거, 자산 연결 |
| `qa/functional/unity-parity` | `qa-functional` | 기능 QA | 동일 저장·동일 선택에서 콘솔판과 결과 대조 |
| `qa/playtest/unity-journey` | `qa-playtest` | 플레이 QA | 일반·파견 슬롯 직접 플레이, 불편 제보와 수정본 재확인 |
| `qa/build/unity-player` | `qa-build` | 빌드 QA | 클린 체크아웃, 대상 플랫폼 빌드와 플레이어 기동 검사 |

## 변경을 올리는 순서

1. 담당자가 역할 worktree에서 변경한 후 PR에 스펙, 영향 범위, 검증할 커밋과 재현 방법을 적는다. QA 도구와 제품 코드는 커밋을 분리한다.
2. 기능 QA와 플레이 QA가 같은 후보를 확인한다. 불편이 재현되면 담당 개발자가 수정하고 원 제보자가 같은 경로를 다시 실행한다.
3. PM이 검증된 제품 변경과 유지할 회귀 검사를 추려 `develop` PR로 올린다. 빌드 QA가 해당 후보를 다시 검증한다. `develop → main` 승격과 출시는 기존 디렉터 승인 절차를 따른다. [브랜치 운영 규칙](BRANCH_POLICY.md)

## 첫 구현의 비교 기준

첫 비교 구간은 타이틀에서 기존 슬롯을 열어 현재 목표를 읽고, 선택 후 다시 실행해 같은 현장으로 돌아오는 흐름이다. 이 구간을 열기 전 PM이 Unity 에디터 버전과 첫 대상 플랫폼을 기록한다.

| 확인할 계약 | 콘솔판 기준 | 첫 검증 |
| --- | --- | --- |
| 진행과 저장 | `SaveSnapshot.cs`, `SaveStore.cs`, `PlayerProfile.cs`, `tests/firstplay/fixtures/` | 기존 저장의 장·선택 결과·일반/파견 슬롯 구분 확인 |
| 원고와 분기 | `Content/season/`, `Content/residents/`, `Content/requests/`, `SeasonJourney.cs` | 같은 입력으로 표시되는 선택지와 후속 주민 반응 대조 |
| 조작과 표현 | `Screen.cs`, `Dialogue.cs`, `Content/presentation/`, `Content/media/` | 한 번의 뒤로 가기, 재독 즉시 표시, 초상·환경음 연결과 누락 시 대체 표시 확인 |

준비 시점에 돌아가는 GitHub Actions는 M27 Windows 콘솔 검증이다. Unity 에디터 프로젝트와 Unity 플레이어 빌드 검증은 구현을 시작할 때 별도로 연결한다.
