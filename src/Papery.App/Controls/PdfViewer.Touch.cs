using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Papery.Core.Viewing;
using Windows.Foundation;

namespace Papery.Controls;

/// <summary>
/// Touch, pen and the mouse habits people bring from other apps.
/// </summary>
/// <remarks>
/// With no tool chosen a finger scrolls and pinches natively (the ScrollViewer does it, smoothly, off the
/// UI thread); a tap follows a link, a double-tap zooms, and press-and-hold selects a word. With a tool
/// chosen (sign, tick, draw, highlight) one finger goes to the tool like a pen would: the pages opt out of
/// the ScrollViewer's own touch handling, and two fingers pan and pinch here instead, cancelling the stroke.
/// The middle mouse button drags the pages, and the mouse's back and forward buttons retrace jumps.
/// </remarks>
public sealed partial class PdfViewer
{
    private readonly HashSet<uint> _touches = [];
    private bool _twoFingers;
    private Point? _panStart;
    private (double X, double Y) _panOffsets;
    private (DateTime At, PageVisual Visual, Point Point) _lastDoubleClick;

    /// <summary>A tool (or marking text) is waiting for input, so a finger draws instead of scrolling.</summary>
    private bool TouchGoesToTool => _tool != null || _markTextOnSelect;

    private void InitializeTouchAndMouse()
    {
        // Seen even when a page has already handled the press, so the middle and side buttons work everywhere.
        _scroll.AddHandler(PointerPressedEvent, new PointerEventHandler(OnScrollPointerPressed), handledEventsToo: true);
        _scroll.AddHandler(PointerMovedEvent, new PointerEventHandler(OnScrollPointerMoved), handledEventsToo: true);
        _scroll.AddHandler(PointerReleasedEvent, new PointerEventHandler(OnScrollPointerReleased), handledEventsToo: true);
        _scroll.PointerCaptureLost += (_, _) => EndPan();
    }

    private void AttachTouchHandlers(PageVisual visual)
    {
        visual.ManipulationMode = TouchGoesToTool ? ManipulationModes.All : ManipulationModes.System;
        visual.ManipulationStarting += (_, e) => e.Container = _scroll; // a steady frame: the pages move as they pan
        visual.ManipulationDelta += OnPageManipulationDelta;
        visual.Tapped += OnPageTapped;
        visual.Holding += OnPageHolding;
        visual.PointerReleased += ForgetTouch;
        visual.PointerCanceled += ForgetTouch;
        visual.PointerCaptureLost += ForgetTouch;
    }

    private void UpdateTouchMode()
    {
        var mode = TouchGoesToTool ? ManipulationModes.All : ManipulationModes.System;
        foreach (var visual in _visuals.Values.Concat(_pool))
        {
            visual.ManipulationMode = mode;
        }
    }

    // ---------------------------------------------------------------- fingers with a tool chosen

    /// <summary>Counts fingers. True when a second one landed: the stroke is dropped and the fingers pan and zoom.</summary>
    private bool NoteTouchPressed(PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Touch)
        {
            return false;
        }

        _touches.Add(e.Pointer.PointerId);
        if (_touches.Count < 2 || !TouchGoesToTool)
        {
            return false;
        }

