using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Papery.Commands;
using Papery.Services;

namespace Papery.Views;

/// <summary>
/// The tools pane on the right of a document: every tool that works on this PDF, by name, with a box
/// to find one by an everyday word ("smaller", "signature"). Most people open a PDF from Explorer or
/// an email and never see the home screen, so this is where they find out what Papery can do next.
/// </summary>
public sealed class ToolsPane : UserControl
{
    // Tools that work on the open document, grouped by what people come to do. Tools that make a new
    // PDF from other things (scan, images, web page...) live on the home screen.
    private static readonly (string Title, string[] Keys)[] Groups =
    [
        ("Sign and mark up", ["sign", "fill", "annotate", "draw", "edit"]),
        ("Pages", ["organise", "merge", "split", "crop", "compress", "filters"]),
        ("Convert", ["pdf-to-word", "pdf-to-excel", "pdf-to-powerpoint", "pdf-to-images", "ocr"]),
        ("Protect", ["protect", "redact"]),
    ];

    private readonly TextBox _filter;
    private readonly StackPanel _list;

    public ToolsPane()
    {
        _filter = new TextBox
        {
            PlaceholderText = "Find a tool",
            Margin = new Thickness(12, 0, 12, 8),
        };
        ToolTipService.SetToolTip(_filter, "Type a word: sign, smaller, password, Word…");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_filter, "Find a tool");
        _filter.TextChanged += (_, _) => Rebuild();
        _filter.KeyDown += (_, e) =>
        {
            // Enter starts the first match, so "sign" + Enter just works.
            if (e.Key == Windows.System.VirtualKey.Enter && Visible().FirstOrDefault() is { } first)
            {
                ToolChosen?.Invoke(this, first);
                e.Handled = true;
            }
        };

        var title = new TextBlock { Text = "Tools", FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        var close = new Button
        {
            Content = new FontIcon { Glyph = "", FontSize = 12 },
            Style = (Style)Application.Current.Resources["PaperyQuietButtonStyle"],
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        ToolTipService.SetToolTip(close, "Hide tools");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(close, "Hide tools");
        close.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);

        var header = new Grid { Padding = new Thickness(16, 10, 6, 8) };
        header.Children.Add(title);
        header.Children.Add(close);

        _list = new StackPanel { Padding = new Thickness(6, 0, 6, 16) };
        var scroll = new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(_filter, 1);
        Grid.SetRow(scroll, 2);
        root.Children.Add(header);
        root.Children.Add(_filter);
        root.Children.Add(scroll);
        Content = root;

        Width = 264;
        BorderThickness = new Thickness(1, 0, 0, 0);
        SetValue(BorderBrushProperty, ThemeResources.Brush(this, "PaperyDividerBrush"));
        Background = ThemeResources.Brush(this, "PaperySidebarBrush");
        ActualThemeChanged += (_, _) =>
        {
            BorderBrush = ThemeResources.Brush(this, "PaperyDividerBrush");
            Background = ThemeResources.Brush(this, "PaperySidebarBrush");
            Rebuild();
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this, "Tools");

        Loaded += (_, _) =>
        {
            AppServices.Pro.Changed += OnProChanged;
            Rebuild();
        };
        Unloaded += (_, _) => AppServices.Pro.Changed -= OnProChanged;
    }

    /// <summary>A tool was picked. The document view checks Pro and starts it.</summary>
    public event EventHandler<ToolInfo>? ToolChosen;

    public event EventHandler? CloseRequested;

    public void FocusFilter() => _filter.Focus(FocusState.Keyboard);

    private void OnProChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(Rebuild);

    private IEnumerable<ToolInfo> Visible()
    {
        var byKey = ToolCatalog.All.ToDictionary(t => t.Key);
        var tools = Groups.SelectMany(g => g.Keys).Where(byKey.ContainsKey).Select(k => byKey[k]);
        string text = _filter.Text.Trim();
        return text.Length == 0 ? tools : tools.Where(t => ToolCatalog.Matches(t, text));
    }

    private void Rebuild()
    {
        _list.Children.Clear();
        var byKey = ToolCatalog.All.ToDictionary(t => t.Key);
        string text = _filter.Text.Trim();

        if (text.Length > 0)
        {
            // Searching: one flat list of matches.
            var hits = Visible().ToList();
            foreach (var tool in hits)
            {
                _list.Children.Add(Row(tool));
            }

            if (hits.Count == 0)
            {
                _list.Children.Add(new TextBlock
                {
                    Text = $"No tool for “{text}”. Try another word, or Ctrl+K for every command.",
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(10, 8, 10, 0),
                    Style = (Style)Application.Current.Resources["PaperySecondaryTextStyle"],
                });
            }

            return;
        }

        foreach (var (title, keys) in Groups)
        {
            _list.Children.Add(new TextBlock
            {
                Text = title,
                Style = (Style)Application.Current.Resources["PaperySectionTitleStyle"],
                Margin = new Thickness(10, _list.Children.Count == 0 ? 4 : 16, 0, 4),
            });
            foreach (string key in keys.Where(byKey.ContainsKey))
            {
                _list.Children.Add(Row(byKey[key]));
            }
        }
    }

    private Button Row(ToolInfo tool)
    {
        bool locked = tool.IsPro && !AppServices.Pro.IsPro;

        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(8),
            Background = tool.TintSubtleBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new FontIcon { Glyph = tool.Glyph, FontSize = 15, Foreground = tool.TintBrush, FontFamily = (FontFamily)Application.Current.Resources["PaperyIcons"] },
        };

        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(new TextBlock { Text = tool.Name, TextTrimming = TextTrimming.CharacterEllipsis });
        words.Children.Add(new TextBlock
        {
            Text = tool.Description,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = ThemeResources.Brush(this, "TextFillColorSecondaryBrush"),
        });
        Grid.SetColumn(words, 1);

        grid.Children.Add(icon);
        grid.Children.Add(words);
        if (locked)
        {
            var pro = new TextBlock { Text = "Pro", Style = (Style)Application.Current.Resources["PaperyQuietBadgeTextStyle"] };
            Grid.SetColumn(pro, 2);
            grid.Children.Add(pro);
        }

        var row = new Button { Content = grid, Style = (Style)Application.Current.Resources["ToolRowStyle"], Tag = tool, Padding = new Thickness(8, 6, 10, 6) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(row, locked ? $"{tool.Name}, Pro feature. {tool.Description}" : tool.AccessibleName);
        row.Click += (_, _) => ToolChosen?.Invoke(this, tool);
        return row;
    }
}
