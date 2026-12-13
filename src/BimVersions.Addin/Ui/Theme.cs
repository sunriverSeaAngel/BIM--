// Оформление окон «BIM-Версии» по макетам U1–U3 автора: светлый фон, тёмная шапка, цвета видов событий.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace BimVersions.Addin.Ui
{
    public static class Theme
    {
        public static readonly CultureInfo Ru = new CultureInfo("ru-RU");

        public static readonly Color Header = Color.FromArgb(31, 42, 54);
        public static readonly Color Back = Color.FromArgb(244, 245, 247);
        public static readonly Color Panel = Color.White;
        public static readonly Color Line = Color.FromArgb(226, 229, 234);
        public static readonly Color Text = Color.FromArgb(28, 33, 40);
        public static readonly Color Muted = Color.FromArgb(108, 117, 128);
        public static readonly Color Accent = Color.FromArgb(47, 90, 120);
        public static readonly Color AccentLight = Color.FromArgb(225, 236, 245);
        public static readonly Color RowSel = Color.FromArgb(233, 241, 248);

        public static readonly Color Created = Color.FromArgb(46, 139, 87);
        public static readonly Color Modified = Color.FromArgb(196, 134, 31);
        public static readonly Color Removed = Color.FromArgb(192, 57, 43);
        public static readonly Color Params = Color.FromArgb(91, 78, 168);
        public static readonly Color ParamsLight = Color.FromArgb(155, 147, 200);
        public static readonly Color Ai = Color.FromArgb(124, 77, 255);
        public static readonly Color AiLight = Color.FromArgb(241, 236, 255);
        public static readonly Color TagBack = Color.FromArgb(253, 243, 224);

        public static readonly string FontName = "Segoe UI";
        public static readonly Font F = new Font(FontName, 9f);
        public static readonly Font FB = new Font(FontName, 9f, FontStyle.Bold);
        public static readonly Font FS = new Font(FontName, 8f);
        public static readonly Font FStrike = new Font(FontName, 9f, FontStyle.Strikeout);
        public static readonly Font FH = new Font(FontName, 11f, FontStyle.Bold);
        public static readonly Font FBig = new Font(FontName, 18f, FontStyle.Bold);
        public static readonly Font FSec = new Font(FontName, 8.5f, FontStyle.Bold);

        public static Color KindColor(EventKind k)
        {
            switch (k)
            {
                case EventKind.Created: return Created;
                case EventKind.Modified: return Modified;
                case EventKind.Removed: return Removed;
                case EventKind.ParamFilled: return Params;
                case EventKind.ParamAdded: return ParamsLight;
                default: return Color.FromArgb(190, 186, 214);
            }
        }

        public static GraphicsPath Round(Rectangle r, int rad)
        {
            var p = new GraphicsPath();
            int d = rad * 2;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Rectangle r, int rad, Color fill, Color border)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Round(r, rad))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                if (border != Color.Empty)
                    using (var p = new Pen(border)) g.DrawPath(p, path);
            }
            g.SmoothingMode = SmoothingMode.Default;
        }

        public static int W(Graphics g, string s, Font f)
        {
            return TextRenderer.MeasureText(g, s ?? "", f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width;
        }

        public static void Txt(Graphics g, string s, Font f, Color c, int x, int y)
        {
            TextRenderer.DrawText(g, s ?? "", f, new Point(x, y), c, TextFormatFlags.NoPadding);
        }

        public static void Txt(Graphics g, string s, Font f, Color c, Rectangle r, TextFormatFlags fl)
        {
            TextRenderer.DrawText(g, s ?? "", f, r, c, fl | TextFormatFlags.NoPadding);
        }

        /// <summary>Чип-метка: «Типоразмер», «Перемещение» и т. п. Возвращает ширину.</summary>
        public static int Chip(Graphics g, string s, int x, int y, Color back, Color fore, Color border)
        {
            int w = W(g, s, FS) + 12;
            FillRound(g, new Rectangle(x, y, w, 18), 6, back, border);
            Txt(g, s, FS, fore, x + 6, y + 2);
            return w;
        }

        public static Button Btn(string text, bool primary)
        {
            var b = new Button
            {
                Text = text, FlatStyle = FlatStyle.Flat, Font = primary ? FB : F, Height = 30,
                BackColor = primary ? Accent : Panel, ForeColor = primary ? Color.White : Text, Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
            };
            b.FlatAppearance.BorderColor = primary ? Accent : Line;
            b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(38, 75, 101) : RowSel;
            return b;
        }

        public static Label Lbl(string text, Font f, Color c)
        {
            return new Label { Text = text, Font = f, ForeColor = c, AutoSize = true, BackColor = Color.Transparent };
        }
    }

    /// <summary>Строка фильтра: флажок, цветная полоса, подпись и счётчик (левая панель U2).</summary>
    public sealed class CheckRow : Control
    {
        bool chk = true;
        public Color Bar { get; set; }
        public int Count { get; set; }
        public object Key { get; set; }
        public event EventHandler Changed;

        public CheckRow()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 22; Cursor = Cursors.Hand; Font = Theme.F; BackColor = Theme.Panel;
        }

        public bool Checked
        {
            get { return chk; }
            set { chk = value; Invalidate(); }
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            if (Changed != null) Changed(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            var box = new Rectangle(0, 4, 13, 13);
            Theme.FillRound(g, box, 3, chk ? Theme.Accent : Color.White, chk ? Theme.Accent : Theme.Muted);
            if (chk)
                using (var p = new Pen(Color.White, 2f))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.DrawLines(p, new[] { new Point(3, 10), new Point(6, 13), new Point(11, 6) });
                    g.SmoothingMode = SmoothingMode.Default;
                }
            int x = 20;
            if (Bar != Color.Empty)
            {
                using (var b = new SolidBrush(Bar)) g.FillRectangle(b, x, 4, 3, 14);
                x += 9;
            }
            Theme.Txt(g, Text, Font, Enabled ? Theme.Text : Theme.Muted, new Rectangle(x, 0, Width - x - 34, Height), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            Theme.Txt(g, Count.ToString("N0", Theme.Ru), Theme.F, Theme.Muted, new Rectangle(Width - 40, 0, 40, Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Переключаемый чип (виды изменений, категории).</summary>
    public sealed class ChipToggle : Control
    {
        bool on;
        public object Key { get; set; }
        public event EventHandler Changed;

        public ChipToggle(string text, bool initial)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            Text = text; on = initial; Font = Theme.FS; Cursor = Cursors.Hand; BackColor = Theme.Panel;
            using (var g = CreateGraphics()) Size = new Size(Theme.W(g, text, Theme.FS) + 18, 22);
            Margin = new Padding(0, 0, 4, 4);
        }

        public bool On
        {
            get { return on; }
            set { on = value; Invalidate(); }
        }

        protected override void OnClick(EventArgs e)
        {
            On = !On;
            if (Changed != null) Changed(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            var r = new Rectangle(0, 0, Width - 1, Height - 2);
            Theme.FillRound(e.Graphics, r, 9, on ? Theme.AccentLight : Color.White, on ? Color.FromArgb(160, 190, 214) : Theme.Line);
            Theme.Txt(e.Graphics, Text, Font, on ? Theme.Accent : Theme.Text, r, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Вкладки в стиле макета: текст и синяя черта под активной.</summary>
    public sealed class TabStrip : Control
    {
        public string[] Tabs = new string[0];
        int sel;
        public event EventHandler SelectedChanged;

        public TabStrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 38; BackColor = Theme.Panel; Font = Theme.F; Cursor = Cursors.Hand;
        }

        public int Selected
        {
            get { return sel; }
            set { sel = value; Invalidate(); if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty); }
        }

        int[] Xs(Graphics g)
        {
            var xs = new int[Tabs.Length + 1];
            int x = 14;
            for (int i = 0; i < Tabs.Length; i++) { xs[i] = x; x += Theme.W(g, Tabs[i], Font) + 28; }
            xs[Tabs.Length] = x;
            return xs;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            using (var g = CreateGraphics())
            {
                var xs = Xs(g);
                for (int i = 0; i < Tabs.Length; i++)
                    if (e.X >= xs[i] && e.X < xs[i + 1]) { Selected = i; break; }
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            var xs = Xs(g);
            for (int i = 0; i < Tabs.Length; i++)
            {
                bool a = i == sel;
                Theme.Txt(g, Tabs[i], a ? Theme.FB : Font, a ? Theme.Text : Theme.Muted, xs[i], 11);
                if (a) using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, xs[i] - 4, Height - 3, xs[i + 1] - xs[i] - 20, 3);
            }
            using (var p = new Pen(Theme.Line)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
        }
    }

    /// <summary>Сегментный переключатель «Выделить / Изолировать / Раскрасить».</summary>
    public sealed class Segmented : Control
    {
        public string[] Items = new string[0];
        int sel;
        public event EventHandler SelectedChanged;

        public Segmented()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 30; Font = Theme.F; Cursor = Cursors.Hand; BackColor = Theme.Panel;
        }

        public int Selected
        {
            get { return sel; }
            set { sel = value; Invalidate(); if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (Items.Length > 0) Selected = Math.Min(Items.Length - 1, e.X * Items.Length / Math.Max(1, Width));
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            int w = Width / Math.Max(1, Items.Length);
            for (int i = 0; i < Items.Length; i++)
            {
                var r = new Rectangle(i * w, 0, (i == Items.Length - 1 ? Width - i * w : w) - 1, Height - 1);
                using (var b = new SolidBrush(i == sel ? Theme.Accent : Color.White)) g.FillRectangle(b, r);
                using (var p = new Pen(i == sel ? Theme.Accent : Theme.Line)) g.DrawRectangle(p, r);
                Theme.Txt(g, Items[i], i == sel ? Theme.FB : Font, i == sel ? Color.White : Theme.Text, r, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }
}
