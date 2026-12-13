// Предпросмотр окон «BIM-Версии» без Revit: подставная модель и хранилище во временной папке.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using BimVersions.Addin;
using BimVersions.Addin.Ui;
using BimVersions.Core;

class FakeHost : IModelHost
{
    public List<ElementState> Cur;
    public string ModelName { get { return "AR_K2_Central"; } }
    public string ModelFile { get { return "AR_K2_Central.rvt, рабочий набор «Архитектура»"; } }
    public string User { get { return "Кизченко А. А."; } }
    public List<ElementState> ReadCurrent(out long ms) { ms = 412; return Cur; }
    public string Show(ICollection<string> c, ICollection<string> m, ICollection<string> p, ShowMode mode, bool v3) { return mode + ": " + (c.Count + m.Count + p.Count) + " эл."; }
    public string Reset(ICollection<string> u, bool v3) { return "сброшено"; }
    public string SaveSelection(string n, ICollection<string> u) { return "набор " + n; }
}

static class Preview
{
    static ElementState E(string uid, string cat, string fam, string type, string level, long x, long y, int id, params string[] kv)
    {
        var d = new Dictionary<string, string>();
        foreach (var s in kv) { var i = s.IndexOf('='); d[s.Substring(0, i)] = s.Substring(i + 1); }
        long w = cat == "Стены" ? 6000 : 1200, h = cat == "Стены" ? 3000 : 1500;
        return new ElementState { UniqueId = uid, Category = cat, Family = fam, Type = type, Level = level, ElementId = id.ToString("N0", Theme.Ru).Replace('\u00a0', ' '),
            Name = (cat == "Окна" ? "Окно " : cat == "Двери" ? "Дверь " : cat == "Стены" ? "Стена " : cat == "Колонны" ? "Колонна " : "Перекрытие ") + type,
            Parameters = d, GeometryHash = x + ";" + y + ";0;" + (x + w) + ";" + (y + 250) + ";" + h };
    }

    static List<ElementState> V1()
    {
        var r = new List<ElementState>();
        var rnd = new Random(7);
        int id = 398100;
        for (int i = 0; i < 60; i++) r.Add(E("W" + i, "Стены", "Базовая стена", i % 3 == 0 ? "Наружная 640" : "ГКЛ 100", "Уровень " + (1 + i % 3), i * 7000, 0, id++, "ADSK_Марка=С-" + i, "Комментарии=", "Предел огнестойкости=" + (i % 2 == 0 ? "REI 150" : "")));
        for (int i = 0; i < 40; i++) r.Add(E("O" + i, "Окна", "ОК_Одностворчатое", i % 2 == 0 ? "900 × 1500" : "1200 × 1500", "Уровень " + (1 + i % 3), i * 3000, 500, id++, "ADSK_Марка=" + (i < 18 ? "" : "ОК-" + (i % 4)), "Предел огнестойкости="));
        for (int i = 0; i < 30; i++) r.Add(E("D" + i, "Двери", "ДГ 21-9", "ДГ 21-9", "Уровень " + (1 + i % 3), i * 4000, 900, id++, "ADSK_Марка=Д-" + i, "Предел огнестойкости=" + (i < 10 ? "EI 30" : "")));
        for (int i = 0; i < 12; i++) r.Add(E("K" + i, "Колонны", "Колонна прямоуг.", "400×400", "Уровень 1", i * 6000, 6000, id++, "ADSK_Марка=К-" + i));
        for (int i = 0; i < 6; i++) r.Add(E("F" + i, "Перекрытия", "Перекрытие", "ЖБ 220", "Уровень " + (1 + i % 3), 0, i * 100, id++, "ADSK_Марка=П-" + i));
        return r;
    }

