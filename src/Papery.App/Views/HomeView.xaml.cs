using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Papery.Commands;
using Papery.Controls;
using Papery.Pdf;
using Papery.Services;
using Windows.ApplicationModel.DataTransfer;

namespace Papery.Views;

/// <summary>A recent file, shown as a little preview of its first page.</summary>
public sealed partial class RecentFileItem(string path) : ObservableObject
{
    public string Path { get; } = path;

    public string Name => System.IO.Path.GetFileName(Path);

    /// <summary>The name without ".pdf": file names are long enough already.</summary>
    public string DisplayName => System.IO.Path.GetFileNameWithoutExtension(Path) is { Length: > 0 } name ? name : Name;

    /// <summary>The folder it lives in ("Downloads"), to tell two files with the same name apart.</summary>
    public string Folder => System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(Path) ?? string.Empty) is { Length: > 0 } folder
        ? folder
        : System.IO.Path.GetPathRoot(Path) ?? string.Empty;

    [ObservableProperty]
    public partial ImageSource? Thumbnail { get; set; }

    /// <summary>Shown instead of a preview: a lock (password) or a warning (file missing). Empty normally.</summary>
    [ObservableProperty]
    public partial string StatusGlyph { get; set; } = string.Empty;
}

/// <summary>One line in the home search box's list: a tool, or a recent file.</summary>
public sealed record SearchHit(string Glyph, string Title, string Subtitle, ToolInfo? Tool, string? Path)
{
    public override string ToString() => Title;
}

/// <summary>A tool on the home screen: the tool plus whether it shows a "Pro" tag right now.</summary>
public sealed record ToolTile(ToolInfo Tool, bool Locked)
{
    public Visibility LockVisibility => Locked ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Narrator says "Pro feature" for locked tools.</summary>
    public string AccessibleName => Locked ? $"{Tool.Name}, Pro feature. {Tool.Description}" : Tool.AccessibleName;
}

/// <summary>The home screen shown when no file is open.</summary>
public sealed partial class HomeView : UserControl
{
    private const int MaxRecentPreviews = 8;
    private const int MaxSearchHits = 8;

    // The six jobs people most often arrive with, shown large. Everything else is in the groups below.
    // What people most often come to do. The free everyday jobs lead, so a first look isn't a row of locks.
    private static readonly string[] Popular = ["sign", "fill", "annotate", "merge", "compress", "pdf-to-word"];

    // The four groups of "all tools", in reading order. A tool not named here falls into a group by its family.
    private static readonly string[][] Groups =
    [
        ["organise", "merge", "split", "crop", "compress", "batch", "compare", "search-files"],
        ["edit", "annotate", "draw", "filters", "ocr"],
        ["pdf-to-word", "pdf-to-excel", "pdf-to-powerpoint", "pdf-to-images", "images-to-pdf", "scan", "html-to-pdf", "text-to-pdf"],
        ["fill", "sign", "protect", "redact"],
    ];

    // People look for a word, and not always ours: "smaller" should find Compress.
    private static readonly Dictionary<string, string> SearchWords = new()
    {
        ["organise"] = "organize reorder rearrange rotate turn delete remove pages move",
        ["merge"] = "combine join put together append add files",
        ["split"] = "separate extract divide pages break",
        ["crop"] = "trim margins cut resize a4 letter page size",
        ["compress"] = "smaller shrink reduce size email too big optimise optimize",
        ["filters"] = "scan clean brighten whiten contrast grayscale black and white",
        ["annotate"] = "highlight comment note underline strike mark up markup review",
        ["draw"] = "pen shape arrow stamp ink freehand",
        ["edit"] = "change text type image picture page numbers header footer watermark",
        ["fill"] = "form fields type checkbox application",
        ["sign"] = "signature initials contract autograph",
        ["images-to-pdf"] = "jpg jpeg png photo picture convert",
        ["pdf-to-images"] = "jpg jpeg png export picture convert",
        ["pdf-to-excel"] = "xlsx spreadsheet table csv convert",
        ["pdf-to-word"] = "docx document convert editable",
        ["pdf-to-powerpoint"] = "pptx slides presentation convert",
        ["html-to-pdf"] = "website html save convert",
        ["text-to-pdf"] = "txt clipboard paste convert",
        ["scan"] = "scanner camera paper receipt",
        ["ocr"] = "ocr recognise recognize text searchable scan copy text",
        ["protect"] = "password lock encrypt unlock secure permissions",
        ["redact"] = "black out hide remove private censor sensitive",
        ["batch"] = "many files bulk all at once folder",
        ["compare"] = "difference diff versions changes",
        ["search-files"] = "find folder many files look for",
    };

