using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Yasin.AudioSystem2.Editor
{
    /// <summary>
    /// Field for sounds: a searchable list, and buttons to listen, to locate the asset and to create a new sound in place.
    /// </summary>
    /// <remarks>Uses IMGUI because it works in both UI Toolkit and custom IMGUI inspectors.</remarks>
    [CustomPropertyDrawer(typeof(Sound))]
    internal sealed class SoundDrawer : PropertyDrawer
    {
        private const float ButtonWidth = 22f;

        private static readonly Color s_missingTint = new Color(1f, 0.5f, 0.5f);

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var sound = property.objectReferenceValue as Sound;
            label = EditorGUI.BeginProperty(position, label, property);
            Rect content = EditorGUI.PrefixLabel(position, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            var createRect = new Rect(content.xMax - ButtonWidth, content.y, ButtonWidth, content.height);
            var locateRect = new Rect(createRect.x - ButtonWidth, content.y, ButtonWidth, content.height);
            var playRect = new Rect(locateRect.x - ButtonWidth, content.y, ButtonWidth, content.height);
            var fieldRect = new Rect(content.x, content.y, playRect.x - content.x - 2f, content.height);

            HandleDrop(fieldRect, property);

            Color background = GUI.backgroundColor;
            if (IsMissing(property))
                GUI.backgroundColor = s_missingTint;
            if (EditorGUI.DropdownButton(fieldRect, FieldText(property, sound), FocusType.Keyboard))
                new SoundDropdown(selected => Assign(property, selected)).Show(fieldRect);
            GUI.backgroundColor = background;

            using (new EditorGUI.DisabledScope(!SoundPreview.CanPlay(sound)))
            {
                if (GUI.Button(playRect, new GUIContent("\u25b6", "Listen"), EditorStyles.miniButtonLeft))
                    SoundPreview.Play(sound);
            }

            using (new EditorGUI.DisabledScope(sound == null))
            {
                if (GUI.Button(locateRect, new GUIContent("\u2299", "Show in Project"), EditorStyles.miniButtonMid))
                    EditorGUIUtility.PingObject(sound);
            }

            if (GUI.Button(createRect, new GUIContent("+", "Create a new sound and assign it"), EditorStyles.miniButtonRight))
                ShowCreatePopup(createRect, property, null);

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }

        /// <summary>"Hit Sound" becomes "Hit".</summary>
        internal static string SuggestName(string fieldLabel)
        {
            string name = fieldLabel.Replace(" ", string.Empty);
            const string suffix = "Sound";
            if (name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal))
                name = name.Substring(0, name.Length - suffix.Length);
            return name.StartsWith("Element", StringComparison.Ordinal) ? "NewSound" : name;
        }

        private static void ShowCreatePopup(Rect rect, SerializedProperty property, AudioClip[] clips) =>
            PopupWindow.Show(rect, new CreateSoundPopup(SuggestName(property.displayName), clips, created => Assign(property, created)));

        /// <summary>Distinguishes a reference to a deleted sound from an empty field.</summary>
        private static bool IsMissing(SerializedProperty property) =>
            !property.hasMultipleDifferentValues
            && property.objectReferenceValue == null
            && property.objectReferenceInstanceIDValue != 0;

        private static GUIContent FieldText(SerializedProperty property, Sound sound)
        {
            if (property.hasMultipleDifferentValues)
                return new GUIContent("\u2014");
            if (sound == null)
                return new GUIContent(IsMissing(property) ? "Missing (Sound)" : "None (Sound)");
            return new GUIContent(SoundAssets.DisplayName(sound));
        }

        /// <summary>Accepts sounds, and audio clips to create a sound from.</summary>
        private static void HandleDrop(Rect rect, SerializedProperty property)
        {
            Event current = Event.current;
            if (!GUI.enabled || !rect.Contains(current.mousePosition)
                || (current.type != EventType.DragUpdated && current.type != EventType.DragPerform))
                return;

            Sound sound = DragAndDrop.objectReferences.OfType<Sound>().FirstOrDefault();
            AudioClip[] clips = DragAndDrop.objectReferences.OfType<AudioClip>().ToArray();
            if (sound == null && clips.Length == 0)
                return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Link;
            if (current.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                if (sound != null)
                    property.objectReferenceValue = sound;
                else
                    ShowCreatePopup(rect, property, clips);
            }
            current.Use();
        }

        private static void Assign(SerializedProperty property, Sound sound)
        {
            // The property passed to OnGUI may be disposed by the time a popup closes.
            var serialized = new SerializedObject(property.serializedObject.targetObjects);
            SerializedProperty target = serialized.FindProperty(property.propertyPath);
            if (target == null)
                return;

            target.objectReferenceValue = sound;
            serialized.ApplyModifiedProperties();
        }

        private sealed class SoundDropdown : AdvancedDropdown
        {
            private readonly Action<Sound> _onSelected;

            public SoundDropdown(Action<Sound> onSelected) : base(new AdvancedDropdownState())
            {
                _onSelected = onSelected;
                minimumSize = new Vector2(260f, 280f);
            }

            protected override AdvancedDropdownItem BuildRoot()
            {
                var root = new AdvancedDropdownItem("Sounds");
                root.AddChild(new SoundItem("None", null));
                foreach (SoundGroup group in SoundAssets.Groups)
                {
                    List<Sound> sounds = SoundAssets.SoundsOf(group).ToList();
                    if (sounds.Count == 0)
                        continue;

                    var folder = new AdvancedDropdownItem(group.name);
                    sounds.ForEach(sound => folder.AddChild(new SoundItem(sound.name, sound)));
                    root.AddChild(folder);
                }
                return root;
            }

            protected override void ItemSelected(AdvancedDropdownItem item)
            {
                if (item is SoundItem selected)
                    _onSelected(selected.Sound);
            }

            private sealed class SoundItem : AdvancedDropdownItem
            {
                public readonly Sound Sound;

                public SoundItem(string label, Sound sound) : base(label) => Sound = sound;
            }
        }
    }
}
