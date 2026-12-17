using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Sidekick;

internal abstract class SmoothControl : Control
{
    protected SmoothControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        // Only buttons and toggles take focus (they opt back in); cards shouldn't steal it.
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
    }

    protected int S(float v) => (int)Math.Round(v * DeviceDpi / 96f);
    protected float Sf(float v) => v * DeviceDpi / 96f;
    protected bool TooSmall => Width < 4 || Height < 4;

    protected const TextFormatFlags OneLine =
        TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;

    // Measuring with EndEllipsis against an empty size truncates the result, so measure without it.
    protected const TextFormatFlags Measure = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

    protected const TextFormatFlags Centered =
        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

    /// <summary>Status pill with a dot, right-aligned to <paramref name="right"/>. Returns its bounds.</summary>
    protected RectangleF DrawPill(Graphics g, string text, Color c, bool lit, float right, float centerY)
    {
        var ts = TextRenderer.MeasureText(g, text, Theme.SmallSemibold, Size.Empty, Measure);
        float ph = Sf(24), pw = ts.Width + Sf(30);
        var pr = new RectangleF(right - pw, centerY - ph / 2, pw, ph);
        using (var pp = Theme.RoundRect(pr, ph / 2))
        {
            using var pb = new SolidBrush(Theme.Alpha(c, lit ? 30 : 14));
            g.FillPath(pb, pp);
            if (lit)
            {
                using var pen = new Pen(Theme.Alpha(c, 75));
                g.DrawPath(pen, pp);
            }
        }
        float d = Sf(6);
        float dx = pr.X + Sf(12);
        if (lit) Theme.Glow(g, new PointF(dx + d / 2, centerY), d * 1.5f, c, 110);
        using (var db = new SolidBrush(c)) g.FillEllipse(db, dx, centerY - d / 2, d, d);
        TextRenderer.DrawText(g, text, Theme.SmallSemibold,
            new Rectangle((int)(pr.X + Sf(23)), (int)pr.Y, ts.Width + 2, (int)ph), c, OneLine | TextFormatFlags.VerticalCenter);
        return pr;
    }
}

internal static class Spacer
{
    public static Control Top(int height) => new() { Dock = DockStyle.Top, Height = height, BackColor = Theme.Bg };
}

// ───────────────────────────────────────────── Button

internal sealed class FlatButton : SmoothControl
{
    bool hover, pressed;
    public bool Primary { get; set; }
    public bool Danger { get; set; }
    public string Glyph { get; set; }

    const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

    public FlatButton()
    {
        Cursor = Cursors.Hand;
        Font = Theme.ButtonFont;
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text ?? "", Font, Size.Empty, Flags);
        return new Size(text.Width + S(30) + (Glyph != null ? S(22) : 0), S(34));
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Parent?.PerformLayout(); Invalidate(); }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space) OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (TooSmall) return;
        var g = e.Graphics;
        g.Clear(BackColor);
        Theme.HighQuality(g);

        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.RoundRect(r, Sf(8));
        Color fg;

        if (!Enabled)
        {
            using var fill = new SolidBrush(Theme.Surface);
            using var pen = new Pen(Theme.Border);
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
            fg = Theme.TextFaint;
        }
        else if (Primary)
        {
            Color a = Theme.Accent, b = Theme.Mix(Theme.Accent, Theme.Accent2, 0.6f);
            if (pressed) { a = Theme.Mix(a, Color.Black, 0.15f); b = Theme.Mix(b, Color.Black, 0.15f); }
            else if (hover) { a = Theme.Mix(a, Color.White, 0.12f); b = Theme.Mix(b, Color.White, 0.12f); }
            using var brush = new LinearGradientBrush(r, a, b, LinearGradientMode.Horizontal);
            using var hl = new Pen(Color.FromArgb(46, 255, 255, 255));
            g.FillPath(brush, path);
            g.DrawPath(hl, path);
            fg = Color.White;
        }
        else if (Danger)
        {
            using var fill = new SolidBrush(hover || pressed ? Theme.Alpha(Theme.Red, pressed ? 50 : 32) : Theme.Surface);
            using var pen = new Pen(Theme.Alpha(Theme.Red, hover ? 140 : 70));
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
            fg = Theme.Red;
        }
        else
        {
            using var fill = new SolidBrush(pressed ? Theme.SurfaceHover : hover ? Theme.SurfaceRaised : Theme.Surface);
            using var pen = new Pen(hover ? Theme.BorderStrong : Theme.Border);
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
            fg = Theme.Text;
        }

        if (Focused && ShowFocusCues)
        {
            using var ring = new Pen(Theme.Alpha(Theme.Accent2, 200), Sf(1.5f));
            g.DrawPath(ring, path);
        }

        var textSize = TextRenderer.MeasureText(g, Text ?? "", Font, Size.Empty, Flags);
        int glyphW = Glyph != null ? S(22) : 0;
        int x = (Width - (glyphW + textSize.Width)) / 2;
        if (Glyph != null)
            TextRenderer.DrawText(g, Glyph, Theme.Glyph, new Rectangle(x, 0, S(16), Height), fg, Flags | TextFormatFlags.HorizontalCenter);
        TextRenderer.DrawText(g, Text ?? "", Font, new Rectangle(x + glyphW, 0, textSize.Width + 2, Height), fg, Flags);
    }
}

// ───────────────────────────────────────────── Toggle switch

