# 길에서 만난 일

콘솔의 `T`와 Unity 미리보기는 같은 원고와 같은 `RoadEncounterDeck`을 사용한다. 새 만남은 그 장에서 가능한 미방문 사건 중 하나를 뽑는다. 지난 행동에서 이어진 사건이 있으면 먼저 제시한다. 한번 연 사건은 선택할 때까지 장을 넘어도 이어진다.

## 에디터에서 열기

1. Unity Package Manager에서 **Install package from disk**를 선택하고 이 폴더의 `package.json`을 연다.
2. 패키지의 **Samples**에서 **길에서 만난 일**을 Import한다. 상단 **TeamRpg → 길에서 만난 일**로 창을 연다.
3. **사건 원고 열기**에서 저장소의 `Content/road-meetings.ko.json`을 선택한다. **무작위 만남**으로 사건을 열고, 장비를 바꾸거나 다음 장으로 이동해 행동과 후속 사건을 확인한다. 미리보기 기록은 메모리에 두며 원고를 다시 열면 초기화한다.

## 게임 화면에 연결하기

- UTF-8 원고를 `RoadManuscript.Read(stream)`으로 읽고, 기존 방문 기록과 함께 `RoadEncounterDeck<TVisit>`을 만든다. Unity의 `TextAsset`은 `new MemoryStream(asset.bytes)`로 넘길 수 있다. 저장 레코드는 `IRoadVisit`의 사건 ID, 선택 ID, 실제 도움을 준 장을 제공한다.
- 현장 버튼은 `Preview(chapter).Kind`로 표시한다. 조회는 추첨하거나 저장하지 않는다. 버튼을 누르면 `Open`에 무기·방어구의 실제 착용 상태, 범위 `[0, count)`의 난수 함수, 저장 함수를 넘긴다.
- 카드의 `Scene.Title`, `Category`, `Intro`, `Resident`로 제목·분류·상황·주민을 표시하고 `Choices`로 행동 버튼을 만든다. 주민 ID는 표시 이름과 초상을 찾는 키로 사용할 수 있다. 행동은 화면 순번 대신 `Choose(chapter, sceneId, choiceId, …)`로 처리한다. 성공하면 반환된 `Result`를 표시한다.
- 저장 콜백은 제시된 장의 기록을 갱신하고 영속화 성공 여부를 반환한다. 쓰기 실패 때 메모리 기록도 복원해야 한다. 콘솔의 `RoadJournal.SaveVisit`이 구현 예다. `Open`과 `Choose`는 기록할 수 없으면 카드를 확정하거나 결과를 돌려주지 않는다.
- 다음 장 주민 부탁은 `Content/road-requests.ko.json`의 사건 ID와 행동 ID에 대응한다. 원고에 사건을 추가할 때 두 파일에 같은 ID를 사용한다. 플레이어 빌드의 관리 코드 스트리핑에 필요한 원고 타입 보존 목록은 샘플의 `link.xml`을 프로젝트 `Assets` 아래에 두어 적용한다.

## 기획 참고

서울 2033에서 장비와 선택이 다음 상황에 영향을 주는 방식을, Roadwarden에서 이동을 짧게 두고 만남에 결정을 집중하는 방식을 참고했다. 나루에서는 물높이를 새겨 둔 사람이 다음 장에 그 눈금의 야간 신호를 정한다. 물동이를 들고 주민과 동행한 사람에게는 쉴 자리를 마련하는 의뢰가 찾아온다. [서울 2033 개발사 소개](https://www.youtube.com/watch?v=6R4bZIGUErY) · [Roadwarden 개발사 소개](https://moralanxietystudio.com/)