    // (keys, what they do) for the shortcut chips. Keys are drawn as keycaps, not written out.
    private static readonly (string[] Keys, string Label)[] Shortcuts =
    [
        (["Ctrl", "O"], "Open"),
        (["Ctrl", "F"], "Find"),
        (["Ctrl", "K"], "Do anything"),
        (["F5"], "Present"),
        (["F1"], "Help"),
    ];

    private readonly HashSet<UIElement> _animated = [];
    private List<RecentFileItem> _recent = [];
    private int _recentShown = -1;
    private int _toolColumns;
    private bool _entranceDone;

    public HomeView()
    {
        InitializeComponent();
        RefreshTools();
        foreach (var key in new[] { "Ctrl", "O" })
        {
            DropKeys.Children.Add(Keycap(key));
        }

        foreach (var (keys, label) in Shortcuts)
        {
            ShortcutChips.Children.Insert(ShortcutChips.Children.Count - 1, Chip(keys, label));
        }

        Loaded += (_, _) =>
        {
            RefreshRecent();
            GettingStarted.Visibility = AppServices.Settings.Current.ShowGettingStarted ? Visibility.Visible : Visibility.Collapsed;
            AppServices.ViewState.RecentFilesChanged += OnRecentFilesChanged;
            AppServices.Pro.Changed += OnProChanged;
            RefreshTools();
            SearchBox.Focus(FocusState.Programmatic); // type what you want to do straight away
            if (!_entranceDone)
            {
                _entranceDone = true;
                Motion.FadeIn(Hero);
                Motion.FadeIn(RecentArea);
            }
        };
        Unloaded += (_, _) =>
        {
            AppServices.ViewState.RecentFilesChanged -= OnRecentFilesChanged;
            AppServices.Pro.Changed -= OnProChanged;
        };
    }

    // Pro can change on a background thread (the Store check), so hop to the UI thread.
    private void OnProChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(RefreshTools);

    /// <summary>"Pro" tags appear on Pro tools only while Pro isn't unlocked.</summary>
    private void RefreshTools()
    {
        bool pro = AppServices.Pro.IsPro;
        ToolTile Tile(ToolInfo t) => new(t, t.IsPro && !pro);

        var byKey = ToolCatalog.All.ToDictionary(t => t.Key);
        PopularGrid.ItemsSource = Popular.Where(byKey.ContainsKey).Select(k => Tile(byKey[k])).ToList();

        var groups = Groups.Select(keys => keys.Where(byKey.ContainsKey).Select(k => byKey[k]).ToList()).ToList();
        var placed = Groups.SelectMany(keys => keys).ToHashSet();
        foreach (var tool in ToolCatalog.All.Where(t => !placed.Contains(t.Key)))
        {
            // A tool added to the catalog later still shows up, in the group its family belongs to.
            groups[GroupFor(tool.Family)].Add(tool);
        }

        OrganiseList.ItemsSource = groups[0].Select(Tile).ToList();
        EditList.ItemsSource = groups[1].Select(Tile).ToList();
        ConvertList.ItemsSource = groups[2].Select(Tile).ToList();
        ProtectList.ItemsSource = groups[3].Select(Tile).ToList();
    }