internal sealed class ToggleSwitch : SmoothControl
{
    bool isChecked, hover;
    float anim;
    readonly System.Windows.Forms.Timer animTimer = new() { Interval = 15 };

    public string Description { get; set; }
    public event EventHandler CheckedChanged;

    public bool Checked
    {
        get => isChecked;
        set
        {
            if (isChecked == value) return;
            isChecked = value;
            animTimer.Start();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }
    }

    /// <summary>Sets the state without raising <see cref="CheckedChanged"/> or animating.</summary>
    public void SetCheckedSilently(bool value)
    {
        isChecked = value;
        anim = value ? 1 : 0;
        animTimer.Stop();
        Invalidate();
    }

    public ToggleSwitch()
    {
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        animTimer.Tick += (_, _) =>
        {
            float target = isChecked ? 1 : 0;
            anim += (target - anim) * 0.3f;
            if (Math.Abs(target - anim) < 0.01f) { anim = target; animTimer.Stop(); }
            Invalidate();
        };
    }

    protected override void OnClick(EventArgs e) { Focus(); Checked = !Checked; base.OnClick(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) Checked = !Checked; base.OnKeyDown(e); }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (TooSmall) return;
        var g = e.Graphics;
        g.Clear(BackColor);
        Theme.HighQuality(g);
        bool en = Enabled;

        int tw = S(40), th = S(22), ty = (Height - th) / 2;
        var track = new RectangleF(0.5f, ty + 0.5f, tw - 1, th - 1);
        using (var tp = Theme.RoundRect(track, th / 2f))
        {
            using (var off = new SolidBrush(hover && en ? Theme.SurfaceRaised : Theme.Surface)) g.FillPath(off, tp);
            using (var ob = new Pen(en ? Theme.BorderStrong : Theme.Border)) g.DrawPath(ob, tp);
            if (anim > 0.01f)
            {
                int a = (int)(255 * anim * (en ? 1f : 0.3f));
                using var on = new LinearGradientBrush(track, Theme.Alpha(Theme.Accent, a), Theme.Alpha(Theme.Accent2, a), LinearGradientMode.Horizontal);
                g.FillPath(on, tp);
            }
            if (Focused && ShowFocusCues)
            {
                using var ring = new Pen(Theme.Alpha(Theme.Accent2, 200), Sf(1.5f));
                g.DrawPath(ring, tp);
            }
        }

        float kd = th - Sf(6);
        float kx = Sf(3) + anim * (tw - Sf(6) - kd);
        Color knob = en ? Theme.Mix(Theme.TextDim, Color.White, anim) : Theme.TextFaint;
        using (var kb = new SolidBrush(knob))
            g.FillEllipse(kb, kx, ty + Sf(3), kd, kd);

        int lx = tw + S(14);
        int lw = Width - lx;
        Color titleColor = en ? Theme.Text : Theme.TextFaint;
        Color descColor = en ? Theme.TextDim : Theme.TextFaint;
        var titleSize = TextRenderer.MeasureText(g, Text ?? "", Theme.Body, Size.Empty, Measure);
        if (string.IsNullOrEmpty(Description))
        {
            TextRenderer.DrawText(g, Text ?? "", Theme.Body, new Rectangle(lx, (Height - titleSize.Height) / 2, lw, titleSize.Height), titleColor, OneLine);
            return;
        }
        var descSize = TextRenderer.MeasureText(g, Description, Theme.Small, Size.Empty, Measure);
        int top = (Height - (titleSize.Height + S(2) + descSize.Height)) / 2;
        TextRenderer.DrawText(g, Text ?? "", Theme.Body, new Rectangle(lx, top, lw, titleSize.Height), titleColor, OneLine);
        TextRenderer.DrawText(g, Description, Theme.Small, new Rectangle(lx, top + titleSize.Height + S(2), lw, descSize.Height), descColor, OneLine);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) animTimer.Dispose();
        base.Dispose(disposing);
    }
}

// ───────────────────────────────────────────── Close-delay stepper

internal sealed class DelayStepper : SmoothControl
{
    static readonly int[] Steps = { 0, 2, 3, 5, 10, 15, 30, 60, 120, 300 };
    int value = 5;
    int hoverPart; // -1 minus, +1 plus

    public string Description { get; set; }
    public int Value => value;
    public event EventHandler ValueChanged;

    public void SetValueSilently(int v)
    {
        value = Math.Max(0, v);
        Invalidate();
    }

    static string Format(int v) => v == 0 ? "None" : v < 60 ? $"{v}s" : $"{v / 60} min";

    Rectangle PlusRect => new(Width - S(30), (Height - S(30)) / 2, S(30), S(30));
    Rectangle MinusRect => new(Width - S(30) * 2 - S(56), (Height - S(30)) / 2, S(30), S(30));
    Rectangle ValueRect => new(MinusRect.Right, 0, S(56), Height);

