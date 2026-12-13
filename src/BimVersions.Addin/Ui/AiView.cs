// Вкладка «ИИ-сводка» (M1, M3, M4): сводка, повторяющиеся действия, журнал решений.
// ИИ-сервис в прототипе не подключён – работает резервный режим M4 (EARS-29): текст по шаблону из статистики ядра.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace BimVersions.Addin.Ui
{
    public sealed class AiView : Panel
    {
        readonly MainForm owner;
        ModelStore store;
        Comparison cmp;
        List<RepeatedAction> patterns;
        string user;
        readonly FlowLayoutPanel flow;
        TextBox summary;
        Label checkLbl;

        public AiView(MainForm owner)
        {
            this.owner = owner;
            BackColor = Theme.Back;
            flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Back, Padding = new Padding(16, 12, 16, 12) };
            Controls.Add(flow);
            flow.Resize += delegate { foreach (Control c in flow.Controls) c.Width = Math.Max(600, flow.ClientSize.Width - 36); };
        }

        public void SetData(ModelStore s, Comparison c, List<RepeatedAction> p, string u)
        {
            store = s; cmp = c; patterns = p; user = u;
            Rebuild();
        }

        Panel Card(int height)
        {
            var card = new Panel { Width = Math.Max(600, flow.ClientSize.Width - 36), Height = height, BackColor = Theme.Panel, Margin = new Padding(0, 0, 0, 12) };
            card.Paint += (s, e) => { using (var pen = new Pen(Theme.Line)) e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1); };
            return card;
        }

        static Label AiBadge(string text, Color back, Color fore)
        {
            return new Label { Text = text, AutoSize = true, BackColor = back, ForeColor = fore, Font = Theme.FSec, Padding = new Padding(6, 3, 6, 3) };
        }

        void Rebuild()
        {
            flow.SuspendLayout();
            flow.Controls.Clear();
            if (cmp == null)
            {
                flow.Controls.Add(Theme.Lbl("Выберите две версии в строке «Сравнить», чтобы получить сводку.", Theme.F, Theme.Muted));
                flow.ResumeLayout();
                return;
            }

            // ---- Карточка сводки (M1/M4) ----
            var c1 = Card(262);
            var t1 = Theme.Lbl("Сводка изменений: " + cmp.From.Label + " → " + cmp.ToLabel, Theme.FH, Theme.Text);
            t1.Location = new Point(16, 14);
            var badge = AiBadge("Сводка без ИИ · ИИ-сервис не подключён (режим M4)", Color.FromArgb(238, 239, 242), Theme.Muted);
            badge.Location = new Point(16, 42);
            var badge2 = AiBadge("Предложено – ждёт решения человека", Theme.AiLight, Theme.Ai);
            badge2.Location = new Point(badge.PreferredWidth + 26, 42);
            string text = Analysis.TemplateSummary(cmp, patterns);
            summary = new TextBox
            {
                Multiline = true, ReadOnly = true, Text = text.Replace("\n", Environment.NewLine), Location = new Point(16, 72), Height = 92,
                Font = new Font(Theme.FontName, 9.5f), BorderStyle = BorderStyle.None, BackColor = Theme.AiLight, ScrollBars = ScrollBars.Vertical,
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
            };
            summary.Width = c1.Width - 32;
            summary.HandleCreated += delegate { summary.SelectionStart = 0; summary.SelectionLength = 0; };
            checkLbl = Theme.Lbl(CheckNumbers(text), Theme.FS, Theme.Created);
            checkLbl.Location = new Point(16, 170);
            var sent = new Label
            {
                Text = "В ИИ-сервис передавались бы только агрегаты: числа по видам изменений и категориям. Не передаются: файл модели, геометрия, имена людей, значения параметров.",
                Location = new Point(16, 186), Size = new Size(c1.Width - 32, 28), Font = Theme.FS, ForeColor = Theme.Muted,
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
            };
            var bAccept = Theme.Btn("Принять сводку", true); bAccept.Width = 140; bAccept.Location = new Point(16, 218);
            var bEdit = Theme.Btn("Править", false); bEdit.Width = 90; bEdit.Location = new Point(164, 218);
            var bReject = Theme.Btn("Отклонить", false); bReject.Width = 100; bReject.Location = new Point(262, 218);
            bEdit.Click += delegate { summary.ReadOnly = false; summary.BackColor = Color.White; summary.Focus(); };
            summary.TextChanged += delegate { checkLbl.Text = CheckNumbers(summary.Text); checkLbl.ForeColor = checkLbl.Text.StartsWith("✓") ? Theme.Created : Theme.Removed; };
            bAccept.Click += delegate
            {
                bool edited = summary.Text.Replace(Environment.NewLine, "\n") != text;
                SaveDecision("Сводка", text, edited ? "принято с правкой" : "принято", edited ? summary.Text : null, "", "");
                SaveSummary(summary.Text);
            };
            bReject.Click += delegate { SaveDecision("Сводка", text, "отклонено", null, "", ""); };
            c1.Controls.AddRange(new Control[] { t1, badge, badge2, summary, checkLbl, sent, bAccept, bEdit, bReject });
            flow.Controls.Add(c1);

            // ---- Повторяющиеся действия ----
            int ph = 56 + Math.Max(1, patterns.Count) * 74;
            var c2 = Card(ph);
            var t2 = Theme.Lbl("Повторяющиеся действия – где ускорить работу плагином", Theme.FH, Theme.Text);
            t2.Location = new Point(16, 14);
            c2.Controls.Add(t2);
            var h2 = Theme.Lbl("Найдены кодом по журналу событий: одинаковое изменение у 3 и более элементов.", Theme.FS, Theme.Muted);
            h2.Location = new Point(16, 36);
            c2.Controls.Add(h2);
            int y = 60;
            if (patterns.Count == 0)
            {
                var none = Theme.Lbl("Повторяющихся действий в этом сравнении нет.", Theme.F, Theme.Muted);
                none.Location = new Point(16, y);
                c2.Controls.Add(none);
            }
            foreach (var p in patterns)
            {
                var pp = p;
                var id = AiBadge(p.Id, p.ByType ? Theme.AiLight : Color.FromArgb(238, 239, 242), p.ByType ? Theme.Ai : Theme.Muted);
                id.Location = new Point(16, y + 2);
                var head = Theme.Lbl(p.Category + ": «" + p.Param + "» – " + p.Kind + " у " + p.Count + " " + MainForm.Plural(p.Count, "элемента", "элементов", "элементов"), Theme.FB, Theme.Text);
                head.Location = new Point(90, y + 2);
                var sug = new Label { Text = p.Suggestion, Location = new Point(90, y + 22), Size = new Size(c2.Width - 360, 34), Font = Theme.FS, ForeColor = Theme.Muted, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
                var bShow = Theme.Btn("Показать", false); bShow.Width = 90; bShow.Location = new Point(c2.Width - 230, y + 8); bShow.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                var bReview = Theme.Btn("Рассмотреть", true); bReview.Width = 110; bReview.Location = new Point(c2.Width - 130, y + 8); bReview.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                bShow.Click += delegate { owner.ShowInModel(new string[0], pp.Uids, new string[0], ShowMode.Select); };
                bReview.Click += delegate { Review(pp); };
                c2.Controls.AddRange(new Control[] { id, head, sug, bShow, bReview });
                y += 74;
            }
            flow.Controls.Add(c2);

            // ---- Журнал решений (M3) ----
            var list = Decisions.All(store);
            var c3 = Card(84 + Math.Min(8, Math.Max(1, list.Count)) * 28 + 30);
            var t3 = Theme.Lbl("Журнал решений", Theme.FH, Theme.Text);
            t3.Location = new Point(16, 14);
            int total = list.Count, plain = list.Count(d => d.Result == "принято"), edit = list.Count(d => d.Result == "принято с правкой"), rej = list.Count(d => d.Result == "отклонено");
            var m = Theme.Lbl(total == 0 ? "Решений пока нет." : "Всего " + total + ": принято без правок " + plain + " (" + (100 * plain / total) + "%), с правкой " + edit + ", отклонено " + rej + ". Цель: ≥ 70% без правок, ≤ 10% отклонено проверкой.", Theme.FS, Theme.Muted);
            m.Location = new Point(16, 38);
            var dg = new DataGridView
            {
                Location = new Point(16, 60), Size = new Size(c3.Width - 32, c3.Height - 76), Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
                BackgroundColor = Theme.Panel, BorderStyle = BorderStyle.None, RowHeadersVisible = false, AllowUserToAddRows = false, ReadOnly = true,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, GridColor = Theme.Line, EnableHeadersVisualStyles = false, Font = Theme.FS,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            };
            dg.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
            dg.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            dg.DefaultCellStyle.SelectionBackColor = Theme.RowSel;
            dg.DefaultCellStyle.SelectionForeColor = Theme.Text;
            foreach (var col in new[] { "Время", "Кто", "Сравнение", "Предложение", "Источник", "Проверка", "Решение", "Кому", "Комментарий" }) dg.Columns.Add(col, col);
            foreach (var d in Enumerable.Reverse(list).Take(50))
                dg.Rows.Add(d.Time, d.User, d.Range, d.Item, d.Source, d.Check, d.Result, d.To, d.Comment);
            c3.Controls.AddRange(new Control[] { t3, m, dg });
            flow.Controls.Add(c3);
            flow.ResumeLayout();
        }

        /// <summary>EARS-28: каждое число в тексте должно быть в статистике ядра.</summary>
        string CheckNumbers(string text)
        {
            var known = new HashSet<string>();
            foreach (EventKind k in Enum.GetValues(typeof(EventKind))) known.Add(cmp.Count(k).ToString());
            known.Add((cmp.Count(EventKind.ParamFilled) + cmp.Count(EventKind.ParamAdded) + cmp.Count(EventKind.ParamRemoved)).ToString());
            foreach (var g in cmp.Events.GroupBy(e => e.Category)) known.Add(g.Count().ToString());
            foreach (var g in cmp.Events.SelectMany(e => e.Tags).GroupBy(t => t)) known.Add(g.Count().ToString());
            known.Add(patterns.Count.ToString());
            known.Add(patterns.Sum(p => p.Count).ToString());
            known.Add(cmp.From.Number.ToString());
            if (cmp.To != null) known.Add(cmp.To.Number.ToString());
            var nums = Regex.Matches(text, @"\d+").Cast<Match>().Select(x => x.Value).ToList();
            var bad = nums.Where(n => !known.Contains(n)).Distinct().ToList();
            return bad.Count == 0
                ? "✓ Проверка: все " + nums.Count + " чисел в тексте совпадают со статистикой ядра"
                : "✗ Проверка: числа " + string.Join(", ", bad) + " не найдены в статистике ядра – такой текст принять нельзя";
        }

        void SaveSummary(string text)
        {
            try
            {
                string dir = Path.Combine(store.Folder, "summaries");
                Directory.CreateDirectory(dir);
                string f = Path.Combine(dir, "v" + cmp.From.Number.ToString("000") + "_" + (cmp.To == null ? "текущая" : "v" + cmp.To.Number.ToString("000")) + ".txt");
                File.WriteAllText(f, text, new UTF8Encoding(true));
            }
            catch { }
        }

        void SaveDecision(string item, string text, string result, string edited, string to, string comment)
        {
            if (result != "отклонено" && !CheckNumbers(edited ?? text).StartsWith("✓"))
            {
                MessageBox.Show(this, "В тексте есть числа, которых нет в статистике. Исправьте текст или отклоните.", "BIM-Версии", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Decisions.Add(store, new Decision
            {
                Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), User = user, Range = cmp.From.Label + " → " + cmp.ToLabel,
                Item = item, Source = "шаблон (M4)", Text = text, Check = CheckNumbers(edited ?? text).StartsWith("✓") ? "числа совпали" : "есть расхождения",
                Result = result, Edited = edited, To = to, Comment = comment,
            });
            Rebuild();
        }

        void Review(RepeatedAction p)
        {
            using (var f = new ReviewForm(p, cmp))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                SaveDecision(p.Id + " " + p.Param, p.Suggestion, f.Result, f.Edited, f.To, f.Comment);
            }
        }
    }

    /// <summary>Окно подтверждения рекомендации (M2): система предлагает – человек решает.</summary>
    public sealed class ReviewForm : Form
    {
        public string Result, Edited, To, Comment;

        public ReviewForm(RepeatedAction p, Comparison cmp)
        {
            Text = "BIM-Версии – рассмотреть предложение";
            Font = Theme.F; BackColor = Theme.Panel; StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            ClientSize = new Size(640, 520);
            int y = 16;
            var t = Theme.Lbl("Рекомендация " + p.Id, Theme.FH, Theme.Text); t.Location = new Point(20, y); y += 28;
            var badge = new Label { Text = "Предложено системой · в модели ничего не меняется", AutoSize = true, BackColor = Theme.AiLight, ForeColor = Theme.Ai, Font = Theme.FSec, Padding = new Padding(6, 3, 6, 3), Location = new Point(20, y) }; y += 32;
            var s1 = Theme.Lbl("Что предлагается", Theme.FSec, Theme.Muted); s1.Location = new Point(20, y); y += 18;
            var what = new TextBox { Text = p.Suggestion, Multiline = true, Location = new Point(20, y), Size = new Size(600, 52), ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.AiLight }; y += 62;
            var s2 = Theme.Lbl("Как проверено", Theme.FSec, Theme.Muted); s2.Location = new Point(20, y); y += 18;
            var names = p.Uids.Select(u => cmp.Newer.Find(u)).Where(e => e != null).Take(6).Select(e => (Analysis.DisplayName(e) ?? "") + " (ID " + e.ElementId + ")");
            var how = new Label
            {
                Text = "• " + p.Count + " элементов найдено кодом в журнале " + cmp.From.Label + " → " + cmp.ToLabel + "; число совпадает со статистикой ядра.\n"
                    + (p.ByType ? "• У всех элементов одного типоразмера новое значение одинаковое – зависимость от типоразмера подтверждена.\n" : "")
                    + "• Примеры: " + string.Join("; ", names) + (p.Count > 6 ? "…" : ""),
                Location = new Point(20, y), Size = new Size(600, 64), ForeColor = Theme.Text,
            }; y += 70;
            var s3 = Theme.Lbl("Что произойдёт после подтверждения", Theme.FSec, Theme.Muted); s3.Location = new Point(20, y); y += 18;
            var after = new Label { Text = "Решение запишется в журнал решений (_log/ai-decisions.jsonl). Модель не изменится; плагин для автоматизации разрабатывается отдельно.", Location = new Point(20, y), Size = new Size(600, 32), ForeColor = Theme.Text }; y += 38;
            var rAccept = new RadioButton { Text = "Принять", Location = new Point(20, y), Checked = true, AutoSize = true };
            var rEdit = new RadioButton { Text = "Принять с правкой", Location = new Point(110, y), AutoSize = true };
            var rReject = new RadioButton { Text = "Отклонить", Location = new Point(260, y), AutoSize = true }; y += 28;
            var edit = new TextBox { Text = p.Suggestion, Multiline = true, Location = new Point(20, y), Size = new Size(600, 40), Enabled = false, BorderStyle = BorderStyle.FixedSingle }; y += 48;
            rEdit.CheckedChanged += delegate { edit.Enabled = rEdit.Checked; };
            var lTo = Theme.Lbl("Кому передать", Theme.F, Theme.Text); lTo.Location = new Point(20, y + 3);
            var to = new TextBox { Location = new Point(130, y), Width = 200, BorderStyle = BorderStyle.FixedSingle, Text = "BIM-координатор" };
            var lC = Theme.Lbl("Комментарий", Theme.F, Theme.Text); lC.Location = new Point(345, y + 3);
            var com = new TextBox { Location = new Point(440, y), Width = 180, BorderStyle = BorderStyle.FixedSingle }; y += 40;
            var ok = Theme.Btn("Записать решение", true); ok.Width = 160; ok.Location = new Point(460, y);
            var cancel = Theme.Btn("Отмена", false); cancel.Width = 90; cancel.Location = new Point(360, y);
            cancel.DialogResult = DialogResult.Cancel;
            ok.Click += delegate
            {
                Result = rAccept.Checked ? "принято" : rEdit.Checked ? "принято с правкой" : "отклонено";
                Edited = rEdit.Checked ? edit.Text : null;
                To = to.Text; Comment = com.Text;
                DialogResult = DialogResult.OK;
            };
            CancelButton = cancel;
            Controls.AddRange(new Control[] { t, badge, s1, what, s2, how, s3, after, rAccept, rEdit, rReject, edit, lTo, to, lC, com, ok, cancel });
        }
    }
}
