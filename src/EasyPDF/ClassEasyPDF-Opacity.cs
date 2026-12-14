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
    /// Gets or sets the PDF stroking opacity (<c>CA</c>) from 0 (transparent) to 1 (opaque, the default).
    /// This also supplies the nonstroking opacity when <see cref="FillOpacity"/> is <see langword="null"/>.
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
    /// Gets or sets the PDF nonstroking opacity (<c>ca</c>) from 0 to 1 for shape fills, text fills,
    /// pictures, barcodes, and QR codes. Set to <see langword="null"/> to inherit <see cref="Opacity"/>.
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

    private void ApplyOpacity()
    {
        var opacity = (Stroke: _opacity, Fill: _fillOpacity ?? _opacity);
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