    void Step(int dir)
    {
        int next = dir > 0
            ? Steps.FirstOrDefault(s => s > value, Steps[^1])
            : Steps.LastOrDefault(s => s < value, 0);
        if (next == value) return;
        value = next;
        ValueChanged?.Invoke(this, EventArgs.Empty);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int part = MinusRect.Contains(e.Location) ? -1 : PlusRect.Contains(e.Location) ? 1 : 0;
        if (part != hoverPart)
        {
            hoverPart = part;
            Cursor = part != 0 && Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { hoverPart = 0; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            if (MinusRect.Contains(e.Location)) Step(-1);
            else if (PlusRect.Contains(e.Location)) Step(1);
        }
        base.OnMouseClick(e);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        OnMouseClick(e);   // rapid clicks still step
        base.OnMouseDoubleClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (TooSmall) return;
        var g = e.Graphics;
        g.Clear(BackColor);
        Theme.HighQuality(g);
        bool en = Enabled;

        // Glyph in the same column as the toggle tracks above.
        TextRenderer.DrawText(g, "", Theme.GlyphLarge, new Rectangle(0, 0, S(40), Height),
            en ? Theme.TextDim : Theme.TextFaint, Centered);

        int lx = S(54);
        int lw = Math.Max(0, MinusRect.X - S(8) - lx);
        var titleSize = TextRenderer.MeasureText(g, "Ag", Theme.Body, Size.Empty, Measure);
        var descSize = TextRenderer.MeasureText(g, "Ag", Theme.Small, Size.Empty, Measure);
        int top = (Height - (titleSize.Height + S(2) + descSize.Height)) / 2;
        TextRenderer.DrawText(g, Text ?? "", Theme.Body, new Rectangle(lx, top, lw, titleSize.Height), en ? Theme.Text : Theme.TextFaint, OneLine);
        TextRenderer.DrawText(g, Description ?? "", Theme.Small, new Rectangle(lx, top + titleSize.Height + S(2), lw, descSize.Height), en ? Theme.TextDim : Theme.TextFaint, OneLine);

        DrawStepButton(g, MinusRect, "", en && value > Steps[0], hoverPart == -1);
        DrawStepButton(g, PlusRect, "", en && value < Steps[^1], hoverPart == 1);
        TextRenderer.DrawText(g, Format(value), Theme.BodySemibold, ValueRect, en ? Theme.Text : Theme.TextFaint, Centered);
    }

    void DrawStepButton(Graphics g, Rectangle r, string glyph, bool active, bool hover)
    {
        var rf = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1);
        using var path = Theme.RoundRect(rf, Sf(8));
        using (var b = new SolidBrush(active && hover ? Theme.SurfaceRaised : Theme.Surface)) g.FillPath(b, path);
        using (var p = new Pen(active && hover ? Theme.BorderStrong : Theme.Border)) g.DrawPath(p, path);
        TextRenderer.DrawText(g, glyph, Theme.GlyphSmall, r, active ? Theme.Text : Theme.TextFaint, Centered);
    }
}

// ───────────────────────────────────────────── App row (card in a list)

internal enum RowStatus { None, Running, Idle }

internal sealed class AppRow : SmoothControl
{
    bool hover, hoverRemove;

    public Image AppIcon { get; set; }
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public RowStatus Status { get; private set; } = RowStatus.None;
    public bool Removable { get; set; }
    public bool Selectable { get; set; }
    public bool Selected { get; private set; }
    public object Item { get; set; }

    public event EventHandler RemoveClicked;
    public event EventHandler SelectedChanged;

    int Gap => S(8);
    Rectangle CardRect => new(0, 0, Width - 1, Height - Gap - 1);

    Rectangle RemoveRect
    {
        get
        {
            var c = CardRect;
            int sz = S(30);
            return new Rectangle(c.Right - S(12) - sz, c.Y + (c.Height - sz) / 2, sz, sz);
        }
    }

    Rectangle CheckRect
    {
        get
        {
            var c = CardRect;
            int sz = S(22);
            return new Rectangle(c.Right - S(16) - sz, c.Y + (c.Height - sz) / 2, sz, sz);
        }
    }

    public void SetStatus(RowStatus status)
    {
        if (Status == status) return;
        Status = status;
        Invalidate();
    }

