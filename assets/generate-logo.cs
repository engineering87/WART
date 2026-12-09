// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE.txt for details)
//
// Generates the WART logo assets (SVG + PNG) from a single geometric definition.
// Usage (from the repository root, Windows, .NET 10 SDK or later):
//     dotnet run assets/generate-logo.cs
#:package System.Drawing.Common@9.0.0
#pragma warning disable CA1416 // System.Drawing is Windows-only; this is a dev-time tool.

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text;

var root = Directory.GetCurrentDirectory();
var assets = Path.Combine(root, "assets");
Directory.CreateDirectory(assets);

// ---------------------------------------------------------------------------
// Palette
// ---------------------------------------------------------------------------
const string DarkBlue = "#0159DF";
const string LightBlue = "#629FFC";
const string InkLight = "#28353B";   // wordmark on light backgrounds
const string InkDark = "#E6EDF3";    // wordmark on dark backgrounds

// ---------------------------------------------------------------------------
// The "W" mark: a folded ribbon drawn on a grid of equilateral triangles.
// (i, j) -> x = i * a, y = j * a * sqrt(3)   where a is half a triangle side.
// ---------------------------------------------------------------------------
var mark = new (string Color, (int I, int J)[] Points)[]
{
    (DarkBlue,  [(1, 0), (0, 1), (2, 1)]),
    (LightBlue, [(1, 0), (3, 0), (4, 1), (3, 2)]),
    (DarkBlue,  [(5, 0), (4, 1), (6, 1)]),
    (LightBlue, [(5, 0), (7, 0), (8, 1), (7, 2)]),
    (DarkBlue,  [(9, 0), (8, 1), (10, 1)]),
    (LightBlue, [(10, 1), (11, 2), (9, 4), (7, 4)]),
    (DarkBlue,  [(2, 3), (4, 3), (3, 4)]),
    (LightBlue, [(5, 2), (6, 3), (5, 4), (3, 4)]),
    (DarkBlue,  [(6, 3), (8, 3), (7, 4)]),
};
const int MarkUnitsX = 11;
const int MarkUnitsY = 4;
var sqrt3 = Math.Sqrt(3);

// ---------------------------------------------------------------------------
// The "WART" wordmark: geometric letters on a 100-unit cap height
// (no font dependency, so it renders identically everywhere).
// Each letter is a list of polygons; holes are drawn with the even-odd rule.
// ---------------------------------------------------------------------------
var letters = new (double Width, double[][] Polygons)[]
{
    // W
    (156, [[0,0, 27,0, 44,66, 62,0, 94,0, 112,66, 129,0, 156,0, 127,100, 98,100, 78,34, 58,100, 29,100]]),
    // A
    (116, [[40,0, 76,0, 116,100, 88,100, 81,80, 35,80, 28,100, 0,100],
           [43,58, 73,58, 58,19]]),
    // R
    (104, [[0,0, 82,0, 104,22, 104,44, 88,60, 104,100, 76,100, 62,64, 26,64, 26,100, 0,100],
           [26,21, 72,21, 78,27, 78,38, 72,44, 26,44]]),
    // T
    (102, [[0,0, 102,0, 102,23, 64,23, 64,100, 38,100, 38,23, 0,23]]),
};
const double LetterGap = 14;
var wordUnitsWidth = letters.Sum(l => l.Width) + LetterGap * (letters.Length - 1);

// ---------------------------------------------------------------------------
// Layout helpers
// ---------------------------------------------------------------------------
static string F(double v) => Math.Round(v, 2).ToString(CultureInfo.InvariantCulture);

IEnumerable<(string Color, PointF[] Points)> MarkPolygons(double x0, double y0, double width)
{
    var a = width / MarkUnitsX;
    foreach (var (color, pts) in mark)
        yield return (color, pts.Select(p => new PointF((float)(x0 + p.I * a), (float)(y0 + p.J * a * sqrt3))).ToArray());
}

double MarkHeight(double width) => width / MarkUnitsX * sqrt3 * MarkUnitsY;

IEnumerable<PointF[]> WordPolygons(double x0, double y0, double width)
{
    var k = width / wordUnitsWidth;
    var x = x0;
    foreach (var (w, polys) in letters)
    {
        foreach (var poly in polys)
        {
            var pts = new PointF[poly.Length / 2];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = new PointF((float)(x + poly[2 * i] * k), (float)(y0 + poly[2 * i + 1] * k));
            yield return pts;
        }
        x += (w + LetterGap) * k;
    }
}

static string SvgPath(IEnumerable<PointF[]> polys)
{
    var sb = new StringBuilder();
    foreach (var p in polys)
    {
        sb.Append('M').Append(F(p[0].X)).Append(' ').Append(F(p[0].Y));
        foreach (var q in p.Skip(1)) sb.Append('L').Append(F(q.X)).Append(' ').Append(F(q.Y));
        sb.Append('Z');
    }
    return sb.ToString();
}

