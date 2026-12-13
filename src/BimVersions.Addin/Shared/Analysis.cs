// Разбор результата ядра в события журнала (экран U2), статистику (U3) и повторяющиеся действия (M1/M4).
// Всё считает обычный код; ИИ в этом нет.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BimVersions.Core;

namespace BimVersions.Addin
{
    public enum EventKind { Created, Modified, Removed, ParamFilled, ParamAdded, ParamRemoved }

    public sealed class Part
    {
        public string Tag;   // «Типоразмер», «Семейство», «Перемещение», «Высота», «Геометрия», имя параметра
        public string Old;
        public string New;
        public string Note;
    }

    public sealed class EventRow
    {
        public EventKind Kind;
        public string UniqueId, ElementId, Name, Category, Level, Participant;
        public DateTime Time;
        public readonly List<string> Tags = new List<string>();
        public readonly List<Part> Parts = new List<Part>();
        public bool Checked;

        public string KindText
        {
            get { return Analysis.KindName(Kind); }
        }

        public string Title
        {
            get { return string.IsNullOrEmpty(Name) ? Category : Name; }
        }

        public string Sub
        {
            get
            {
                string s = string.IsNullOrEmpty(ElementId) ? "" : "ID " + ElementId;
                if (!string.IsNullOrEmpty(Level)) s += (s.Length > 0 ? ", " : "") + Level;
                return s;
            }
        }

        public string DetailsText
        {
            get
            {
                return string.Join("; ", Parts.Select(p =>
                    p.Note ?? (p.Tag + ": " + (string.IsNullOrEmpty(p.Old) ? "пусто" : p.Old) + " → " + (string.IsNullOrEmpty(p.New) ? "пусто" : p.New))));
            }
        }
    }

    public sealed class RepeatedAction
    {
        public string Id, Category, Param, Kind, Suggestion;
        public int Count;
        public bool ByType;
        public List<string> Uids = new List<string>();
    }

    public sealed class Comparison
    {
        public VersionInfo From;          // null не бывает
        public VersionInfo To;            // null – текущая модель
        public Snapshot Older, Newer;
        public ChangeSet Changes;
        public List<EventRow> Events = new List<EventRow>();
        public long Ms;

        public string ToLabel
        {
            get { return To == null ? "Текущая модель" : To.Label; }
        }

        public int Count(EventKind k)
        {
            return Events.Count(e => e.Kind == k);
        }

        public IEnumerable<string> Uids(EventKind k)
        {
            return Events.Where(e => e.Kind == k).Select(e => e.UniqueId).Distinct();
        }

        public int Affected
        {
            get { return Events.Select(e => e.UniqueId).Distinct().Count(); }
        }
    }

    public static class Analysis
    {
        public static readonly string[] ChangeTags = { "Типоразмер", "Семейство", "Перемещение", "Поворот", "Высота", "Геометрия", "Параметры" };

        public static string KindName(EventKind k)
        {
            switch (k)
            {
                case EventKind.Created: return "Создан";
                case EventKind.Modified: return "Изменён";
                case EventKind.Removed: return "Удалён";
                case EventKind.ParamFilled: return "Параметр заполнен";
                case EventKind.ParamAdded: return "Параметр добавлен";
                default: return "Параметр удалён";
            }
        }

        public static string KindGroupName(EventKind k)
        {
            switch (k)
            {
                case EventKind.Created: return "Созданы";
                case EventKind.Modified: return "Изменены";
                case EventKind.Removed: return "Удалены";
                case EventKind.ParamFilled: return "Параметры заполнены";
                case EventKind.ParamAdded: return "Параметры добавлены";
                default: return "Параметры удалены";
            }
        }

