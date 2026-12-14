using System.Drawing;
using iTextSharp.text.pdf;

namespace Tests;

public class ClipTests
{
    [Fact]
    public void UsesTheActivePathAsTheClip()
    {
        using var writer = new PDFWriter { ScaleMode = ScaleModes.Points };
        writer.NewPage(300, 300, false);
        writer.Clip().Dispose();

        writer.MoveTo(10, 20).LineTo(30, 0).LineTo(0, 40);
        using (writer.Clip()) {
            writer.MoveTo(0, 25).LineTo(80, 0);
        }

        ReadOperations(writer.GetDirectContent().InternalBuffer.ToByteArray())
            .Where(command => command.Operator is "q" or "m" or "l" or "W" or "n" or "S" or "Q")
            .ShouldBe(new[] {
                ("q", ""), ("m", "10 20"), ("l", "40 20"), ("l", "40 60"), ("W", ""), ("n", ""),
                ("m", "0 25"), ("l", "80 25"), ("S", ""), ("Q", ""),
            });
    }

    [Fact]
    public void ClipsToARectangleInTheCurrentScale()
    {
        using var writer = new PDFWriter { ScaleMode = ScaleModes.Inches };
        writer.NewPage(8.5f, 11, false, 1, 1);
        writer.MoveTo(1, 1).LineTo(1, 0);
        writer.Clip(new RectangleF(0.25f, 0.5f, 1, 2)).Dispose();

        writer.Position.ShouldBe(new PointF(2, 1));
        ReadOperations(writer.GetDirectContent().InternalBuffer.ToByteArray())
            .Where(command => command.Operator is "m" or "l" or "S" or "q" or "re" or "W" or "n" or "Q")
            .ShouldBe(new[] {
                ("m", "72 72"), ("l", "144 72"), ("S", ""),
                ("q", ""), ("re", "18 36 72 144"), ("W", ""), ("n", ""), ("Q", ""),
            });
    }

    [Fact]
    public void DisposingAParentClosesItsChildrenAndTheirPendingDrawing()
    {
        using var writer = new PDFWriter { ScaleMode = ScaleModes.Points };
        writer.NewPage(300, 300, false);
        var parent = writer.Clip(new RectangleF(0, 0, 100, 100));
        writer.Clip(new RectangleF(10, 10, 50, 50)).Dispose();
        var child = writer.Clip(new RectangleF(20, 20, 50, 50));
        writer.MoveTo(0, 25).LineTo(120, 0);
        parent.Dispose();

        using (writer.Clip(new RectangleF(0, 0, 100, 100))) {
            child.Dispose();
            parent.Dispose();
            writer.MoveTo(0, 40).LineTo(120, 0);
        }

        ReadOperations(writer.GetDirectContent().InternalBuffer.ToByteArray()).Select(command => command.Operator)
            .Where(operation => operation is "q" or "Q" or "S")
            .ShouldBe(new[] { "q", "q", "Q", "q", "S", "Q", "Q", "q", "S", "Q" });
    }

    [Fact]
    public void WritingPagesClosesActiveClips()
    {
        using var writer = new PDFWriter { ScaleMode = ScaleModes.Points };
        writer.NewPage(300, 300, false);
        var parent = writer.Clip(new RectangleF(0, 0, 100, 100));
        var child = writer.Clip(new RectangleF(10, 10, 50, 50));
        writer.MoveTo(0, 25).LineTo(120, 0);

        writer.NewPage(300, 300, false);
        var nextClip = writer.Clip(new RectangleF(0, 0, 100, 100));
        parent.Dispose();
        child.Dispose();
        writer.MoveTo(0, 25).LineTo(120, 0);
        using var document = new PdfReader(writer.ToArray());
        nextClip.Dispose();

        ReadPageClipOperations(document, 1).ShouldBe(new[] { "q", "W", "q", "W", "S", "Q", "Q" });
        ReadPageClipOperations(document, 2).ShouldBe(new[] { "q", "W", "S", "Q" });
    }

