using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Path = Avalonia.Controls.Shapes.Path;

namespace Ava3D.Demo.Views;

/// <summary>
/// The scene browser: every scene, under its topic, with a search box over the top.
///
/// It replaced a drop-down of sixty numbered names. The list had outgrown the control — you opened it,
/// scrolled, and read — and the numbers that told you how far through it you were stopped meaning anything
/// once nobody was going through it in order. A tree says the thing the numbers were standing in for:
/// what kind of scene this is and what else there is of that kind.
///
/// Its own control rather than more of MainView, for the reason <see cref="Diagnostics"/> is: it can be
/// built, clicked and photographed on its own. It knows nothing about scenes beyond a title, a line and an
/// index. What picking one does is the shell's business, which is why it reports an index and nothing else.
/// </summary>
public partial class SceneBrowser : UserControl
{
    /// <summary>One scene as the browser shows it. <paramref name="Index"/> is the shell's, handed back on a pick.</summary>
    public sealed record Entry(int Index, string Title, string Summary);

    /// <summary>A topic and its scenes. <paramref name="Icon"/> is a geometry key in <c>Shell.axaml</c>.</summary>
    public sealed record Topic(string Title, string Icon, IReadOnlyList<Entry> Scenes);

    private readonly TextBox _search;
    private readonly TreeView _tree;
    private readonly TextBlock _noMatch, _filmingNote;

    private IReadOnlyList<Topic> _topics = [];

    /// <summary>
    /// Which topics are open, by title, so a search that opens everything gives the tree back the way it
    /// was left when it is cleared.
    /// </summary>
    private readonly HashSet<string> _open = [];

    /// <summary>The rows currently in the tree, by scene index. Rebuilt with the tree.</summary>
    private readonly Dictionary<int, TreeViewItem> _rows = [];

    private readonly List<TreeViewItem> _groups = [];

    /// <summary>Set while the tree is being changed from code, so its selection changes are not picks.</summary>
    private bool _updating;

    /// <summary>Raised when somebody chooses a scene: a click, a tap, or the arrow keys moving onto one.</summary>
    public event Action<int>? Picked;

    /// <summary>
    /// Raised when a scene row is tapped, including the one already playing.
    ///
    /// Separate from <see cref="Picked"/> because the two are different acts on a phone. Walking the tree
    /// with the arrow keys picks scene after scene and should leave the browser where it is; a tap is
    /// somebody who has found what they came for, and the browser that is lying over the picture should get
    /// out of the way of it.
    /// </summary>
    public event Action? Chosen;

    /// <summary>The scene marked as playing, or -1.</summary>
    public int Current { get; private set; } = -1;

    public SceneBrowser()
    {
        AvaloniaXamlLoader.Load(this);

        _search = this.FindControl<TextBox>("Search")!;
        _tree = this.FindControl<TreeView>("Tree")!;
        _noMatch = this.FindControl<TextBlock>("NoMatch")!;
        _filmingNote = this.FindControl<TextBlock>("FilmingNote")!;

        _search.TextChanged += (_, _) => Rebuild();

        _tree.SelectionChanged += (_, _) =>
        {
            if (!_updating && _tree.SelectedItem is TreeViewItem { Tag: int index })
                Picked?.Invoke(index);
        };
    }

    /// <summary>
    /// What the tree is built from. Every topic starts shut except the one holding <see cref="Current"/>,
    /// which <see cref="Show"/> opens.
    /// </summary>
    public void Fill(IReadOnlyList<Topic> topics)
    {
        _topics = topics;
        _open.Clear();
        Rebuild();
    }

    /// <summary>The topic a scene is filed under, for the bar's breadcrumb.</summary>
    public Topic? TopicOf(int index) => _topics.FirstOrDefault(t => t.Scenes.Any(s => s.Index == index));

    /// <summary>
    /// Marks <paramref name="index"/> as the scene on screen: selects it, opens its topic, and scrolls it
    /// into view. Raises nothing — this is the shell saying what happened, not somebody picking.
    /// </summary>
    public void Show(int index)
    {
        Current = index;

        if (TopicOf(index) is { } topic)
        {
            _open.Add(topic.Title);

            if (_groups.FirstOrDefault(g => g.Tag as string == topic.Title) is { } group)
                group.IsExpanded = true;
        }

        Mark();

        if (!_rows.TryGetValue(index, out var row))
            return;

        _updating = true;
        try
        {
            _tree.SelectedItem = row;
        }
        finally
        {
            _updating = false;
        }

        // After layout, because a row inside a topic opened a moment ago has no position yet to scroll to.
        Dispatcher.UIThread.Post(() => row.BringIntoView(), DispatcherPriority.Background);
    }