        _twoFingers = true;
        _tool?.Cancel();
        _toolVisual?.ReleasePointerCaptures();
        _toolVisual = null;
        _pressVisual?.ReleasePointerCaptures();
        _pressVisual = null;
        e.Handled = true;
        return true;
    }

    private void ForgetTouch(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Touch)
        {
            return;
        }

        _touches.Remove(e.Pointer.PointerId);
        if (_touches.Count == 0)
        {
            _twoFingers = false;
        }
    }

    private void OnPageManipulationDelta(object sender, ManipulationDeltaRoutedEventArgs e)
    {
        if (!_twoFingers)
        {
            return; // one finger is drawing
        }

        double old = TargetZoom;
        double zoom = Zoom.Clamp(old * e.Delta.Scale);
        if (Math.Abs(zoom - old) > 0.0001)
        {
            FitMode = FitMode.None;
        }

        // Keep the point between the fingers under the fingers while they move apart and along.
        var at = e.Position;
        double contentX = (_scroll.HorizontalOffset + at.X) / old;
        double contentY = (_scroll.VerticalOffset + at.Y) / old;
        _pendingZoom = zoom;
        _scroll.ChangeView(
            Math.Max(0, (contentX * zoom) - at.X - e.Delta.Translation.X),
            Math.Max(0, (contentY * zoom) - at.Y - e.Delta.Translation.Y),
            (float)zoom,
            true);
        e.Handled = true;
    }

    // ---------------------------------------------------------------- fingers with no tool

    /// <summary>A finger tap: follow a link, or clear a selection. (A mouse or pen click is handled on press and release.)</summary>
    private async void OnPageTapped(object sender, TappedRoutedEventArgs e)
    {
        if (e.PointerDeviceType != PointerDeviceType.Touch || TouchGoesToTool || _document == null)
        {
            return;
        }

        var visual = (PageVisual)sender;
        var (x, y) = Normalize(visual, e.GetPosition(visual));
        try
        {
            if (await LinkAtAsync(visual.PageIndex, x, y) is { } link)
            {
                LinkClicked?.Invoke(this, link);
            }
            else
            {
                ClearSelection();
            }
        }
        catch (Exception ex) when (ex is ObjectDisposedException or InvalidDataException)
        {
        }
    }

    /// <summary>Press and hold with a finger selects the word underneath; the Copy menu follows on release.</summary>
    private async void OnPageHolding(object sender, HoldingRoutedEventArgs e)
    {
        if (e.PointerDeviceType != PointerDeviceType.Touch || e.HoldingState != Microsoft.UI.Input.HoldingState.Started || TouchGoesToTool || _document == null)
        {
            return;
        }

        var visual = (PageVisual)sender;
        var (x, y) = Normalize(visual, e.GetPosition(visual));
        try
        {
            int index = await _document.GetCharIndexAtAsync(visual.PageIndex, x, y);
            if (index >= 0 && _document is { } open)
            {
                SetSelection(await open.GetWordAtAsync(visual.PageIndex, index));
            }
        }
        catch (Exception ex) when (ex is ObjectDisposedException or InvalidDataException)
        {
        }
    }

    /// <summary>Double-tap: in to a comfortable reading size around the finger, or back out to the page width.</summary>
    private void ToggleTouchZoom(Point at)
    {
        if (_layout == null)
        {
            return;
        }

        double fit = FitWidthForCurrentRow();
        if (_scroll.ZoomFactor > fit * 1.4)
        {
            SetFitMode(FitMode.Width);
            return;
        }

        FitMode = FitMode.None;
        ZoomAround(Math.Min(fit * 2, Zoom.Max), at);
        ZoomChanged?.Invoke(this, EventArgs.Empty);
    }

    // ---------------------------------------------------------------- the mouse's other buttons

    private void OnScrollPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(_scroll);
        var buttons = point.Properties;
        if (buttons.IsXButton1Pressed)
        {
            GoBack(); // the mouse's back button, as in a browser
            e.Handled = true;
        }
        else if (buttons.IsXButton2Pressed)
        {
            GoForward();
            e.Handled = true;
        }
        else if (buttons.IsMiddleButtonPressed && _document != null)
        {
            // Middle button: grab the pages and drag them, like a hand tool.
            _panStart = point.Position;
            _panOffsets = (_scroll.HorizontalOffset, _scroll.VerticalOffset);
            _scroll.CapturePointer(e.Pointer);
            ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeAll);
            e.Handled = true;
        }
    }

    private void OnScrollPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_panStart is not { } start)
        {
            return;
        }

        var now = e.GetCurrentPoint(_scroll).Position;
        _scroll.ChangeView(_panOffsets.X - (now.X - start.X), _panOffsets.Y - (now.Y - start.Y), null, true);
        e.Handled = true;
    }

    private void OnScrollPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_panStart != null)
        {
            _scroll.ReleasePointerCapture(e.Pointer);
            EndPan();
            e.Handled = true;
        }
    }

    private void EndPan()
    {
        if (_panStart != null)
        {
            _panStart = null;
            ProtectedCursor = null;
        }
    }

    // ---------------------------------------------------------------- triple-click

    /// <summary>A third click soon after a double-click, in the same place: select the whole line.</summary>
    private bool IsTripleClick(PageVisual visual, Point at) =>
        _lastDoubleClick.Visual == visual
        && DateTime.UtcNow - _lastDoubleClick.At < TimeSpan.FromMilliseconds(500)
        && Math.Abs(at.X - _lastDoubleClick.Point.X) + Math.Abs(at.Y - _lastDoubleClick.Point.Y) < 6;
}
