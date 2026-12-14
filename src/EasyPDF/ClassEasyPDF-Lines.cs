using System.Drawing;

namespace Shane32.EasyPDF;

public partial class PDFWriter
{
    /// <summary>
    /// The current X position measured in points.
    /// </summary>
    private float _currentX;
    /// <summary>
    /// The current Y position measured in points.
    /// </summary>
    private float _currentY;
    private float _polygonStartX;
    private float _polygonStartY;

    private bool _inLine;
    private bool _pathHasFillOpacity;
    private Color _foreColor = Color.Black;
    private Color _fillColor = Color.Black;

    /// <summary>
    /// When a document is initially created, this initializes <see cref="_content"/>
    /// with the proper settings to draw lines.
    /// </summary>
    private void _InitLineVars()
    {
        ForeColor = _foreColor;
        FillColor = _fillColor;
        _lastLineStyle = null;
    }

    /// <summary>
    /// Completes the current line being drawn.
    /// </summary>
    public PDFWriter FinishLine()
    {
        if (_inLine) {
            try {
                _content.Stroke();
            } finally {
                FinishPath();
            }
        }

        return this;
    }

    /// <summary>
    /// Completes the current line being drawn and updates the line style.
    /// </summary>
    private PDFWriter FinishLineAndUpdateLineStyle()
    {
        FinishLine();
        UpdateLineStyle();

        return this;
    }

    /// <summary>
    /// Closes the current polygon being drawn, either bordering or filling it.
    /// Sets the current position to the start of the polygon.
    /// </summary>
    /// <param name="border">Draws a border around the polygon with the current <see cref="ForeColor"/>.</param>
    /// <param name="fill">Fills the polygon with the current <see cref="FillColor"/>.</param>
    /// <param name="eoFill">Uses the even-odd fill rule to fill polygons with overlapping boundaries.</param>
    public PDFWriter FinishPolygon(bool border, bool fill, bool eoFill = false)
    {
        UpdateLineStyle();
        if (_inLine) {
            try {
                if (border) {
                    if (eoFill) {
                        _content.ClosePathEoFillStroke();
                    } else if (fill) {
                        _content.ClosePathFillStroke();
                    } else {
                        _content.ClosePathStroke();
                    }
                } else if (eoFill) {
                    _content.EoFill();
                } else if (fill) {
                    _content.Fill();
                } else {
                    _content.NewPath();
                }
            } finally {
                _currentX = _polygonStartX;
                _currentY = _polygonStartY;
                FinishPath();
            }
        }

        return this;
    }

    /// <summary>
    /// Gets or sets the color used for printing text, lines and borders.
    /// </summary>
    public Color ForeColor {
        get => _foreColor;

        set {
            FinishLineAndUpdateLineStyle();
            _foreColor = value;
            _content2?.SetColorStroke(value.ToiTextSharpColor());
        }
    }

    /// <summary>
    /// Gets or sets the color used for filling polygons.
    /// </summary>
    public Color FillColor {
        get => _fillColor;

        set {
            FinishLineAndUpdateLineStyle();
            _fillColor = value;
            _content2?.SetColorFill(value.ToiTextSharpColor());
        }
    }

    /// <summary>
    /// Gets or sets the current line style.
    /// </summary>
    public LineStyle LineStyle { get; set; } = new();

    private LineStyle? _lastLineStyle;
    private ScaleModes _lastScaleMode = ScaleModes.Points;
    private void UpdateLineStyle()
    {
        var force = _lastLineStyle == null || _lastScaleMode != _scaleMode;
        if (force || _lastLineStyle != LineStyle) {
            FinishLine();
            if (force || _lastLineStyle!.CapStyle != LineStyle.CapStyle) {
                _content.SetLineCap((int)LineStyle.CapStyle);
            }
            if (force || _lastLineStyle!.JoinStyle != LineStyle.JoinStyle) {
                _content.SetLineJoin((int)LineStyle.JoinStyle);
            }
            if (force || _lastLineStyle!.Width != LineStyle.Width) {
                _content.SetLineWidth(LineStyle.Width);
                force = true;
            }
            if (force || _lastLineStyle!.DashStyle != LineStyle.DashStyle) {
                var lineWidth = LineStyle.Width;
                _content.SetLineDash(LineStyle.DashStyle.MultipliedArray(lineWidth), LineStyle.DashStyle.MultipliedPhase(lineWidth));
            }
            _lastLineStyle = LineStyle with { };
            _lastScaleMode = _scaleMode;
        }
    }

    /// <summary>
    /// Gets or sets the current X coordinate of the page, with 0 representing the left edge of the page's margins.
    /// </summary>
    public float CurrentX {
        get => _TranslateRev(_currentX);

        set {
            FinishLine();
            _currentX = _Translate(value);
        }
    }