        public static Comparison Compare(Snapshot older, VersionInfo from, Snapshot newer, VersionInfo to, string currentUser)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var cmp = new Comparison { From = from, To = to, Older = older, Newer = newer };
            cmp.Changes = DiffEngine.Compare(older, newer);
            string who = to != null ? to.Author : currentUser;
            DateTime when = to != null ? to.When : DateTime.Now;
            foreach (var c in cmp.Changes.Changes)
            {
                var a = older.Find(c.UniqueId);
                var b = newer.Find(c.UniqueId);
                var src = b ?? a;
                Func<EventKind, EventRow> make = k => new EventRow
                {
                    Kind = k, UniqueId = c.UniqueId, ElementId = src.ElementId, Name = DisplayName(src),
                    Category = src.Category ?? "(без категории)", Level = src.Level, Participant = who, Time = when,
                };
                if (c.Kind == ChangeKind.Added) { cmp.Events.Add(make(EventKind.Created)); continue; }
                if (c.Kind == ChangeKind.Removed)
                {
                    var r = make(EventKind.Removed);
                    r.Parts.Add(new Part { Note = "Был: " + (a.Type ?? a.Category) + (string.IsNullOrEmpty(a.Level) ? "" : ", " + a.Level) + " (можно посмотреть в версии " + (from != null ? from.Number.ToString() : "") + ")" });
                    cmp.Events.Add(r);
                    continue;
                }
                EventRow mod = null, filled = null, added = null, removed = null;
                foreach (string attr in c.Attributes)
                {
                    if (attr == "Семейство") Ensure(ref mod, make, EventKind.Modified).Parts.Add(new Part { Tag = "Семейство", Old = a.Family, New = b.Family });
                    else if (attr == "Тип") Ensure(ref mod, make, EventKind.Modified).Parts.Add(new Part { Tag = "Типоразмер", Old = a.Type, New = b.Type });
                    else if (attr == "Геометрия") Geometry(Ensure(ref mod, make, EventKind.Modified), a.GeometryHash, b.GeometryHash);
                    else if (attr.StartsWith("Параметр:"))
                    {
                        string p = attr.Substring(9);
                        string ov = Get(a, p), nv = Get(b, p);
                        if (p == "Поворот")
                        {
                            Ensure(ref mod, make, EventKind.Modified).Parts.Add(new Part { Tag = "Поворот", Old = ov, New = nv });
                            continue;
                        }
                        bool hadKey = a.Parameters != null && a.Parameters.ContainsKey(p);
                        bool hasKey = b.Parameters != null && b.Parameters.ContainsKey(p);
                        if (!hadKey && hasKey) Ensure(ref added, make, EventKind.ParamAdded).Parts.Add(new Part { Tag = p, New = nv });
                        else if (hadKey && !hasKey) Ensure(ref removed, make, EventKind.ParamRemoved).Parts.Add(new Part { Tag = p, Old = ov });
                        else if (string.IsNullOrEmpty(ov) && !string.IsNullOrEmpty(nv)) Ensure(ref filled, make, EventKind.ParamFilled).Parts.Add(new Part { Tag = p, Old = ov, New = nv });
                        else
                        {
                            var m = Ensure(ref mod, make, EventKind.Modified);
                            m.Parts.Add(new Part { Tag = p, Old = ov, New = nv });
                            if (!m.Tags.Contains("Параметры")) m.Tags.Add("Параметры");
                        }
                    }
                }
                if (mod != null)
                {
                    foreach (var part in mod.Parts)
                        if (ChangeTags.Contains(part.Tag) && part.Tag != "Параметры" && !mod.Tags.Contains(part.Tag))
                            mod.Tags.Add(part.Tag);
                    cmp.Events.Add(mod);
                }
                if (filled != null) cmp.Events.Add(filled);
                if (added != null) cmp.Events.Add(added);
                if (removed != null) cmp.Events.Add(removed);
            }
            cmp.Events = cmp.Events.OrderBy(e => e.Category, StringComparer.CurrentCulture)
                .ThenBy(e => (int)e.Kind).ThenBy(e => e.Title, StringComparer.CurrentCulture).ToList();
            sw.Stop();
            cmp.Ms = sw.ElapsedMilliseconds;
            return cmp;
        }

        static EventRow Ensure(ref EventRow r, Func<EventKind, EventRow> make, EventKind k)
        {
            if (r == null) r = make(k);
            return r;
        }

        static string Get(ElementState s, string p)
        {
            string v;
            return s.Parameters != null && s.Parameters.TryGetValue(p, out v) ? v : null;
        }

