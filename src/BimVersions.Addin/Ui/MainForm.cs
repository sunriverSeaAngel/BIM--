// Главное окно «BIM-Версии» (макеты U2, U3, M1/M4): сравнение двух версий, журнал событий, выбор в модели.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using BimVersions.Core;

namespace BimVersions.Addin.Ui
{
    public sealed class MainForm : Form
    {
        readonly IModelHost host;
        ModelStore store;
        List<ElementState> current;
        long currentMs;
        Comparison cmp;
        List<RepeatedAction> patterns = new List<RepeatedAction>();

        // Шапка и строка сравнения
        Label lblProject, lblModel;
        ComboBox cbFrom, cbTo;
        TextBox search;
        // Левая панель
        FlowLayoutPanel left;
        readonly List<CheckRow> kindRows = new List<CheckRow>();
        readonly List<ChipToggle> tagChips = new List<ChipToggle>();
        readonly List<ChipToggle> catChips = new List<ChipToggle>();
        FlowLayoutPanel catFlow, peopleFlow;
        // Центр
        TabStrip tabs;
        Panel content;
        DataGridView grid, elGrid, histGrid, parGrid;
        Control journalView, elementsView, paramsView;
        StatsView statsView;
        AiView aiView;
        // Правая панель
        CheckRow selCreated, selModified, selParams, selRemoved, selOnlyChecked;
        CheckBox pFilled, pAdded, pRemoved;
        FlowLayoutPanel selTagFlow;
        Segmented mode;
        RadioButton where2d, where3d;
        Button btnSelect;
        Label lblChecked;
        // Строка состояния
        Label stLeft, stRight;

        public MainForm(IModelHost host, ModelStore store, int startTab)
        {
            this.host = host;
            this.store = store;
            Text = "BIM-Версии";
            Font = Theme.F;
            BackColor = Theme.Back;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1320, 840);
            MinimumSize = new Size(1100, 640);
            KeyPreview = true;
            Build();
            Shown += delegate
            {
                LoadCurrent();
                FillVersionCombos();
                tabs.Selected = startTab;
                RunCompare();
            };
        }

        // ---------- построение окна ----------