    /// <summary>
    /// Gets or sets the current Y coordinate of the page, with 0 representing the top edge of the page's margins.
    /// </summary>
    public float CurrentY {
        get => _TranslateRev(_currentY);

        set {
            FinishLine();
            _currentY = _Translate(value);
        }
    }

    /// <summary>
    /// Gets or sets the current position as an offset from the page's margins.
    /// </summary>
    public PointF Position {
        get => new PointF(_TranslateRev(_currentX), _TranslateRev(_currentY));

        set {
            FinishLine();
            _currentX = _Translate(value.X);
            _currentY = _Translate(value.Y);
        }
    }

    /// <summary>
    /// Moves the current position to the specified coordinates relative to the current position.
    /// </summary>
    public PDFWriter OffsetTo(float offsetX, float offsetY)
    {
        FinishLine();
        _currentX += _Translate(offsetX);
        _currentY += _Translate(offsetY);
        return this;
    }

    /// <summary>
    /// Moves the current position to the specified coordinates.
    /// </summary>
    public PDFWriter MoveTo(float x, float y)
        => MoveTo(new PointF(x, y));

    /// <inheritdoc cref="MoveTo(float, float)"/>
    public PDFWriter MoveTo(PointF position)
    {
        Position = position;
        return this;
    }

    private void StartOrContinuePolygon()
    {
        UpdateLineStyle();
        if (!_inLine) {
            // The graphics state must be set before the PDF path begins.
            _pathHasFillOpacity = BeginShapeFillOpacity();
            _content.MoveTo(_currentX, _currentY);
            _polygonStartX = _currentX;
            _polygonStartY = _currentY;
        }
    }

    private void FinishPath()
    {
        _inLine = false;
        if (_pathHasFillOpacity) {
            _pathHasFillOpacity = false;
            _content.RestoreState();
        }
    }

    /// <summary>
    /// Draws or continues a line from the current position to the specified coordinates.
    /// </summary>
    public PDFWriter LineTo(float offsetX, float offsetY)
    {
        StartOrContinuePolygon();
        var x2 = _currentX + _Translate(offsetX);
        var y2 = _currentY + _Translate(offsetY);

        _content.LineTo(x2, y2);
        _inLine = true;
        _currentX = x2;
        _currentY = y2;
        return this;
    }

    /// <summary>
    /// Draws a rectangle of the specified size, and then draws another rectangle inset by the specified amount.
    /// Current position is unchanged.
    /// </summary>
    public PDFWriter RectangleDualOffset(float width, float height, float inset, float borderRadius = 0f)
    {
        var currentX = _currentX;
        var currentY = _currentY;
        Rectangle(width, height, borderRadius);
        var insetPoints = _Translate(inset);
        _currentX = currentX + insetPoints;
        _currentY = currentY + insetPoints;
        Rectangle(width - inset * 2, height - inset * 2, borderRadius);
        _currentX = currentX;
        _currentY = currentY;
        return this;
    }

    /// <summary>
    /// Draws a rectangle of the specified size, optionally with rounded corners.
    /// Current position is unchanged.
    /// </summary>
    /// <param name="width">The width of the rectangle.</param>
    /// <param name="height">The height of the rectangle.</param>
    /// <param name="borderRadius">The amount of radius to apply to the corners.</param>
    /// <param name="fill">Fills the rectange with the current <see cref="FillColor"/>.</param>
    /// <param name="border">Draws a border on the rectangle with the current <see cref="ForeColor"/>.</param>
    public PDFWriter Rectangle(float width, float height, float borderRadius = 0f, bool fill = false, bool border = true)
        => Rectangle(width, height, borderRadius, fill, border, applyFillOpacity: true);

    private PDFWriter Rectangle(float width, float height, float borderRadius, bool fill, bool border, bool applyFillOpacity)
    {
        FinishLineAndUpdateLineStyle();

        var widthPoints = _Translate(width);
        var heightPoints = _Translate(height);

        if (!(fill || border))
            return this;

        var restore = fill && applyFillOpacity && BeginShapeFillOpacity();
        try {
            if (borderRadius == 0f) {
                _content.Rectangle(_currentX, _currentY, widthPoints, heightPoints);
            } else {
                _content.RoundRectangle(_currentX, _currentY, widthPoints, heightPoints, _Translate(borderRadius));
            }
            PaintShape(border, fill);
        } finally {
            if (restore)
                _content.RestoreState();
        }

        return this;
    }

    private void PaintShape(bool border, bool fill)
    {
        if (border) {
            if (fill)
                _content.FillStroke();
            else
                _content.Stroke();
        } else {
            _content.Fill();
        }
    }