    public void SetSelected(bool selected)
    {
        if (Selected == selected) return;
        Selected = selected;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool overRemove = Removable && RemoveRect.Contains(e.Location);
        if (!hover || overRemove != hoverRemove)
        {
            hover = true;
            hoverRemove = overRemove;
            Cursor = overRemove || Selectable ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hover = hoverRemove = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            if (Removable && RemoveRect.Contains(e.Location))
            {
                RemoveClicked?.Invoke(this, EventArgs.Empty);
            }
            else if (Selectable)
            {
                Selected = !Selected;
                Invalidate();
                SelectedChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (TooSmall || Height <= Gap + 4) return;
        var g = e.Graphics;
        g.Clear(BackColor);
        Theme.HighQuality(g);

        var card = CardRect;
        var cardF = new RectangleF(card.X + 0.5f, card.Y + 0.5f, card.Width - 1, card.Height - 1);
        using var path = Theme.RoundRect(cardF, Sf(10));

        Color fill = Selected ? Theme.Mix(Theme.Surface, Theme.Accent, 0.14f) : hover ? Theme.SurfaceHover : Theme.Surface;
        Color border = Selected ? Theme.Alpha(Theme.Accent, 210)
            : Status == RowStatus.Running ? Theme.Alpha(Theme.Green, 70)
            : hover ? Theme.BorderStrong : Theme.Border;
        using (var b = new SolidBrush(fill)) g.FillPath(b, path);
        using (var p = new Pen(border)) g.DrawPath(p, path);

        if (Status == RowStatus.Running)
        {
            var bar = new RectangleF(card.X + Sf(1), card.Y + Sf(14), Sf(3), card.Height - Sf(28));
            using var bp = Theme.RoundRect(bar, Sf(1.5f));
            using var bb = new SolidBrush(Theme.Green);
            g.FillPath(bb, bp);
        }

        int isz = S(32), ix = S(16), iy = card.Y + (card.Height - isz) / 2;
        Theme.DrawAppIcon(g, AppIcon, new RectangleF(ix, iy, isz, isz), Title);

        int right;
        if (Removable)
        {
            var rr = RemoveRect;
            if (hoverRemove)
            {
                using var hp = Theme.RoundRect(rr, Sf(8));
                using var hb = new SolidBrush(Theme.Alpha(Theme.Red, 40));
                g.FillPath(hb, hp);
            }
            Color gc = hoverRemove ? Theme.Red : hover ? Theme.TextDim : Theme.TextFaint;
            TextRenderer.DrawText(g, "", Theme.GlyphSmall, rr, gc, Centered);
            right = rr.X - S(8);
        }
        else if (Selectable)
        {
            var cr = CheckRect;
            var crf = new RectangleF(cr.X, cr.Y, cr.Width, cr.Height);
            if (Selected)
            {
                using var cb = new LinearGradientBrush(crf, Theme.Accent, Theme.Accent2, 45f);
                g.FillEllipse(cb, crf);
                TextRenderer.DrawText(g, "", Theme.GlyphSmall, cr, Color.White, Centered);
            }
            else
            {
                using var cp = new Pen(hover ? Theme.TextDim : Theme.BorderStrong, Sf(1.5f));
                g.DrawEllipse(cp, crf.X + 1, crf.Y + 1, crf.Width - 2, crf.Height - 2);
            }
            right = cr.X - S(12);
        }
        else
        {
            right = card.Right - S(14);
        }

        if (Status != RowStatus.None)
        {
            bool on = Status == RowStatus.Running;
            var pr = DrawPill(g, on ? "Running" : "Not running", on ? Theme.Green : Theme.TextDim, on,
                right, card.Y + card.Height / 2f);
            right = (int)pr.X - S(10);
        }

        int tx = ix + isz + S(14);
        int tw = Math.Max(0, right - tx);
        var titleSize = TextRenderer.MeasureText(g, "Ag", Theme.BodySemibold, Size.Empty, Measure);
        var subSize = TextRenderer.MeasureText(g, "Ag", Theme.Small, Size.Empty, Measure);
        int top = card.Y + (card.Height - (titleSize.Height + S(2) + subSize.Height)) / 2;
        TextRenderer.DrawText(g, Title, Theme.BodySemibold, new Rectangle(tx, top, tw, titleSize.Height), Theme.Text, OneLine);
        TextRenderer.DrawText(g, Subtitle, Theme.Small, new Rectangle(tx, top + titleSize.Height + S(2), tw, subSize.Height), Theme.TextDim, OneLine);
    }
}

// ───────────────────────────────────────────── Sidekick card (overview list)

internal sealed record TriggerChip(Image Icon, string Name, string ExeName);

internal sealed class RuleCard : SmoothControl
{
    bool hover;
    StatusView view = new("Idle", Theme.TextDim, false, "", Theme.TextDim);
    HashSet<string> running = new(StringComparer.OrdinalIgnoreCase);
    bool dimmed;

    public Image AppIcon { get; set; }
    public string Title { get; set; } = "";
    public List<TriggerChip> Triggers { get; set; } = new();

    int Gap => S(8);

    public RuleCard()
    {
        Cursor = Cursors.Hand;
    }

    public void SetState(StatusView status, HashSet<string> runningTriggers, bool isDimmed)
    {
        view = status;
        running = runningTriggers ?? new(StringComparer.OrdinalIgnoreCase);
        dimmed = isDimmed;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (TooSmall || Height <= Gap + 20) return;
        var g = e.Graphics;
        g.Clear(BackColor);
        Theme.HighQuality(g);

        var card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - Gap - 1.5f);
        using var path = Theme.RoundRect(card, Sf(12));
        using (var b = new SolidBrush(hover ? Theme.SurfaceHover : Theme.Surface)) g.FillPath(b, path);

        if (view.Lit)
        {
            var state = g.Save();
            g.SetClip(path);
            Theme.Glow(g, new PointF(card.Right - Sf(40), card.Top), Sf(120), view.PillColor, 38);
            g.Restore(state);

            var bar = new RectangleF(card.X + Sf(1), card.Y + Sf(16), Sf(3), card.Height - Sf(32));
            using var bp = Theme.RoundRect(bar, Sf(1.5f));
            using var bb = new SolidBrush(view.PillColor);
            g.FillPath(bb, bp);
        }

        Color border = view.Lit ? Theme.Alpha(view.PillColor, 80) : hover ? Theme.BorderStrong : Theme.Border;
        using (var p = new Pen(border)) g.DrawPath(p, path);

        float opacity = dimmed ? 0.45f : 1f;
        float isz = Sf(40);
        var ir = new RectangleF(Sf(16), card.Y + Sf(16), isz, isz);
        Theme.DrawAppIcon(g, AppIcon, ir, Title, opacity);

        // Chevron
        var chev = new Rectangle((int)(card.Right - S(34)), (int)card.Y, S(22), (int)card.Height);
        TextRenderer.DrawText(g, "", Theme.GlyphSmall, chev, hover ? Theme.Text : Theme.TextFaint, Centered);

        // Status pill, aligned with the title row
        float rowY = ir.Y + Sf(11);
        var pill = DrawPill(g, view.Pill, view.PillColor, view.Lit, chev.X - S(4), rowY);

        // Title + status line
        int tx = (int)(ir.Right + S(14));
        int tw = Math.Max(0, (int)pill.X - S(10) - tx);
        var titleSize = TextRenderer.MeasureText(g, "Ag", Theme.BodySemibold, Size.Empty, Measure);
        int ty = (int)(rowY - titleSize.Height / 2f);
        TextRenderer.DrawText(g, Title, Theme.BodySemibold, new Rectangle(tx, ty, tw, titleSize.Height),
            dimmed ? Theme.TextDim : Theme.Text, OneLine);
        int lineW = Math.Max(0, chev.X - S(8) - tx);
        TextRenderer.DrawText(g, view.Line, Theme.Small, new Rectangle(tx, ty + titleSize.Height + S(3), lineW, S(18)),
            view.LineColor, OneLine);

        // Trigger app chips
        int chip = S(22);
        int cy = (int)(card.Bottom - S(14) - chip);
        if (Triggers.Count == 0)
        {
            TextRenderer.DrawText(g, "No trigger apps yet — click to add some", Theme.Small,
                new Rectangle(tx, cy, lineW, chip), Theme.Amber, OneLine | TextFormatFlags.VerticalCenter);
            return;
        }

        int step = chip + S(6);
        string tail = $"{Triggers.Count(t => running.Contains(t.ExeName))} of {Triggers.Count} open";
        int tailW = TextRenderer.MeasureText(g, tail, Theme.Small, Size.Empty, Measure).Width;
        int avail = chev.X - S(8) - tx - tailW - S(40);
        int fit = Math.Max(1, avail / step);
        int shown = Triggers.Count <= fit ? Triggers.Count : Math.Max(1, fit - 1);

        int x = tx;
        foreach (var t in Triggers.Take(shown))
        {
            bool on = running.Contains(t.ExeName);
            var r = new RectangleF(x, cy, chip, chip);
            Theme.DrawAppIcon(g, t.Icon, r, t.Name, on ? opacity : (dimmed ? 0.3f : 0.5f));
            if (on)
            {
                float d = Sf(9);
                var dot = new RectangleF(r.Right - d + Sf(2), r.Bottom - d + Sf(2), d, d);
                using (var ring = new SolidBrush(hover ? Theme.SurfaceHover : Theme.Surface))
                    g.FillEllipse(ring, dot.X - Sf(1.5f), dot.Y - Sf(1.5f), d + Sf(3), d + Sf(3));
                using var db = new SolidBrush(Theme.Green);
                g.FillEllipse(db, dot);
            }
            x += step;
        }
        if (shown < Triggers.Count)
        {
            string more = $"+{Triggers.Count - shown}";
            TextRenderer.DrawText(g, more, Theme.SmallSemibold, new Rectangle(x, cy, S(32), chip), Theme.TextDim,
                OneLine | TextFormatFlags.VerticalCenter);
            x += S(32);
        }
        TextRenderer.DrawText(g, tail, Theme.Small, new Rectangle(x + S(4), cy, tailW + 4, chip), Theme.TextFaint,
            OneLine | TextFormatFlags.VerticalCenter);
    }
}

// ───────────────────────────────────────────── Sidekick header (detail page)

internal sealed class RuleHeader : SmoothControl
{
    Image icon;
    string title = "", subtitle = "";
    StatusView view = new("Idle", Theme.TextDim, false, "", Theme.TextDim);

