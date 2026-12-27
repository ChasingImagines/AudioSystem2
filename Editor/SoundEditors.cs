using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yasin.AudioSystem2.Editor
{
    [CustomEditor(typeof(Sound))]
    internal sealed class SoundEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var sound = (Sound)target;
            var root = new VisualElement();

            var buttons = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 4f } };
            buttons.Add(new Button(() => SoundPreview.Play(sound)) { text = "Play", style = { flexGrow = 1f } });
            buttons.Add(new Button(SoundPreview.Stop) { text = "Stop", style = { flexGrow = 1f } });
            buttons.SetEnabled(SoundPreview.IsSupported);
            root.Add(buttons);

            AddFields(root, serializedObject);
            return root;
        }

        internal static void AddFields(VisualElement parent, SerializedObject sound)
        {
            AddField(parent, sound, new PropertyField(sound.FindProperty("clips")));
            AddField(parent, sound, new PropertyField(sound.FindProperty("volume")));

            var pitch = new Vector2Field("Pitch") { bindingPath = "pitch", tooltip = sound.FindProperty("pitch").tooltip };
            pitch.AddToClassList(Vector2Field.alignedFieldUssClassName);
            SetAxisLabel(pitch, "unity-x-input", "Min");
            SetAxisLabel(pitch, "unity-y-input", "Max");
            AddField(parent, sound, pitch);

            AddField(parent, sound, new PropertyField(sound.FindProperty("loop")));

            AddOverride(parent, sound, SoundOverrides.Range, "range", settings => FormattableString.Invariant($"{settings.range} m"));
            AddOverride(parent, sound, SoundOverrides.Cooldown, "cooldown", settings => FormattableString.Invariant($"{settings.cooldown} s"));
            AddOverride(parent, sound, SoundOverrides.Limit, "limit", settings => settings.limit > 0 ? settings.limit.ToString() : "unlimited");
        }

        private static void SetAxisLabel(Vector2Field field, string axis, string text)
        {
            var input = field.Q<FloatField>(axis);
            input.label = text;
            // The built-in style leaves room for a single letter.
            input.labelElement.style.minWidth = 28f;
            input.labelElement.style.flexShrink = 0f;
        }

        private static void AddField(VisualElement parent, SerializedObject sound, VisualElement field)
        {
            field.Bind(sound);
            parent.Add(field);
        }

        /// <summary>Shows the value of the group until the sound gets its own.</summary>
        private static void AddOverride(VisualElement parent, SerializedObject sound, SoundOverrides setting, string name, Func<SoundSettings, string> describe)
        {
            SerializedProperty overrides = sound.FindProperty("overrides");
            SerializedProperty own = sound.FindProperty($"settings.{name}");
            SoundGroup group = ((Sound)sound.targetObject).group;

            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center }, tooltip = own.tooltip };
            var toggle = new Toggle { tooltip = "Use a value of its own instead of the one from the group" };
            var field = new PropertyField(own) { style = { flexGrow = 1f } };
            field.Bind(sound);
            var inherited = new Label { style = { flexGrow = 1f, opacity = 0.6f, marginLeft = 3f } };
            row.Add(toggle);
            row.Add(field);
            row.Add(inherited);
            parent.Add(row);

            void Refresh()
            {
                if (sound.targetObject == null)
                    return;
                bool isOwn = (overrides.intValue & (int)setting) != 0 || group == null;
                toggle.SetValueWithoutNotify(isOwn);
                field.style.display = isOwn ? DisplayStyle.Flex : DisplayStyle.None;
                inherited.style.display = isOwn ? DisplayStyle.None : DisplayStyle.Flex;
                if (!isOwn)
                    inherited.text = $"{own.displayName}: {describe(group.settings)} (from group)";
            }

            toggle.RegisterValueChangedCallback(change =>
            {
                sound.Update();
                overrides.intValue = change.newValue ? overrides.intValue | (int)setting : overrides.intValue & ~(int)setting;
                sound.ApplyModifiedProperties();
                Refresh();
            });
            row.TrackPropertyValue(overrides, _ => Refresh());
            // The group can be edited in the same Inspector.
            row.schedule.Execute(Refresh).Every(300);
            Refresh();
        }
    }

    [CustomEditor(typeof(SoundGroup))]
    internal sealed class SoundGroupEditor : UnityEditor.Editor
    {
        private readonly HashSet<Sound> _expanded = new HashSet<Sound>();
        private VisualElement _list;
        private string _search = string.Empty;

        private SoundGroup Group => (SoundGroup)target;

        private void OnEnable() => SoundAssets.Changed += Rebuild;

        private void OnDisable() => SoundAssets.Changed -= Rebuild;

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            foreach (string name in new[] { "volume", "settings.range", "settings.cooldown", "settings.limit", "playWhilePaused", "mixerGroup" })
                root.Add(new PropertyField(serializedObject.FindProperty(name)));

            root.Add(CreateDropArea());

            var search = new ToolbarSearchField { style = { width = StyleKeyword.Auto, marginTop = 4f, marginBottom = 4f } };
            search.RegisterValueChangedCallback(change =>
            {
                _search = change.newValue;
                Rebuild();
            });
            root.Add(search);

            _list = new VisualElement();
            root.Add(_list);
            Rebuild();
            return root;
        }

        private VisualElement CreateDropArea()
        {
            var border = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            var area = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.Center,
                    marginTop = 8f, height = 40f,
                    borderTopWidth = 1f, borderBottomWidth = 1f, borderLeftWidth = 1f, borderRightWidth = 1f,
                    borderTopColor = border, borderBottomColor = border, borderLeftColor = border, borderRightColor = border
                }
            };
            area.Add(new Label("Drop audio clips here to add sounds"));
            area.Add(new Button(() => _expanded.Add(SoundAssets.AddSound(Group, "NewSound"))) { text = "Add Empty" });

            area.RegisterCallback<DragUpdatedEvent>(_ =>
            {
                if (DragAndDrop.objectReferences.OfType<AudioClip>().Any())
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            });
            area.RegisterCallback<DragPerformEvent>(_ =>
            {
                AudioClip[] clips = DragAndDrop.objectReferences.OfType<AudioClip>().ToArray();
                if (clips.Length == 0)
                    return;
                DragAndDrop.AcceptDrag();
                SoundAssets.AddFromClips(Group, clips);
            });
            return area;
        }

        private void Rebuild()
        {
            if (_list == null || target == null)
                return;

            _list.Clear();
            foreach (Sound sound in SoundAssets.SoundsOf(Group))
            {
                if (sound.name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0)
                    _list.Add(CreateRow(sound));
            }

            if (_list.childCount == 0)
                _list.Add(new Label(_search.Length > 0 ? "No matching sounds." : "No sounds yet."));
        }

        private VisualElement CreateRow(Sound sound)
        {
            var row = new VisualElement();
            var header = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var details = new VisualElement { style = { marginLeft = 18f, marginBottom = 8f } };

            // Fields are created on demand, because a group can hold hundreds of sounds.
            void ShowDetails()
            {
                details.Clear();
                if (_expanded.Contains(sound))
                    SoundEditor.AddFields(details, new SerializedObject(sound));
            }

            var arrow = new Toggle { value = _expanded.Contains(sound), style = { width = 14f } };
            arrow.AddToClassList(Foldout.toggleUssClassName);
            arrow.RegisterValueChangedCallback(change =>
            {
                if (change.newValue)
                    _expanded.Add(sound);
                else
                    _expanded.Remove(sound);
                ShowDetails();
            });

            var name = new TextField { value = sound.name, isDelayed = true, style = { flexGrow = 1f, flexShrink = 1f } };
            name.RegisterValueChangedCallback(change => SoundAssets.RenameSound(sound, change.newValue));

            var play = new Button(() => SoundPreview.Play(sound)) { text = "\u25b6", tooltip = "Listen" };
            play.SetEnabled(SoundPreview.CanPlay(sound));

            int clips = sound.clips.Count(clip => clip != null);
            header.Add(arrow);
            header.Add(name);
            header.Add(new Label(clips == 1 ? "1 clip" : $"{clips} clips")
            {
                style = { width = 52f, unityTextAlign = TextAnchor.MiddleRight, opacity = clips > 0 ? 0.6f : 1f, color = clips > 0 ? StyleKeyword.Null : new StyleColor(AudioSystemWindow.WarningColor) }
            });
            header.Add(play);
            header.Add(new Button(() => ConfirmRemove(sound)) { text = "Delete" });
            row.Add(header);
            row.Add(details);
            ShowDetails();
            return row;
        }

        private static void ConfirmRemove(Sound sound)
        {
            bool confirmed = EditorUtility.DisplayDialog(
                "Delete sound",
                $"Delete '{sound.name}'? Fields that use it will show as missing. The References tab in the AudioSystem window lists them.",
                "Delete", "Cancel");
            if (confirmed)
                SoundAssets.RemoveSound(sound);
        }
    }
}
