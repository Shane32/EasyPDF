using System.Drawing;

namespace Shane32.EasyPDF;

public partial class PDFWriter
{
    private ClipScope? _activeClip;

    /// <summary>
    /// Clips drawing to the current path without drawing it. Has no effect if no path is active.
    /// </summary>
    /// <returns>A scope that restores the previous clip on disposal.</returns>
    public IDisposable Clip()
    {
        if (!_inLine)
            return ClipScope.Empty;

        // The graphics-state save must precede the first path operator.
        var buffer = _content.InternalBuffer;
        var path = new byte[buffer.Size - _pathStart];
        Buffer.BlockCopy(buffer.Buffer, _pathStart, path, 0, path.Length);
        buffer.Size = _pathStart;

        var scope = SaveClipState();
        buffer.Append(path);
        ApplyClip();
        _inLine = false;
        return scope;
    }

    /// <summary>
    /// Clips drawing to the specified rectangle relative to the page margins in the current scale mode.
    /// </summary>
    /// <returns>A scope that restores the previous clip on disposal.</returns>
    public IDisposable Clip(RectangleF rectangle)
    {
        FinishLine();
        var scope = SaveClipState();
        _content.Rectangle(_Translate(rectangle.X), _Translate(rectangle.Y), _Translate(rectangle.Width), _Translate(rectangle.Height));
        ApplyClip();
        return scope;
    }

    private ClipScope SaveClipState()
    {
        var scope = new ClipScope(this);
        _content.SaveState();
        _activeClip = scope;
        return scope;
    }

    private void ApplyClip()
    {
        _content.Clip();
        _content.NewPath();
    }

    private void RestoreClips(ClipScope? scope = null)
    {
        if (_activeClip == null)
            return;

        FinishLine();
        ClipScope restored;
        do {
            restored = _activeClip;
            _content.RestoreState();
            _activeClip = restored.Detach();
        } while (_activeClip != null && restored != scope);

        _lastLineStyle = restored.LineStyle;
        _lastScaleMode = restored.ScaleMode;
        _appliedOpacity = restored.Opacity;

        if (scope == null)
            return;

        if (_foreColor != restored.ForeColor)
            _content.SetColorStroke(_foreColor.ToiTextSharpColor());
        if (_fillColor != restored.FillColor)
            _content.SetColorFill(_fillColor.ToiTextSharpColor());
        if (_marginOffset != restored.MarginOffset)
            _content.ConcatCtm(1f, 0f, 0f, 1f, _marginOffset.X - restored.MarginOffset.X, _marginOffset.Y - restored.MarginOffset.Y);
    }

    private sealed class ClipScope : IDisposable
    {
        public static ClipScope Empty { get; } = new();

        private PDFWriter? _writer;
        private ClipScope? _parent;
        public LineStyle? LineStyle { get; }
        public ScaleModes ScaleMode { get; }
        public (float Stroke, float Fill) Opacity { get; }
        public Color ForeColor { get; }
        public Color FillColor { get; }
        public PointF MarginOffset { get; }

        private ClipScope()
        {
        }

        public ClipScope(PDFWriter writer)
        {
            _writer = writer;
            _parent = writer._activeClip;
            LineStyle = writer._lastLineStyle;
            ScaleMode = writer._lastScaleMode;
            Opacity = writer._appliedOpacity;
            ForeColor = writer._foreColor;
            FillColor = writer._fillColor;
            MarginOffset = writer._marginOffset;
        }

        public ClipScope? Detach()
        {
            var parent = _parent;
            _parent = null;
            _writer = null;
            return parent;
        }

        public void Dispose() => _writer?.RestoreClips(this);
    }
}
