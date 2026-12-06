using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using TeamRpg;

var assembly = typeof(SaveStore).Assembly;
var journalType = assembly.GetType("TeamRpg.RequestJournal", true)!;
var voices = assembly.GetType("TeamRpg.TownVoices", true)!;
var nonpublic = BindingFlags.NonPublic | BindingFlags.Static;
var browse = voices.GetMethod("Browse", nonpublic)!;
var nameOf = voices.GetMethod("NameOf", nonpublic)!;
var snapshot = journalType.GetProperty("Snapshot", BindingFlags.NonPublic | BindingFlags.Instance)!;
var requestsFile = Path.Combine(AppContext.BaseDirectory, "Content", "requests.ko.json");
var publishedJson = File.ReadAllBytes(requestsFile);
var slot = Directory.CreateTempSubdirectory().FullName;
Environment.SetEnvironmentVariable("TEAMRPG_SAVE_DIR", slot);

object Journal(Dictionary<string,string>? saved = null) =>
    Activator.CreateInstance(journalType, BindingFlags.NonPublic | BindingFlags.Instance, null, [saved], null)!;
Dictionary<string,string>? States(object journal) => (Dictionary<string,string>?)snapshot.GetValue(journal);
static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidDataException(detail);
}
string Visit(string person, int chapter, object journal, Func<bool> save, params string[] keys)
{
    using var input = new StringReader(string.Join("\n", new[] { (string)nameOf.Invoke(null, [person])! }.Concat(keys).Append("0")));
    using var output = new StringWriter();
    var priorOut = Console.Out;
    var priorIn = Console.In;
    try
    {
        Console.SetOut(output);
        Console.SetIn(input);
        browse.Invoke(null, [chapter, new Dictionary<string,string>(), journal, save]);
    }
    finally { Console.SetIn(priorIn); Console.SetOut(priorOut); }
    return output.ToString();
}

