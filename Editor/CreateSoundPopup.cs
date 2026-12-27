using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Yasin.AudioSystem2.Editor
{
    /// <summary>Small form for creating a sound without leaving the Inspector.</summary>
    internal sealed class CreateSoundPopup : PopupWindowContent
    {
        private const string NameControl = "AudioSystem2.SoundName";
        private const string LastGroupKey = "AudioSystem2.LastGroup";

        private readonly Action<Sound> _onCreated;
        private AudioClip[] _clips;
        private string _name;
        private int _groupIndex;
        private bool _focused;

        public CreateSoundPopup(string suggestedName, AudioClip[] clips, Action<Sound> onCreated)
        {
            _name = suggestedName;
            _clips = clips ?? Array.Empty<AudioClip>();
            _onCreated = onCreated;

            string lastGroup = SessionState.GetString(LastGroupKey, string.Empty);
            _groupIndex = Math.Max(0, SoundAssets.Groups.ToList().FindIndex(group => group.name == lastGroup));
        }

        public override Vector2 GetWindowSize() => new Vector2(320f, 104f);

        public override void OnGUI(Rect rect)
        {
            Event current = Event.current;
            bool confirmed = current.type == EventType.KeyDown
                             && (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter);

            EditorGUIUtility.labelWidth = 60f;
            EditorGUILayout.Space(4f);

            GUI.SetNextControlName(NameControl);
            _name = EditorGUILayout.TextField("Name", _name);

            if (_clips.Length > 1)
            {
                EditorGUILayout.LabelField("Clips", $"{_clips.Length} variations");
            }
            else
            {
                var clip = (AudioClip)EditorGUILayout.ObjectField("Clip", _clips.FirstOrDefault(), typeof(AudioClip), false);
                _clips = clip != null ? new[] { clip } : Array.Empty<AudioClip>();
            }

            // The final entry creates a new group.
            IReadOnlyList<SoundGroup> groups = SoundAssets.Groups;
            string[] options = groups.Select(group => group.name).Append("New group\u2026").ToArray();
            _groupIndex = EditorGUILayout.Popup("Group", Mathf.Min(_groupIndex, groups.Count), options);

            if (!_focused)
            {
                _focused = true;
                EditorGUI.FocusTextInControl(NameControl);
            }

            if (GUILayout.Button("Create") || confirmed)
            {
                Create(_groupIndex < groups.Count ? groups[_groupIndex] : null);
                GUIUtility.ExitGUI();
            }
        }

        private void Create(SoundGroup group)
        {
            editorWindow.Close();
            if (group == null)
                group = SoundAssets.CreateGroupWithDialog();
            if (group == null)
                return;

            SessionState.SetString(LastGroupKey, group.name);
            _onCreated(SoundAssets.AddSound(group, _name, _clips));
        }
    }
}
