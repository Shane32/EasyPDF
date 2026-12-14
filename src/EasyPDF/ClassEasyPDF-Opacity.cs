using iTextSharp.text.pdf;
using iTextPdfWriter = iTextSharp.text.pdf.PdfWriter;

namespace Shane32.EasyPDF;

public partial class PDFWriter
{
    private float _opacity = 1f;
    private float? _fillOpacity;
    private (float Stroke, float Fill) _appliedOpacity = (1f, 1f);
    private Dictionary<(float Stroke, float Fill), PdfGState>? _opacityStates;

    /// <summary>
    /// Gets or sets the default drawing opacity for lines, shape borders and fills, text, pictures,
    /// barcodes, and QR codes. Values range from 0 (transparent) to 1 (opaque, the default).
    /// </summary>
    public float Opacity {
        get => _opacity;
        set {
            ValidateOpacity(value, nameof(Opacity));
            if (_opacity == value)
                return;

            FinishLine();
            _opacity = value;
        }
    }

    /// <summary>
    /// Gets or sets an opacity from 0 to 1 for shape fills. Set to <see langword="null"/> to use
    /// <see cref="Opacity"/> for shape fills. Strokes, text, pictures, barcodes, and QR codes use
    /// <see cref="Opacity"/>.
    /// </summary>
    public float? FillOpacity {
        get => _fillOpacity;
        set {
            if (value.HasValue)
                ValidateOpacity(value.Value, nameof(FillOpacity));
            if (_fillOpacity == value)
                return;

            FinishLine();
            _fillOpacity = value;
        }
    }

    private static void ValidateOpacity(float value, string propertyName)
    {
        if (!(value >= 0f && value <= 1f))
            throw new ArgumentOutOfRangeException(propertyName, value, "Opacity must be between 0 and 1.");
    }

    private void ResetAppliedOpacity() => _appliedOpacity = (1f, 1f);

    private void ApplyOpacity(bool useFillOpacity = false)
    {
        var opacity = (Stroke: _opacity, Fill: useFillOpacity ? _fillOpacity ?? _opacity : _opacity);
        if (_appliedOpacity == opacity)
            return;

        _content.SetGState(GetOpacityState(opacity.Stroke, opacity.Fill));
        _appliedOpacity = opacity;
    }

    private PdfGState GetOpacityState(float stroke, float fill)
    {
        if (stroke < 1f || fill < 1f)
            EnableTransparency();

        _opacityStates ??= new();
        if (!_opacityStates.TryGetValue((stroke, fill), out var state)) {
            state = new PdfGState { StrokeOpacity = stroke, FillOpacity = fill };
            _opacityStates.Add((stroke, fill), state);
        }

        return state;
    }

    private void EnableTransparency()
    {
        if (_stamper == null) {
            _content.PdfWriter.SetAtLeastPdfVersion(iTextPdfWriter.VERSION_1_4);
        } else {
            // The stamper has already written the header and uses the source catalog.
            var reader = _stamper.Reader;
            var catalog = reader.Catalog;
            if (reader.PdfVersion < iTextPdfWriter.VERSION_1_4 && string.CompareOrdinal(catalog.GetAsName(PdfName.Version)?.ToString(), "/1.4") < 0)
                catalog.Put(PdfName.Version, new PdfName("1.4"));
        }
    }
}
