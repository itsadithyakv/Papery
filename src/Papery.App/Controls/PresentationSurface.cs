using System.Runtime.InteropServices;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Papery.Pdf;
using Papery.Services;
using Windows.System;
using Windows.UI.Core;

namespace Papery.Controls;

/// <summary>
/// The slide show: one page at a time, edge to edge on black, rendered at the screen's exact pixel size.
/// </summary>
/// <remarks>
/// It is its own surface rather than the reading view in a special mode, so nothing from reading leaks in
/// (scrolling half-way between pages, pinch zoom, reading colours, a blurry first frame).
/// Built for how people really present: a clicker (Page Down / Page Up, B or full stop for a black screen,
/// F5 and Esc from its start/stop button), a laptop driving a projector, a touchpad that sends a flood of
/// small wheel steps, a tap or swipe on a touch screen, and typing a slide number then Enter to jump.
/// The next slides are drawn before they're needed, so moving forward is instant.
/// </remarks>
public sealed partial class PresentationSurface : UserControl
{
    private const int CacheSize = 6;
    private static readonly TimeSpan ChromeHideDelay = TimeSpan.FromSeconds(2.5);
    private static readonly TimeSpan WheelStepGap = TimeSpan.FromMilliseconds(220);

    private readonly Grid _root;
    private readonly Image _slide;
    private readonly Border _blank;
    private readonly StackPanel _endScreen;
    private readonly Border _chrome;
    private readonly TextBlock _counter;
    private readonly Button _otherScreenButton;
    private readonly Border _jumpHint;
    private readonly TextBlock _jumpText;
    private readonly DispatcherTimerLike _hideTimer;

    // Rendered slides, by page, at the current screen size. Small: a few full-screen bitmaps.
    private readonly Dictionary<int, WriteableBitmap> _cache = new();
    private readonly LinkedList<int> _cacheOrder = new();
    private readonly Dictionary<int, Task> _rendering = new();
    private readonly Dictionary<int, Task<IReadOnlyList<PdfLink>>> _links = new();
    private CancellationTokenSource _renderCancel = new();
    private (int Width, int Height) _screenPixels;

    private PdfDocument? _document;
    private int _page;
    private bool _atEnd;
    private bool _cursorHidden;
    private double _wheelDelta;
    private DateTime _lastWheelStep;
    private string _jumpDigits = string.Empty;
    private Windows.Foundation.Point _lastPointer;