    [Fact]
    public void DrawingKeepsTheStyleChangedInsideTheClip()
    {
        using var writer = new PDFWriter { ScaleMode = ScaleModes.Points, Opacity = 0.75f, FillOpacity = 0.5f };
        writer.NewPage(300, 300, false);
        writer.Rectangle(50, 25, fill: true);

        using (writer.Clip(new RectangleF(0, 0, 100, 100))) {
            writer.LineStyle = new LineStyle(2, LineCapStyle.Round, LineJoinStyle.Rounded, LineDashStyle.Dash);
            writer.Opacity = 0.5f;
            writer.FillOpacity = 0.25f;
            writer.ForeColor = Color.Red;
            writer.FillColor = Color.Blue;
            writer.OffsetMargins(7, 11);
            writer.Rectangle(50, 25, fill: true);
        }

        writer.Rectangle(50, 25, fill: true);
        var commands = ReadOperations(writer.GetDirectContent().InternalBuffer.ToByteArray()).ToList();
        var insideClip = commands.SkipWhile(command => command.Operator != "q").TakeWhile(command => command.Operator != "Q");
        var afterClip = commands.SkipWhile(command => command.Operator != "Q").Skip(1).TakeWhile(command => command.Operator != "B");
        foreach (var operation in new[] { "J", "j", "w", "d", "gs", "RG", "rg", "cm" }) {
            afterClip.Last(command => command.Operator == operation).ShouldBe(insideClip.Last(command => command.Operator == operation));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawingKeepsTheColorsSetInsideNestedClips(bool disposeParentFirst)
    {
        using var writer = new PDFWriter { ScaleMode = ScaleModes.Points };
        writer.NewPage(300, 300, false);

        var parent = writer.Clip(new RectangleF(0, 0, 100, 100));
        writer.ForeColor = Color.Lime;
        writer.FillColor = Color.Yellow;
        writer.MoveTo(10, 10).Rectangle(20, 20, fill: true);

        var child = writer.Clip(new RectangleF(10, 10, 50, 50));
        writer.ForeColor = Color.Red;
        writer.FillColor = Color.Blue;
        writer.MoveTo(20, 20).Rectangle(20, 20, fill: true);

        if (!disposeParentFirst) {
            child.Dispose();
            writer.MoveTo(70, 70).Rectangle(20, 20, fill: true);
        }
        parent.Dispose();
        child.Dispose();
        writer.MoveTo(110, 110).Rectangle(20, 20, fill: true);

        using var document = new PdfReader(writer.ToArray());
        var parentColors = (Stroke: "0 1 0", Fill: "1 1 0");
        var childColors = (Stroke: "1 0 0", Fill: "0 0 1");
        ReadRectangleColors(document.GetPageContent(1)).ShouldBe(disposeParentFirst
            ? new[] { parentColors, childColors, childColors }
            : new[] { parentColors, childColors, childColors, childColors });
    }

    private static IEnumerable<(string Stroke, string Fill)> ReadRectangleColors(byte[] content)
    {
        var colors = (Stroke: "0 0 0", Fill: "0 0 0");
        var savedColors = new Stack<(string Stroke, string Fill)>();
        foreach (var (operation, operands) in ReadOperations(content)) {
            switch (operation) {
                case "q":
                    savedColors.Push(colors);
                    break;
                case "Q":
                    colors = savedColors.Pop();
                    break;
                case "RG":
                    colors.Stroke = operands;
                    break;
                case "rg":
                    colors.Fill = operands;
                    break;
                case "B":
                    yield return colors;
                    break;
            }
        }
    }

    private static IEnumerable<string> ReadPageClipOperations(PdfReader document, int page)
        => ReadOperations(document.GetPageContent(page)).Select(command => command.Operator)
            .SkipWhile(operation => operation != "cm")
            .Where(operation => operation is "q" or "Q" or "W" or "S");

    private static IEnumerable<(string Operator, string Operands)> ReadOperations(byte[] content)
    {
        var parser = new PdfContentParser(new PrTokeniser(content));
        var commands = new List<PdfObject>();
        while (parser.Parse(commands).Count != 0) {
            yield return (commands[commands.Count - 1].ToString(), string.Join(" ", commands.Take(commands.Count - 1)));
        }
    }
}