    /// <summary>
    /// Whether the film is on, which makes the tree a list of rooms you cannot go to. Disabled rather than
    /// hidden, and with the sentence that says why, so the browser does not look broken.
    /// </summary>
    public bool Filming
    {
        get => !_tree.IsEnabled;
        set
        {
            _tree.IsEnabled = !value;
            _search.IsEnabled = !value;
            _filmingNote.IsVisible = value;
        }
    }

    /// <summary>Rows for everything that matches the search, or everything when there is none.</summary>
    private void Rebuild()
    {
        var query = Squashed(_search.Text);
        var searching = query.Length > 0;

        _updating = true;
        try
        {
            _tree.Items.Clear();
            _rows.Clear();
            _groups.Clear();

            foreach (var topic in _topics)
            {
                // A topic whose name matches brings all of its scenes with it: searching "light" should show
                // the lighting topic whole, not the two scenes in it that happen to say so.
                var scenes = !searching || Squashed(topic.Title).Contains(query, StringComparison.OrdinalIgnoreCase)
                    ? topic.Scenes
                    : [.. topic.Scenes.Where(s => Squashed(s.Title).Contains(query, StringComparison.OrdinalIgnoreCase))];

                if (scenes.Count == 0)
                    continue;

                var group = Group(topic, scenes.Count);
                group.IsExpanded = searching || _open.Contains(topic.Title);

                foreach (var scene in scenes)
                {
                    var row = Row(scene);
                    group.Items.Add(row);
                    _rows[scene.Index] = row;
                }

                _tree.Items.Add(group);
                _groups.Add(group);
            }

            _noMatch.IsVisible = searching && _groups.Count == 0;

            if (_rows.TryGetValue(Current, out var current))
                _tree.SelectedItem = current;
        }
        finally
        {
            _updating = false;
        }

        Mark();
    }

    /// <summary>The playing scene's bar, and its topic's lit icon.</summary>
    private void Mark()
    {
        foreach (var (index, row) in _rows)
            row.Classes.Set("active", index == Current);

        foreach (var group in _groups)
            group.Classes.Set("holds", group.Items.OfType<TreeViewItem>().Any(r => r.Tag is int i && i == Current));
    }

    private TreeViewItem Group(Topic topic, int count)
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };

        // Looked up once the row is in the window, which is where the application's resources are reachable
        // from — the tree is filled before the browser has a parent.
        var icon = new Path { Classes = { "icon" } };
        icon.Bind(Path.DataProperty, icon.GetResourceObservable(topic.Icon));

        var name = new TextBlock { Text = topic.Title, Classes = { "group" } };
        var number = new TextBlock { Text = count.ToString(), Classes = { "count" } };
        Grid.SetColumn(name, 1);
        Grid.SetColumn(number, 2);
        header.Children.Add(icon);
        header.Children.Add(name);
        header.Children.Add(number);

        var group = new TreeViewItem
        {
            Header = header,
            Tag = topic.Title,
            Theme = (ControlTheme)Resources["Browser.Group"]!
        };

        group.Tapped += (_, e) => OnGroupTapped(group, e);
        group.DoubleTapped += (_, e) => OnGroupTapped(group, e);
        group.PropertyChanged += (_, e) =>
        {
            // Remembered only outside a search, which opens every topic it shows and is not a choice.
            if (e.Property == TreeViewItem.IsExpandedProperty && !_updating && Squashed(_search.Text).Length == 0)
            {
                if (group.IsExpanded)
                    _open.Add(topic.Title);
                else
                    _open.Remove(topic.Title);
            }
        };

        return group;
    }

    private TreeViewItem Row(Entry scene)
    {
        var row = new TreeViewItem
        {
            Header = new TextBlock { Text = scene.Title, Classes = { "scene" } },
            Tag = scene.Index,
            Theme = (ControlTheme)Resources["Browser.Scene"]!
        };

        ToolTip.SetTip(row, scene.Summary);
        row.Tapped += (_, _) => Chosen?.Invoke();
        return row;
    }

    /// <summary>
    /// A click anywhere on a topic's row opens or shuts it — every click, however quickly the second follows
    /// the first.
    ///
    /// Which is why this answers DoubleTapped as well. Avalonia raises DoubleTapped <i>instead of</i> Tapped
    /// for the second click of a pair, so listening for taps alone made a quick open-and-shut leave the topic
    /// open, and a person checking what was under a topic had to wait half a second to put it away again.
    ///
    /// Both bubble, so a click on one of its scenes arrives here too and is left alone: the row nearest the
    /// click has to be the topic itself.
    /// </summary>
    private static void OnGroupTapped(TreeViewItem group, TappedEventArgs e)
    {
        if (e.Source is Visual source && source.FindAncestorOfType<TreeViewItem>(includeSelf: true) == group)
            group.IsExpanded = !group.IsExpanded;
    }

    /// <summary>Spaces out, so "clocktower" finds "Clock tower" the way <c>AVA3D_SCENE</c> does.</summary>
    private static string Squashed(string? text) => (text ?? string.Empty).Replace(" ", string.Empty);
}
