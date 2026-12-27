using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yasin.AudioSystem2.Editor
{
    /// <summary>What plays right now, why other sounds were not heard, and where sounds are used.</summary>
    internal sealed class AudioSystemWindow : EditorWindow
    {
        private readonly List<SoundMonitor.Row> _playing = new List<SoundMonitor.Row>();
        private readonly List<SoundMonitor.Row> _recent = new List<SoundMonitor.Row>();
        private string _search = string.Empty;
        private bool _problemsOnly;
        private int _shownVersion = -1;
        private bool _isPointingAtRecent;

        private VisualElement _monitor;
        private VisualElement _references;
        private MultiColumnListView _playingTable;
        private MultiColumnListView _recentTable;
        private Label _status;
        private ScrollView _report;

        /// <summary>Readable on both editor themes.</summary>
        internal static Color WarningColor => EditorGUIUtility.isProSkin ? new Color(1f, 0.76f, 0.3f) : new Color(0.6f, 0.35f, 0f);

        [MenuItem("Tools/AudioSystem 2")]
        public static void Open()
        {
            var window = GetWindow<AudioSystemWindow>("AudioSystem 2");
            window.minSize = new Vector2(480f, 420f);
        }

        private void CreateGUI()
        {
            _monitor = CreateMonitor();
            _references = CreateReferences();
            rootVisualElement.Add(CreateToolbar());
            rootVisualElement.Add(_monitor);
            rootVisualElement.Add(_references);
            ShowTab(_monitor);

            Refresh();
            rootVisualElement.schedule.Execute(Refresh).Every(150);
        }

        private Toolbar CreateToolbar()
        {
            var toolbar = new Toolbar();
            var monitorTab = new ToolbarToggle { text = "Monitor", value = true };
            var referencesTab = new ToolbarToggle { text = "References" };

            void Select(ToolbarToggle selected)
            {
                monitorTab.SetValueWithoutNotify(selected == monitorTab);
                referencesTab.SetValueWithoutNotify(selected == referencesTab);
                ShowTab(selected == monitorTab ? _monitor : _references);
            }

            monitorTab.RegisterValueChangedCallback(_ => Select(monitorTab));
            referencesTab.RegisterValueChangedCallback(_ => Select(referencesTab));

            var search = new ToolbarSearchField { style = { flexShrink = 1f } };
            search.RegisterValueChangedCallback(change =>
            {
                _search = change.newValue;
                _shownVersion = -1;
                Refresh();
            });

            toolbar.Add(monitorTab);
            toolbar.Add(referencesTab);
            toolbar.Add(new ToolbarSpacer { style = { flexGrow = 1f } });
            toolbar.Add(search);
            toolbar.Add(new ToolbarButton(CreateGroup) { text = "New Group" });

            var table = new ToolbarMenu { text = "CSV" };
            table.menu.AppendAction("Export\u2026", _ => ExportTable());
            table.menu.AppendAction("Import\u2026", _ => ImportTable());
            toolbar.Add(table);
            return toolbar;
        }

        private void ShowTab(VisualElement tab)
        {
            _monitor.style.display = tab == _monitor ? DisplayStyle.Flex : DisplayStyle.None;
            _references.style.display = tab == _references ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void CreateGroup()
        {
            SoundGroup group = SoundAssets.CreateGroupWithDialog();
            if (group != null)
                Selection.activeObject = group;
        }

        private static void ExportTable()
        {
            string path = EditorUtility.SaveFilePanel("Export Sounds", string.Empty, "sounds", "csv");
            if (!string.IsNullOrEmpty(path))
                SoundTable.ExportFile(path);
        }

        private static void ImportTable()
        {
            string path = EditorUtility.OpenFilePanel("Import Sounds", string.Empty, "csv");
            if (string.IsNullOrEmpty(path))
                return;

            try
            {
                string csv = File.ReadAllText(path);
                List<SoundTable.Change> changes = SoundTable.Import(csv, dryRun: true);
                if (changes.Count == 0)
                {
                    EditorUtility.DisplayDialog("Import Sounds", "The file contains no changes.", "OK");
                    return;
                }

                string summary = string.Join("\n", changes.Take(20).Select(change => $"{change.action}  {change.sound}"));
                if (changes.Count > 20)
                    summary += $"\n\u2026and {changes.Count - 20} more";
                if (EditorUtility.DisplayDialog("Import Sounds", summary, "Import", "Cancel"))
                    SoundTable.Import(csv);
            }
            catch (Exception exception) when (exception is ArgumentException || exception is IOException)
            {
                EditorUtility.DisplayDialog("Nothing was imported", exception.Message, "OK");
            }
        }

        private VisualElement CreateMonitor()
        {
            var root = new VisualElement { style = { flexGrow = 1f } };
            _status = new Label { style = { paddingLeft = 6f, paddingTop = 4f, paddingBottom = 4f, whiteSpace = WhiteSpace.Normal } };
            root.Add(_status);

            _playingTable = CreateTable(_playing, "Heard");
            _recentTable = CreateTable(_recent, "Result");
            // New rows would move the one that is about to be clicked.
            _recentTable.RegisterCallback<PointerEnterEvent>(_ => _isPointingAtRecent = true);
            _recentTable.RegisterCallback<PointerLeaveEvent>(_ => _isPointingAtRecent = false);

            var problems = new Toggle { text = "Problems only", style = { marginLeft = 12f } };
            problems.RegisterValueChangedCallback(change =>
            {
                _problemsOnly = change.newValue;
                _shownVersion = -1;
                Refresh();
            });

            var split = new TwoPaneSplitView(1, 220f, TwoPaneSplitViewOrientation.Vertical) { style = { flexGrow = 1f } };
            split.Add(CreatePane("Playing now", _playingTable, null));
            split.Add(CreatePane("Recent", _recentTable, problems));
            root.Add(split);
            return root;
        }

        private static VisualElement CreatePane(string title, VisualElement content, VisualElement option)
        {
            var pane = new VisualElement { style = { flexGrow = 1f } };
            var header = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 6f, height = 22f } };
            header.Add(new Label(title) { style = { unityFontStyleAndWeight = FontStyle.Bold } });
            if (option != null)
                header.Add(option);
            pane.Add(header);
            content.style.flexGrow = 1f;
            pane.Add(content);
            return pane;
        }

        private static MultiColumnListView CreateTable(List<SoundMonitor.Row> rows, string resultTitle)
        {
            var table = new MultiColumnListView
            {
                itemsSource = rows,
                fixedItemHeight = 20f,
                showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly
            };

            void AddColumn(string title, float width, bool stretch, Func<SoundMonitor.Row, string> getText, bool isResult = false) => table.columns.Add(new Column
            {
                title = title,
                width = width,
                stretchable = stretch,
                makeCell = () => new Label { style = { unityTextAlign = TextAnchor.MiddleLeft, paddingLeft = 4f, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis } },
                bindCell = (cell, index) =>
                {
                    var label = (Label)cell;
                    label.text = getText(rows[index]);
                    label.tooltip = label.text;
                    if (isResult)
                        label.style.color = rows[index].IsProblem ? WarningColor : new StyleColor(StyleKeyword.Null);
                }
            });

            AddColumn("Sound", 160f, false, row => row.Name);
            AddColumn(resultTitle, 240f, true, row => row.Result, isResult: true);
            AddColumn("Where", 160f, true, row => row.Place);
            AddColumn("Time", 60f, false, row => row.Time);

            table.selectionChanged += selection =>
            {
                // Rows change position, so a lasting highlight would end up on another one.
                object selected = selection.FirstOrDefault();
                table.SetSelectionWithoutNotify(Array.Empty<int>());
                if (selected is SoundMonitor.Row row && row.Target != null)
                {
                    Selection.activeObject = row.Target;
                    EditorGUIUtility.PingObject(row.Target);
                }
            };
            return table;
        }

        private void Refresh()
        {
            _status.text = SoundMonitor.DescribeState();
            bool Matches(SoundMonitor.Row row) => row.Name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0;

            _playing.Clear();
            _playing.AddRange(SoundMonitor.Playing().Where(Matches));
            _playingTable.RefreshItems();

            if (_shownVersion == SoundLog.Version || (_isPointingAtRecent && _shownVersion >= 0))
                return;
            _shownVersion = SoundLog.Version;
            _recent.Clear();
            _recent.AddRange(SoundMonitor.Recent().Where(row => Matches(row) && (!_problemsOnly || row.IsProblem)));
            _recentTable.RefreshItems();
        }

        private VisualElement CreateReferences()
        {
            var root = new VisualElement { style = { flexGrow = 1f } };
            root.Add(new HelpBox("Searches saved scenes, prefabs and assets under Assets/. Save your changes first.", HelpBoxMessageType.Info));
            root.Add(new Button(Scan) { text = "Search Project" });
            _report = new ScrollView { style = { flexGrow = 1f, paddingLeft = 6f, paddingRight = 6f } };
            root.Add(_report);
            return root;
        }

        private void Scan()
        {
            ReferenceScanner.Report report = ReferenceScanner.ScanProject();
            if (report == null)
                return;

            _report.Clear();
            AddSection("Files with missing sounds", report.FilesWithMissingSounds, path => AssetButton(path));
            AddSection("Unused sounds", report.Usages.Where(usage => usage.Value.Count == 0), usage =>
                ObjectButton(SoundAssets.DisplayName(usage.Key), usage.Key));

            foreach (KeyValuePair<Sound, SortedSet<string>> usage in report.Usages.Where(usage => usage.Value.Count > 0))
                AddSection(SoundAssets.DisplayName(usage.Key), usage.Value, path => AssetButton(path));

            if (_report.childCount == 0)
                _report.Add(new Label("The project has no sounds yet."));
        }

        private void AddSection<T>(string title, IEnumerable<T> items, Func<T, VisualElement> createRow)
        {
            List<T> list = items.ToList();
            if (list.Count == 0)
                return;

            var foldout = new Foldout { text = $"{title} ({list.Count})", value = false };
            foreach (T item in list)
                foldout.Add(createRow(item));
            _report.Add(foldout);
        }

        private static VisualElement AssetButton(string path) =>
            ObjectButton(path, AssetDatabase.LoadMainAssetAtPath(path));

        private static VisualElement ObjectButton(string text, UnityEngine.Object target) => new Button(() =>
        {
            Selection.activeObject = target;
            EditorGUIUtility.PingObject(target);
        })
        {
            text = text,
            style = { unityTextAlign = TextAnchor.MiddleLeft }
        };
    }
}
