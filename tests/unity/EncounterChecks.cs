#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using TeamRpg.Encounters;

public static class EncounterChecks
{
    private sealed class Visit : IRoadVisit
    {
        public string Event { get; }
        public string? Choice { get; }
        public int? HelpedIn { get; }
        public Visit(string id, string? choice, int? helped) { Event = id; Choice = choice; HelpedIn = helped; }
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    public static string Verify(Stream source)
    {
        var scenes = RoadManuscript.Read(source);
        var visits = new Dictionary<int, Visit>();
        var deck = new RoadEncounterDeck<Visit>(scenes, visits);
        int draws = 0;
        int Draw(int count) { draws++; return count - 1; }
        bool Write(int chapter, string id, string? choice, int? helped)
        {
            visits[chapter] = new Visit(id, choice, helped);
            return true;
        }

        Check(deck.Preview(3).Kind == RoadOfferKind.Unavailable && deck.Preview(4).Kind == RoadOfferKind.New, "첫 제시 시점");
        var first = deck.Open(4, false, false, Draw, Write)!;
        var deferred = deck.Open(5, false, false, Draw, Write)!;
        Check(first.Scene.Id == deferred.Scene.Id && draws == 1 && !deferred.FirstOffer, "보류 뒤 다시 뽑음");
        Check(deck.Choose(5, "잘못된 카드", first.Choices[0].Id, false, false, Write) == null, "지난 카드 입력 수락");
        Check(deck.Choose(5, first.Scene.Id, first.Choices[0].Id, false, false, Write) != null &&
            visits[4].HelpedIn == 5 && deck.Preview(5).Kind == RoadOfferKind.Resolved, "실제 도움 시점");
        Check(deck.Choose(5, first.Scene.Id, first.Choices[0].Id, false, false, Write) == null, "중복 선택");

        visits.Clear();
        visits[4] = new Visit("ford-gauge", "mark", null);
        Check(deck.Preview(5).Kind == RoadOfferKind.FollowUp, "물눈금 후속 신호");
        var follow = deck.Open(5, false, false, Draw, Write)!;
        Check(follow.Scene.Id == "ford-dusk" && follow.Scene.Category == "야간 신호", "후속 표시");
        Check(deck.Choose(5, follow.Scene.Id, "caller", false, false, Write)!.Result.Length > 0, "후속 결과");
        var review = deck.Open(5, false, false, Draw, Write)!;
        Check(review.Selected?.Id == "caller" && review.Choices.Count == 0 && draws == 2, "재독과 추첨 횟수");
        visits.Clear();
        visits[4] = new Visit("ford-gauge", "walk", null);
        Check(deck.Preview(5).Kind == RoadOfferKind.New, "동행 선택에서 눈금 분기 노출");
        visits[4] = new Visit("seed-sill", null, null);
        Check(deck.Choose(4, "seed-sill", "buckle", true, false, Write) == null &&
            deck.Choose(4, "seed-sill", "buckle", false, true, Write) != null, "장비 자격 재검사");
        return $"PASS 사건 {scenes.Count}개 · 원고 로드, 추첨, 보류, 장비, 늦은 도움, 후속, 재독";
    }
}