    static List<ElementState> Next(List<ElementState> prev, int step)
    {
        var r = prev.Select(e => e.Clone()).ToList();
        if (step == 1)
        {
            for (int i = 0; i < 12; i++) r.First(e => e.UniqueId == "O" + i).Parameters["ADSK_Марка"] = i % 2 == 0 ? "ОК-1" : "ОК-2";
            r.RemoveAll(e => e.UniqueId == "W5" || e.UniqueId == "D3");
            r.Add(E("W100", "Стены", "Базовая стена", "ГКЛ 100", "Уровень 3", 1000, 9000, 415008));
            r.First(e => e.UniqueId == "K4").GeometryHash = "24250;6000;0;25450;6250;1500";
        }
        else
        {
            var w = r.First(e => e.UniqueId == "O3"); w.Type = "1200 × 1500";
            var w7 = r.First(e => e.UniqueId == "O7"); w7.Family = "ОК_Двустворчатое_ПВХ"; w7.Type = "1200 × 1500";
            for (int i = 10; i < 16; i++) r.First(e => e.UniqueId == "D" + i).Parameters["Предел огнестойкости"] = "EI 30";
            for (int i = 0; i < 5; i++) { var e = r.First(x => x.UniqueId == "W" + (10 + i)); e.GeometryHash = Shift(e.GeometryHash, 350, -120); }
            r.First(e => e.UniqueId == "D12").GeometryHash = "48000;900;-50;49200;1150;1450";
            foreach (var e in r.Where(x => x.Category == "Двери")) e.Parameters["Класс огнестойкости"] = "";
            r.RemoveAll(e => e.UniqueId == "O2");
            r.Add(E("D100", "Двери", "ДГ 21-9", "ДГ 21-9", "Уровень 3", 1500, 9000, 415011));
            r.Add(E("D101", "Двери", "ДГ 21-9", "ДГ 21-9", "Уровень 3", 3500, 9000, 415012));
            r.First(e => e.UniqueId == "W20").Parameters.Remove("Комментарии");
        }
        return r;
    }

    static string Shift(string g, long dx, long dy)
    {
        var b = Analysis.Box(g);
        return (b[0] + dx) + ";" + (b[1] + dy) + ";" + b[2] + ";" + (b[3] + dx) + ";" + (b[4] + dy) + ";" + b[5];
    }

    static Control FindGrid(Control c, string col)
    {
        var dg = c as DataGridView;
        if (dg != null && dg.Columns.Contains(col) && dg.Columns.Contains("cat")) return dg;
        foreach (Control x in c.Controls) { var r = FindGrid(x, col); if (r != null) return r; }
        return null;
    }

    [STAThread]
    static void Main(string[] args)
    {
        string root = "/tmp/bim-preview-store";
        if (Directory.Exists(root)) Directory.Delete(root, true);
        Storage.SetRoot(root);
        var host = new FakeHost();
        var v1 = V1(); var v2 = Next(v1, 1); var cur = Next(v2, 2);
        var store = new ModelStore(root, host.ModelName);
        store.Commit(v1, "Ахмедов Р. Ш.", "Исходная модель", 380);
        store.Commit(v2, "Сидорова Е. А.", "Марки окон, перегородки", 395);
        var other = new ModelStore(root, "KR_K2_Central");
        other.Commit(v1.Where(e => e.Category == "Колонны" || e.Category == "Перекрытия").ToList(), "Ким М. О.", "", 120);
        host.Cur = cur;
        Decisions.Add(store, new Decision { Time = "2026-12-12 16:40", User = "Петров И. В.", Range = "Версия 1 → Версия 2", Item = "P-03.1 ADSK_Марка", Source = "шаблон (M4)", Check = "числа совпали", Result = "принято", To = "BIM-координатор" });

        string what = args.Length > 0 ? args[0] : "0";
        string shot = args.Length > 1 ? args[1] : "/tmp/shot.png";
        Form f;
        if (what == "commit") f = new CommitForm(store, cur.Count, host.User);
        else if (what == "project") f = new ProjectForm(store.Name, host.ModelName);
        else f = new MainForm(host, store, int.Parse(what));
        var t = new Timer { Interval = 2500 };
        t.Tick += delegate
        {
            t.Stop();
            if (what == "review")
            {
                ((MainForm)f).Hide();
            }
            Process.Start("import", "-window root " + shot).WaitForExit();
            Application.Exit();
        };
        f.Shown += delegate
        {
            if (what == "1")
            {
                var g = (DataGridView)FindGrid(f, "el");
                if (g != null && g.Rows.Count > 3) { g.ClearSelection(); g.Rows[3].Selected = true; }
            }
            t.Start();
        };
        f.StartPosition = FormStartPosition.Manual;
        f.Location = new System.Drawing.Point(0, 0);
        Application.Run(f);
    }
}
