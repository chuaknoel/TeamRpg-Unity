"""기존 16장 슬롯을 실제 터미널에서 재개해 무작위·후속 사건과 다음 장 의뢰를 확인한다."""
import argparse
import json
from pathlib import Path
import re
import sys

tests = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(tests / "aftertide"))
from terminal import Terminal, has_text


def read(path):
    return json.loads(path.read_bytes())


def run(exe, out, seeded):
    slot = out / "slot"
    slot.mkdir(parents=True)
    disk = slot / "save.json"
    fixture = tests / "lantern/fixtures/token.json"
    disk.write_bytes(fixture.read_bytes())
    if seeded:
        data = read(disk)
        data["version"] = 5
        data["world"]["roadMeetings"] = {"16": {"event": "ford-gauge", "choice": None}}
        disk.write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")
    catalog = {s["id"]: s for s in read(exe.parent / "Content/road-meetings.ko.json")}
    sheets = {s["scene"]: s for s in read(exe.parent / "Content/road-requests.ko.json")}

    def launch(log):
        game = Terminal([exe, "--fast", "--mute"], slot, out / log, 180, 46)
        game.expect("1. 이어하기")
        game.send("1\r", "기존 슬롯 불러오기")
        return game

    game = launch("offer.json")
    try:
        initial = game.expect(r"T\. 길에서 만난 일.*선택:")
        assert ("이어 보기" if seeded else "무작위 만남") in initial
        game.send("t\r", "사건 열기")
        opened = game.expect("0. 현장으로.*선택:")
        visit = read(disk)["world"]["roadMeetings"]["16"]
        event = catalog[visit["event"]]
        assert has_text(opened, event["title"]) and has_text(opened, event["category"])
        before = disk.read_bytes()
        game.send("\x1b", "Esc 한 번으로 복귀")
        game.expect("이어 보기.*선택:")
        assert disk.read_bytes() == before
    finally:
        game.finish(True)

    game = launch("resume.json")
    try:
        game.expect("이어 보기.*선택:")
        game.send("t\r", "보던 사건 재개")
        pending = game.expect("0. 현장으로.*선택:")
        assert has_text(pending, event["title"])
        action = event["options"][0]
        game.send("1\r", action["label"])
        result = game.expect("돌아보기.*선택:")
        quest = sheets[event["id"]]["options"][action["id"]]["title"]
        assert has_text(result, action["result"]) and has_text(result, quest)
        assert read(disk)["world"]["roadMeetings"]["16"]["choice"] == action["id"]
        game.send("\r", "17장으로 이동")
        field = game.expect("길에서 이어진 부탁.*선택:")
        assert has_text(field, quest)
        if seeded:
            assert "지난 선택에서 이어진 만남" in field
            game.send("t\r", "전 장의 물눈금에서 이어진 사건 열기")
            follow = game.expect("0. 현장으로.*선택:")
            assert "등잔 아래 물눈금" in follow and "야간 신호" in follow
            game.send("2\r", "두 나루의 목소리 확인")
            game.expect("돌아보기.*선택:")
            assert read(disk)["world"]["roadMeetings"]["17"] == {"event": "ford-dusk", "choice": "caller"}
    finally:
        game.finish(True)
    print(f"PASS T → Esc → 재실행 → {event['title']} → {quest}")


if __name__ == "__main__":
    cli = argparse.ArgumentParser()
    cli.add_argument("exe", type=Path)
    cli.add_argument("output", type=Path)
    args = cli.parse_args()
    run(args.exe.resolve(), args.output / "random", False)
    run(args.exe.resolve(), args.output / "ford", True)