    public void SetState(Image appIcon, string name, string path, StatusView status)
    {
        icon = appIcon;
        title = name ?? "";
        subtitle = path ?? "";
        view = status;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (TooSmall) return;
        var g = e.Graphics;
        g.Clear(BackColor);
        Theme.HighQuality(g);

        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.RoundRect(r, Sf(14));
        using (var bg = new LinearGradientBrush(r, Theme.Mix(Theme.Surface, Theme.SurfaceRaised, 0.6f), Theme.Surface, 90f))
            g.FillPath(bg, path);

        var state = g.Save();
        g.SetClip(path);
        Theme.Glow(g, new PointF(r.Right - Sf(40), r.Top), Sf(160), view.PillColor, view.Lit ? 60 : 18);
        Theme.Glow(g, new PointF(r.Left + Sf(40), r.Top + r.Height / 2), Sf(70), Theme.Accent, 30);
        g.Restore(state);
        using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, path);

        float isz = Sf(48);
        var ir = new RectangleF(Sf(18), (Height - isz) / 2, isz, isz);
        Theme.DrawAppIcon(g, icon, ir, title);

        var pill = DrawPill(g, view.Pill, view.PillColor, view.Lit, Width - S(16), S(28));

        int tx = (int)(ir.Right + S(16));
        int tw = Math.Max(0, Width - S(16) - tx);
        var hs = TextRenderer.MeasureText(g, "Ag", Theme.Heading, Size.Empty, Measure);
        var bs = TextRenderer.MeasureText(g, "Ag", Theme.Body, Size.Empty, Measure);
        var ss = TextRenderer.MeasureText(g, "Ag", Theme.Small, Size.Empty, Measure);
        int top = (Height - (hs.Height + S(3) + bs.Height + S(2) + ss.Height)) / 2;
        TextRenderer.DrawText(g, title, Theme.Heading, new Rectangle(tx, top, Math.Max(0, (int)pill.X - S(10) - tx), hs.Height), Theme.Text, OneLine);
        TextRenderer.DrawText(g, view.Line, Theme.Body, new Rectangle(tx, top + hs.Height + S(3), tw, bs.Height), view.LineColor, OneLine);
        TextRenderer.DrawText(g, subtitle, Theme.Small, new Rectangle(tx, top + hs.Height + S(3) + bs.Height + S(2), tw, ss.Height), Theme.TextFaint,
            OneLine | TextFormatFlags.PathEllipsis);
    }
}