        public static string DisplayName(ElementState s)
        {
            if (!string.IsNullOrEmpty(s.Name)) return s.Name;
            if (!string.IsNullOrEmpty(s.Type)) return s.Type;
            return s.Category;
        }

        public static long[] Box(string g)
        {
            if (string.IsNullOrEmpty(g)) return null;
            var p = g.Split(';');
            if (p.Length != 6) return null;
            var r = new long[6];
            for (int i = 0; i < 6; i++)
                if (!long.TryParse(p[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out r[i])) return null;
            return r;
        }

        static void Geometry(EventRow row, string ga, string gb)
        {
            long[] a = Box(ga), b = Box(gb);
            if (a == null || b == null)
            {
                row.Parts.Add(new Part { Tag = "Геометрия", Note = "Геометрия изменена" });
                return;
            }
            long sx = a[3] - a[0], sy = a[4] - a[1], sz = a[5] - a[2];
            long tx = b[3] - b[0], ty = b[4] - b[1], tz = b[5] - b[2];
            long dx = b[0] - a[0], dy = b[1] - a[1], dz = b[2] - a[2];
            if (sx == tx && sy == ty && sz == tz)
            {
                var parts = new List<string>();
                if (dx != 0) parts.Add("ΔX " + Signed(dx) + " мм");
                if (dy != 0) parts.Add("ΔY " + Signed(dy) + " мм");
                if (dz != 0) parts.Add("ΔZ " + Signed(dz) + " мм");
                row.Parts.Add(new Part { Tag = "Перемещение", Note = string.Join(", ", parts) });
                return;
            }
            if (sz != tz && sx == tx && sy == ty)
            {
                row.Parts.Add(new Part { Tag = "Высота", Old = sz + " мм", New = tz + " мм" });
                return;
            }
            row.Parts.Add(new Part { Tag = "Геометрия", Old = sx + "×" + sy + "×" + sz, New = tx + "×" + ty + "×" + tz + " мм" });
        }

        static string Signed(long v)
        {
            return (v > 0 ? "+" : "−") + Math.Abs(v).ToString("N0", Ui.Theme.Ru);
        }

        /// <summary>Повторяющиеся действия: одинаковое изменение у многих элементов (основа предложений плагинов).</summary>
        public static List<RepeatedAction> Patterns(Comparison cmp, int min)
        {
            var res = new List<RepeatedAction>();
            var paramEvents = cmp.Events.Where(e => e.Kind == EventKind.Modified || e.Kind == EventKind.ParamFilled);
            var groups = paramEvents
                .SelectMany(e => e.Parts.Where(p => p.Note == null && !ChangeTags.Contains(p.Tag)).Select(p => new { e, p }))
                .GroupBy(x => x.e.Category + "\u0001" + x.p.Tag);
            int n = 1;
            foreach (var g in groups.OrderByDescending(g => g.Count()))
            {
                if (g.Count() < min) continue;
                var first = g.First();
                var ra = new RepeatedAction
                {
                    Category = first.e.Category, Param = first.p.Tag, Count = g.Count(),
                    Kind = first.e.Kind == EventKind.ParamFilled ? "заполнение" : "изменение",
                };
                ra.Uids.AddRange(g.Select(x => x.e.UniqueId));
                // P-03: новое значение однозначно определяется типоразмером.
                var byType = g.GroupBy(x => (cmp.Newer.Find(x.e.UniqueId) ?? new ElementState()).Type ?? "")
                    .ToDictionary(t => t.Key, t => t.Select(x => x.p.New ?? "").Distinct().Count());
                ra.ByType = byType.Values.All(c => c == 1);
                ra.Id = (ra.ByType ? "P-03" : "P-01") + "." + n++;
                ra.Suggestion = ra.ByType
                    ? "Значение «" + ra.Param + "» зависит только от типоразмера (" + byType.Count + " тип.). Плагин может заполнять его автоматически по таблице «типоразмер → значение»."
                    : "«" + ra.Param + "» менялся вручную у " + ra.Count + " элементов категории «" + ra.Category + "». Можно ускорить пакетным редактированием по фильтру.";
                res.Add(ra);
            }
            var moves = cmp.Events.Where(e => e.Kind == EventKind.Modified)
                .SelectMany(e => e.Parts.Where(p => p.Tag == "Перемещение").Select(p => new { e, p }))
                .GroupBy(x => x.p.Note);
            foreach (var g in moves.Where(g => g.Count() >= min))
            {
                var ra = new RepeatedAction
                {
                    Id = "P-05." + n++, Category = string.Join(", ", g.Select(x => x.e.Category).Distinct()),
                    Param = "Перемещение", Count = g.Count(), Kind = "перемещение",
                    Suggestion = g.Count() + " элементов сдвинуты одинаково (" + g.Key + "). Если это перенос оси или отметки – его можно делать одной командой плагина.",
                };
                ra.Uids.AddRange(g.Select(x => x.e.UniqueId));
                res.Add(ra);
            }
            return res;
        }

        /// <summary>Заполненность параметров в версии (U3): доля элементов категории с непустым значением.</summary>
        public static List<Tuple<string, string, double>> Fill(Snapshot s, int top)
        {
            var res = new List<Tuple<string, string, double>>();
            if (s.Elements.Count == 0) return res;
            var keys = s.Elements.Where(e => e.Parameters != null).SelectMany(e => e.Parameters.Keys.Where(k => !Service(k)).Select(k => new { k, e.Category }))
                .GroupBy(x => x.k).Select(g => new { Name = g.Key, Cats = g.Select(x => x.Category).Distinct().ToList(), N = g.Count() })
                .Where(x => x.N >= 2).OrderByDescending(x => x.N).Take(40).ToList();
            foreach (var k in keys)
            {
                var pool = s.Elements.Where(e => k.Cats.Contains(e.Category)).ToList();
                int filled = pool.Count(e => !string.IsNullOrEmpty(Get(e, k.Name)));
                res.Add(Tuple.Create(k.Name, string.Join(", ", k.Cats.Take(3)) + (k.Cats.Count > 3 ? "…" : ""), pool.Count == 0 ? 0 : (double)filled / pool.Count));
            }
            // Показываем самые «проблемные» и самые заполненные вперемешку не нужно: сортируем по заполненности.
            return res.OrderByDescending(t => t.Item3).Take(top).ToList();
        }

        static bool Service(string name)
        {
            string n = name.ToLowerInvariant();
            return n.Contains("ifc") || n.StartsWith("стадия") || n.StartsWith("phase") || n == "поворот" || n.Contains("типоразмер");
        }

        /// <summary>Шаблонная сводка (резервный режим M4, EARS-29). Числа берутся только из статистики ядра.</summary>
        public static string TemplateSummary(Comparison cmp, List<RepeatedAction> patterns)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("Сравнение: " + cmp.From.Label + " → " + cmp.ToLabel + ". ");
            sb.Append("Создано " + cmp.Count(EventKind.Created) + ", изменено " + cmp.Count(EventKind.Modified) + ", удалено " + cmp.Count(EventKind.Removed) + " элементов");
            int pf = cmp.Count(EventKind.ParamFilled) + cmp.Count(EventKind.ParamAdded) + cmp.Count(EventKind.ParamRemoved);
            sb.Append(pf > 0 ? "; ещё у " + pf + " элементов менялся только состав или заполнение параметров.\n" : ".\n");
            var cats = cmp.Events.GroupBy(e => e.Category).OrderByDescending(g => g.Count()).Take(3).ToList();
            if (cats.Count > 0)
                sb.Append("Больше всего событий: " + string.Join(", ", cats.Select(g => "«" + g.Key + "» – " + g.Count())) + ".\n");
            var tags = cmp.Events.SelectMany(e => e.Tags).GroupBy(t => t).OrderByDescending(g => g.Count()).Take(3).ToList();
            if (tags.Count > 0)
                sb.Append("Виды изменений: " + string.Join(", ", tags.Select(g => g.Key.ToLower() + " – " + g.Count())) + ".\n");
            if (patterns.Count > 0)
                sb.Append("Похожих повторяющихся действий: " + patterns.Count + " (" + patterns.Sum(p => p.Count) + " элементов) – их можно ускорить плагином.");
            else
                sb.Append("Повторяющихся действий не найдено.");
            return sb.ToString();
        }
    }
}