    private static int GroupFor(ToolFamily family) => family switch
    {
        ToolFamily.Pages or ToolFamily.Size => 0,
        ToolFamily.Markup or ToolFamily.Edit => 1,
        ToolFamily.Convert => 2,
        _ => 3,
    };

    /// <summary>Four columns of tools when there is room, two in a narrow window, one in a very narrow one.</summary>
    private void OnToolGridSizeChanged(object sender, SizeChangedEventArgs e)
    {
        int columns = e.NewSize.Width >= 820 ? 4 : e.NewSize.Width >= 440 ? 2 : 1;
        if (columns == _toolColumns)
        {
            return;
        }

        _toolColumns = columns;
        FrameworkElement[] panels = [GroupOrganise, GroupEdit, GroupConvert, GroupProtect];

        // Move everything to the first column before changing how many there are, so nothing points at a missing one.
        foreach (var panel in panels)
        {
            Grid.SetColumn(panel, 0);
        }

        ToolGrid.ColumnDefinitions.Clear();
        for (int i = 0; i < columns; i++)
        {
            ToolGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        for (int i = 0; i < panels.Length; i++)
        {
            Grid.SetColumn(panels[i], i % columns);
            Grid.SetRow(panels[i], i / columns);
        }
    }

    /// <summary>The user wants to choose a file to open (optionally with a tool in mind).</summary>
    public event EventHandler<ToolInfo?>? OpenRequested;

    /// <summary>Files were dropped or picked from Recent (optionally onto a tool card).</summary>
    public event EventHandler<(IReadOnlyList<string> Files, ToolInfo? Tool)>? FilesChosen;

    public event EventHandler? SettingsRequested;

    public event EventHandler? HelpRequested;

    /// <summary>Starts the home screen tour (also used from the Help page).</summary>
    public void StartTour()
    {
        var steps = new List<GuidedTour.Step>
        {
            new(() => OpenButton, "Open a PDF", "Start here, or drag PDFs straight into the window. Each file gets its own tab."),
            new(() => SearchBox, "Say what you want to do", "Type a word like sign, merge or smaller. Recent files show up here too."),
            new(() => RecentArea, "Pick up where you left off", "Recent files reopen at the same page and zoom."),
            new(() => PopularGrid, "Drop a file on a tool", "Drop a PDF onto any tool to open it ready for that job."),
            new(() => ToolGrid, "Every tool in one place", "Tools marked Pro are part of Papery Pro."),
            new(() => HelpButton, "Help is always here", "Keyboard shortcuts and tours live here (F1)."),
        };
        new GuidedTour((Panel)Content, steps).Start();
    }

    // ================================================================= recent files

    private void OnRecentFilesChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(RefreshRecent);

    private void RefreshRecent()
    {
        _recent = AppServices.ViewState.RecentFiles.Take(MaxRecentPreviews).Select(p => new RecentFileItem(p)).ToList();
        bool any = _recent.Count > 0;
        RecentSection.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        ClearRecentButton.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        DropHint.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        DropZone.Visibility = any ? Visibility.Collapsed : Visibility.Visible; // the empty state: first run, or cleared
        _recentShown = -1;
        ShowRecent(RecentList.ActualWidth);
        foreach (var item in _recent)
        {
            _ = LoadPreviewAsync(item);
        }
    }

    private void OnRecentSizeChanged(object sender, SizeChangedEventArgs e) => ShowRecent(e.NewSize.Width);

    /// <summary>Recent files take two rows at most, so the tools below stay in view on a small screen.</summary>
    private void ShowRecent(double width)
    {
        // Same sum as the UniformGridLayout in the XAML: 220 wide at least, 10 apart.
        int columns = width > 0 ? Math.Max(1, (int)((width + 10) / 230)) : 4;
        int count = Math.Min(_recent.Count, columns * 2);
        if (count != _recentShown)
        {
            _recentShown = count;
            RecentList.ItemsSource = _recent.Take(count).ToList();
        }
    }

    /// <summary>Renders the first page small. Locked or missing files get an icon instead.</summary>
    private async Task LoadPreviewAsync(RecentFileItem item)
    {
        if (!File.Exists(item.Path))
        {
            item.StatusGlyph = ""; // warning: moved or deleted
            return;
        }

        try
        {
            await using var document = await PdfEngine.Shared.OpenAsync(item.Path);
            var size = document.PageSizes[0];
            double scale = XamlRoot?.RasterizationScale ?? 1;
            int w = (int)(80 * scale);
            int h = Math.Clamp((int)(w * size.Height / size.Width), 16, (int)(120 * scale));
            var bitmap = await document.RenderPageAsync(0, w, h, PdfRenderOptions.Annotations, PdfWorkPriority.Background);
            item.Thumbnail = PageBitmaps.ToWriteableBitmap(bitmap);
        }
        catch (PdfOpenException ex) when (ex.Error == PdfOpenError.PasswordRequired)
        {
            item.StatusGlyph = ""; // lock
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            item.StatusGlyph = ""; // plain document icon
        }
    }

    private void OnRecentPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        if (_animated.Add(args.Element) && args.Element is Control card)
        {
            HighlightOnHover(card, () => null);
            Motion.FadeIn(card);
        }
    }