try
{
    // Add a sixth request to the test deployment after build, without changing game code.
    var raw = JsonNode.Parse(publishedJson)!.AsArray();
    var extension = raw[0]!.DeepClone();
    extension["id"] = "test-extra";
    extension["title"] = "런타임 추가 부탁";
    raw.Add(extension);
    File.WriteAllText(requestsFile, raw.ToJsonString());
    var defs = raw.Deserialize<Quest[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    int endings = 0;
    foreach (var quest in defs)
    foreach (var route in quest.Routes)
    {
        var journal = Journal();
        int writes = 0;
        bool Save() { writes++; return true; }
        int chapter = 10;
        string IssuerMenu() => (1 + Array.IndexOf(defs.Where(q => q.Issuer == quest.Issuer).ToArray(), quest)).ToString();
        string HelperMenu() => (1 + Array.IndexOf(defs.Where(q => q.Issuer == route.Helper || q == quest).ToArray(), quest)).ToString();
        string method = (1 + Array.IndexOf(quest.Routes.Where(r => r.Helper == route.Helper).ToArray(), route)).ToString();
        Visit(quest.Issuer, chapter, journal, Save, "R", IssuerMenu(), "0");
        Check(States(journal) == null && writes == 0, "취소 시 미수락 상태");
        Visit(quest.Issuer, chapter, journal, Save, "R", IssuerMenu(), "1");
        Check(States(journal)![quest.Id] == "accepted", quest.Title);
        journal = Journal(States(journal));
        Visit(route.Helper, chapter, journal, Save, "R", HelperMenu(), method, "0");
        Check(States(journal)![quest.Id] == "accepted" && writes == 1, "방법 확정 전 복귀");
        Visit(route.Helper, chapter, journal, Save, "R", HelperMenu(), method, "1");
        Check(States(journal)![quest.Id] == "ready:" + route.Id, route.Id);
        journal = Journal(States(journal));
        Visit(quest.Issuer, chapter, journal, Save, "R", IssuerMenu(), "0");
        Check(States(journal)![quest.Id] == "ready:" + route.Id && writes == 2, "최종 전달 유예");
        var finish = Visit(quest.Issuer, chapter, journal, Save, "R", IssuerMenu(), "1");
        Check(finish.Contains(route.Delivered) && States(journal)![quest.Id] == "done:" + route.Id, route.Id);
        journal = Journal(States(journal));
        foreach (var actor in new[] {route.Helper, quest.Issuer})
        {
            string text = Visit(actor, chapter, journal, Save);
            Check(text.Contains(route.Echoes[actor]), "후일담 " + actor);
            foreach (var other in quest.Routes.Where(r => r != route && r.Echoes.ContainsKey(actor)))
                Check(!text.Contains(other.Echoes[actor]), "선택하지 않은 후일담 노출 " + actor);
        }
        Visit(quest.Issuer, chapter, journal, Save, "R", IssuerMenu());
        Check(writes == 3, "한 번만 완료");
        endings++;
    }
    Console.WriteLine($"PASS 주민 부탁 {defs.Length - 1}편 {endings - extension["routes"]!.AsArray().Count}결말 및 JSON 추가 부탁 1편, 모든 단계 취소·재접속·양쪽 대사");

    string[] early = ["quiet-wheel", "dye-label", "off-shift"];
    foreach (var quest in defs.Where(q => early.Contains(q.Id)))
        Check(Visit(quest.Issuer, 0, Journal(), () => false, "R", "0").Contains(quest.Title), "초반 개방 " + quest.Id);

    var old = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "old-slot.json"));
    var owner = new SaveStore(slot);
    File.WriteAllBytes(owner.FilePath, old);
    var stale = new SaveStore(slot);
    Check(owner.TryLoad(out var game, out _) && game!.World.Requests == null, "이전 버전 불러오기");
    Check(stale.TryLoad(out _, out _) && File.ReadAllBytes(owner.FilePath).SequenceEqual(old), "읽기 시 원본 보존");
    var writer = Journal();
    bool SaveWith(SaveStore store, object j) =>
        store.TrySave(game!.Player, game.Items, game.World with {Requests = States(j)}, out _);
    Visit("moran", 0, writer, () => SaveWith(owner, writer), "R", "1", "1");
    Check(File.ReadAllBytes(owner.BackupPath).SequenceEqual(old), "구버전 원본 백업");
    var written = File.ReadAllBytes(owner.FilePath);
    Check(JsonNode.Parse(written)!["version"]!.GetValue<int>() == 4, "v4 스키마");
    var loser = Journal();
    Visit("dogyeom", 0, loser, () => SaveWith(stale, loser), "R", "1", "1");
    Check(States(loser) == null && File.ReadAllBytes(owner.FilePath).SequenceEqual(written), "오래된 세션 롤백");
    Check(stale.TryLoad(out var restored, out _) && restored!.World.Requests!["quiet-wheel"] == "accepted", "다른 세션 재실행");
    var retry = Journal(restored!.World.Requests);
    Visit("dogyeom", 0, retry, () => false, "R","1","1","1");
    Check(States(retry)!["quiet-wheel"] == "accepted", "중간 저장 실패 롤백");
    try { Visit("dogyeom", 0, retry, () => throw new IOException("test"), "R","1","1","1"); }
    catch (TargetInvocationException e) when (e.InnerException is IOException) { }
    Check(States(retry)!["quiet-wheel"] == "accepted", "예외 시 중간 상태 롤백");
    foreach (var invalid in new Dictionary<string,string>[] {new(), new() {["missing"] = "accepted"},
        new() {["hands-free"] = "accepted"}, new() {["quiet-wheel"] = "ready:missing"}})
        Check(!stale.TrySave(game!.Player, game.Items, game.World with {Requests = invalid}, out _), "손상된 진행 거절");
    Check(File.ReadAllBytes(owner.FilePath).SequenceEqual(written) && File.ReadAllBytes(owner.BackupPath).SequenceEqual(old), "실패 후 두 파일 보존");
    var second = new SaveStore(Path.Combine(slot, "dispatch"));
    Check(second.TrySave(game!.Player, game.Items, game.World, out _) && second.TryLoad(out var dispatch, out _) &&
        dispatch!.World.Requests == null && JsonNode.Parse(File.ReadAllBytes(second.FilePath))!["version"]!.GetValue<int>() == 2, "분리 슬롯 및 구 형식 유지");
    Console.WriteLine("PASS 초반 3편, v1→v4 이어하기·원본 백업, 동시 저장 거절, 실패·예외 복구, 독립 슬롯, 잘못된 진척 거절");
    BoardChecks.Run(args, slot, saved => Journal(saved), States);
    using (var manuscript = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Content", "road-meetings.ko.json")))
        Console.WriteLine(EncounterChecks.Verify(manuscript));
    RoadChecks.Run(slot);
    RoadRequestChecks.Run(slot);
}
finally
{
    File.WriteAllBytes(requestsFile, publishedJson);
    Directory.Delete(slot, true);
}

internal sealed record Route(string Id, string Helper, string Delivered, Dictionary<string,string> Echoes);
internal sealed record Quest(string Id, string Title, string Issuer, Route[] Routes)
{
    public int AfterChapter { get; init; }
    public Dictionary<string,string> When { get; init; } = new();
}
