// Окна «Зафиксировать версию» и «Выберите проект для проверки» (макет U1).
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BimVersions.Addin.Ui
{
    public sealed class CommitForm : Form
    {
        readonly TextBox author, comment;

        public string Author { get { return author.Text.Trim(); } }
        public string Comment { get { return comment.Text.Trim(); } }

        public CommitForm(ModelStore store, int elements, string user)
        {
            Text = "BIM-Версии – зафиксировать версию";
            Font = Theme.F; BackColor = Theme.Panel; StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            ClientSize = new Size(520, 330);
            int next = store.Last == null ? 1 : store.Last.Number + 1;
            var t = Theme.Lbl("Зафиксировать версию " + next, Theme.FH, Theme.Text); t.Location = new Point(20, 16);
            var s = new Label
            {
                Text = "Модель «" + store.Name + "»: " + elements.ToString("N0", Theme.Ru) + " элементов. "
                    + (store.Last == null ? "Это первая версия – с неё начнётся история." : "Предыдущая: " + store.Last.Label.ToLower() + " от " + store.Last.When.ToString("dd.MM.yyyy HH:mm") + ".")
                    + " Версии не изменяются после сохранения.",
                Location = new Point(20, 44), Size = new Size(480, 36), ForeColor = Theme.Muted,
            };
            var la = Theme.Lbl("Автор", Theme.FSec, Theme.Muted); la.Location = new Point(20, 92);
            author = new TextBox { Text = user, Location = new Point(20, 110), Width = 480, BorderStyle = BorderStyle.FixedSingle };
            var lc = Theme.Lbl("Что изменилось (комментарий к версии)", Theme.FSec, Theme.Muted); lc.Location = new Point(20, 146);
            comment = new TextBox { Location = new Point(20, 164), Size = new Size(480, 80), Multiline = true, BorderStyle = BorderStyle.FixedSingle };
            var where = new Label { Text = "Хранилище: " + store.Folder, Location = new Point(20, 250), Size = new Size(480, 18), Font = Theme.FS, ForeColor = Theme.Muted, AutoEllipsis = true };
            var ok = Theme.Btn("Зафиксировать", true); ok.Width = 140; ok.Location = new Point(360, 282);
            var cancel = Theme.Btn("Отмена", false); cancel.Width = 90; cancel.Location = new Point(262, 282);
            ok.Click += delegate
            {
                if (Author.Length == 0) { MessageBox.Show(this, "Укажите автора.", "BIM-Версии"); return; }
                DialogResult = DialogResult.OK;
            };
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok; CancelButton = cancel;
            Controls.AddRange(new Control[] { t, s, la, author, lc, comment, where, ok, cancel });
        }
    }

    public sealed class ProjectForm : Form
    {
        public ModelStore Chosen;
        public int Mode;    // 0 – с последней версии до текущей модели, 1 – две последние версии, 2 – выбрать вручную
        readonly DataGridView grid;
        readonly Label infoTitle, infoSub;
        readonly RadioButton m0, m1, m2;
        readonly string openModel;

        public ProjectForm(string currentStore, string openModel)
        {
            this.openModel = openModel;
            Text = "BIM-Версии – выбор проекта";
            Font = Theme.F; BackColor = Theme.Panel; StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            ClientSize = new Size(944, 560);
            var t = Theme.Lbl("Выберите проект для проверки", new Font(Theme.FontName, 14f, FontStyle.Bold), Theme.Text); t.Location = new Point(20, 16);
            var s = Theme.Lbl("Журнал, статистика и выбор в модели будут показаны только для этой модели.", Theme.F, Theme.Muted); s.Location = new Point(21, 46);
            grid = new DataGridView
            {
                Location = new Point(0, 80), Size = new Size(600, 420), BackgroundColor = Theme.Panel, BorderStyle = BorderStyle.None,
                RowHeadersVisible = false, AllowUserToAddRows = false, ReadOnly = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, GridColor = Theme.Line, EnableHeadersVisualStyles = false, Font = Theme.F,
                ColumnHeadersHeight = 30, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            };
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            grid.ColumnHeadersDefaultCellStyle.Font = Theme.FS;
            grid.DefaultCellStyle.SelectionBackColor = Theme.RowSel;
            grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            grid.DefaultCellStyle.Padding = new Padding(10, 0, 4, 0);
            grid.RowTemplate.Height = 46;
            grid.Columns.Add("m", "Модель");
            grid.Columns.Add("l", "Последняя версия");
            grid.Columns.Add("n", "Версий");
            grid.Columns["m"].Width = 270; grid.Columns["l"].Width = 210; grid.Columns["n"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            var models = Storage.Models();
            if (!models.Any(x => x.Name == openModel) && !string.IsNullOrEmpty(openModel)) models.Insert(0, new ModelStore(Storage.Root, openModel));
            foreach (var m in models)
            {
                string last = m.Last == null ? "ещё не фиксировалась" : m.Last.When.ToString("d MMM, HH:mm", Theme.Ru) + ", " + m.Last.Author;
                int i = grid.Rows.Add(m.Name + (m.Name == openModel ? "  (открыта)" : ""), last, m.Versions.Count);
                grid.Rows[i].Tag = m;
            }
            var right = new Panel { Location = new Point(600, 80), Size = new Size(344, 420), BackColor = Theme.Panel };
            right.Paint += (o, e) => { using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, 0, 0, right.Height); };
            infoTitle = Theme.Lbl("", Theme.FH, Theme.Text); infoTitle.Location = new Point(18, 12);
            infoSub = new Label { Location = new Point(18, 36), Size = new Size(310, 34), ForeColor = Theme.Muted, Font = Theme.FS };
            var what = Theme.Lbl("Что проверяем", Theme.FSec, Theme.Muted); what.Location = new Point(18, 84);
            m0 = new RadioButton { Text = "С последней версии до текущей модели", Location = new Point(18, 106), Width = 310, Checked = true };
            m1 = new RadioButton { Text = "Между двумя последними версиями", Location = new Point(18, 132), Width = 310 };
            m2 = new RadioButton { Text = "Между версиями – выберу в окне", Location = new Point(18, 158), Width = 310 };
            var root = new Label { Text = "Хранилище: " + Storage.Root, Location = new Point(18, 380), Size = new Size(310, 30), Font = Theme.FS, ForeColor = Theme.Muted };
            right.Controls.AddRange(new Control[] { infoTitle, infoSub, what, m0, m1, m2, root });
            grid.SelectionChanged += delegate { UpdateInfo(); };
            var bottom = new Panel { Location = new Point(0, 500), Size = new Size(944, 60), BackColor = Theme.Panel };
            bottom.Paint += (o, e) => { using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, 0, bottom.Width, 0); };
            var ok = Theme.Btn("Начать проверку", true); ok.Width = 150; ok.Location = new Point(774, 14);
            var cancel = Theme.Btn("Отмена", false); cancel.Width = 90; cancel.Location = new Point(676, 14);
            cancel.DialogResult = DialogResult.Cancel;
            ok.Click += delegate
            {
                if (grid.SelectedRows.Count == 0) return;
                Chosen = (ModelStore)grid.SelectedRows[0].Tag;
                Mode = m0.Checked ? 0 : m1.Checked ? 1 : 2;
                DialogResult = DialogResult.OK;
            };
            bottom.Controls.AddRange(new Control[] { ok, cancel });
            CancelButton = cancel;
            Controls.AddRange(new Control[] { t, s, grid, right, bottom });
            Shown += delegate
            {
                grid.ClearSelection();
                foreach (DataGridViewRow r in grid.Rows)
                    if (((ModelStore)r.Tag).Name == currentStore) { r.Selected = true; grid.CurrentCell = r.Cells[0]; }
                UpdateInfo();
            };
        }

        void UpdateInfo()
        {
            if (grid.SelectedRows.Count == 0) return;
            var m = (ModelStore)grid.SelectedRows[0].Tag;
            infoTitle.Text = m.Name;
            infoSub.Text = m.Last == null ? "Версий ещё нет: после «Зафиксировать версию» начнётся история." : "Последняя версия " + m.Last.Number + " от " + m.Last.When.ToString("dd.MM.yyyy HH:mm") + ", " + m.Last.Elements.ToString("N0", Theme.Ru) + " элементов";
            bool open = m.Name == openModel;
            m0.Enabled = open;
            if (!open && m0.Checked) m1.Checked = true;
        }
    }
}
