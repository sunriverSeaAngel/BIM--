// Вкладка «Статистика» (макет U3): карточки, активность по версиям, что произошло с элементами, виды изменений, заполненность.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using BimVersions.Core;

namespace BimVersions.Addin.Ui
{
    public sealed class StatsView : Panel
    {
        ModelStore store;
        Comparison cmp;
        Snapshot cur;
        List<Tuple<string, int, int, int, int>> activity = new List<Tuple<string, int, int, int, int>>();
        List<Tuple<string, string, double>> fill = new List<Tuple<string, string, double>>();
        readonly List<Tuple<Rectangle, List<string>>> hits = new List<Tuple<Rectangle, List<string>>>();
        public event Action<List<string>> Pick;

        public StatsView()
        {
            DoubleBuffered = true;
            BackColor = Theme.Back;
            AutoScroll = true;
            ResizeRedraw = true;
        }

        public void SetData(ModelStore s, Comparison c, Snapshot current)
        {
            store = s; cmp = c; cur = current;
            activity.Clear();
            fill.Clear();
            if (s != null)
            {
                // Активность по версиям: каждая пара соседних версий (и текущая модель против последней).
                var seq = s.Versions.Select(v => Tuple.Create(v.Label.Replace("Версия ", "v"), (Func<Snapshot>)(() => s.Load(v.Number)), v)).ToList();
                if (current != null) seq.Add(Tuple.Create("сейчас", (Func<Snapshot>)(() => current), (VersionInfo)null));
                for (int i = Math.Max(1, seq.Count - 14); i < seq.Count; i++)
                {
                    try
                    {
                        var a = Analysis.Compare(seq[i - 1].Item2(), seq[i - 1].Item3, seq[i].Item2(), seq[i].Item3, "");
                        activity.Add(Tuple.Create(seq[i].Item1, a.Count(EventKind.Created), a.Count(EventKind.Modified), a.Count(EventKind.Removed),
                            a.Count(EventKind.ParamFilled) + a.Count(EventKind.ParamAdded) + a.Count(EventKind.ParamRemoved)));
                    }
                    catch { }
                }
            }
            if (c != null) fill = Analysis.Fill(c.Newer, 5);
            AutoScrollMinSize = new Size(0, 720);
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            var p = new Point(e.X - AutoScrollPosition.X, e.Y - AutoScrollPosition.Y);
            foreach (var h in hits)
                if (h.Item1.Contains(p) && h.Item2.Count > 0 && Pick != null) { Pick(h.Item2); break; }
            base.OnMouseClick(e);
        }