        void Build()
        {
            var center = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel };
            var right = BuildRight();
            var leftPanel = BuildLeft();
            var status = BuildStatus();
            var top = BuildTop();
            var header = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = Theme.Header };
            header.Paint += (s, e) =>
            {
                Theme.Txt(e.Graphics, "BIM-Версии", Theme.FB, Color.White, 12, 7);
                Theme.Txt(e.Graphics, "надстройка для Autodesk Revit 2024", Theme.F, Color.FromArgb(170, 182, 196), 12 + Theme.W(e.Graphics, "BIM-Версии", Theme.FB) + 10, 7);
            };

            tabs = new TabStrip { Dock = DockStyle.Top, Tabs = new[] { "Журнал событий", "По элементам", "По параметрам", "Статистика", "ИИ-сводка" } };
            content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel };
            journalView = BuildJournal();
            elementsView = BuildElements();
            paramsView = BuildParams();
            statsView = new StatsView { Dock = DockStyle.Fill };
            statsView.Pick += uids => ShowInModel(uids, uids, uids, ShowMode.Select);
            aiView = new AiView(this) { Dock = DockStyle.Fill };
            foreach (Control c in new[] { journalView, elementsView, paramsView, statsView, (Control)aiView })
            {
                c.Visible = false;
                content.Controls.Add(c);
            }
            tabs.SelectedChanged += delegate { SwitchTab(); };
            center.Controls.Add(content);
            center.Controls.Add(tabs);

            Controls.Add(center);
            Controls.Add(right);
            Controls.Add(leftPanel);
            Controls.Add(status);
            Controls.Add(top);
            Controls.Add(header);
        }

        Panel BuildTop()
        {
            var top = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = Theme.Panel };
            top.Paint += (s, e) => { using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, top.Height - 1, top.Width, top.Height - 1); };
            lblProject = Theme.Lbl("", Theme.FH, Theme.Text);
            lblProject.Location = new Point(14, 10);
            lblModel = Theme.Lbl("", Theme.FS, Theme.Muted);
            lblModel.Location = new Point(15, 34);
            var btnProject = Theme.Btn("Проекты…", false);
            btnProject.Width = 84;
            btnProject.Location = new Point(250, 16);
            btnProject.Click += delegate { OpenProjects(); };

            var cmpBox = new Panel { Location = new Point(348, 12), Size = new Size(440, 38), BackColor = Color.FromArgb(248, 249, 251) };
            cmpBox.Paint += (s, e) => { using (var p = new Pen(Theme.Line)) e.Graphics.DrawRectangle(p, 0, 0, cmpBox.Width - 1, cmpBox.Height - 1); };
            var l1 = Theme.Lbl("Сравнить", Theme.F, Theme.Text);
            l1.Location = new Point(8, 11);
            cbFrom = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(70, 7), Width = 160, Font = Theme.F, FlatStyle = FlatStyle.Flat };
            var arrow = Theme.Lbl("→", Theme.F, Theme.Muted);
            arrow.Location = new Point(236, 11);
            cbTo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(256, 7), Width = 176, Font = Theme.F, FlatStyle = FlatStyle.Flat };
            cbFrom.SelectionChangeCommitted += delegate { RunCompare(); };
            cbTo.SelectionChangeCommitted += delegate { RunCompare(); };
            cmpBox.Controls.AddRange(new Control[] { l1, cbFrom, arrow, cbTo });

            search = new TextBox { Location = new Point(804, 19), Width = 220, Font = Theme.F, BorderStyle = BorderStyle.FixedSingle };
            SetCue(search, "ID элемента, параметр или участник");
            search.TextChanged += delegate { RefreshViews(); };
            var btnExport = Theme.Btn("Экспорт отчёта", false);
            btnExport.Width = 116;
            btnExport.Click += delegate { Export(); };
            var btnCommit = Theme.Btn("Зафиксировать версию", true);
            btnCommit.Width = 164;
            btnCommit.Click += delegate { CommitVersion(); };
            top.Controls.AddRange(new Control[] { lblProject, lblModel, btnProject, cmpBox, search, btnExport, btnCommit });
            top.Resize += delegate
            {
                btnCommit.Location = new Point(top.Width - btnCommit.Width - 12, 16);
                btnExport.Location = new Point(btnCommit.Left - btnExport.Width - 8, 16);
                search.Width = Math.Max(120, btnExport.Left - 12 - search.Left);
            };
            return top;
        }

        static void SetCue(TextBox tb, string cue)
        {
            tb.ForeColor = Theme.Muted;
            tb.Text = cue;
            tb.Tag = cue;
            tb.GotFocus += delegate { if (tb.Text == cue) { tb.Text = ""; tb.ForeColor = Theme.Text; } };
            tb.LostFocus += delegate { if (tb.Text == "") { tb.ForeColor = Theme.Muted; tb.Text = cue; } };
        }

        string Query
        {
            get { return search == null || search.Text == (string)search.Tag ? "" : search.Text.Trim(); }
        }

        Control BuildLeft()
        {
            var host = new Panel { Dock = DockStyle.Left, Width = 214, BackColor = Theme.Panel, AutoScroll = true };
            host.Paint += (s, e) => { using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, host.Width - 1, 0, host.Width - 1, host.Height); };
            left = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, Location = new Point(12, 12), AutoSize = true, BackColor = Theme.Panel };
            left.Controls.Add(Section("Тип события"));
            foreach (EventKind k in Enum.GetValues(typeof(EventKind)))
            {
                var r = new CheckRow { Text = Analysis.KindGroupName(k), Bar = Theme.KindColor(k), Key = k, Width = 184 };
                r.Changed += delegate { RefreshViews(); };
                kindRows.Add(r);
                left.Controls.Add(r);
            }
            left.Controls.Add(Section("Вид изменения"));
            var tagFlow = new FlowLayoutPanel { Width = 188, AutoSize = true, MaximumSize = new Size(188, 0), BackColor = Theme.Panel, Margin = new Padding(0) };
            foreach (string t in Analysis.ChangeTags)
            {
                var c = new ChipToggle(t, true) { Key = t };
                c.Changed += delegate { RefreshViews(); };
                tagChips.Add(c);
                tagFlow.Controls.Add(c);
            }
            left.Controls.Add(tagFlow);
            left.Controls.Add(Section("Участники"));
            peopleFlow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Panel, Margin = new Padding(0) };
            left.Controls.Add(peopleFlow);
            left.Controls.Add(Section("Категории"));
            catFlow = new FlowLayoutPanel { Width = 188, AutoSize = true, MaximumSize = new Size(188, 0), BackColor = Theme.Panel, Margin = new Padding(0) };
            left.Controls.Add(catFlow);
            host.Controls.Add(left);
            return host;
        }

        static Label Section(string text)
        {
            var l = Theme.Lbl(text, Theme.FSec, Theme.Muted);
            l.Margin = new Padding(0, 12, 0, 6);
            return l;
        }

        Control BuildRight()
        {
            var p = new Panel { Dock = DockStyle.Right, Width = 330, BackColor = Theme.Panel, AutoScroll = true };
            p.Paint += (s, e) => { using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, 0, 0, 0, p.Height); };
            int x = 16, w = 296, y = 14;
            var t = Theme.Lbl("Выбор в модели", Theme.FH, Theme.Text); t.Location = new Point(x, y); y += 24;
            var sub = Theme.Lbl("", Theme.FS, Theme.Muted); sub.Location = new Point(x, y); sub.Name = "sub"; y += 26;
            var what = Theme.Lbl("Что выбрать", Theme.FSec, Theme.Muted); what.Location = new Point(x, y); y += 20;
            selCreated = new CheckRow { Text = "Созданные", Bar = Theme.Created, Location = new Point(x, y), Width = w }; y += 24;
            selModified = new CheckRow { Text = "Изменённые", Bar = Theme.Modified, Location = new Point(x, y), Width = w }; y += 24;
            selTagFlow = new FlowLayoutPanel { Location = new Point(x + 20, y), Width = w - 20, Height = 50, BackColor = Theme.Panel }; y += 52;
            selParams = new CheckRow { Text = "Изменились параметры", Bar = Theme.Params, Location = new Point(x, y), Width = w }; y += 24;
            pFilled = new CheckBox { Text = "Заполнены значения", Location = new Point(x + 20, y), Width = 220, Checked = true, Font = Theme.F }; y += 22;
            pAdded = new CheckBox { Text = "Получили новый параметр", Location = new Point(x + 20, y), Width = 220, Checked = true, Font = Theme.F }; y += 22;
            pRemoved = new CheckBox { Text = "Потеряли удалённый параметр", Location = new Point(x + 20, y), Width = 220, Checked = true, Font = Theme.F }; y += 26;
            selRemoved = new CheckRow { Text = "Удалённые", Bar = Theme.Removed, Location = new Point(x, y), Width = w, Checked = false, Enabled = false }; y += 22;
            var remNote = new Label { Text = "Их нет в текущей модели – список есть в журнале и в отчёте.", Font = Theme.FS, ForeColor = Theme.Muted, Location = new Point(x + 20, y), Size = new Size(w - 20, 30) }; y += 36;
            selOnlyChecked = new CheckRow { Text = "Только отмеченные в журнале", Location = new Point(x, y), Width = w, Checked = false }; y += 22;
            lblChecked = new Label { Text = "", Font = Theme.FS, ForeColor = Theme.Muted, Location = new Point(x + 20, y), Size = new Size(w - 20, 18) }; y += 28;
            var how = Theme.Lbl("Как показать", Theme.FSec, Theme.Muted); how.Location = new Point(x, y); y += 20;
            mode = new Segmented { Items = new[] { "Выделить", "Изолировать", "Раскрасить" }, Location = new Point(x, y), Width = w, Selected = 2 }; y += 36;
            var legend = new Panel { Location = new Point(x, y), Size = new Size(w, 38), BackColor = Theme.Panel };
            legend.Paint += (s, e) =>
            {
                int lx = 0;
                foreach (var it in new[] { Tuple.Create("созданные", Theme.Created), Tuple.Create("изменённые", Theme.Modified), Tuple.Create("параметры", Theme.Params) })
                {
                    using (var b = new SolidBrush(it.Item2)) e.Graphics.FillRectangle(b, lx, 4, 9, 9);
                    Theme.Txt(e.Graphics, it.Item1, Theme.FS, Theme.Muted, lx + 13, 1);
                    lx += Theme.W(e.Graphics, it.Item1, Theme.FS) + 28;
                }
                Theme.Txt(e.Graphics, "остальные элементы не меняются", Theme.FS, Theme.Muted, 0, 19);
            };
            y += 46;
            var wh = Theme.Lbl("Где", Theme.FSec, Theme.Muted); wh.Location = new Point(x, y); y += 20;
            where2d = new RadioButton { Text = "Текущий вид", Location = new Point(x, y), Width = w, Checked = true, Font = Theme.F }; y += 22;
            where3d = new RadioButton { Text = "3D-вид «BIM-Версии: проверка изменений»", Location = new Point(x, y), Width = w, Font = Theme.F }; y += 34;
            btnSelect = Theme.Btn("Выбрать элементы в модели", true);
            btnSelect.Location = new Point(x, y); btnSelect.Size = new Size(w, 38); y += 46;
            btnSelect.Click += delegate { ApplySelection(); };
            var btnSave = Theme.Btn("Сохранить набор", false);
            btnSave.Location = new Point(x, y); btnSave.Size = new Size(w / 2 - 4, 32);
            btnSave.Click += delegate { SaveSet(); };
            var btnReset = Theme.Btn("Сбросить показ", false);
            btnReset.Location = new Point(x + w / 2 + 4, y); btnReset.Size = new Size(w / 2 - 4, 32);
            btnReset.Click += delegate { ResetShow(); };
            foreach (var r in new[] { selCreated, selModified, selParams, selOnlyChecked })
                r.Changed += delegate { UpdateSelectButton(); };
            foreach (var c in new[] { pFilled, pAdded, pRemoved })
                c.CheckedChanged += delegate { UpdateSelectButton(); };
            p.Controls.AddRange(new Control[] { t, sub, what, selCreated, selModified, selTagFlow, selParams, pFilled, pAdded, pRemoved, selRemoved, remNote, selOnlyChecked, lblChecked, how, mode, legend, wh, where2d, where3d, btnSelect, btnSave, btnReset });
            return p;
        }

        Panel BuildStatus()
        {
            var st = new Panel { Dock = DockStyle.Bottom, Height = 26, BackColor = Theme.Panel };
            st.Paint += (s, e) =>
            {
                using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, 0, st.Width, 0);
                using (var b = new SolidBrush(Theme.Created)) e.Graphics.FillEllipse(b, 12, 10, 7, 7);
            };
            stLeft = new Label { Location = new Point(24, 6), AutoSize = true, Font = Theme.FS, ForeColor = Theme.Muted };
            stRight = new Label { Dock = DockStyle.Right, Width = 260, Font = Theme.FS, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleRight, Padding = new Padding(0, 0, 12, 0) };
            st.Controls.Add(stLeft);
            st.Controls.Add(stRight);
            return st;
        }

        // ---------- журнал ----------

        sealed class GroupRow
        {
            public string Text;
            public int Count;
        }

        Control BuildJournal()
        {
            grid = NewGrid();
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "chk", HeaderText = "", Width = 30 });
            grid.Columns.Add("time", "Время");
            grid.Columns.Add("who", "Участник");
            grid.Columns.Add("kind", "Событие");
            grid.Columns.Add("el", "Элемент");
            grid.Columns.Add("what", "Что изменилось");
            grid.Columns["time"].Width = 66;
            grid.Columns["who"].Width = 118;
            grid.Columns["kind"].Width = 140;
            grid.Columns["el"].Width = 175;
            grid.Columns["what"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.RowTemplate.Height = 46;
            grid.ReadOnly = false;
            foreach (DataGridViewColumn c in grid.Columns) c.ReadOnly = c.Name != "chk";
            grid.CellPainting += JournalPaint;
            grid.CellContentClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 0) return;
                var ev = grid.Rows[e.RowIndex].Tag as EventRow;
                if (ev == null) return;
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                ev.Checked = (bool)(grid.Rows[e.RowIndex].Cells[0].Value ?? false);
                UpdateSelectButton();
            };
            grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                var ev = grid.Rows[e.RowIndex].Tag as EventRow;
                if (ev != null && ev.Kind != EventKind.Removed) ShowInModel(new[] { ev.UniqueId }, new string[0], new string[0], ShowMode.Select);
            };
            return grid;
        }

        static DataGridView NewGrid()
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill, BackgroundColor = Theme.Panel, BorderStyle = BorderStyle.None, RowHeadersVisible = false,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Theme.Line, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing, ColumnHeadersHeight = 32,
                EnableHeadersVisualStyles = false, Font = Theme.F,
            };
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            g.ColumnHeadersDefaultCellStyle.Font = Theme.FS;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Panel;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.DefaultCellStyle.SelectionBackColor = Theme.RowSel;
            g.DefaultCellStyle.SelectionForeColor = Theme.Text;
            g.DefaultCellStyle.ForeColor = Theme.Text;
            g.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            return g;
        }

        void JournalPaint(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            var row = grid.Rows[e.RowIndex];
            var g = e.Graphics;
            var gr = row.Tag as GroupRow;
            if (gr != null)
            {
                using (var b = new SolidBrush(Color.FromArgb(247, 248, 250))) g.FillRectangle(b, e.CellBounds);
                var r = e.CellBounds;
                int x0 = grid.GetCellDisplayRectangle(0, e.RowIndex, false).X + 10;
                g.SetClip(r);
                Theme.Txt(g, gr.Text, Theme.FB, Theme.Text, x0, r.Y + (r.Height - 15) / 2);
                Theme.Txt(g, gr.Count + " " + Plural(gr.Count, "событие", "события", "событий"), Theme.FS, Theme.Muted, x0 + Theme.W(g, gr.Text, Theme.FB) + 10, r.Y + (r.Height - 13) / 2);
                g.ResetClip();
                using (var p = new Pen(Theme.Line)) g.DrawLine(p, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);
                e.Handled = true;
                return;
            }
            var ev = row.Tag as EventRow;
            if (ev == null || e.ColumnIndex == 0) return;
            bool sel = row.Selected || ev.Checked;
            using (var b = new SolidBrush(sel ? Theme.RowSel : Theme.Panel)) g.FillRectangle(b, e.CellBounds);
            using (var p = new Pen(Theme.Line)) g.DrawLine(p, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);
            var cb = e.CellBounds;
            int cy = cb.Y + cb.Height / 2;
            string col = grid.Columns[e.ColumnIndex].Name;
            if (col == "time")
                Theme.Txt(g, ev.Time.ToString("dd.MM HH:mm"), Theme.FS, Theme.Muted, cb.X + 6, cy - 7);
            else if (col == "who")
            {
                Avatar(g, ev.Participant, cb.X + 6, cy - 11);
                Theme.Txt(g, ev.Participant, Theme.F, Theme.Text, new Rectangle(cb.X + 34, cb.Y, cb.Width - 36, cb.Height), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            else if (col == "kind")
            {
                using (var b = new SolidBrush(Theme.KindColor(ev.Kind))) g.FillRectangle(b, cb.X + 6, cy - 4, 8, 8);
                Theme.Txt(g, ev.KindText, Theme.FB, ev.Kind >= EventKind.ParamFilled ? Theme.Params : Theme.Text, cb.X + 20, cy - 8);
            }
            else if (col == "el")
            {
                Theme.Txt(g, ev.Title, Theme.FB, Theme.Text, new Rectangle(cb.X + 6, cb.Y + 6, cb.Width - 10, 17), TextFormatFlags.EndEllipsis);
                Theme.Txt(g, ev.Sub, Theme.FS, Theme.Muted, new Rectangle(cb.X + 6, cb.Y + 25, cb.Width - 10, 15), TextFormatFlags.EndEllipsis);
            }
            else if (col == "what")
            {
                g.SetClip(cb);
                int x = cb.X + 6, y = cb.Y + 5;
                if (ev.Kind == EventKind.Created)
                    Theme.Txt(g, "Новый элемент" + (string.IsNullOrEmpty(ev.Level) ? "" : " на уровне «" + ev.Level + "»"), Theme.F, Theme.Text, x, cy - 8);
                foreach (var part in ev.Parts.Take(2))
                {
                    int px = x;
                    if (part.Tag != null && ev.Kind != EventKind.Removed)
                        px += Theme.Chip(g, part.Tag, px, y, Theme.TagBack, Color.FromArgb(150, 98, 10), Color.Empty) + 6;
                    if (part.Note != null)
                        Theme.Txt(g, part.Note, Theme.F, Theme.Text, new Rectangle(px, y + 1, cb.Right - px - 4, 17), TextFormatFlags.EndEllipsis);
                    else
                    {
                        string o = string.IsNullOrEmpty(part.Old) ? "пусто" : part.Old;
                        Theme.Txt(g, o, string.IsNullOrEmpty(part.Old) ? Theme.F : Theme.FStrike, string.IsNullOrEmpty(part.Old) ? Theme.Removed : Theme.Muted, px, y + 1);
                        px += Theme.W(g, o, Theme.F) + 6;
                        Theme.Txt(g, "→", Theme.F, Theme.Muted, px, y + 1);
                        px += 16;
                        string n = string.IsNullOrEmpty(part.New) ? "пусто" : part.New;
                        Theme.Txt(g, n, Theme.FB, Theme.Text, new Rectangle(px, y + 1, cb.Right - px - 4, 17), TextFormatFlags.EndEllipsis);
                    }
                    y += 20;
                }
                if (ev.Parts.Count > 2)
                    Theme.Txt(g, "и ещё " + (ev.Parts.Count - 2), Theme.FS, Theme.Muted, cb.Right - 70, cb.Bottom - 16);
                g.ResetClip();
            }
            e.Handled = true;
        }

        static readonly Color[] AvatarColors = { Color.FromArgb(53, 92, 125), Color.FromArgb(136, 84, 120), Color.FromArgb(61, 122, 90), Color.FromArgb(140, 110, 60) };

        public static void Avatar(Graphics g, string name, int x, int y)
        {
            name = name ?? "?";
            var parts = name.Split(new[] { ' ', '.', '_' }, StringSplitOptions.RemoveEmptyEntries);
            string ini = parts.Length >= 2 ? (parts[0].Substring(0, 1) + parts[1].Substring(0, 1)) : name.Substring(0, Math.Min(2, name.Length));
            var c = AvatarColors[Math.Abs(name.GetHashCode()) % AvatarColors.Length];
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(c)) g.FillEllipse(b, x, y, 22, 22);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.Default;
            Theme.Txt(g, ini.ToUpper(), new Font(Theme.FontName, 7f, FontStyle.Bold), Color.White, new Rectangle(x, y, 22, 22), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        // ---------- по элементам (история элемента, EARS-09) ----------

        Control BuildElements()
        {
            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, BackColor = Theme.Line, SplitterWidth = 1 };
            elGrid = NewGrid();
            elGrid.Columns.Add("el", "Элемент");
            elGrid.Columns.Add("cat", "Категория");
            elGrid.Columns.Add("id", "ID");
            elGrid.Columns.Add("ev", "События");
            elGrid.Columns["el"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            elGrid.Columns["cat"].Width = 150; elGrid.Columns["id"].Width = 90; elGrid.Columns["ev"].Width = 260;
            elGrid.SelectionChanged += delegate { ShowHistory(); };
            elGrid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0) ShowInModel(new[] { (string)elGrid.Rows[e.RowIndex].Tag }, new string[0], new string[0], ShowMode.Select);
            };
            histGrid = NewGrid();
            histGrid.Columns.Add("v", "Версия");
            histGrid.Columns.Add("d", "Дата");
            histGrid.Columns.Add("a", "Автор");
            histGrid.Columns.Add("w", "Что изменилось");
            histGrid.Columns["v"].Width = 130; histGrid.Columns["d"].Width = 120; histGrid.Columns["a"].Width = 120;
            histGrid.Columns["w"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            var hl = new Label { Text = "  История выбранного элемента по всем версиям", Dock = DockStyle.Top, Height = 26, Font = Theme.FB, ForeColor = Theme.Text, TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.FromArgb(247, 248, 250) };
            split.Panel1.Controls.Add(elGrid);
            split.Panel2.Controls.Add(histGrid);
            split.Panel2.Controls.Add(hl);
            split.Panel1.BackColor = Theme.Panel; split.Panel2.BackColor = Theme.Panel;
            split.SizeChanged += delegate { if (split.Height > 200) split.SplitterDistance = split.Height * 55 / 100; };
            return split;
        }

        void ShowHistory()
        {
            histGrid.Rows.Clear();
            if (elGrid.SelectedRows.Count == 0) return;
            string uid = elGrid.SelectedRows[0].Tag as string;
            if (uid == null) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            ElementState prev = null;
            VersionInfo prevV = null;
            var steps = store.Versions.Select(v => Tuple.Create(v, (Func<Snapshot>)(() => store.Load(v.Number)))).ToList();
            if (current != null && store.Name == host.ModelName)
                steps.Add(Tuple.Create((VersionInfo)null, (Func<Snapshot>)(() => CurrentSnapshot())));
            foreach (var st in steps)
            {
                var s = st.Item2();
                var e = s.Find(uid);
                string label = st.Item1 == null ? "Текущая модель" : st.Item1.Label;
                string date = st.Item1 == null ? "сейчас" : st.Item1.When.ToString("dd.MM.yyyy HH:mm");
                string who = st.Item1 == null ? host.User : st.Item1.Author;
                string what = null;
                if (prev == null && e != null) what = prevV == null ? "есть в первой версии" : "создан";
                else if (prev != null && e == null) what = "удалён";
                else if (prev != null && e != null)
                {
                    var c = Analysis.Compare(new Snapshot("", 0, new[] { prev }), prevV, new Snapshot("", 1, new[] { e }), st.Item1, host.User);
                    if (c.Events.Count > 0) what = string.Join("; ", c.Events.Select(x => x.KindText.ToLower() + (x.Parts.Count > 0 ? ": " + x.DetailsText : "")));
                }
                if (what != null) histGrid.Rows.Add(label, date, who, what);
                prev = e;
                prevV = st.Item1 ?? prevV;
                if (st.Item1 != null) prevV = st.Item1;
            }
            sw.Stop();
            stLeft.Text = StatusText() + "   История элемента: " + sw.ElapsedMilliseconds + " мс";
        }

        Snapshot currentSnap;

        Snapshot CurrentSnapshot()
        {
            if (currentSnap == null) currentSnap = new Snapshot(store.Name, (store.Last == null ? 0 : store.Last.Number) + 1, current);
            return currentSnap;
        }

        // ---------- по параметрам ----------

        Control BuildParams()
        {
            parGrid = NewGrid();
            parGrid.Columns.Add("p", "Параметр");
            parGrid.Columns.Add("f", "Заполнен");
            parGrid.Columns.Add("m", "Изменён");
            parGrid.Columns.Add("a", "Добавлен");
            parGrid.Columns.Add("r", "Удалён");
            parGrid.Columns.Add("c", "Категории");
            parGrid.Columns["p"].Width = 240;
            foreach (var n in new[] { "f", "m", "a", "r" }) parGrid.Columns[n].Width = 80;
            parGrid.Columns["c"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            parGrid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                var uids = (List<string>)parGrid.Rows[e.RowIndex].Tag;
                ShowInModel(new string[0], new string[0], uids, ShowMode.Select);
            };
            return parGrid;
        }

        // ---------- данные ----------

        void LoadCurrent()
        {
            current = null;
            currentSnap = null;
            if (store.Name != host.ModelName) return;
            try
            {
                current = host.ReadCurrent(out currentMs);
            }
            catch (Exception ex)
            {
                Storage.Log(store, "Ошибка чтения модели: " + ex);
                MessageBox.Show(this, "Не удалось прочитать модель: " + ex.Message, "BIM-Версии", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        sealed class VItem
        {
            public VersionInfo V;
            public string Text;
            public override string ToString() { return Text; }
        }

        void FillVersionCombos()
        {
            lblProject.Text = store.Name;
            lblModel.Text = store.Name == host.ModelName ? (host.ModelFile ?? "") : "модель не открыта – доступен только журнал версий";
            cbFrom.Items.Clear();
            cbTo.Items.Clear();
            foreach (var v in store.Versions)
            {
                cbFrom.Items.Add(new VItem { V = v, Text = v.Label + "  " + v.Short });
                cbTo.Items.Add(new VItem { V = v, Text = v.Label + "  " + v.Short });
            }
            if (current != null) cbTo.Items.Add(new VItem { V = null, Text = "Текущая модель  сейчас" });
            if (store.Versions.Count == 0) return;
            if (current != null)
            {
                cbFrom.SelectedIndex = cbFrom.Items.Count - 1;
                cbTo.SelectedIndex = cbTo.Items.Count - 1;
            }
            else
            {
                cbFrom.SelectedIndex = Math.Max(0, cbFrom.Items.Count - 2);
                cbTo.SelectedIndex = cbTo.Items.Count - 1;
            }
        }

        public void SelectRange(int fromVersion, int toVersion)
        {
            for (int i = 0; i < cbFrom.Items.Count; i++)
                if (((VItem)cbFrom.Items[i]).V.Number == fromVersion) cbFrom.SelectedIndex = i;
            for (int i = 0; i < cbTo.Items.Count; i++)
            {
                var v = ((VItem)cbTo.Items[i]).V;
                if ((toVersion == 0 && v == null) || (v != null && v.Number == toVersion)) cbTo.SelectedIndex = i;
            }
        }

        void RunCompare()
        {
            cmp = null;
            patterns = new List<RepeatedAction>();
            if (store.Versions.Count == 0 || cbFrom.SelectedItem == null || cbTo.SelectedItem == null)
            {
                RefreshAll();
                return;
            }
            var from = ((VItem)cbFrom.SelectedItem).V;
            var to = ((VItem)cbTo.SelectedItem).V;
            if (to != null && to.Number <= from.Number)
            {
                stLeft.Text = "Выберите более позднюю версию справа.";
                RefreshAll();
                return;
            }
            Cursor = Cursors.WaitCursor;
            try
            {
                var older = store.Load(from.Number);
                var newer = to == null ? CurrentSnapshot() : store.Load(to.Number);
                cmp = Analysis.Compare(older, from, newer, to, host.User);
                patterns = Analysis.Patterns(cmp, 3);
                WriteLastCompare();
                int ff = from.Format, tf = to == null ? VersionInfo.CurrentFormat : to.Format;
                if (ff != tf)
                    MessageBox.Show(this, "Версии сняты разными версиями плагина (формат " + ff + " и " + tf + "): геометрия может показаться изменённой у всех элементов. Зафиксируйте новую версию и сравнивайте с ней.", "BIM-Версии", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Storage.Log(store, "Сравнение " + from.Label + " → " + cmp.ToLabel + ": создано " + cmp.Count(EventKind.Created) + ", изменено " + cmp.Count(EventKind.Modified) + ", удалено " + cmp.Count(EventKind.Removed) + ", параметры " + (cmp.Count(EventKind.ParamFilled) + cmp.Count(EventKind.ParamAdded) + cmp.Count(EventKind.ParamRemoved)) + "; " + cmp.Ms + " мс");
            }
            catch (Exception ex)
            {
                Storage.Log(store, "Ошибка сравнения: " + ex);
                MessageBox.Show(this, "Ошибка сравнения: " + ex.Message, "BIM-Версии", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { Cursor = Cursors.Default; }
            RefreshAll();
        }

        /// <summary>Машиночитаемый итог последнего сравнения – для проверки без экрана.</summary>
        void WriteLastCompare()
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("from=" + cmp.From.Number);
                sb.AppendLine("to=" + (cmp.To == null ? "current" : cmp.To.Number.ToString()));
                sb.AppendLine("older_elements=" + cmp.Older.Elements.Count);
                sb.AppendLine("newer_elements=" + cmp.Newer.Elements.Count);
                foreach (EventKind k in Enum.GetValues(typeof(EventKind))) sb.AppendLine(k + "=" + cmp.Count(k));
                sb.AppendLine("ms=" + cmp.Ms);
                foreach (var e in cmp.Events)
                    sb.AppendLine(string.Join("\t", new[] { e.Kind.ToString(), e.Category, e.ElementId, e.Title, string.Join("|", e.Tags), e.DetailsText }));
                File.WriteAllText(Path.Combine(store.LogFolder, "last-compare.txt"), sb.ToString(), new UTF8Encoding(true));
            }
            catch { }
        }

        void RefreshAll()
        {
            BuildFilters();
            RefreshViews();
            Control sub = Controls.Find("sub", true).FirstOrDefault();
            if (sub != null) sub.Text = cmp == null ? "" : cmp.From.Label + " → " + cmp.ToLabel + ", с учётом фильтров слева";
            statsView.SetData(store, cmp, current == null ? null : CurrentSnapshot());
            aiView.SetData(store, cmp, patterns, host.User);
        }

        void BuildFilters()
        {
            foreach (var r in kindRows) r.Count = cmp == null ? 0 : cmp.Count((EventKind)r.Key);
            foreach (var r in kindRows) r.Invalidate();
            catFlow.Controls.Clear();
            catChips.Clear();
            peopleFlow.Controls.Clear();
            selTagFlow.Controls.Clear();
            if (cmp == null) return;
            foreach (var g in cmp.Events.GroupBy(e => e.Category).OrderByDescending(g => g.Count()))
            {
                var c = new ChipToggle(g.Key, true) { Key = g.Key };
                c.Changed += delegate { RefreshViews(); };
                catChips.Add(c);
                catFlow.Controls.Add(c);
            }
            foreach (var g in cmp.Events.GroupBy(e => e.Participant))
            {
                var row = new CheckRow { Text = g.Key, Count = g.Count(), Width = 184, Bar = Color.Empty };
                peopleFlow.Controls.Add(row);
            }
            var mods = cmp.Events.Where(e => e.Kind == EventKind.Modified).ToList();
            foreach (string t in Analysis.ChangeTags)
            {
                int n = mods.Count(e => e.Tags.Contains(t));
                if (n == 0) continue;
                var chip = new ChipToggle(t + " " + n, true) { Key = t };
                chip.Changed += delegate { UpdateSelectButton(); };
                selTagFlow.Controls.Add(chip);
            }
        }

        IEnumerable<EventRow> Filtered()
        {
            if (cmp == null) return new EventRow[0];
            var kinds = new HashSet<EventKind>(kindRows.Where(r => r.Checked).Select(r => (EventKind)r.Key));
            var tags = new HashSet<string>(tagChips.Where(c => c.On).Select(c => (string)c.Key));
            var cats = new HashSet<string>(catChips.Where(c => c.On).Select(c => (string)c.Key));
            string q = Query.ToLowerInvariant();
            return cmp.Events.Where(e =>
                kinds.Contains(e.Kind)
                && (e.Kind != EventKind.Modified || e.Tags.Count == 0 || e.Tags.Any(tags.Contains))
                && (cats.Count == 0 || cats.Contains(e.Category))
                && (q.Length == 0 || (e.Title ?? "").ToLowerInvariant().Contains(q) || (e.ElementId ?? "").Contains(q)
                    || (e.Participant ?? "").ToLowerInvariant().Contains(q) || e.DetailsText.ToLowerInvariant().Contains(q)
                    || (e.Category ?? "").ToLowerInvariant().Contains(q)));
        }

        void RefreshViews()
        {
            var list = Filtered().ToList();
            grid.SuspendLayout();
            grid.Rows.Clear();
            foreach (var grp in list.GroupBy(e => e.Category))
            {
                int gi = grid.Rows.Add(false, "", "", "", "", "");
                grid.Rows[gi].Tag = new GroupRow { Text = grp.Key, Count = grp.Count() };
                grid.Rows[gi].Height = 30;
                grid.Rows[gi].Cells[0].ReadOnly = true;
                foreach (var ev in grp)
                {
                    int i = grid.Rows.Add(ev.Checked, "", "", "", "", "");
                    grid.Rows[i].Tag = ev;
                    int parts = Math.Min(2, ev.Parts.Count);
                    grid.Rows[i].Height = parts <= 1 ? 46 : 50;
                }
            }
            grid.ResumeLayout();

            elGrid.Rows.Clear();
            foreach (var g in list.GroupBy(e => e.UniqueId))
            {
                var f = g.First();
                int i = elGrid.Rows.Add(f.Title, f.Category, f.ElementId, string.Join(", ", g.Select(x => x.KindText.ToLower())));
                elGrid.Rows[i].Tag = g.Key;
            }

            parGrid.Rows.Clear();
            var pr = list.Where(e => e.Kind != EventKind.Created && e.Kind != EventKind.Removed)
                .SelectMany(e => e.Parts.Where(p => p.Note == null && !Analysis.ChangeTags.Contains(p.Tag) && p.Tag != "Типоразмер").Select(p => new { e, p }))
                .GroupBy(x => x.p.Tag).OrderByDescending(g => g.Count());
            foreach (var g in pr)
            {
                int i = parGrid.Rows.Add(g.Key,
                    g.Count(x => x.e.Kind == EventKind.ParamFilled), g.Count(x => x.e.Kind == EventKind.Modified),
                    g.Count(x => x.e.Kind == EventKind.ParamAdded), g.Count(x => x.e.Kind == EventKind.ParamRemoved),
                    string.Join(", ", g.Select(x => x.e.Category).Distinct()));
                parGrid.Rows[i].Tag = g.Select(x => x.e.UniqueId).Distinct().ToList();
            }

            selCreated.Count = cmp == null ? 0 : cmp.Count(EventKind.Created);
            selModified.Count = cmp == null ? 0 : cmp.Count(EventKind.Modified);
            selParams.Count = cmp == null ? 0 : cmp.Count(EventKind.ParamFilled) + cmp.Count(EventKind.ParamAdded) + cmp.Count(EventKind.ParamRemoved);
            selRemoved.Count = cmp == null ? 0 : cmp.Count(EventKind.Removed);
            foreach (var r in new[] { selCreated, selModified, selParams, selRemoved }) r.Invalidate();
            UpdateSelectButton();
            stLeft.Text = StatusText();
            stRight.Text = "Показано " + list.Count + " событий из " + (cmp == null ? 0 : cmp.Events.Count);
        }

        string StatusText()
        {
            string s = "Хранилище: " + Storage.Root + "   Версий: " + store.Versions.Count;
            if (current != null) s += "   Модель: " + current.Count.ToString("N0", Theme.Ru) + " эл. (чтение " + currentMs + " мс)";
            if (cmp != null) s += "   Сравнение: " + cmp.Ms + " мс";
            return s;
        }

        void SwitchTab()
        {
            var views = new[] { journalView, elementsView, paramsView, statsView, (Control)aiView };
            for (int i = 0; i < views.Length; i++) views[i].Visible = i == tabs.Selected;
        }

        // ---------- выбор в модели ----------

        void Groups(out List<string> created, out List<string> modified, out List<string> param)
        {
            created = new List<string>(); modified = new List<string>(); param = new List<string>();
            if (cmp == null) return;
            var visible = Filtered().Where(e => e.Kind != EventKind.Removed).ToList();
            if (selOnlyChecked.Checked) visible = visible.Where(e => e.Checked).ToList();
            var selTags = new HashSet<string>(selTagFlow.Controls.OfType<ChipToggle>().Where(c => c.On).Select(c => (string)c.Key));
            foreach (var e in visible)
            {
                if (e.Kind == EventKind.Created && selCreated.Checked) created.Add(e.UniqueId);
                else if (e.Kind == EventKind.Modified && selModified.Checked && (e.Tags.Count == 0 || e.Tags.Any(selTags.Contains))) modified.Add(e.UniqueId);
                else if (selParams.Checked && ((e.Kind == EventKind.ParamFilled && pFilled.Checked) || (e.Kind == EventKind.ParamAdded && pAdded.Checked) || (e.Kind == EventKind.ParamRemoved && pRemoved.Checked)))
                    param.Add(e.UniqueId);
            }
            // Элемент учитывается один раз: геометрия/тип важнее параметров.
            var cm = new HashSet<string>(created.Concat(modified));
            param = param.Where(u => !cm.Contains(u)).Distinct().ToList();
            created = created.Distinct().ToList();
            modified = modified.Distinct().ToList();
        }

        void UpdateSelectButton()
        {
            if (btnSelect == null) return;
            List<string> c, m, p;
            Groups(out c, out m, out p);
            int n = c.Count + m.Count + p.Count;
            btnSelect.Text = "Выбрать " + n + " " + Plural(n, "элемент", "элемента", "элементов") + " в модели";
            btnSelect.Enabled = n > 0 && current != null && store.Name == host.ModelName;
            int ch = cmp == null ? 0 : cmp.Events.Count(e => e.Checked);
            lblChecked.Text = ch == 0 ? "Отметьте строки флажками в журнале" : "Отмечено строк: " + ch;
        }

        public static string Plural(int n, string one, string few, string many)
        {
            int m10 = n % 10, m100 = n % 100;
            if (m10 == 1 && m100 != 11) return one;
            if (m10 >= 2 && m10 <= 4 && (m100 < 10 || m100 >= 20)) return few;
            return many;
        }

        void ApplySelection()
        {
            List<string> c, m, p;
            Groups(out c, out m, out p);
            ShowInModel(c, m, p, (ShowMode)mode.Selected);
        }

        public void ShowInModel(ICollection<string> created, ICollection<string> modified, ICollection<string> param, ShowMode how)
        {
            if (current == null || store.Name != host.ModelName)
            {
                stLeft.Text = "Выбор в модели доступен только для открытой модели.";
                return;
            }
            try
            {
                string msg = host.Show(created, modified, param, how, where3d.Checked);
                stLeft.Text = msg;
                Storage.Log(store, "Показ в модели: " + msg);
            }
            catch (Exception ex)
            {
                Storage.Log(store, "Ошибка показа: " + ex);
                MessageBox.Show(this, ex.Message, "BIM-Версии", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void ResetShow()
        {
            if (current == null || cmp == null) return;
            try
            {
                stLeft.Text = host.Reset(cmp.Events.Select(e => e.UniqueId).Distinct().ToList(), where3d.Checked);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "BIM-Версии"); }
        }

        void SaveSet()
        {
            if (current == null || cmp == null) return;
            List<string> c, m, p;
            Groups(out c, out m, out p);
            var all = c.Concat(m).Concat(p).ToList();
            if (all.Count == 0) return;
            string name = "BIM-Версии " + cmp.From.Label + " - " + cmp.ToLabel + " " + DateTime.Now.ToString("dd.MM HH-mm");
            try { stLeft.Text = host.SaveSelection(name, all); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "BIM-Версии"); }
        }

        // ---------- действия ----------

        void CommitVersion()
        {
            if (current == null)
            {
                MessageBox.Show(this, "Зафиксировать можно только открытую модель.", "BIM-Версии");
                return;
            }
            using (var f = new CommitForm(store, current.Count, host.User))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                var vi = store.Commit(current, f.Author, f.Comment, currentMs);
                currentSnap = null;
                FillVersionCombos();
                if (store.Versions.Count >= 2) SelectRange(store.Versions[store.Versions.Count - 2].Number, vi.Number);
                RunCompare();
                stLeft.Text = "Сохранена " + vi.Label.ToLower() + ": " + vi.Elements + " элементов.";
            }
        }

        void OpenProjects()
        {
            using (var f = new ProjectForm(store.Name, host.ModelName))
            {
                if (f.ShowDialog(this) != DialogResult.OK || f.Chosen == null) return;
                store = f.Chosen;
                LoadCurrent();
                FillVersionCombos();
                if (f.Mode == 1 && store.Versions.Count >= 2)
                    SelectRange(store.Versions[store.Versions.Count - 2].Number, store.Last.Number);
                RunCompare();
            }
        }

        void Export()
        {
            if (cmp == null) return;
            string dir = Path.Combine(store.Folder, "reports");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "Изменения_v" + cmp.From.Number.ToString("000") + "_" + (cmp.To == null ? "текущая" : "v" + cmp.To.Number.ToString("000")) + "_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv");
            var sb = new StringBuilder();
            sb.AppendLine("Событие;Категория;ID;Элемент;Уровень;Виды изменения;Что изменилось;Участник;UniqueId");
            foreach (var e in Filtered())
                sb.AppendLine(string.Join(";", new[] { e.KindText, e.Category, e.ElementId, e.Title, e.Level, string.Join(", ", e.Tags), e.DetailsText, e.Participant, e.UniqueId }
                    .Select(v => "\"" + (v ?? "").Replace("\"", "\"\"") + "\"")));
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(true));
            stLeft.Text = "Отчёт сохранён: " + file;
            MessageBox.Show(this, "Отчёт сохранён (открывается в Excel):\n" + file, "BIM-Версии", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