// ---------------------------------------------------------------------------
// Full logo (mark + wordmark + tagline)
// ---------------------------------------------------------------------------
const double CanvasW = 520, Pad = 20;
const double MarkW = 300;
const double WordW = CanvasW - 2 * Pad;
var markX = (CanvasW - MarkW) / 2;
var markY = Pad;
var wordY = markY + MarkHeight(MarkW) + 38;
var wordH = 100 * WordW / wordUnitsWidth;
const double TaglineSize = 40;
var taglineTop = wordY + wordH + 16;
var taglineBaseline = taglineTop + TaglineSize * 0.78;
var canvasH = Math.Ceiling(taglineTop + TaglineSize + Pad / 2);

string LogoSvg(string ink, string title) =>
    $"""
    <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {F(CanvasW)} {F(canvasH)}" width="{F(CanvasW)}" height="{F(canvasH)}" role="img" aria-labelledby="title">
      <title id="title">{title}</title>
    {string.Concat(MarkPolygons(markX, markY, MarkW).Select(m => $"  <path fill=\"{m.Color}\" d=\"{SvgPath([m.Points])}\"/>\n"))}  <path fill="{ink}" fill-rule="evenodd" d="{SvgPath(WordPolygons(Pad, wordY, WordW))}"/>
      <text x="{F(Pad)}" y="{F(taglineBaseline)}" textLength="{F(WordW)}" lengthAdjust="spacingAndGlyphs" fill="{ink}" font-family="'Segoe UI', 'Helvetica Neue', Helvetica, Arial, sans-serif" font-size="{F(TaglineSize)}" font-weight="400">WebAPI Real Time</text>
    </svg>
    """;

File.WriteAllText(Path.Combine(assets, "wart-logo.svg"), LogoSvg(InkLight, "WART - WebAPI Real Time"));
File.WriteAllText(Path.Combine(assets, "wart-logo-dark.svg"), LogoSvg(InkDark, "WART - WebAPI Real Time"));

// Mark-only SVG (square, used for the package icon and social previews).
const double IconSize = 128, IconPad = 5;
var iconMarkW = IconSize - 2 * IconPad;
var iconMarkY = (IconSize - MarkHeight(iconMarkW)) / 2;
File.WriteAllText(Path.Combine(assets, "wart-icon.svg"),
    $"""
    <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {F(IconSize)} {F(IconSize)}" width="{F(IconSize)}" height="{F(IconSize)}" role="img" aria-label="WART">
    {string.Concat(MarkPolygons(IconPad, iconMarkY, iconMarkW).Select(m => $"  <path fill=\"{m.Color}\" d=\"{SvgPath([m.Points])}\"/>\n"))}</svg>
    """);

// ---------------------------------------------------------------------------
// PNG rendering (System.Drawing). PNGs are needed where SVG is not supported
// (e.g. the NuGet package icon and the README rendered on nuget.org).
// ---------------------------------------------------------------------------
static Color Hex(string hex) => ColorTranslator.FromHtml(hex);

void RenderLogoPng(string file, string ink, float scale)
{
    using var bmp = new Bitmap((int)(CanvasW * scale), (int)(canvasH * scale), PixelFormat.Format32bppArgb);
    using var g = Graphics.FromImage(bmp);
    g.SmoothingMode = SmoothingMode.AntiAlias;
    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    g.ScaleTransform(scale, scale);

    foreach (var (color, pts) in MarkPolygons(markX, markY, MarkW))
        using (var b = new SolidBrush(Hex(color))) g.FillPolygon(b, pts);

    using var inkBrush = new SolidBrush(Hex(ink));
    using (var word = new GraphicsPath(FillMode.Alternate))
    {
        foreach (var p in WordPolygons(Pad, wordY, WordW)) word.AddPolygon(p);
        g.FillPath(inkBrush, word);
    }

    // Tagline: stretch the text to the wordmark width, like textLength in the SVG.
    using var tagline = new GraphicsPath();
    using var family = new FontFamily("Segoe UI");
    tagline.AddString("WebAPI Real Time", family, (int)FontStyle.Regular, (float)TaglineSize, new PointF(0, 0), StringFormat.GenericTypographic);
    var bounds = tagline.GetBounds();
    using var m = new Matrix();
    m.Translate((float)Pad, (float)taglineTop + 2);
    m.Scale((float)(WordW / bounds.Width), (float)(TaglineSize * 0.74 / bounds.Height));
    m.Translate(-bounds.X, -bounds.Y);
    tagline.Transform(m);
    g.FillPath(inkBrush, tagline);

    bmp.Save(file, ImageFormat.Png);
}

void RenderIconPng(string file, int size)
{
    using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
    using var g = Graphics.FromImage(bmp);
    g.SmoothingMode = SmoothingMode.AntiAlias;
    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    var s = size / (float)IconSize;
    g.ScaleTransform(s, s);
    foreach (var (color, pts) in MarkPolygons(IconPad, iconMarkY, iconMarkW))
        using (var b = new SolidBrush(Hex(color))) g.FillPolygon(b, pts);
    bmp.Save(file, ImageFormat.Png);
}

RenderLogoPng(Path.Combine(assets, "wart-logo.png"), InkLight, 2f);
RenderLogoPng(Path.Combine(assets, "wart-logo-dark.png"), InkDark, 2f);
RenderIconPng(Path.Combine(root, "icon.png"), 128);

Console.WriteLine($"Logo canvas {CanvasW}x{canvasH}; assets written to {assets} and icon.png");