    private void OnRecentClick(object sender, RoutedEventArgs e) =>
        FilesChosen?.Invoke(this, ([(string)((FrameworkElement)sender).Tag], null));

    private void OnRemoveRecent(object sender, RoutedEventArgs e)
    {
        AppServices.ViewState.RemoveRecent((string)((FrameworkElement)sender).Tag);
        _ = AppServices.ViewState.SaveAsync();
    }

    private void OnClearRecent(object sender, RoutedEventArgs e)
    {
        AppServices.ViewState.ClearRecent();
        _ = AppServices.ViewState.SaveAsync();
    }

    // ================================================================= tools and buttons

    private void OnToolPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        if (_animated.Add(args.Element) && args.Element is Control card)
        {
            HighlightOnHover(card, () => (card.Tag as ToolInfo)?.TintBrush);
            Motion.FadeIn(card);
        }
    }

    /// <summary>
    /// Calm hover: the card doesn't move, its outline just takes the tool's colour (the brand sky when null).
    /// Clearing the local value hands the border back to the theme style.
    /// </summary>
    private static void HighlightOnHover(Control card, Func<Brush?> tint)
    {
        // Looked up at hover time: list cards are recycled for different tools as you scroll.
        card.PointerEntered += (_, _) => card.BorderBrush = tint() ?? ThemeResources.Brush(card, "PaperyCoralBrush");
        card.PointerExited += (_, _) => card.ClearValue(Control.BorderBrushProperty);
        card.PointerCanceled += (_, _) => card.ClearValue(Control.BorderBrushProperty);
    }

    private void OnOpenClick(object sender, RoutedEventArgs e) => OpenRequested?.Invoke(this, null);

    private void OnSettingsClick(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, EventArgs.Empty);

    private void OnHelpClick(object sender, RoutedEventArgs e) => HelpRequested?.Invoke(this, EventArgs.Empty);

    private void OnTourClick(object sender, RoutedEventArgs e) => StartTour();

    private void OnHideTipsClick(object sender, RoutedEventArgs e)
    {
        GettingStarted.Visibility = Visibility.Collapsed;
        AppServices.Settings.Update(s => s.ShowGettingStarted = false);
    }

    private void OnToolClick(object sender, RoutedEventArgs e) => OpenRequested?.Invoke(this, (ToolInfo)((FrameworkElement)sender).Tag);

    // ================================================================= search

    private void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            sender.ItemsSource = Search(sender.Text);
        }
    }

    private void OnSearchSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        // Enter with nothing picked takes the first match, so "sign" + Enter just works.
        var hit = args.ChosenSuggestion as SearchHit ?? Search(args.QueryText).FirstOrDefault();
        if (hit is null)
        {
            return;
        }

        sender.Text = string.Empty;
        sender.ItemsSource = null;
        if (hit.Path is not null)
        {
            FilesChosen?.Invoke(this, ([hit.Path], null));
        }
        else
        {
            OpenRequested?.Invoke(this, hit.Tool);
        }
    }

    /// <summary>Tools whose name, description or everyday words match, then recent files by name.</summary>
    private static List<SearchHit> Search(string text)
    {
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0)
        {
            return [];
        }

        static bool Has(string haystack, string word) => haystack.Contains(word, StringComparison.CurrentCultureIgnoreCase);
        bool pro = AppServices.Pro.IsPro;

        var tools = ToolCatalog.All
            .Select(t => (Tool: t, Words: SearchWords.GetValueOrDefault(t.Key, string.Empty)))
            .Where(x => words.All(w => Has(x.Tool.Name, w) || Has(x.Tool.Description, w) || Has(x.Words, w)))
            .OrderByDescending(x => x.Tool.Name.StartsWith(words[0], StringComparison.CurrentCultureIgnoreCase))
            .ThenByDescending(x => Has(x.Tool.Name, words[0]))
            .Select(x => new SearchHit(x.Tool.Glyph, x.Tool.Name, x.Tool.IsPro && !pro ? $"{x.Tool.Description} · Pro" : x.Tool.Description, x.Tool, null));

        var files = AppServices.ViewState.RecentFiles
            .Where(p => words.All(w => Has(System.IO.Path.GetFileName(p), w)))
            .Select(p => new SearchHit("\uE8A5", System.IO.Path.GetFileName(p), System.IO.Path.GetDirectoryName(p) ?? string.Empty, null, p));

        return [.. tools.Concat(files).Take(MaxSearchHits)];
    }

    // ================================================================= drag and drop

    private void OnDragEnter(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        // Nothing moves: a calm outline around the window says "yes, here".
        DropOverlay.Visibility = Visibility.Visible;
    }

    private void OnDragLeave(object sender, DragEventArgs e) => ResetDropZone();

    private void ResetDropZone() => DropOverlay.Visibility = Visibility.Collapsed;

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            DropOverlay.Visibility = Visibility.Visible; // moving between cards can send a stray "leave"
            e.DragUIOverride.Caption = sender is FrameworkElement { Tag: ToolInfo tool } ? tool.Name : "Open in Papery";
            e.Handled = true;
        }
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        ResetDropZone();
        var files = await DropFiles.GetPathsAsync(e);
        if (files.Count > 0)
        {
            FilesChosen?.Invoke(this, (files, null));
        }
    }

    private async void OnToolDrop(object sender, DragEventArgs e)
    {
        e.Handled = true; // don't also trigger the page-wide drop
        ResetDropZone();
        var files = await DropFiles.GetPathsAsync(e);
        if (files.Count > 0)
        {
            FilesChosen?.Invoke(this, (files, (ToolInfo)((FrameworkElement)sender).Tag));
        }
    }

    // ================================================================= little visual pieces

    /// <summary>A keyboard key drawn as a keycap (slightly thicker bottom edge, like a real key).</summary>
    internal static Border Keycap(string key) => new()
    {
        Child = new TextBlock { Text = key, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
        Style = (Style)Application.Current.Resources["PaperyKeycapStyle"], // a style, so colours follow the theme
    };

    private static Border Chip(string[] keys, string label)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (string key in keys)
        {
            row.Children.Add(Keycap(key));
        }

        row.Children.Add(new TextBlock { Text = label, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        var chip = new Border { Child = row, Style = (Style)Application.Current.Resources["PaperyChipStyle"] };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(chip, $"{string.Join(" ", keys)}: {label}");
        return chip;
    }
}