    public PresentationSurface()
    {
        IsTabStop = true;
        UseSystemFocusVisuals = false;
        TabFocusNavigation = KeyboardNavigationMode.Cycle;
        Visibility = Visibility.Collapsed;
        AutomationPropertiesHelper.SetName(this, "Slide show");

        _slide = new Image { Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _blank = new Border { Background = new SolidColorBrush(Microsoft.UI.Colors.Black), Visibility = Visibility.Collapsed };

        _endScreen = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 8, Visibility = Visibility.Collapsed };
        _endScreen.Children.Add(new TextBlock { Text = "End of slide show", FontSize = 28, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = White(0.92), HorizontalAlignment = HorizontalAlignment.Center });
        _endScreen.Children.Add(new TextBlock { Text = "Click or press any key to leave. Left arrow goes back.", FontSize = 15, Foreground = White(0.6), HorizontalAlignment = HorizontalAlignment.Center });

        _counter = new TextBlock { Foreground = White(0.9), FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0), MinWidth = 64, TextAlignment = TextAlignment.Center };
        _otherScreenButton = ChromeButton("", "Show on the other screen", () => MoveToOtherScreenRequested?.Invoke(this, EventArgs.Empty));
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        bar.Children.Add(ChromeButton("", "Previous slide (Left arrow)", Previous));
        bar.Children.Add(_counter);
        bar.Children.Add(ChromeButton("", "Next slide (Right arrow, Space)", Next));
        bar.Children.Add(new Border { Width = 1, Height = 20, Margin = new Thickness(6, 0, 6, 0), Background = White(0.2) });
        bar.Children.Add(ChromeButton("", "Black screen (B)", () => ToggleBlank(Microsoft.UI.Colors.Black)));
        bar.Children.Add(_otherScreenButton);
        bar.Children.Add(ChromeButton("", "End the slide show (Esc)", () => ExitRequested?.Invoke(this, EventArgs.Empty)));
        _chrome = new Border
        {
            Child = bar,
            Padding = new Thickness(6),
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0xD9, 0x16, 0x18, 0x1C)),
            BorderBrush = White(0.08),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(24),
            Opacity = 0,
            OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromMilliseconds(180) },
            IsHitTestVisible = false,
        };

        _jumpText = new TextBlock { Foreground = White(0.95), FontSize = 18 };
        _jumpHint = new Border
        {
            Child = _jumpText,
            Padding = new Thickness(16, 10, 16, 10),
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0xD9, 0x16, 0x18, 0x1C)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(24),
            Visibility = Visibility.Collapsed,
        };

        _root = new Grid { Background = new SolidColorBrush(Microsoft.UI.Colors.Black) };
        _root.Children.Add(_slide);
        _root.Children.Add(_blank);
        _root.Children.Add(_endScreen);
        _root.Children.Add(_jumpHint);
        _root.Children.Add(_chrome);
        Content = _root;

        _hideTimer = new DispatcherTimerLike(ChromeHideDelay, HideChrome);

        ManipulationMode = ManipulationModes.TranslateX | ManipulationModes.TranslateRailsX;
        KeyDown += OnKeyDown;
        Tapped += OnTapped;
        DoubleTapped += (_, e) => { if (e.PointerDeviceType != Microsoft.UI.Input.PointerDeviceType.Touch) { OnClickAt(e.GetPosition(_slide)); } e.Handled = true; };
        RightTapped += (_, e) => { Previous(); e.Handled = true; };
        PointerWheelChanged += OnWheel;
        PointerMoved += OnPointerMoved;
        ManipulationCompleted += OnSwipe;
        SizeChanged += (_, _) => OnScreenSizeChanged();
        LostFocus += (_, _) => DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, KeepFocus);
    }

    /// <summary>Esc, the close button, or moving past the end screen.</summary>
    public event EventHandler? ExitRequested;

    /// <summary>The "other screen" button: the window should move to the next display.</summary>
    public event EventHandler? MoveToOtherScreenRequested;

    /// <summary>A web or email link on a slide was clicked.</summary>
    public event EventHandler<PdfLink>? LinkActivated;

    public int CurrentPage => _page;

    public bool IsActive => _document != null;

    /// <summary>Shows the other-screen button only when there's another screen to go to.</summary>
    public bool HasOtherScreen
    {
        set => _otherScreenButton.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    public void Start(PdfDocument document, int page)
    {
        _document = document;
        _page = Math.Clamp(page, 0, document.PageCount - 1);
        _atEnd = false;
        _jumpDigits = string.Empty;
        _blank.Visibility = _endScreen.Visibility = _jumpHint.Visibility = Visibility.Collapsed;
        _slide.Source = null;
        ClearCache();
        Visibility = Visibility.Visible;
        KeepAwake(true);

        // Show the controls for a moment, so people know they're there, then get out of the way.
        ShowChrome();
        Show();
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, KeepFocus);
    }

    public void Stop()
    {
        if (_document == null)
        {
            return;
        }

        _document = null;
        _hideTimer.Stop();
        SetCursorHidden(false);
        KeepAwake(false);
        ClearCache();
        _slide.Source = null;
        Visibility = Visibility.Collapsed;
    }

    // ---------------------------------------------------------------- moving between slides

    public void Next()
    {
        if (_document == null || Unblank())
        {
            return;
        }

        if (_atEnd)
        {
            ExitRequested?.Invoke(this, EventArgs.Empty);
        }
        else if (_page >= _document.PageCount - 1)
        {
            _atEnd = true; // like PowerPoint: one more press shows an end screen, so the last slide never vanishes by accident
            Show();
        }
        else
        {
            _page++;
            Show();
        }
    }

    public void Previous()
    {
        if (_document == null || Unblank())
        {
            return;
        }

        if (_atEnd)
        {
            _atEnd = false;
        }
        else if (_page > 0)
        {
            _page--;
        }

        Show();
    }

    public void GoTo(int page)
    {
        if (_document == null)
        {
            return;
        }

        Unblank();
        _atEnd = false;
        _page = Math.Clamp(page, 0, _document.PageCount - 1);
        Show();
    }

    private void Show()
    {
        if (_document == null)
        {
            return;
        }

        _endScreen.Visibility = _atEnd ? Visibility.Visible : Visibility.Collapsed;
        _slide.Visibility = _atEnd ? Visibility.Collapsed : Visibility.Visible;
        _counter.Text = _atEnd ? "End" : $"{_page + 1} / {_document.PageCount}";
        AutomationPropertiesHelper.SetName(this, _atEnd ? "Slide show, end" : $"Slide {_page + 1} of {_document.PageCount}");

        if (!_atEnd)
        {
            // Until the new slide is drawn the previous one stays up (no black flash), but it never
            // shows for long: the slides around this one are drawn ahead of time.
            if (_cache.TryGetValue(_page, out var ready))
            {
                Present(ready);
            }
            else
            {
                _ = RenderAsync(_page, PdfWorkPriority.Visible);
            }
        }

        // Draw ahead: the next two slides and the one before.
        foreach (int p in new[] { _page + 1, _page + 2, _page - 1 })
        {
            if (p >= 0 && p < _document.PageCount && !_cache.ContainsKey(p))
            {
                _ = RenderAsync(p, PdfWorkPriority.Background);
            }
        }
    }

    private void Present(WriteableBitmap bitmap)
    {
        double scale = XamlRoot?.RasterizationScale ?? 1;
        _slide.Source = bitmap;
        _slide.Width = bitmap.PixelWidth / scale;
        _slide.Height = bitmap.PixelHeight / scale;
    }

    // ---------------------------------------------------------------- drawing

    private (int Width, int Height) SlidePixels(int page)
    {
        var size = _document!.PageSizes[page];
        double fit = Math.Min(_screenPixels.Width / (double)size.Width, _screenPixels.Height / (double)size.Height);
        return (Math.Max(1, (int)Math.Round(size.Width * fit)), Math.Max(1, (int)Math.Round(size.Height * fit)));
    }

    private Task RenderAsync(int page, PdfWorkPriority priority)
    {
        if (_rendering.TryGetValue(page, out var running))
        {
            return running;
        }

        var task = RenderCoreAsync(page, priority);
        _rendering[page] = task;
        return task;
    }

    private async Task RenderCoreAsync(int page, PdfWorkPriority priority)
    {
        var document = _document;
        if (document == null || _screenPixels.Width <= 0)
        {
            _rendering.Remove(page);
            return;
        }

        var token = _renderCancel.Token;
        var (w, h) = SlidePixels(page);
        try
        {
            // Slides are shown as printed colours, never the reading view's dark or sepia paper.
            var bitmap = await document.RenderPageAsync(page, w, h, PdfRenderOptions.Annotations, priority, token);
            if (token.IsCancellationRequested || document != _document)
            {
                return;
            }

            var image = PageBitmaps.ToWriteableBitmap(bitmap);
            AddToCache(page, image);
            if (page == _page && !_atEnd)
            {
                Present(image);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
            // The document was closed while a slide was drawing.
        }
        catch (Exception ex)
        {
            Log.Error($"Drawing slide {page + 1} failed", ex);
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                _rendering.Remove(page);
            }
        }
    }

    private void AddToCache(int page, WriteableBitmap image)
    {
        _cache[page] = image;
        _cacheOrder.Remove(page);
        _cacheOrder.AddLast(page);
        while (_cacheOrder.Count > CacheSize)
        {
            // Drop the slide furthest from the one on screen.
            int far = _cacheOrder.OrderByDescending(p => Math.Abs(p - _page)).First();
            _cacheOrder.Remove(far);
            _cache.Remove(far);
        }
    }

    private void ClearCache()
    {
        _renderCancel.Cancel();
        _renderCancel.Dispose();
        _renderCancel = new CancellationTokenSource();
        _cache.Clear();
        _cacheOrder.Clear();
        _rendering.Clear();
        _links.Clear();
    }

    private void OnScreenSizeChanged()
    {
        double scale = XamlRoot?.RasterizationScale ?? 1;
        var pixels = ((int)Math.Round(ActualWidth * scale), (int)Math.Round(ActualHeight * scale));
        if (pixels == _screenPixels || pixels.Item1 <= 0 || pixels.Item2 <= 0)
        {
            return;
        }

        // A new screen size (going full screen, or moved to the projector): everything is redrawn to fit it.
        _screenPixels = pixels;
        if (_document != null)
        {
            var links = new Dictionary<int, Task<IReadOnlyList<PdfLink>>>(_links);
            ClearCache();
            foreach (var pair in links)
            {
                _links[pair.Key] = pair.Value; // links don't depend on size
            }

            Show();
        }
    }

    // ---------------------------------------------------------------- keyboard

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        e.Handled = true; // while presenting, every key belongs to the slide show
        if (IsDown(VirtualKey.Control) || IsDown(VirtualKey.Menu))
        {
            return;
        }

        var key = e.Key;
        int? digit = key switch
        {
            >= VirtualKey.Number0 and <= VirtualKey.Number9 => key - VirtualKey.Number0,
            >= VirtualKey.NumberPad0 and <= VirtualKey.NumberPad9 => key - VirtualKey.NumberPad0,
            _ => null,
        };
        if (digit is int d && !IsDown(VirtualKey.Shift))
        {
            // Type a slide number and press Enter, like PowerPoint.
            if (_jumpDigits.Length < 5)
            {
                _jumpDigits += d.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            ShowJumpHint();
            return;
        }

        if (_jumpDigits.Length > 0)
        {
            if (key == VirtualKey.Enter && int.TryParse(_jumpDigits, out int slide))
            {
                ClearJump();
                GoTo(slide - 1);
                return;
            }

            if (key is VirtualKey.Escape or VirtualKey.Back)
            {
                ClearJump();
                return;
            }

            ClearJump();
        }

        if (_atEnd && key is not (VirtualKey.Left or VirtualKey.Up or VirtualKey.PageUp or VirtualKey.Back or VirtualKey.P or VirtualKey.Home or VirtualKey.F5))
        {
            ExitRequested?.Invoke(this, EventArgs.Empty); // the end screen: any other key leaves
            return;
        }

        switch (key)
        {
            case VirtualKey.Right or VirtualKey.Down or VirtualKey.Space or VirtualKey.PageDown or VirtualKey.Enter or VirtualKey.N:
                Next();
                break;
            case VirtualKey.Left or VirtualKey.Up or VirtualKey.PageUp or VirtualKey.Back or VirtualKey.P:
                Previous();
                break;
            case VirtualKey.Home:
                GoTo(0);
                break;
            case VirtualKey.End:
                GoTo(int.MaxValue);
                break;
            case VirtualKey.B or (VirtualKey)190: // B or full stop: black screen (what clickers send)
                ToggleBlank(Microsoft.UI.Colors.Black);
                break;
            case VirtualKey.W or (VirtualKey)188: // W or comma: white screen
                ToggleBlank(Microsoft.UI.Colors.White);
                break;
            case VirtualKey.Escape:
                ExitRequested?.Invoke(this, EventArgs.Empty);
                break;
            case VirtualKey.F5:
                break; // a clicker's start button sends F5 again: already presenting, so nothing to do
            default:
                ShowChrome();
                break;
        }
    }

    private void ShowJumpHint()
    {
        _jumpText.Text = $"Go to slide {_jumpDigits}, then press Enter";
        _jumpHint.Visibility = Visibility.Visible;
    }

    private void ClearJump()
    {
        _jumpDigits = string.Empty;
        _jumpHint.Visibility = Visibility.Collapsed;
    }

    private void ToggleBlank(Windows.UI.Color colour)
    {
        if (_blank.Visibility == Visibility.Visible && _blank.Background is SolidColorBrush { Color: var c } && c == colour)
        {
            _blank.Visibility = Visibility.Collapsed;
            return;
        }

        _blank.Background = new SolidColorBrush(colour);
        _blank.Visibility = Visibility.Visible;
    }

    /// <summary>Next or back on a blank screen only brings the slide back. True if it did.</summary>
    private bool Unblank()
    {
        if (_blank.Visibility != Visibility.Visible)
        {
            return false;
        }

        _blank.Visibility = Visibility.Collapsed;
        return true;
    }

    // ---------------------------------------------------------------- pointer, touch, wheel

    private void OnTapped(object sender, TappedRoutedEventArgs e)
    {
        e.Handled = true;
        if (IsInChrome(e.OriginalSource))
        {
            return;
        }

        OnClickAt(e.GetPosition(_slide));
    }

    private async void OnClickAt(Windows.Foundation.Point point)
    {
        try
        {
            // A link on the slide is followed; a click anywhere else moves on.
            if (await LinkAtAsync(point) is { } link)
            {
                if (link.TargetPage is int target)
                {
                    GoTo(target);
                }
                else
                {
                    LinkActivated?.Invoke(this, link);
                }

                return;
            }

            Next();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log.Error("Slide show click failed", ex);
            Next();
        }
    }

    private async Task<PdfLink?> LinkAtAsync(Windows.Foundation.Point point)
    {
        if (_document == null || _atEnd || _blank.Visibility == Visibility.Visible || _slide.ActualWidth <= 0)
        {
            return null;
        }

        double x = point.X / _slide.ActualWidth, y = point.Y / _slide.ActualHeight;
        if (x < 0 || y < 0 || x > 1 || y > 1)
        {
            return null;
        }

        int page = _page;
        if (!_links.TryGetValue(page, out var task))
        {
            task = _document.GetLinksAsync(page);
            _links[page] = task;
        }

        var links = await task;
        return page == _page ? links.FirstOrDefault(l => l.Area.Contains(x, y)) : null;
    }

    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        e.Handled = true;
        if (IsDown(VirtualKey.Control))
        {
            return; // no zooming slides
        }

        // A precision touchpad sends dozens of small steps per flick. Add them up and move at most
        // one slide per short pause, so a single flick never races through the deck.
        _wheelDelta += e.GetCurrentPoint(this).Properties.MouseWheelDelta;
        if (Math.Abs(_wheelDelta) < 100 || DateTime.UtcNow - _lastWheelStep < WheelStepGap)
        {
            return;
        }

        bool forward = _wheelDelta < 0;
        _wheelDelta = 0;
        _lastWheelStep = DateTime.UtcNow;
        if (forward)
        {
            Next();
        }
        else
        {
            Previous();
        }
    }

    private void OnSwipe(object sender, ManipulationCompletedRoutedEventArgs e)
    {
        double dx = e.Cumulative.Translation.X;
        if (Math.Abs(dx) < 60)
        {
            return;
        }

        if (dx < 0)
        {
            Next();
        }
        else
        {
            Previous();
        }

        e.Handled = true;
    }

    private async void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(this).Position;
        if (Math.Abs(point.X - _lastPointer.X) + Math.Abs(point.Y - _lastPointer.Y) < 3)
        {
            return; // a projector remote or a resting hand jitters by a pixel; that isn't "moving the mouse"
        }

        _lastPointer = point;
        if (e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Mouse)
        {
            ShowChrome();
        }

        try
        {
            bool overLink = await LinkAtAsync(e.GetCurrentPoint(_slide).Position) != null;
            ProtectedCursor = InputSystemCursor.Create(overLink ? InputSystemCursorShape.Hand : InputSystemCursorShape.Arrow);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log.Error("Reading slide links failed", ex);
        }
    }

    // ---------------------------------------------------------------- controls and cursor

    private void ShowChrome()
    {
        SetCursorHidden(false);
        _chrome.Opacity = 1;
        _chrome.IsHitTestVisible = true;
        _hideTimer.Restart();
    }

    private void HideChrome()
    {
        if (_chrome.IsHitTestVisible && IsPointerOver(_chrome))
        {
            _hideTimer.Restart(); // don't pull the controls away from under the mouse
            return;
        }

        _chrome.Opacity = 0;
        _chrome.IsHitTestVisible = false;
        if (_document != null)
        {
            SetCursorHidden(true);
        }
    }

    private bool IsPointerOver(FrameworkElement element)
    {
        var bounds = element.TransformToVisual(this).TransformBounds(new Windows.Foundation.Rect(0, 0, element.ActualWidth, element.ActualHeight));
        return bounds.Contains(_lastPointer);
    }

    private bool IsInChrome(object source)
    {
        for (var d = source as DependencyObject; d != null; d = VisualTreeHelper.GetParent(d))
        {
            if (ReferenceEquals(d, _chrome))
            {
                return true;
            }
        }

        return false;
    }

    private Button ChromeButton(string glyph, string name, Action click)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 16, Foreground = White(0.92) },
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Width = 40,
            Height = 36,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(9),
            IsTabStop = false,
            AllowFocusOnInteraction = false, // keys keep going to the slide show
        };
        ToolTipService.SetToolTip(button, name);
        AutomationPropertiesHelper.SetName(button, name);
        button.Click += (_, _) =>
        {
            click();
            _hideTimer.Restart();
        };
        return button;
    }

    private void KeepFocus()
    {
        if (_document != null && XamlRoot != null && FocusManager.GetFocusedElement(XamlRoot) is not ContentDialog)
        {
            Focus(FocusState.Programmatic);
        }
    }

    private void SetCursorHidden(bool hidden)
    {
        if (hidden == _cursorHidden)
        {
            return;
        }

        // ShowCursor keeps a count, so it is only ever called in matched pairs.
        _cursorHidden = hidden;
        _ = ShowCursor(!hidden);
    }

    private static SolidColorBrush White(double opacity) =>
        new(Windows.UI.Color.FromArgb((byte)Math.Round(opacity * 255), 255, 255, 255));

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    // ---------------------------------------------------------------- keeping the screen on

    // A laptop that dims its screen or sleeps in the middle of a talk is the classic slide show failure.
    private static void KeepAwake(bool on) =>
        _ = SetThreadExecutionState(on ? EsContinuous | EsDisplayRequired | EsSystemRequired : EsContinuous);

    private const uint EsContinuous = 0x80000000;
    private const uint EsSystemRequired = 0x00000001;
    private const uint EsDisplayRequired = 0x00000002;

    [LibraryImport("kernel32.dll")]
    private static partial uint SetThreadExecutionState(uint flags);

    [LibraryImport("user32.dll")]
    private static partial int ShowCursor([MarshalAs(UnmanagedType.Bool)] bool show);

    private static class AutomationPropertiesHelper
    {
        public static void SetName(DependencyObject element, string name) =>
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(element, name);
    }

    /// <summary>A one-shot UI-thread timer that can be restarted.</summary>
    private sealed class DispatcherTimerLike
    {
        private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _timer;

        public DispatcherTimerLike(TimeSpan interval, Action tick)
        {
            _timer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
            _timer.Interval = interval;
            _timer.IsRepeating = false;
            _timer.Tick += (_, _) => tick();
        }

        public void Restart()
        {
            _timer.Stop();
            _timer.Start();
        }

        public void Stop() => _timer.Stop();
    }
}
