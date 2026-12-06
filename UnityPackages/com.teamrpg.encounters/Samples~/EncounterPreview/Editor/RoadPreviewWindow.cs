#nullable enable
using System.Collections.Generic;
using System.IO;
using TeamRpg.Encounters;
using UnityEditor;
using UnityEngine;

namespace TeamRpg.EncounterPreview
{
    public sealed class RoadPreviewWindow : EditorWindow
    {
        private sealed class Visit : IRoadVisit
        {
            public string Event { get; }
            public string? Choice { get; }
            public int? HelpedIn { get; }
            public Visit(string id, string? choice, int? helped) { Event = id; Choice = choice; HelpedIn = helped; }
        }

        private readonly Dictionary<int, Visit> visits = new Dictionary<int, Visit>();
        private RoadEncounterDeck<Visit>? deck;
        private int chapter = 4;
        private bool weapon, armor;
        private RoadCard? card;
        private Vector2 scroll;

        [MenuItem("TeamRpg/길에서 만난 일")]
        public static void ShowPreview() => GetWindow<RoadPreviewWindow>("길에서 만난 일");

        private void OnGUI()
        {
            if (GUILayout.Button("사건 원고 열기"))
            {
                var path = EditorUtility.OpenFilePanel("road-meetings.ko.json 선택", "", "json");
                if (path.Length > 0)
                {
                    try
                    {
                        using (var stream = File.OpenRead(path))
                            deck = new RoadEncounterDeck<Visit>(RoadManuscript.Read(stream), visits);
                        visits.Clear();
                        chapter = 4;
                        card = null;
                    }
                    catch (System.Exception error) { ShowNotification(new GUIContent(error.Message)); }
                }
            }
            if (deck == null) return;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField($"제{chapter}장 · 미리보기", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            weapon = EditorGUILayout.ToggleLeft("무기 착용", weapon);
            armor = EditorGUILayout.ToggleLeft("방어구 착용", armor);
            if (EditorGUI.EndChangeCheck() && card != null) OpenCurrent();
            if (card != null)
            {
                EditorGUILayout.LabelField(card.Scene.Category + " · " + card.Scene.Title, EditorStyles.boldLabel);
                EditorGUILayout.LabelField("주민 · " + card.Scene.Resident);
                EditorGUILayout.LabelField(card.Scene.Intro, EditorStyles.wordWrappedLabel);
                if (card.Selected != null)
                    EditorGUILayout.HelpBox(card.Selected.Label + "\n" + card.Selected.Result, MessageType.Info);
                foreach (var option in card.Choices)
                {
                    if (!GUILayout.Button(option.Label)) continue;
                    deck.Choose(chapter, card.Scene.Id, option.Id, weapon, armor, Write);
                    OpenCurrent();
                    break;
                }
                if (GUILayout.Button("현장으로 돌아가기")) card = null;
            }
            else
            {
                var offer = deck.Preview(chapter);
                if (offer.Kind != RoadOfferKind.Unavailable)
                {
                    string title = offer.Kind == RoadOfferKind.New ? "무작위 만남" :
                        offer.Kind == RoadOfferKind.FollowUp ? "지난 선택에서 이어진 만남" :
                        (offer.Kind == RoadOfferKind.Pending ? "이어 보기 · " : "돌아보기 · ") + offer.KnownScene!.Title;
                    if (GUILayout.Button(title)) OpenCurrent();
                }
            }
            if (chapter < 26 && GUILayout.Button("다음 장으로"))
            {
                chapter++;
                card = null;
            }
            EditorGUILayout.EndScrollView();
        }

        private void OpenCurrent() =>
            card = deck!.Open(chapter, weapon, armor, count => Random.Range(0, count), Write);

        private bool Write(int offered, string scene, string? choice, int? helped)
        {
            visits[offered] = new Visit(scene, choice, helped);
            return true;
        }
    }
}
