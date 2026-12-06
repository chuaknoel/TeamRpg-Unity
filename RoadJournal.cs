using TeamRpg.Encounters;
using System.Text.Json.Serialization;

namespace TeamRpg;

public sealed record RoadVisit([property: JsonRequired] string Event, [property: JsonRequired] string? Choice) : IRoadVisit
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? HelpedIn { get; init; }
}
internal static class RoadCatalog
{
    private static readonly Lazy<IReadOnlyDictionary<string,RoadScene>> scenes = new(Load);
    internal static IReadOnlyDictionary<string,RoadScene> All => scenes.Value;

    private static IReadOnlyDictionary<string,RoadScene> Load()
    {
        using var stream = GameContentPath.Open(Dialogue.Asset("road-meetings.ko.json"));
        var result = RoadManuscript.Read(stream);
        int lastChapter = SeasonCatalog.Load().Keys.Max();
        foreach (var scene in result.Values)
            if (scene.FromChapter > lastChapter || !TownVoices.Available(scene.Resident, scene.FromChapter - 1))
                throw new InvalidDataException($"길에서 만난 일의 등장 시점과 주민을 확인하세요 · {scene.Id}");
        return result;
    }
}

internal sealed class RoadJournal
{
    private readonly SortedDictionary<int,RoadVisit> visits;
    private readonly RoadEncounterDeck<RoadVisit> deck;

    internal RoadJournal(Dictionary<int,RoadVisit>? saved = null)
    {
        visits = saved == null ? new() : new(saved);
        deck = new(RoadCatalog.All, visits);
    }

    internal IReadOnlyDictionary<int,RoadVisit> Entries => visits;
    internal Dictionary<int,RoadVisit>? Snapshot => visits.Count == 0 ? null : new(visits);

    internal static void Validate(Dictionary<int,RoadVisit>? saved, int chapterThreeStep, int current)
    {
        if (saved == null) return;
        if (chapterThreeStep != 4 || saved.Count == 0) throw new InvalidDataException("길에서 만난 일의 진행 시점이 맞지 않습니다.");
        var prior = new Dictionary<string,RoadVisit>(StringComparer.Ordinal);
        bool pending = false;
        int lastHelp = 0;
        foreach (var (chapter, visit) in saved.OrderBy(p => p.Key))
        {
            if (pending || chapter > current || chapter <= lastHelp || visit == null ||
                visit.HelpedIn is int helped && (visit.Choice == null || helped < chapter || helped > current) || string.IsNullOrWhiteSpace(visit.Event) ||
                !RoadCatalog.All.TryGetValue(visit.Event, out var scene) || chapter < scene.FromChapter ||
                scene.Requires is {} condition && (!prior.TryGetValue(condition.Event, out var earlier) ||
                    earlier.Choice != condition.Choice || earlier.HelpedIn >= chapter) ||
                !prior.TryAdd(visit.Event, visit) || visit.Choice != null && !scene.Options.Any(o => o.Id == visit.Choice))
                throw new InvalidDataException($"길에서 만난 일의 장·선택·선행 기록을 확인하세요 · {chapter}");
            pending = visit.Choice == null;
            lastHelp = visit.HelpedIn ?? chapter;
        }
    }

    internal string? Hint(int chapter)
    {
        var offer = deck.Preview(chapter);
        return offer.Kind switch
        {
            RoadOfferKind.Pending => $"이어 보기 · {offer.KnownScene!.Title}",
            RoadOfferKind.Resolved => $"돌아보기 · {offer.KnownScene!.Title}",
            RoadOfferKind.FollowUp => "지난 선택에서 이어진 만남",
            RoadOfferKind.New => visits.Count == 0 ? "무작위 만남 · 주민을 돕는 선택 · 지금 들르거나 나중에" : "무작위 만남 · 들러 보기",
            _ => null
        };
    }

    private bool SaveVisit(int chapter, RoadVisit next, Func<bool> save)
    {
        visits.TryGetValue(chapter, out var old);
        visits[chapter] = next;
        bool committed = false;
        try { return committed = save(); }
        finally
        {
            if (!committed)
            {
                if (old == null) visits.Remove(chapter);
                else visits[chapter] = old;
            }
        }
    }

    internal void Open(int current, Player player, Func<bool> save)
    {
        bool Persist(int offered, string sceneId, string? choice, int? helped) =>
            SaveVisit(offered, new RoadVisit(sceneId, choice) { HelpedIn = helped }, save);
        var card = deck.Open(current, player.equippedWeapon != null, player.equippedArmor != null, Random.Shared.Next, Persist);
        if (card == null) return;
        var scene = card.Scene;
        Console.WriteLine($"[길에서 만난 일 · {scene.Title}] {TownVoices.NameOf(scene.Resident)} · {scene.Category}");
        if (card.Selected is {} chosen)
        {
            Console.WriteLine($"내가 고른 행동 · {chosen.Label}");
            Console.WriteLine(chosen.Result);
            return;
        }
        string introKey = $"road.{scene.Id}.intro";
        if (card.FirstOffer || !Dialogue.WasShown(introKey, scene.Intro)) Dialogue.Show(introKey, scene.Intro);
        else Console.WriteLine("보던 상황 · V. 상황 설명 다시 보기");
        var options = card.Choices;
        for (int i = 0; i < options.Count; i++)
        {
            string gear = options[i].Gear switch { "armor" => " [착용 방어구]", "weapon" => " [착용 무기]", _ => "" };
            Console.WriteLine($"{i+1}. {options[i].Label}{gear}");
        }
        Console.WriteLine("0. 현장으로 (Esc) · 나중에 같은 일을 이어 갈 수 있다.");
        while (true)
        {
            Console.Write("선택: ");
            string? input = Screen.ReadChoice(escapeAsBack: true)?.Trim();
            if (input == null || input == "0") return;
            if (string.Equals(input, "v", StringComparison.OrdinalIgnoreCase))
            { Console.WriteLine(scene.Intro); continue; }
            if (!int.TryParse(input, out int number) || number < 1 || number > options.Count)
            { Console.WriteLine("표시된 행동 번호를 입력하세요."); continue; }
            var option = deck.Choose(current, scene.Id, options[number - 1].Id,
                player.equippedWeapon != null, player.equippedArmor != null, Persist);
            if (option != null)
            {
                Console.WriteLine(option.Result);
                if (RoadRequests.For(new RoadVisit(scene.Id, option.Id)) is {} q)
                {
                    string when = current == SeasonCatalog.Load().Keys.Max() ? "본편을 마치면" : "다음 장에서";
                    Console.WriteLine($"{when} · {TownVoices.NameOf(q.Issuer)}의 부탁 〈{q.Title}〉 (R)");
                }
            }
            return;
        }
    }

    internal void Recall(string resident) => Memories(resident, replay: true);

    internal bool Memories(string resident, bool replay = false)
    {
        bool available = false;
        using var passage = Dialogue.BeginPassage();
        foreach (var visit in visits.Values)
        {
            var scene = RoadCatalog.All[visit.Event];
            if (scene.Resident != resident || visit.Choice == null) continue;
            available = true;
            string line = scene.Options.First(o => o.Id == visit.Choice).Echo;
            string key = $"road.{scene.Id}.{visit.Choice}.echo";
            if (replay || !Dialogue.WasShown(key, line)) Dialogue.Show(key, line);
        }
        return available;
    }
}
