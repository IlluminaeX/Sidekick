using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace Sidekick;

internal static class Theme
{
    public static readonly Color Bg = Color.FromArgb(12, 13, 17);
    public static readonly Color Surface = Color.FromArgb(21, 23, 29);
    public static readonly Color SurfaceHover = Color.FromArgb(28, 31, 39);
    public static readonly Color SurfaceRaised = Color.FromArgb(34, 37, 47);
    public static readonly Color Border = Color.FromArgb(36, 40, 50);
    public static readonly Color BorderStrong = Color.FromArgb(56, 61, 76);
    public static readonly Color Text = Color.FromArgb(236, 238, 244);
    public static readonly Color TextDim = Color.FromArgb(140, 147, 164);
    public static readonly Color TextFaint = Color.FromArgb(92, 98, 116);
    public static readonly Color Accent = Color.FromArgb(124, 92, 255);
    public static readonly Color Accent2 = Color.FromArgb(56, 189, 248);
    public static readonly Color Green = Color.FromArgb(52, 211, 153);
    public static readonly Color Amber = Color.FromArgb(251, 191, 36);
    public static readonly Color Red = Color.FromArgb(248, 113, 113);

    public static readonly Font Body = new("Segoe UI", 9.5f);
    public static readonly Font BodySemibold = new("Segoe UI Semibold", 10f);
    public static readonly Font ButtonFont = new("Segoe UI Semibold", 9.5f);
    public static readonly Font Small = new("Segoe UI", 8.5f);
    public static readonly Font SmallSemibold = new("Segoe UI Semibold", 8f);
    public static readonly Font Title = new("Segoe UI Semibold", 15f);
    public static readonly Font Heading = new("Segoe UI Semibold", 12.5f);
    public static readonly Font Big = new("Segoe UI Semibold", 26f);
    public static readonly Font Glyph = new("Segoe MDL2 Assets", 9.5f);
    public static readonly Font GlyphSmall = new("Segoe MDL2 Assets", 8f);
    public static readonly Font GlyphLarge = new("Segoe MDL2 Assets", 16f);

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static Color Mix(Color a, Color b, float t) => Color.FromArgb(
        Lerp(a.A, b.A, t), Lerp(a.R, b.R, t), Lerp(a.G, b.G, t), Lerp(a.B, b.B, t));

    static int Lerp(int x, int y, float t) => Math.Clamp((int)Math.Round(x + (y - x) * t), 0, 255);

    public static Color Alpha(Color c, int a) => Color.FromArgb(Math.Clamp(a, 0, 255), c);

    public static void HighQuality(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }

    /// <summary>Soft radial glow, used behind the logo and inside the status card.</summary>
    public static void Glow(Graphics g, PointF center, float radius, Color color, int alpha)
    {
        if (radius < 1) return;
        using var gp = new GraphicsPath();
        gp.AddEllipse(center.X - radius, center.Y - radius, radius * 2, radius * 2);
        using var brush = new PathGradientBrush(gp)
        {
            CenterColor = Alpha(color, alpha),
            SurroundColors = new[] { Alpha(color, 0) },
        };
        g.FillPath(brush, gp);
    }

    static readonly Color[] AvatarColors =
    {
        Color.FromArgb(124, 92, 255), Color.FromArgb(56, 189, 248), Color.FromArgb(52, 211, 153),
        Color.FromArgb(244, 114, 182), Color.FromArgb(251, 146, 60), Color.FromArgb(167, 139, 250),
    };

    /// <summary>Draws an app's icon, or a coloured letter tile when it has none.</summary>
    public static void DrawAppIcon(Graphics g, Image icon, RectangleF r, string title, float opacity = 1f)
    {
        if (icon != null)
        {
            if (opacity >= 0.99f)
            {
                g.DrawImage(icon, r);
            }
            else
            {
                using var attrs = new ImageAttributes();
                attrs.SetColorMatrix(new ColorMatrix { Matrix33 = opacity });
                g.DrawImage(icon, Rectangle.Round(r), 0, 0, icon.Width, icon.Height, GraphicsUnit.Pixel, attrs);
            }
            return;
        }

        title = string.IsNullOrEmpty(title) ? "?" : title;
        int a = (int)(255 * opacity);
        var color = AvatarColors[(title.GetHashCode() & 0x7fffffff) % AvatarColors.Length];
        using (var path = RoundRect(r, r.Width * 0.25f))
        using (var brush = new LinearGradientBrush(r, Alpha(color, a), Alpha(Mix(color, Color.Black, 0.35f), a), 45f))
        {
            g.FillPath(brush, path);
        }
        var font = r.Width >= 28 ? BodySemibold : SmallSemibold;
        TextRenderer.DrawText(g, title[..1].ToUpperInvariant(), font, Rectangle.Round(r), Alpha(Color.White, a),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    /// <summary>App mark: gradient tile with an orbit ring and a node.</summary>
    public static void DrawLogo(Graphics g, RectangleF r, Color c1, Color c2)
    {
        using (var path = RoundRect(r, r.Width * 0.28f))
        using (var brush = new LinearGradientBrush(r, c1, c2, 45f))
        {
            g.FillPath(brush, path);
        }

        float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        float ring = r.Width * 0.22f;
        using (var pen = new Pen(Color.White, Math.Max(1.6f, r.Width * 0.08f)))
        {
            g.DrawEllipse(pen, cx - ring, cy - ring, ring * 2, ring * 2);
        }

        float dot = r.Width * 0.075f;
        g.FillEllipse(Brushes.White, cx - dot, cy - dot, dot * 2, dot * 2);

        float ang = -45f * MathF.PI / 180f;
        float nx = cx + MathF.Cos(ang) * ring, ny = cy + MathF.Sin(ang) * ring;
        float node = r.Width * 0.12f;
        using (var nb = new SolidBrush(Mix(c1, c2, 0.6f)))
        {
            g.FillEllipse(nb, nx - node, ny - node, node * 2, node * 2);
        }
        using (var np = new Pen(Color.White, Math.Max(1.4f, r.Width * 0.06f)))
        {
            g.DrawEllipse(np, nx - node, ny - node, node * 2, node * 2);
        }
    }
}

internal static class AppIcons
{
    public static readonly Icon Active = Make(32, Theme.Accent, Theme.Accent2);
    public static readonly Icon Idle = Make(32, Color.FromArgb(104, 110, 128), Color.FromArgb(66, 71, 86));
    public static readonly Icon Paused = Make(32, Theme.Amber, Color.FromArgb(234, 88, 12));
    public static readonly Icon Window = Make(64, Theme.Accent, Theme.Accent2);

    static Icon Make(int size, Color a, Color b)
    {
        using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            Theme.DrawLogo(g, new RectangleF(1, 1, size - 2, size - 2), a, b);
        }
        // The handle lives for the lifetime of the app (only four icons are ever made).
        return Icon.FromHandle(bmp.GetHicon());
    }
}