// ───────────────────────────────────────────── Scrollable list of rows

internal sealed class AppListPanel : Panel
{
    public string EmptyTitle { get; set; } = "";
    public string EmptySubtitle { get; set; } = "";
    public string EmptyGlyph { get; set; } = "";

    public AppListPanel()
    {
        AutoScroll = true;
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    int S(float v) => (int)Math.Round(v * DeviceDpi / 96f);

    // Don't jump the scroll position when a child gets focus.
    protected override Point ScrollToControl(Control activeControl) => DisplayRectangle.Location;

    /// <param name="rowHeight">Row height at 96 DPI, including the gap below each card.</param>
    public void SetRows(IReadOnlyList<Control> rows, int rowHeight = 68)
    {
        SuspendLayout();
        AutoScrollPosition = Point.Empty;
        var old = Controls.Cast<Control>().ToList();
        Controls.Clear();
        foreach (var c in old) c.Dispose();

        // Dock=Top stacks the highest index first, so add in reverse to keep list order.
        for (int i = rows.Count - 1; i >= 0; i--)
        {
            rows[i].Dock = DockStyle.Top;
            rows[i].Height = S(rowHeight);
            rows[i].BackColor = BackColor;
            Controls.Add(rows[i]);
        }
        ResumeLayout();
        Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.SetWindowTheme(Handle, "DarkMode_Explorer", null);   // dark scrollbar
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Controls.Count > 0 || string.IsNullOrEmpty(EmptyTitle) || Width < 20 || Height < 20) return;

        var g = e.Graphics;
        Theme.HighQuality(g);
        float boxH = Math.Min(Height - 2, S(196));
        var box = new RectangleF(1, 1, Width - 3, boxH);
        using (var path = Theme.RoundRect(box, S(12)))
        using (var pen = new Pen(Theme.BorderStrong, 1) { DashPattern = new[] { 4f, 4f } })
        {
            g.DrawPath(pen, path);
        }

        float cs = S(48);
        var circle = new RectangleF((Width - cs) / 2, box.Y + S(26), cs, cs);
        Theme.Glow(g, new PointF(circle.X + cs / 2, circle.Y + cs / 2), cs, Theme.Accent, 45);
        using (var cb = new SolidBrush(Theme.SurfaceRaised)) g.FillEllipse(cb, circle);
        TextRenderer.DrawText(g, EmptyGlyph, Theme.GlyphLarge, Rectangle.Round(circle), Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        int ty = (int)(circle.Bottom + S(14));
        TextRenderer.DrawText(g, EmptyTitle, Theme.BodySemibold, new Rectangle(S(20), ty, Width - S(40), S(22)), Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        if (!string.IsNullOrEmpty(EmptySubtitle))
            TextRenderer.DrawText(g, EmptySubtitle, Theme.Small, new Rectangle(S(32), ty + S(26), Width - S(64), Math.Max(0, (int)box.Bottom - ty - S(26) - S(8))), Theme.TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
    }
}

// ───────────────────────────────────────────── App header

internal sealed class HeaderControl : SmoothControl
{
    string pill = "Idle";
    Color pillColor = Theme.TextDim;
    bool lit;

    public string Subtitle { get; set; } = "";

    public void SetPill(string text, Color color, bool isLit)
    {
        if (pill == text && pillColor == color && lit == isLit) return;
        pill = text;
        pillColor = color;
        lit = isLit;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (TooSmall) return;
        var g = e.Graphics;
        g.Clear(BackColor);
        Theme.HighQuality(g);

        float ls = Sf(44);
        var logo = new RectangleF(0, (Height - ls) / 2, ls, ls);
        Theme.Glow(g, new PointF(logo.X + ls / 2, logo.Y + ls / 2), Math.Min(ls * 0.85f, Height / 2f), Theme.Accent, 90);
        Theme.DrawLogo(g, logo, Theme.Accent, Theme.Accent2);

        var pr = DrawPill(g, pill, pillColor, lit, Width - 1, Height / 2f);

        int tx = (int)ls + S(14);
        int tw = Math.Max(0, (int)pr.X - S(10) - tx);
        var titleSize = TextRenderer.MeasureText(g, "Ag", Theme.Title, Size.Empty, Measure);
        var subSize = TextRenderer.MeasureText(g, "Ag", Theme.Small, Size.Empty, Measure);
        int top = (Height - (titleSize.Height + S(1) + subSize.Height)) / 2;
        TextRenderer.DrawText(g, Text ?? "", Theme.Title, new Rectangle(tx, top, tw, titleSize.Height), Theme.Text, OneLine);
        TextRenderer.DrawText(g, Subtitle, Theme.Small, new Rectangle(tx, top + titleSize.Height + S(1), tw, subSize.Height), Theme.TextDim, OneLine);
    }
}

// ───────────────────────────────────────────── Overview status card

internal enum Indicator { Idle, Active, Paused, Countdown, Error }

internal sealed class StatusCard : SmoothControl
{
    int number, countdown, countdownMax;
    string caption = "", line = "";
    Color lineColor = Theme.TextDim;
    Indicator indicator;
    readonly System.Windows.Forms.Timer pulse = new() { Interval = 33 };
    float phase;

    public StatusCard()
    {
        pulse.Tick += (_, _) =>
        {
            phase = (phase + 0.02f) % 1f;
            Invalidate();
        };
    }

    public void SetState(int bigNumber, string numberCaption, string statusLine, Color statusColor,
        Indicator mode, int countdownValue = 0, int countdownTotal = 0)
    {
        number = bigNumber;
        caption = numberCaption ?? "";
        line = statusLine ?? "";
        lineColor = statusColor;
        indicator = mode;
        countdown = countdownValue;
        countdownMax = countdownTotal;
        RefreshAnimation();
        Invalidate();
    }

    public void RefreshAnimation()
    {
        bool want = indicator == Indicator.Active && Visible;
        if (want && !pulse.Enabled) pulse.Start();
        else if (!want && pulse.Enabled) pulse.Stop();
    }

    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); RefreshAnimation(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (TooSmall) return;
        var g = e.Graphics;
        g.Clear(BackColor);
        Theme.HighQuality(g);

        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.RoundRect(r, Sf(14));
        using (var bg = new LinearGradientBrush(r, Theme.Mix(Theme.Surface, Theme.SurfaceRaised, 0.6f), Theme.Surface, 90f))
            g.FillPath(bg, path);

        Color mood = indicator switch
        {
            Indicator.Error => Theme.Red,
            Indicator.Paused or Indicator.Countdown => Theme.Amber,
            Indicator.Active => Theme.Accent,
            _ => Theme.TextFaint,
        };
        bool lively = indicator != Indicator.Idle;

        var state = g.Save();
        g.SetClip(path);
        Theme.Glow(g, new PointF(r.Right - Sf(40), r.Top), Sf(170), mood, lively ? 70 : 25);
        if (indicator == Indicator.Active) Theme.Glow(g, new PointF(r.Left + Sf(30), r.Bottom), Sf(120), Theme.Accent2, 30);
        g.Restore(state);

        using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, path);

        // Big number
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        string num = number.ToString();
        var fmt = StringFormat.GenericTypographic;
        var numSize = g.MeasureString(num, Theme.Big, PointF.Empty, fmt);
        float nx = Sf(20), ny = Sf(12);
        var numRect = new RectangleF(nx, ny, Math.Max(1, numSize.Width), Math.Max(1, numSize.Height));
        (Color n1, Color n2) = indicator == Indicator.Paused ? (Theme.Amber, Theme.Mix(Theme.Amber, Theme.Red, 0.4f))
            : number > 0 ? (Theme.Mix(Theme.Accent, Color.White, 0.15f), Theme.Accent2)
            : (Theme.Text, Theme.TextDim);
        using (var nb = new LinearGradientBrush(numRect, n1, n2, LinearGradientMode.ForwardDiagonal))
            g.DrawString(num, Theme.Big, nb, nx, ny, fmt);
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var ls = TextRenderer.MeasureText(g, caption, Theme.Body, Size.Empty, Measure);
        TextRenderer.DrawText(g, caption, Theme.Body,
            new Point((int)(nx + numSize.Width + Sf(10)), (int)(ny + numSize.Height - ls.Height - Sf(8))), Theme.TextDim, OneLine);

        TextRenderer.DrawText(g, line, Theme.Body,
            new Rectangle(S(20), Height - S(36), Math.Max(0, Width - S(20) - S(84)), S(22)), lineColor, OneLine);

        // Indicator on the right
        float cx = Width - Sf(46), cy = Height / 2f;
        var glyphRect = new Rectangle((int)cx - S(20), (int)cy - S(20), S(40), S(40));
        switch (indicator)
        {
            case Indicator.Error:
                TextRenderer.DrawText(g, "", Theme.GlyphLarge, glyphRect, Theme.Red, Centered);
                break;
            case Indicator.Paused:
                Theme.Glow(g, new PointF(cx, cy), Sf(30), Theme.Amber, 60);
                TextRenderer.DrawText(g, "", Theme.GlyphLarge, glyphRect, Theme.Amber, Centered);
                break;
            case Indicator.Countdown:
            {
                float rad = Sf(19);
                var rr = new RectangleF(cx - rad, cy - rad, rad * 2, rad * 2);
                using (var bp = new Pen(Theme.Border, Sf(3))) g.DrawEllipse(bp, rr);
                float sweep = 360f * countdown / Math.Max(1, countdownMax);
                using (var ap = new Pen(Theme.Amber, Sf(3)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(ap, rr, -90, sweep);
                TextRenderer.DrawText(g, countdown.ToString(), Theme.BodySemibold, Rectangle.Round(rr), Theme.Amber, Centered);
                break;
            }
            case Indicator.Active:
            {
                float d = Sf(12);
                for (int i = 0; i < 2; i++)
                {
                    float p = (phase + i * 0.5f) % 1f;
                    float rad = d / 2 + p * Sf(20);
                    using var rp = new Pen(Theme.Alpha(Theme.Green, (int)((1 - p) * 170)), Sf(2));
                    g.DrawEllipse(rp, cx - rad, cy - rad, rad * 2, rad * 2);
                }
                Theme.Glow(g, new PointF(cx, cy), d * 1.6f, Theme.Green, 140);
                using var db = new SolidBrush(Theme.Green);
                g.FillEllipse(db, cx - d / 2, cy - d / 2, d, d);
                break;
            }
            default:
            {
                float d = Sf(12);
                using var rp = new Pen(Theme.BorderStrong, Sf(2));
                g.DrawEllipse(rp, cx - d, cy - d, d * 2, d * 2);
                using var db = new SolidBrush(Theme.TextFaint);
                g.FillEllipse(db, cx - d / 2, cy - d / 2, d, d);
                break;
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) pulse.Dispose();
        base.Dispose(disposing);
    }
}

// ───────────────────────────────────────────── Bar with a label and buttons (left and/or right)

internal sealed class SectionBar : SmoothControl
{
    readonly List<FlatButton> left = new(), right = new();

    public string Label { get; set; } = "";
    /// <summary>Count shown in a pill next to the label; negative hides it.</summary>
    public int Count { get; set; } = -1;

    public void AddButton(FlatButton button) => Add(button, right);
    public void AddLeftButton(FlatButton button) => Add(button, left);

    void Add(FlatButton button, List<FlatButton> side)
    {
        side.Add(button);
        button.BackColor = BackColor;
        Controls.Add(button);
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int x = 0;
        foreach (var b in left)
        {
            var size = b.GetPreferredSize(Size.Empty);
            b.Bounds = new Rectangle(x, (Height - size.Height) / 2, size.Width, size.Height);
            x += size.Width + S(8);
        }
        x = Width;
        for (int i = right.Count - 1; i >= 0; i--)
        {
            var size = right[i].GetPreferredSize(Size.Empty);
            x -= size.Width;
            right[i].Bounds = new Rectangle(x, (Height - size.Height) / 2, size.Width, size.Height);
            x -= S(8);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (TooSmall) return;
        var g = e.Graphics;
        g.Clear(BackColor);
        Theme.HighQuality(g);
        if (string.IsNullOrEmpty(Label) || left.Count > 0) return;

        var ls = TextRenderer.MeasureText(g, Label, Theme.SmallSemibold, Size.Empty, Measure);
        TextRenderer.DrawText(g, Label, Theme.SmallSemibold, new Point(0, (Height - ls.Height) / 2), Theme.TextDim, OneLine);

        if (Count >= 0)
        {
            string c = Count.ToString();
            var cs = TextRenderer.MeasureText(g, c, Theme.SmallSemibold, Size.Empty, Measure);
            int ph = S(20), pw = Math.Max(ph, cs.Width + S(14));
            var pr = new RectangleF(ls.Width + S(8), (Height - ph) / 2f, pw, ph);
            using var pp = Theme.RoundRect(pr, ph / 2f);
            using var pb = new SolidBrush(Theme.SurfaceRaised);
            g.FillPath(pb, pp);
            TextRenderer.DrawText(g, c, Theme.SmallSemibold, Rectangle.Round(pr), Theme.Text, Centered);
        }
    }
}

// ───────────────────────────────────────────── Container with a hairline on top

internal sealed class FooterPanel : SmoothControl
{
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        using var pen = new Pen(Theme.Border);
        g.DrawLine(pen, 0, 0, Width, 0);
    }
}

// ───────────────────────────────────────────── Title + subtitle text block

internal sealed class TextBlock : SmoothControl
{
    public string Subtitle { get; set; } = "";

    protected override void OnPaint(PaintEventArgs e)
    {
        if (TooSmall) return;
        var g = e.Graphics;
        g.Clear(BackColor);
        var ts = TextRenderer.MeasureText(g, "Ag", Theme.Title, Size.Empty, Measure);
        TextRenderer.DrawText(g, Text ?? "", Theme.Title, new Rectangle(0, 0, Width, ts.Height), Theme.Text, OneLine);
        TextRenderer.DrawText(g, Subtitle, Theme.Small, new Rectangle(0, ts.Height + S(2), Width, Height - ts.Height - S(2)), Theme.TextDim, OneLine);
    }
}

// ───────────────────────────────────────────── Search box

internal sealed class SearchBox : SmoothControl
{
    public readonly TextBox Box = new()
    {
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface,
        ForeColor = Theme.Text,
        Font = Theme.Body,
        PlaceholderText = "Search apps",
    };

    public SearchBox()
    {
        Cursor = Cursors.IBeam;
        Controls.Add(Box);
        Box.GotFocus += (_, _) => Invalidate();
        Box.LostFocus += (_, _) => Invalidate();
    }

    protected override void OnClick(EventArgs e) { Box.Focus(); base.OnClick(e); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int left = S(38);
        int h = Box.PreferredHeight;
        Box.Bounds = new Rectangle(left, (Height - h) / 2, Math.Max(0, Width - left - S(12)), h);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (TooSmall) return;
        var g = e.Graphics;
        g.Clear(BackColor);
        Theme.HighQuality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.RoundRect(r, Sf(9));
        using (var b = new SolidBrush(Theme.Surface)) g.FillPath(b, path);
        using (var p = new Pen(Box.Focused ? Theme.Alpha(Theme.Accent, 220) : Theme.Border, Box.Focused ? Sf(1.5f) : 1f)) g.DrawPath(p, path);
        TextRenderer.DrawText(g, "", Theme.Glyph, new Rectangle(S(12), 0, S(18), Height), Theme.TextDim, Centered);
    }
}