    /// <summary>
    /// Draws or continues a line as a curve from the current position to the specified offset coordinates.
    /// </summary>
    /// <param name="offsetX">The X offset coordinate.</param>
    /// <param name="offsetY">The Y offset coordinate.</param>
    /// <param name="fromSide">Controls if this is a inner or outer curve.</param>
    /// <param name="bulge">Controls the amount of curvature. The default value is for a 90 degree curve and equals <c>(float)(4d * (Math.Pow(2d, 0.5d) - 1d) / 3d)</c>.</param>
    public PDFWriter CornerTo(float offsetX, float offsetY, bool fromSide, float bulge = 0.5522847498307936f) // 0.5522847498307936f = (float)(4d * (Math.Pow(2d, 0.5d) - 1d) / 3d);
        => CornerTo(offsetX, offsetY, fromSide, bulge, bulge);

    /// <summary>
    /// Draws or continues a line as a curve from the current position to the specified offset coordinates.
    /// </summary>
    /// <param name="offsetX">The X offset coordinate.</param>
    /// <param name="offsetY">The Y offset coordinate.</param>
    /// <param name="fromSide">Controls if this is a inner or outer curve.</param>
    /// <param name="bulgeHorizontal">Controls the amount of curvature.</param>
    /// <param name="bulgeVertical">Controls the amount of curvature.</param>
    public PDFWriter CornerTo(float offsetX, float offsetY, bool fromSide, float bulgeHorizontal, float bulgeVertical)
    {
        StartOrContinuePolygon();
        var x2 = _currentX + _Translate(offsetX);
        var y2 = _currentY + _Translate(offsetY);

        if (fromSide) {
            _content.CurveTo(_currentX, (y2 - _currentY) * bulgeVertical + _currentY, x2 - (x2 - _currentX) * bulgeHorizontal, y2, x2, y2);
        } else {
            _content.CurveTo((x2 - _currentX) * bulgeHorizontal + _currentX, _currentY, x2, y2 - (y2 - _currentY) * bulgeVertical, x2, y2);
        }

        _inLine = true;
        _currentX = x2;
        _currentY = y2;
        return this;
    }

    /// <summary>
    /// Draws a bezier curve starting at the current position to (<paramref name="x4"/>, <paramref name="y4"/>) with
    /// (<paramref name="x2"/>, <paramref name="y2"/>) and (<paramref name="x3"/>, <paramref name="y3"/>) as control points.
    /// All coordinates are offsets from the current position.
    /// </summary>
    public PDFWriter BezierTo(float x2, float y2, float x3, float y3, float x4, float y4)
    {
        StartOrContinuePolygon();
        x2 = _currentX + _Translate(x2);
        y2 = _currentY + _Translate(y2);
        x3 = _currentX + _Translate(x3);
        y3 = _currentY + _Translate(y3);
        x4 = _currentX + _Translate(x4);
        y4 = _currentY + _Translate(y4);
        _content.CurveTo(x2, y2, x3, y3, x4, y4);
        _inLine = true;
        _currentX = x4;
        _currentY = y4;
        return this;
    }

    /// <summary>
    /// Draws a bezier curve starting at the current position to (<paramref name="x4"/>, <paramref name="y4"/>) with
    /// (<paramref name="x2"/>, <paramref name="y2"/>) as a control point.
    /// All coordinates are offsets from the current position.
    /// </summary>
    public PDFWriter BezierTo(float x2, float y2, float x4, float y4)
    {
        StartOrContinuePolygon();
        x2 = _currentX + _Translate(x2);
        y2 = _currentY + _Translate(y2);
        x4 = _currentX + _Translate(x4);
        y4 = _currentY + _Translate(y4);
        _content.CurveTo(x2, y2, x4, y4);
        _inLine = true;
        _currentX = x4;
        _currentY = y4;
        return this;
    }

    /// <summary>
    /// Draws a circle centered at the specified position with a specified radius.
    /// </summary>
    /// <param name="radius">The radius of the circle.</param>
    /// <param name="fill">Fills the circle with the current <see cref="FillColor"/>.</param>
    /// <param name="border">Draws a border on the circle with the current <see cref="ForeColor"/>.</param>
    public PDFWriter Circle(float radius, bool border = true, bool fill = false)
    {
        FinishLineAndUpdateLineStyle();
        if (!(border || fill))
            return this;

        var restore = fill && BeginShapeFillOpacity();
        try {
            _content.Circle(_currentX, _currentY, _Translate(radius));
            PaintShape(border, fill);
        } finally {
            if (restore)
                _content.RestoreState();
        }

        return this;
    }
}
