using System.Drawing.Drawing2D;

namespace BCFPSOptimizer;

internal sealed class MeterBar : Control
{
    float value;
    public float Value { get => value; set { this.value = Math.Clamp(value, 0, 100); Invalidate(); } }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using var bg = new SolidBrush(Color.FromArgb(53, 55, 63)); using var fill = new LinearGradientBrush(ClientRectangle, Color.FromArgb(235, 32, 54), Color.FromArgb(255, 74, 87), 0f);; e.Graphics.FillRoundedRectangle(bg, ClientRectangle, 6); var r = new Rectangle(0, 0, (int)(Width * value / 100), Height); if (r.Width > 1) e.Graphics.FillRoundedRectangle(fill, r, 6); }
}

internal sealed class ToggleSwitch : CheckBox
{
    public ToggleSwitch() { Appearance = Appearance.Button; AutoSize = false; Size = new Size(48, 24); FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand; }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; e.Graphics.Clear(Parent?.BackColor ?? Color.Black); var track = new Rectangle(1, 3, Width - 2, Height - 6); using var b = new SolidBrush(Checked ? Color.FromArgb(235, 32, 54) : Color.FromArgb(63, 65, 72)); e.Graphics.FillRoundedRectangle(b, track, track.Height); int d = Height - 10, x = Checked ? Width - d - 5 : 5; using var knob = new SolidBrush(Color.White); e.Graphics.FillEllipse(knob, x, 5, d, d); }
}

internal sealed class ReadinessGauge : Control
{
    int score = 75;
    public int Score { get => score; set { score = Math.Clamp(value, 0, 100); Invalidate(); } }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; var r = new Rectangle(18, 12, Width - 36, Width - 36); using var basePen = new Pen(Color.FromArgb(50, 53, 60), 15) { StartCap = LineCap.Round, EndCap = LineCap.Round }; using var valuePen = new Pen(Color.FromArgb(235, 32, 54), 15) { StartCap = LineCap.Round, EndCap = LineCap.Round }; e.Graphics.DrawArc(basePen, r, 145, 250); e.Graphics.DrawArc(valuePen, r, 145, 250 * score / 100f); using var f = new Font("Segoe UI", 28, FontStyle.Bold); using var small = new Font("Segoe UI", 9, FontStyle.Bold); using var white = new SolidBrush(Color.White); using var gray = new SolidBrush(Color.Gray); var s = $"{score}%"; var sz = e.Graphics.MeasureString(s, f); e.Graphics.DrawString(s, f, white, (Width - sz.Width) / 2, 65); var label = "SYSTEM READINESS"; var ls = e.Graphics.MeasureString(label, small); e.Graphics.DrawString(label, small, gray, (Width - ls.Width) / 2, 112); }
}

internal sealed class ActivityGraph : Control
{
    readonly Queue<float> cpu = new(), ram = new();
    public void Add(float c, float r) { cpu.Enqueue(c); ram.Enqueue(r); while (cpu.Count > 60) cpu.Dequeue(); while (ram.Count > 60) ram.Dequeue(); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; e.Graphics.Clear(Color.FromArgb(17, 19, 23)); Draw(e.Graphics, cpu, Color.FromArgb(235, 32, 54)); Draw(e.Graphics, ram, Color.FromArgb(45, 210, 116)); }
    void Draw(Graphics g, IEnumerable<float> values, Color color) { var a = values.ToArray(); if (a.Length < 2) return; var pts = a.Select((v, i) => new PointF(i * Width / 59f, Height - 3 - v / 100f * (Height - 6))).ToArray(); using var p = new Pen(color, 1.6f); g.DrawLines(p, pts); }
}

internal static class GraphicsExtensions
{
    public static void FillRoundedRectangle(this Graphics g, Brush brush, Rectangle bounds, int radius) { if (bounds.Width <= 0 || bounds.Height <= 0) return; int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)); using var path = new GraphicsPath(); path.AddArc(bounds.X, bounds.Y, d, d, 180, 90); path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90); path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90); path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90); path.CloseFigure(); g.FillPath(brush, path); }
}
