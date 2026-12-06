#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamRpg.Encounters
{
    public enum RoadOfferKind { Unavailable, New, FollowUp, Pending, Resolved }

    public sealed class RoadOffer
    {
        internal RoadOffer(RoadOfferKind kind, int chapter, RoadScene[] pool, string? choice = null)
        {
            Kind = kind;
            Chapter = chapter;
            Pool = pool;
            Choice = choice;
        }

        public RoadOfferKind Kind { get; }
        public int Chapter { get; }
        public RoadScene? KnownScene => Kind == RoadOfferKind.Pending || Kind == RoadOfferKind.Resolved ? Pool[0] : null;
        internal RoadScene[] Pool { get; }
        internal string? Choice { get; }
    }

    public sealed class RoadCard
    {
        internal RoadCard(RoadScene scene, string? choice, bool hasWeapon, bool hasArmor, bool firstOffer)
        {
            Scene = scene;
            FirstOffer = firstOffer;
            Selected = choice == null ? null : scene.Options.First(o => o.Id == choice);
            Choices = Selected == null ? scene.Options.Where(o => o.Available(hasWeapon, hasArmor)).ToArray() : Array.Empty<RoadOption>();
        }

        public RoadScene Scene { get; }
        public bool FirstOffer { get; }
        public IReadOnlyList<RoadOption> Choices { get; }
        public RoadOption? Selected { get; }
    }

    // The host updates the live journal and returns true only after the write succeeds.
    public delegate bool WriteRoadVisit(int offeredIn, string sceneId, string? choiceId, int? helpedIn);

    public sealed class RoadEncounterDeck<TVisit> where TVisit : IRoadVisit
    {
        private readonly IReadOnlyDictionary<string, RoadScene> scenes;
        private readonly IReadOnlyDictionary<int, TVisit> visits;

        public RoadEncounterDeck(IReadOnlyDictionary<string, RoadScene> scenes, IReadOnlyDictionary<int, TVisit> visits)
        {
            this.scenes = scenes;
            this.visits = visits;
        }

        public RoadOffer Preview(int current)
        {
            var last = visits.OrderByDescending(pair => pair.Key).FirstOrDefault();
            int chapter = visits.Count > 0 && last.Key <= current && (last.Value.Choice == null || last.Value.HelpedIn == current) ? last.Key : current;
            if (visits.TryGetValue(chapter, out var visit))
                return new RoadOffer(visit.Choice == null ? RoadOfferKind.Pending : RoadOfferKind.Resolved,
                    chapter, new[] { scenes[visit.Event] }, visit.Choice);

            var eligible = scenes.Values.Where(s => s.FromChapter <= chapter && !visits.Values.Any(v => v.Event == s.Id) &&
                (s.Requires == null || visits.Any(v => (v.Value.HelpedIn ?? v.Key) < chapter &&
                    v.Value.Event == s.Requires.Event && v.Value.Choice == s.Requires.Choice))).ToArray();
            var followups = eligible.Where(s => s.Requires != null).ToArray();
            if (followups.Length > 0) return new RoadOffer(RoadOfferKind.FollowUp, chapter, followups);
            return new RoadOffer(eligible.Length == 0 ? RoadOfferKind.Unavailable : RoadOfferKind.New, chapter, eligible);
        }

        public RoadCard? Open(int current, bool hasWeapon, bool hasArmor, Func<int, int> draw, WriteRoadVisit write)
        {
            var offer = Preview(current);
            if (offer.Kind == RoadOfferKind.Unavailable) return null;
            var scene = offer.KnownScene;
            bool first = scene == null;
            if (scene == null)
            {
                scene = offer.Pool[draw(offer.Pool.Length)];
                if (!write(offer.Chapter, scene.Id, null, null)) return null;
            }
            return new RoadCard(scene, offer.Choice, hasWeapon, hasArmor, first);
        }

        public RoadOption? Choose(int current, string sceneId, string choiceId, bool hasWeapon, bool hasArmor, WriteRoadVisit write)
        {
            var offer = Preview(current);
            if (offer.Kind != RoadOfferKind.Pending || offer.KnownScene?.Id != sceneId) return null;
            var action = offer.KnownScene.Options.FirstOrDefault(o => o.Id == choiceId && o.Available(hasWeapon, hasArmor));
            if (action == null || !write(offer.Chapter, sceneId, action.Id, current > offer.Chapter ? current : (int?)null))
                return null;
            return action;
        }
    }
}
