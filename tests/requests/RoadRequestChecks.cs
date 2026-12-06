using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TeamRpg;

internal static class RoadRequestChecks
{
    private sealed record Copy(string Title, string Offer, string Close);
    private sealed record Sheet(string Scene, Dictionary<string, Copy> Options, Route[] Routes);
    private sealed record Scene(string Id, string Resident, int FromChapter, RoadVisit? Requires);
    private static readonly Assembly Game = typeof(SaveStore).Assembly;
    private const BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Instance;
    private const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
    private static readonly Type Journal = Game.GetType("TeamRpg.RequestJournal", true)!;
    private static readonly Type Requests = Game.GetType("TeamRpg.ResidentRequests", true)!;
    private static readonly IReadOnlyDictionary<string, string> NoFacts = new Dictionary<string, string>();

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException("상황에서 이어진 부탁 · " + message);
    }

    private static object Context(Dictionary<int, RoadVisit>? visits, int current, Dictionary<string, string>? saved = null)
    {
        var journal = Activator.CreateInstance(Journal, Instance, null, [saved], null)!;
        Journal.GetProperty("Road", Instance)!.SetValue(journal, RoadChecks.Journal(visits));
        Journal.GetProperty("CurrentChapter", Instance)!.SetValue(journal, (Func<int>)(() => current));
        return journal;
    }

    private static Dictionary<string, string>? States(object journal) =>
        (Dictionary<string, string>?)Journal.GetProperty("Snapshot", Instance)!.GetValue(journal);

    private static string Board(object journal, int completed, Func<bool> save, params string[] keys) =>
        RoadChecks.Interact(() => Requests.GetMethod("OpenBoard", Static)!.Invoke(null, [completed, NoFacts, journal, save]), string.Join('\n', keys));

    private static bool ReadOnly() => throw new InvalidOperationException("조회 도중 저장 시도");

    private static string? Number(object journal, int completed, string title)
    {
        string screen = Board(journal, completed, ReadOnly, "F " + title, "0").Split("[현장 주민 부탁]").Last();
        return screen.Split('\n').Select(line => line.Trim()).SingleOrDefault(line => line.Contains("] " + title + " · "))?.Split('.')[0];
    }

    private static void Accept(object journal, int completed, string title, Func<bool> save)
    {
        var number = Number(journal, completed, title) ?? throw new InvalidDataException(title + " 게시판 누락");
        Board(journal, completed, save, "F " + title, number, "1", "0");
    }

    private static T[] Load<T>(string file) => JsonSerializer.Deserialize<T[]>(
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Content", file)), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    internal static void Run(string root)
    {
        var scenes = Load<Scene>("road-meetings.ko.json").ToDictionary(s => s.Id);
        var sheets = Load<Sheet>("road-requests.ko.json");
        Check(scenes.Count == 18 && sheets.Select(s => s.Scene).ToHashSet().SetEquals(scenes.Keys), "18개 상황의 의뢰 자료 연결");
        int variants = 0, endings = 0;
        foreach (var sheet in sheets)
        foreach (var (choice, copy) in sheet.Options)
        {
            var scene = scenes[sheet.Scene];
            int helped = Math.Max(scene.FromChapter, 10);
            var visit = new RoadVisit(sheet.Scene, choice);
            var visits = new Dictionary<int, RoadVisit> { [helped] = visit };
            if (scene.Requires is { } prior) visits.Add(scenes[prior.Event].FromChapter, prior);
            string id = $"road-{sheet.Scene}-{choice}";
            int next = helped + 1;
            Check(Number(Context(visits, helped), helped, copy.Title) == null, "도운 장에서 잠금 " + id);
            var pending = new Dictionary<int, RoadVisit>(visits) { [helped] = visit with { Choice = null } };
            Check(Number(Context(pending, next), helped, copy.Title) == null, "보류는 해금하지 않음 " + id);
            var alternate = sheet.Options.Keys.First(other => other != choice);
            var otherHistory = new Dictionary<int, RoadVisit>(visits) { [helped] = visit with { Choice = alternate } };
            Check(Number(Context(otherHistory, next), helped, copy.Title) == null, "다른 행동과 격리 " + id);
            Check(Number(Context(visits, next + 1), next, copy.Title) != null, "해금된 부탁이 다음 장 이후에도 유지 " + id);

            foreach (var (route, index) in sheet.Routes.Select((route, i) => (route, i + 1)))
            {
                var journal = Context(visits, next);
                int writes = 0;
                bool Save() { writes++; return true; }
                Accept(journal, helped, copy.Title, Save);
                Check(States(journal)![id] == "accepted" && writes == 1, copy.Title + " 수락");
                journal = Context(visits, next, States(journal));
                string number = Number(journal, helped, copy.Title)!;
                var done = Board(journal, helped, Save, "F " + copy.Title, number, index.ToString(), "1", "1", "0");
                Check(States(journal)![id] == "done:" + route.Id && writes == 3, copy.Title + " 재개·준비·전달");
                Check(done.Contains(route.Delivered) && done.Contains(copy.Close), copy.Title + " 경로와 행동별 결말");
                var reopened = Context(visits, next + 1, States(journal));
                Check(Number(reopened, next, copy.Title) == null, "완료한 의뢰 재발급 방지 " + id);
                string Echo(bool replay) => RoadChecks.Interact(() => Requests.GetMethod("Echoes", Static)!.Invoke(null, [scene.Resident, reopened, replay]));
                var echo = Echo(false);
                Check(echo.Contains(route.Echoes[scene.Resident]) && echo.Contains(copy.Close), "발급 주민의 전달 후 기억 " + id);
                Check(!Echo(false).Contains(copy.Close) && Echo(true).Contains(copy.Close), "재방문과 H로 요청한 후일담 " + id);
                endings++;
            }
            variants++;
        }
        Check(variants == 38 && endings == 76, "38개 행동과 76개 전달 경로");
        var sample = sheets.Single(s => s.Scene == "awning-shadow").Options["lower"];
        var late = new Dictionary<int, RoadVisit> { [10] = new("awning-shadow", "lower") { HelpedIn = 15 } };
        Check(Number(Context(late, 15), 15, sample.Title) == null && Number(Context(late, 16), 15, sample.Title) != null, "도움이 늦으면 실제 도움 다음 장에 해금");
        var finale = new Dictionary<int, RoadVisit> { [26] = new("awning-shadow", "lower") };
        Check(Number(Context(finale, 26), 25, sample.Title) == null && Number(Context(finale, 26), 26, sample.Title) != null, "26장 본편 완료 전후");
        CheckSaveAndConflict(root, sample);
        Console.WriteLine($"PASS 상황 의뢰 {scenes.Count}편·{variants}행동·{endings}경로, 지연 도움·26장·이전 v5·저장 충돌·재개");
    }

    private static void CheckSaveAndConflict(string root, Copy sample)
    {
        // Unmodified v5 from Test 9c2b1c4a. The chapter-ten hunter lowered the awning before requests existed.
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "road-v5-before-requests.json"));
        Check(Convert.ToHexString(SHA256.HashData(bytes)) == "083DFC8E71DD55E85530EE618ED4344A977C9BFFC3250F40F3841F97F9B481FF", "이전 v5 원본 지문");
        string directory = Directory.CreateDirectory(Path.Combine(root, "road-requests")).FullName;
        File.WriteAllBytes(Path.Combine(directory, "save.json"), bytes);
        var owner = new SaveStore(directory);
        Check(owner.TryLoad(out var old, out var message), message);
        var visits = old!.World.RoadMeetings!;
        Check(visits[10] == new RoadVisit("awning-shadow", "lower") && File.ReadAllBytes(owner.FilePath).SequenceEqual(bytes), "HelpedIn 없는 이전 v5 무변경 읽기");
        var existing = Path.Combine(AppContext.BaseDirectory, "road-v3.json");
        string later = Directory.CreateDirectory(Path.Combine(root, "later-journey")).FullName;
        File.Copy(existing, Path.Combine(later, "save.json"));
        Check(new SaveStore(later).TryLoad(out var resumed, out message), message);
        var game = resumed!;
        var world = game.World with { RoadMeetings = visits };
        Check(owner.TrySave(game.Player, game.Items, world, out message), message);
        var stale = new SaveStore(directory);
        Check(stale.TryLoad(out _, out message), message);
        string id = "road-awning-shadow-lower";
        var first = Context(visits, 16);
        bool Store(SaveStore writer, object journal) => writer.TrySave(game.Player, game.Items, world with { Requests = States(journal) }, out _);
        Accept(first, 15, sample.Title, () => Store(owner, first));
        var accepted = File.ReadAllBytes(owner.FilePath);
        Check(States(first)![id] == "accepted", "실제 v5에 수락 저장");
        var second = Context(visits, 16);
        Accept(second, 15, sample.Title, () => Store(stale, second));
        Check(States(second) == null && File.ReadAllBytes(owner.FilePath).SequenceEqual(accepted), "경합 시 메모리·파일 롤백");
        Check(stale.TryLoad(out var loaded, out message) && loaded!.World.Requests![id] == "accepted", "재시작에 수락 단계 유지");
        var wrongChoice = new Dictionary<int, RoadVisit> { [10] = new("awning-shadow", "roll") };
        Check(!owner.TrySave(game.Player, game.Items, loaded!.World with { RoadMeetings = wrongChoice }, out _), "선택 바꿔치기 거절");
        Check(!owner.TrySave(game.Player, game.Items, loaded.World with { RoadMeetings = null }, out _), "선행 기록이 없으면 의뢰 저장 거절");
        var notMature = new Dictionary<int, RoadVisit> { [10] = new("awning-shadow", "lower") { HelpedIn = 16 } };
        Check(!owner.TrySave(game.Player, game.Items, loaded.World with { RoadMeetings = notMature }, out _), "도운 장에서 수락한 저장 거절");
        Check(File.ReadAllBytes(owner.FilePath).SequenceEqual(accepted), "검증 거절 뒤 유효한 저장 보존");
    }
}
