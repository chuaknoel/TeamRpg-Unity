#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;

namespace TeamRpg.Encounters
{
    public static class RoadManuscript
    {
        public static IReadOnlyDictionary<string, RoadScene> Read(Stream utf8Json)
        {
            var serializer = new DataContractJsonSerializer(typeof(RoadScene[]));
            var rows = serializer.ReadObject(utf8Json) as RoadScene[];
            if (rows == null || rows.Length == 0) throw new InvalidDataException("길에서 만날 일이 없습니다.");
            var scenes = new Dictionary<string, RoadScene>(StringComparer.Ordinal);
            foreach (var scene in rows)
            {
                if (scene == null || string.IsNullOrWhiteSpace(scene.Id) || scenes.ContainsKey(scene.Id) ||
                    string.IsNullOrWhiteSpace(scene.Title) || string.IsNullOrWhiteSpace(scene.Intro) ||
                    string.IsNullOrWhiteSpace(scene.Category) || string.IsNullOrWhiteSpace(scene.Resident) ||
                    scene.FromChapter < 4 || scene.Options == null || scene.Options.Length < 2)
                    throw new InvalidDataException($"길에서 만난 일의 제목·분류·등장 시점·주민을 확인하세요 · {scene?.Id}");
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var option in scene.Options)
                    if (option == null || string.IsNullOrWhiteSpace(option.Id) || !ids.Add(option.Id) ||
                        string.IsNullOrWhiteSpace(option.Label) || string.IsNullOrWhiteSpace(option.Result) ||
                        string.IsNullOrWhiteSpace(option.Echo) ||
                        (option.Gear != null && option.Gear != "weapon" && option.Gear != "armor"))
                        throw new InvalidDataException($"길에서 만난 일의 선택과 후일담을 확인하세요 · {scene.Id}");
                if (scene.Options.Count(o => o.Gear == null) < 2)
                    throw new InvalidDataException($"장비 없이 고를 수 있는 행동이 둘 이상 필요합니다 · {scene.Id}");
                scenes.Add(scene.Id, scene);
            }
            foreach (var scene in rows)
            {
                var need = scene.Requires;
                if (need != null && (string.IsNullOrWhiteSpace(need.Event) || !scenes.TryGetValue(need.Event, out var prior) ||
                    prior.FromChapter >= scene.FromChapter || !prior.Options.Any(o => o.Id == need.Choice)))
                    throw new InvalidDataException($"앞선 장에서 가능한 선택을 선행 조건으로 지정하세요 · {scene.Id}");
            }
            return scenes;
        }
    }
}