        static void Card(Graphics g, Rectangle r)
        {
            Theme.FillRound(g, r, 6, Theme.Panel, Theme.Line);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
            hits.Clear();
            int W = Math.Max(680, ClientSize.Width) - 32, x0 = 16, y = 12;
            if (cmp == null)
            {
                Theme.Txt(g, "Нет данных для статистики: выберите две версии в строке «Сравнить».", Theme.F, Theme.Muted, x0, y + 10);
                return;
            }
            Theme.Txt(g, "ⓘ  Нажмите на столбец или строку, чтобы выбрать эти элементы в модели.", Theme.FS, Theme.Muted, x0, y);
            y += 24;

            // Карточки
            int cw = (W - 36) / 4;
            int model = cmp.Newer.Elements.Count;
            var cards = new[]
            {
                Tuple.Create("Событий в сравнении", cmp.Events.Count.ToString("N0", Theme.Ru), cmp.From.Label + " → " + cmp.ToLabel),
                Tuple.Create("Затронуто элементов", cmp.Affected.ToString("N0", Theme.Ru), (model == 0 ? 0 : 100.0 * cmp.Affected / model).ToString("0.0", Theme.Ru) + "% от " + model.ToString("N0", Theme.Ru) + " в модели"),
                Tuple.Create("Версий в хранилище", store.Versions.Count.ToString(), store.Last == null ? "" : "последняя: " + store.Last.When.ToString("dd.MM.yyyy HH:mm")),
                Tuple.Create("Удалено элементов", cmp.Count(EventKind.Removed).ToString("N0", Theme.Ru), "есть в " + cmp.From.Label.ToLower() + ", нет сейчас"),
            };
            for (int i = 0; i < 4; i++)
            {
                var r = new Rectangle(x0 + i * (cw + 12), y, cw, 78);
                Card(g, r);
                Theme.Txt(g, cards[i].Item1, Theme.FS, Theme.Muted, r.X + 12, r.Y + 10);
                Theme.Txt(g, cards[i].Item2, Theme.FBig, i == 3 ? Theme.Removed : Theme.Text, r.X + 10, r.Y + 26);
                Theme.Txt(g, cards[i].Item3, Theme.FS, Theme.Muted, new Rectangle(r.X + 12, r.Y + 58, r.Width - 20, 16), TextFormatFlags.EndEllipsis);
            }
            y += 92;

            // Активность по версиям
            int aw = W * 56 / 100;
            var ar = new Rectangle(x0, y, aw, 260);
            Card(g, ar);
            Theme.Txt(g, "Активность по версиям", Theme.FB, Theme.Text, ar.X + 14, ar.Y + 12);
            Theme.Txt(g, "Сколько и каких событий было между соседними версиями", Theme.FS, Theme.Muted, ar.X + 14, ar.Y + 30);
            var plot = new Rectangle(ar.X + 46, ar.Y + 56, ar.Width - 66, 160);
            int max = Math.Max(1, activity.Count == 0 ? 1 : activity.Max(a => a.Item2 + a.Item3 + a.Item4 + a.Item5));
            int step = Nice(max);
            using (var pen = new Pen(Theme.Line))
                for (int v = 0; v <= max + step - 1; v += step)
                {
                    int yy = plot.Bottom - (int)(plot.Height * (double)v / (Math.Ceiling((double)max / step) * step));
                    g.DrawLine(pen, plot.X, yy, plot.Right, yy);
                    Theme.Txt(g, v.ToString(), Theme.FS, Theme.Muted, new Rectangle(ar.X + 6, yy - 7, 34, 14), TextFormatFlags.Right);
                }
            double top = Math.Ceiling((double)max / step) * step;
            if (activity.Count > 0)
            {
                int bw = Math.Min(44, plot.Width / activity.Count - 10);
                for (int i = 0; i < activity.Count; i++)
                {
                    var a = activity[i];
                    int bx = plot.X + i * plot.Width / activity.Count + (plot.Width / activity.Count - bw) / 2;
                    int by = plot.Bottom;
                    foreach (var seg in new[] { Tuple.Create(a.Item2, Theme.Created), Tuple.Create(a.Item3, Theme.Modified), Tuple.Create(a.Item4, Theme.Removed), Tuple.Create(a.Item5, Theme.Params) })
                    {
                        int h = (int)(plot.Height * seg.Item1 / top);
                        if (h <= 0) continue;
                        using (var b = new SolidBrush(seg.Item2)) g.FillRectangle(b, bx, by - h, bw, h);
                        by -= h;
                    }
                    Theme.Txt(g, a.Item1, Theme.FS, i == activity.Count - 1 ? Theme.Text : Theme.Muted, new Rectangle(bx - 10, plot.Bottom + 4, bw + 20, 14), TextFormatFlags.HorizontalCenter);
                }
            }
            else Theme.Txt(g, "Нужно хотя бы две версии.", Theme.F, Theme.Muted, plot.X + 10, plot.Y + 60);
            Legend(g, ar.X + 14, ar.Bottom - 22);

            // Что произошло с элементами
            var wr = new Rectangle(x0 + aw + 12, y, W - aw - 12, 260);
            Card(g, wr);
            Theme.Txt(g, "Что произошло с элементами", Theme.FB, Theme.Text, wr.X + 14, wr.Y + 12);
            var byEl = cmp.Events.GroupBy(ev => ev.UniqueId).ToList();
            var created = byEl.Where(gr => gr.Any(ev => ev.Kind == EventKind.Created)).Select(gr => gr.Key).ToList();
            var removed = byEl.Where(gr => gr.Any(ev => ev.Kind == EventKind.Removed)).Select(gr => gr.Key).ToList();
            var modOnly = byEl.Where(gr => gr.Any(ev => ev.Kind == EventKind.Modified && ev.Tags.Any(t => t != "Параметры")) && !gr.Any(ev => ev.Kind >= EventKind.ParamFilled || (ev.Kind == EventKind.Modified && ev.Tags.Contains("Параметры")))).Select(gr => gr.Key).ToList();
            var modAndPar = byEl.Where(gr => gr.Any(ev => ev.Kind == EventKind.Modified && ev.Tags.Any(t => t != "Параметры")) && gr.Any(ev => ev.Kind >= EventKind.ParamFilled || (ev.Kind == EventKind.Modified && ev.Tags.Contains("Параметры")))).Select(gr => gr.Key).ToList();
            var parOnly = byEl.Select(gr => gr.Key).Except(created).Except(removed).Except(modOnly).Except(modAndPar).ToList();
            int total = Math.Max(1, byEl.Count);
            Theme.Txt(g, byEl.Count.ToString("N0", Theme.Ru) + " элементов, каждый учтён один раз", Theme.FS, Theme.Muted, wr.X + 14, wr.Y + 30);
            var rows = new[]
            {
                Tuple.Create("Созданы", created, Theme.Created),
                Tuple.Create("Изменены, параметры не трогали", modOnly, Theme.Modified),
                Tuple.Create("Изменены и параметры тоже", modAndPar, Color.FromArgb(160, 110, 60)),
                Tuple.Create("Изменились только параметры", parOnly, Theme.Params),
                Tuple.Create("Удалены", removed, Theme.Removed),
            };
            int sx = wr.X + 14, sw = wr.Width - 28;
            foreach (var r in rows)
            {
                int w = (int)Math.Round((double)sw * r.Item2.Count / total);
                if (w <= 0) continue;
                using (var b = new SolidBrush(r.Item3)) g.FillRectangle(b, sx, wr.Y + 52, w, 22);
                sx += w;
            }
            int ry = wr.Y + 88;
            foreach (var r in rows)
            {
                using (var b = new SolidBrush(r.Item3)) g.FillRectangle(b, wr.X + 14, ry + 3, 10, 10);
                Theme.Txt(g, r.Item1, Theme.F, Theme.Text, wr.X + 32, ry);
                Theme.Txt(g, r.Item2.Count.ToString("N0", Theme.Ru), Theme.FB, Theme.Text, new Rectangle(wr.Right - 110, ry, 50, 16), TextFormatFlags.Right);
                Theme.Txt(g, (100 * r.Item2.Count / total) + "%", Theme.FS, Theme.Muted, new Rectangle(wr.Right - 54, ry + 1, 40, 16), TextFormatFlags.Right);
                if (r.Item3 != Theme.Removed) hits.Add(Tuple.Create(new Rectangle(wr.X + 10, ry - 4, wr.Width - 20, 26), r.Item2));
                ry += 30;
            }
            y += 272;

            // Нижний ряд
            int bw3 = (W - 24) / 3;
            var r1 = new Rectangle(x0, y, bw3, 230);
            Card(g, r1);
            Theme.Txt(g, "Кто что делал", Theme.FB, Theme.Text, r1.X + 14, r1.Y + 12);
            Theme.Txt(g, "События по участникам", Theme.FS, Theme.Muted, r1.X + 14, r1.Y + 30);
            int py = r1.Y + 56;
            foreach (var who in cmp.Events.GroupBy(ev => ev.Participant).OrderByDescending(gr => gr.Count()).Take(5))
            {
                MainForm.Avatar(g, who.Key, r1.X + 14, py - 3);
                Theme.Txt(g, who.Key, Theme.F, Theme.Text, new Rectangle(r1.X + 42, py, 110, 16), TextFormatFlags.EndEllipsis);
                int bx = r1.X + 156, bwid = r1.Width - 156 - 54, n = who.Count();
                int off = 0;
                foreach (EventKind k in Enum.GetValues(typeof(EventKind)))
                {
                    int c = who.Count(ev => ev.Kind == k);
                    int w = bwid * c / Math.Max(1, n);
                    using (var b = new SolidBrush(Theme.KindColor(k))) g.FillRectangle(b, bx + off, py + 3, w, 10);
                    off += w;
                }
                Theme.Txt(g, n.ToString("N0", Theme.Ru), Theme.FB, Theme.Text, new Rectangle(r1.Right - 50, py, 38, 16), TextFormatFlags.Right);
                py += 30;
            }
            Legend(g, r1.X + 14, r1.Bottom - 22);

            var r2 = new Rectangle(x0 + bw3 + 12, y, bw3, 230);
            Card(g, r2);
            var mods = cmp.Events.Where(ev => ev.Kind == EventKind.Modified).ToList();
            Theme.Txt(g, "Как меняли элементы", Theme.FB, Theme.Text, r2.X + 14, r2.Y + 12);
            Theme.Txt(g, mods.Count + " изменений по видам", Theme.FS, Theme.Muted, r2.X + 14, r2.Y + 30);
            var tagCounts = Analysis.ChangeTags.Select(t => Tuple.Create(t, mods.Where(ev => ev.Tags.Contains(t)).Select(ev => ev.UniqueId).ToList())).Where(t => t.Item2.Count > 0).OrderByDescending(t => t.Item2.Count).ToList();
            int tmax = Math.Max(1, tagCounts.Count == 0 ? 1 : tagCounts.Max(t => t.Item2.Count));
            py = r2.Y + 56;
            foreach (var t in tagCounts)
            {
                Theme.Txt(g, t.Item1, Theme.F, Theme.Text, r2.X + 14, py);
                int bx = r2.X + 110, bwid = r2.Width - 110 - 50;
                using (var b = new SolidBrush(Color.FromArgb(238, 239, 242))) g.FillRectangle(b, bx, py + 3, bwid, 10);
                using (var b = new SolidBrush(Theme.Modified)) g.FillRectangle(b, bx, py + 3, bwid * t.Item2.Count / tmax, 10);
                Theme.Txt(g, t.Item2.Count.ToString(), Theme.FB, Theme.Text, new Rectangle(r2.Right - 46, py, 34, 16), TextFormatFlags.Right);
                hits.Add(Tuple.Create(new Rectangle(r2.X + 10, py - 4, r2.Width - 20, 24), t.Item2));
                py += 26;
            }
            if (tagCounts.Count == 0) Theme.Txt(g, "Изменённых элементов нет.", Theme.F, Theme.Muted, r2.X + 14, py);
            Theme.Txt(g, "Одно изменение может включать сразу несколько видов,\nнапример перемещение и типоразмер.", Theme.FS, Theme.Muted, r2.X + 14, r2.Bottom - 36);

            var r3 = new Rectangle(x0 + 2 * (bw3 + 12), y, W - 2 * (bw3 + 12), 230);
            Card(g, r3);
            Theme.Txt(g, "Заполненность параметров", Theme.FB, Theme.Text, r3.X + 14, r3.Y + 12);
            Theme.Txt(g, "Доля элементов, у которых параметр заполнен (" + cmp.ToLabel.ToLower() + ")", Theme.FS, Theme.Muted, r3.X + 14, r3.Y + 30);
            py = r3.Y + 54;
            foreach (var f in fill)
            {
                Theme.Txt(g, f.Item1, Theme.F, Theme.Text, new Rectangle(r3.X + 14, py, 130, 16), TextFormatFlags.EndEllipsis);
                Theme.Txt(g, f.Item2, Theme.FS, Theme.Muted, new Rectangle(r3.X + 14, py + 15, 130, 14), TextFormatFlags.EndEllipsis);
                int bx = r3.X + 150, bwid = r3.Width - 150 - 60;
                var col = f.Item3 >= 0.9 ? Theme.Created : f.Item3 >= 0.5 ? Theme.Accent : Theme.Removed;
                using (var b = new SolidBrush(Color.FromArgb(238, 239, 242))) g.FillRectangle(b, bx, py + 6, bwid, 10);
                using (var b = new SolidBrush(col)) g.FillRectangle(b, bx, py + 6, (int)(bwid * f.Item3), 10);
                Theme.Txt(g, Math.Round(f.Item3 * 100) + "%", Theme.FB, f.Item3 < 0.5 ? Theme.Removed : Theme.Text, new Rectangle(r3.Right - 54, py + 3, 42, 16), TextFormatFlags.Right);
                py += 34;
            }
            if (fill.Count == 0) Theme.Txt(g, "Нет параметров для оценки.", Theme.F, Theme.Muted, r3.X + 14, py);
        }

        static int Nice(int max)
        {
            foreach (int s in new[] { 1, 2, 5, 10, 20, 25, 50, 100, 200, 250, 500, 1000, 2000, 5000, 10000 })
                if (max / s <= 4) return s;
            return 20000;
        }

        static void Legend(Graphics g, int x, int y)
        {
            foreach (var it in new[] { Tuple.Create("Созданы", Theme.Created), Tuple.Create("Изменены", Theme.Modified), Tuple.Create("Удалены", Theme.Removed), Tuple.Create("Параметры", Theme.Params) })
            {
                using (var b = new SolidBrush(it.Item2)) g.FillRectangle(b, x, y + 3, 9, 9);
                Theme.Txt(g, it.Item1, Theme.FS, Theme.Muted, x + 13, y);
                x += Theme.W(g, it.Item1, Theme.FS) + 28;
            }
        }
    }
}
