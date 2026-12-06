#nullable enable
using System.Runtime.Serialization;

namespace TeamRpg.Encounters
{
    public interface IRoadVisit
    {
        string Event { get; }
        string? Choice { get; }
        int? HelpedIn { get; }
    }

    [DataContract]
    public sealed class RoadCondition
    {
        public RoadCondition(string @event, string choice) { Event = @event; Choice = choice; }
        [DataMember(Name = "event")]
        public string Event { get; private set; }
        [DataMember(Name = "choice")]
        public string Choice { get; private set; }
    }

    [DataContract]
    public sealed class RoadOption
    {
        public RoadOption(string id, string label, string result, string echo, string? gear = null)
        {
            Id = id;
            Label = label;
            Result = result;
            Echo = echo;
            Gear = gear;
        }

        [DataMember(Name = "id")]
        public string Id { get; private set; }
        [DataMember(Name = "label")]
        public string Label { get; private set; }
        [DataMember(Name = "result")]
        public string Result { get; private set; }
        [DataMember(Name = "echo")]
        public string Echo { get; private set; }
        [DataMember(Name = "gear")]
        public string? Gear { get; private set; }

        internal bool Available(bool hasWeapon, bool hasArmor) =>
            Gear == null || (Gear == "weapon" && hasWeapon) || (Gear == "armor" && hasArmor);
    }

    [DataContract]
    public sealed class RoadScene
    {
        public RoadScene(string id, string title, string category, string resident, int fromChapter,
            string intro, RoadOption[] options, RoadCondition? requires = null)
        {
            Id = id;
            Title = title;
            Category = category;
            Resident = resident;
            FromChapter = fromChapter;
            Intro = intro;
            Options = options;
            Requires = requires;
        }

        [DataMember(Name = "id")]
        public string Id { get; private set; }
        [DataMember(Name = "title")]
        public string Title { get; private set; }
        [DataMember(Name = "category")]
        public string Category { get; private set; }
        [DataMember(Name = "resident")]
        public string Resident { get; private set; }
        [DataMember(Name = "fromChapter")]
        public int FromChapter { get; private set; }
        [DataMember(Name = "intro")]
        public string Intro { get; private set; }
        [DataMember(Name = "options")]
        public RoadOption[] Options { get; private set; }
        [DataMember(Name = "requires")]
        public RoadCondition? Requires { get; private set; }
    }
}
