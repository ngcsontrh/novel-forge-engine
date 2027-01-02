using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace NovelForgeEngine.Desktop.Controls;

/// <summary>
/// Non-interactive overlay that paints search match highlights on top of a target <see cref="TextBox"/>.
/// </summary>
internal sealed class EditorSearchHighlightOverlay : Control
{
    private static readonly IBrush MatchFillBrush = new SolidColorBrush(Color.FromArgb(0x55, 0xF5, 0x9E, 0x0B));
    private static readonly IBrush ActiveMatchFillBrush = new SolidColorBrush(Color.FromArgb(0x99, 0xF9, 0x73, 0x16));
    private static readonly IPen ActiveMatchBorderPen = new Pen(new SolidColorBrush(Color.FromArgb(0xDD, 0xFB, 0x92, 0x3C)), 1.2);

    private TextBox? _targetTextBox;
    private ScrollViewer? _scrollViewer;
    private TextPresenter? _textPresenter;
    private IReadOnlyList<(int Start, int Length, bool IsActive)> _highlights = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="EditorSearchHighlightOverlay"/> class.
    /// </summary>
    public EditorSearchHighlightOverlay()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
    }

    /// <summary>
    /// Attaches this overlay to the specified <see cref="TextBox"/> so highlights follow scrolling and edits.
    /// </summary>
    /// <param name="textBox">The editor text box to track.</param>
    public void Attach(TextBox textBox)
    {
        Detach();
        _targetTextBox = textBox;
        _targetTextBox.PropertyChanged += OnTextBoxPropertyChanged;
        _targetTextBox.LayoutUpdated += OnTargetLayoutUpdated;
        ResolveTemplateParts();
        InvalidateVisual();
    }

    /// <summary>
    /// Detaches from the tracked <see cref="TextBox"/> and clears event subscriptions.
    /// </summary>
    public void Detach()
    {
        if (_scrollViewer is not null)
        {
            _scrollViewer.ScrollChanged -= OnScrollChanged;
            _scrollViewer = null;
        }

        _textPresenter = null;

        if (_targetTextBox is not null)
        {
            _targetTextBox.PropertyChanged -= OnTextBoxPropertyChanged;
            _targetTextBox.LayoutUpdated -= OnTargetLayoutUpdated;
            _targetTextBox = null;
        }
    }

    /// <summary>
    /// Replaces the currently rendered highlight spans.
    /// </summary>
    /// <param name="highlights">Character ranges to highlight, marking the active occurrence.</param>
    public void SetHighlights(IReadOnlyList<(int Start, int Length, bool IsActive)> highlights)
    {
        _highlights = highlights;
        InvalidateVisual();
    }

    /// <summary>
    /// Scrolls the tracked <see cref="TextBox"/> so that the specified character range is visible.
    /// </summary>
    /// <param name="start">Zero-based start index.</param>
    /// <param name="length">Length of the range.</param>
    public void ScrollToRange(int start, int length)
    {
        ResolveTemplateParts();
        if (_textPresenter is null || _scrollViewer is null || _targetTextBox is null)
            return;

        string text = _targetTextBox.Text ?? string.Empty;
        if (text.Length == 0)
            return;

        int safeStart = Math.Clamp(start, 0, text.Length);
        int safeLen = Math.Clamp(length, 0, text.Length - safeStart);
        var layout = _textPresenter.TextLayout;
        if (layout is null)
            return;

        using var enumerator = layout.HitTestTextRange(safeStart, safeLen).GetEnumerator();
        if (!enumerator.MoveNext())
            return;

        var rect = enumerator.Current;
        double viewportHeight = _scrollViewer.Viewport.Height;
        double currentOffsetY = _scrollViewer.Offset.Y;

        if (viewportHeight <= 0)
            return;

        if (rect.Top < currentOffsetY || rect.Bottom > currentOffsetY + viewportHeight)
        {
            double targetY = Math.Max(0, rect.Top - (viewportHeight * 0.35));
            _scrollViewer.Offset = new Vector(_scrollViewer.Offset.X, targetY);
        }
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (_highlights.Count == 0 || _targetTextBox is null)
            return;

        ResolveTemplateParts();
        if (_textPresenter is null)
            return;

        var layout = _textPresenter.TextLayout;
        if (layout is null)
            return;

        var origin = _textPresenter.TranslatePoint(default, this);
        if (origin is null)
            return;

        var clipRect = _scrollViewer?.TranslatePoint(default, this) is { } svOrigin && _scrollViewer is not null
            ? new Rect(svOrigin, new Size(_scrollViewer.Viewport.Width, _scrollViewer.Viewport.Height))
            : new Rect(Bounds.Size);

        string text = _targetTextBox.Text ?? string.Empty;
        if (text.Length == 0)
            return;

        using (context.PushClip(clipRect))
        using (context.PushTransform(Matrix.CreateTranslation(origin.Value.X, origin.Value.Y)))
        {
            for (int i = 0; i < _highlights.Count; i++)
            {
                var (start, length, isActive) = _highlights[i];
                if (start < 0 || length <= 0 || start >= text.Length)
                    continue;

                int safeLength = Math.Min(length, text.Length - start);
                var brush = isActive ? ActiveMatchFillBrush : MatchFillBrush;
                var pen = isActive ? ActiveMatchBorderPen : null;

                foreach (var rect in layout.HitTestTextRange(start, safeLength))
                {
                    if (rect.Width <= 0 || rect.Height <= 0)
                        continue;

                    // Skip rects completely outside vertical viewport for large chapters.
                    double topInOverlay = rect.Top + origin.Value.Y;
                    double bottomInOverlay = rect.Bottom + origin.Value.Y;
                    if (bottomInOverlay < clipRect.Top || topInOverlay > clipRect.Bottom)
                        continue;

                    context.DrawRectangle(brush, pen, rect, radiusX: 2, radiusY: 2);
                }
            }
        }
    }

    private void ResolveTemplateParts()
    {
        if (_targetTextBox is null)
            return;

        if (_scrollViewer is null)
        {
            _scrollViewer = _targetTextBox.FindDescendantOfType<ScrollViewer>();
            if (_scrollViewer is not null)
                _scrollViewer.ScrollChanged += OnScrollChanged;
        }

        _textPresenter ??= _targetTextBox.FindDescendantOfType<TextPresenter>();
    }

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e) => InvalidateVisual();

    private void OnTargetLayoutUpdated(object? sender, EventArgs e)
    {
        if (_highlights.Count > 0)
            InvalidateVisual();
    }

    private void OnTextBoxPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TextBox.TextProperty || e.Property == TemplatedControl.FontSizeProperty)
            InvalidateVisual();
    }
}
