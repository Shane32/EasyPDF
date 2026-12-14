using iTextSharp.text.pdf;
using Image = iTextSharp.text.Image;

namespace Tests;

public class OpacityTests
{
    [Fact]
    public void AppliesStrokeAndNonstrokingOpacityToDrawingOperations()
    {
        using var writer = new PDFWriter { ScaleMode = ScaleModes.Points, Opacity = 0.5f };
        writer.NewPage(300, 300, false);
        writer.FillOpacity = 0.25f;
        var image = Image.GetInstance(1, 1, 1, 8, new byte[] { 0 });

        writer.Rectangle(50, 25, fill: true);
        writer.MoveTo(60, 0).PaintPicture(image);
        writer.MoveTo(0, 35).WriteLine("Draft");
        writer.MoveTo(0, 50).Barcode("Draft");
        writer.MoveTo(0, 80).QRCode("Draft");
        writer.MoveTo(200, 35).LineTo(10, 0).LineTo(0, 10).FinishPolygon(true, true);
        writer.MoveTo(250, 35).LineTo(10, 0);
        writer.Opacity = 1f;
        writer.MoveTo(200, 0).Circle(10, fill: true);

        using (writer.SaveState()) {
            writer.Opacity = 0f;
            writer.FillOpacity = null;
            writer.Rectangle(50, 25, fill: true);
        }

        writer.NewPage(300, 300, false);
        writer.Rectangle(50, 25, fill: true);
        writer.FillOpacity = null;
        writer.Rectangle(50, 25, fill: true);
        writer.Opacity = 0.5f;
        writer.MoveTo(60, 0).PaintPicture(image);

        using var document = new PdfReader(writer.ToArray());
        var marks = GetPaintOperations(document, 1);
        marks.Where(mark => mark is { Operator: "f" }).ShouldAllBe(mark => mark.Fill == 0.25f);
        marks.Where(mark => mark.Operator != "f").ShouldBe(new[] {
            ("B", 0.5f, 0.25f),
            ("Do", 0.5f, 0.25f),
            ("TJ", 0.5f, 0.25f),
            ("b", 0.5f, 0.25f),
            ("S", 0.5f, 0.25f),
            ("B", 1f, 0.25f),
            ("B", 0f, 0f),
        });
        GetPaintOperations(document, 2).ShouldBe(new[] { ("B", 1f, 0.25f), ("B", 1f, 1f), ("Do", 0.5f, 0.5f) });
    }

    [Fact]
    public void EmitsGraphicsStateOnlyWhenTheAppliedOpacityChanges()
    {
        using var writer = new PDFWriter { ScaleMode = ScaleModes.Points };
        writer.NewPage(300, 300, false);
        writer.Opacity = 0.75f;
        writer.Opacity = 0.5f;
        writer.FillOpacity = 0.25f;
        writer.Rectangle(50, 25, fill: true);
        writer.Circle(10, fill: true);
        writer.FillOpacity = null;
        writer.Rectangle(50, 25, fill: true);
        writer.FillOpacity = 0.25f;
        writer.Rectangle(50, 25, fill: true);

        var states = GetShapeGraphicsStates(writer.GetDirectContent());
        states.Count.ShouldBe(3);
        states[0].ShouldBe(states[2]);
        states[0].ShouldNotBe(states[1]);

        writer.FillOpacity = 0.75f;
        writer.NewPage(300, 300, false);
        writer.Rectangle(50, 25, fill: true);
        GetShapeGraphicsStates(writer.GetDirectContent()).Count.ShouldBe(1);
    }

    private static List<PdfName> GetShapeGraphicsStates(PdfContentByte content)
    {
        var parser = new PdfContentParser(new PrTokeniser(content.InternalBuffer.ToByteArray()));
        var commands = new List<PdfObject>();
        var states = new List<PdfName>();
        while (parser.Parse(commands).Count != 0) {
            var operation = commands[commands.Count - 1].ToString();
            operation.ShouldNotBe("q");
            operation.ShouldNotBe("Q");
            if (operation == "gs")
                states.Add((PdfName)commands[0]);
        }

        return states;
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(1.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(float.PositiveInfinity)]
    public void RejectsInvalidOpacity(float opacity)
    {
        using var writer = new PDFWriter();
        Should.Throw<ArgumentOutOfRangeException>(() => writer.Opacity = opacity);
        Should.Throw<ArgumentOutOfRangeException>(() => writer.FillOpacity = opacity);
        writer.Opacity.ShouldBe(1f);
        writer.FillOpacity.ShouldBeNull();
    }

    [Fact]
    public void AppliesOpacityWhenAnnotatingAnEarlierPdfVersion()
    {
        using var stream = new MemoryStream();
        using var original = new iTextSharp.text.Document();
        var originalWriter = PdfWriter.GetInstance(original, stream);
        originalWriter.PdfVersion = PdfWriter.VERSION_1_3;
        original.Open();
        original.Add(new iTextSharp.text.Paragraph("Original"));
        original.Close();

        using var writer = new PDFWriter { ScaleMode = ScaleModes.Points, Opacity = 0.5f, FillOpacity = 0.25f };
        using var source = new PdfReader(stream.ToArray());
        writer.AnnotatePage(source);
        writer.MoveTo(150, 20).Rectangle(50, 25, fill: true);

        using var document = new PdfReader(writer.ToArray());
        (document.PdfVersion >= '4' || document.Catalog.Get(PdfName.Version)?.ToString() == "/1.4").ShouldBeTrue();
        GetPaintOperations(document, 1).Where(mark => mark.Operator == "B").ShouldBe(new[] { ("B", 0.5f, 0.25f) });
    }

    private static List<(string Operator, float Stroke, float Fill)> GetPaintOperations(PdfReader document, int page)
    {
        var states = document.GetPageN(page).GetAsDict(PdfName.Resources).GetAsDict(PdfName.Extgstate);
        var parser = new PdfContentParser(new PrTokeniser(document.GetPageContent(page)));
        var commands = new List<PdfObject>();
        var stack = new Stack<(float Stroke, float Fill)>();
        var opacity = (Stroke: 1f, Fill: 1f);
        var marks = new List<(string Operator, float Stroke, float Fill)>();
        while (parser.Parse(commands).Count != 0) {
            var operation = commands[commands.Count - 1].ToString();
            switch (operation) {
                case "q":
                    stack.Push(opacity);
                    break;
                case "Q":
                    opacity = stack.Pop();
                    break;
                case "gs":
                    var state = states.GetAsDict((PdfName)commands[0]);
                    opacity = (((PdfNumber)state.Get(new PdfName("CA"))).FloatValue, ((PdfNumber)state.Get(new PdfName("ca"))).FloatValue);
                    break;
                case "B" or "b" or "f" or "S" or "Do" or "TJ" or "Tj":
                    marks.Add((operation, opacity.Stroke, opacity.Fill));
                    break;
            }
        }

        return marks;
    }
}
