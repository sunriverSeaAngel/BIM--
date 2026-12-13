// Сравнение версий по UniqueId (EARS-05, EARS-06). Сложность O(n), без сопоставления по геометрии.
using System;
using System.Collections.Generic;

namespace BimVersions.Core
{
    public static class DiffEngine
    {
        public static ChangeSet Compare(Snapshot older, Snapshot newer)
        {
            if (older == null) throw new ArgumentNullException("older");
            if (newer == null) throw new ArgumentNullException("newer");
            var changes = new List<ElementChange>();

            ElementState prev;
            foreach (var e in newer.Elements)
            {
                if (!older.Index.TryGetValue(e.UniqueId, out prev))
                {
                    // EARS-06: нет совпадающего UniqueId – элемент добавлен, даже если геометрия совпадает с удалённым.
                    changes.Add(new ElementChange(e.UniqueId, ChangeKind.Added, e.Category, Array.Empty<string>()));
                    continue;
                }
                var attrs = ChangedAttributes(prev, e);
                if (attrs.Count > 0)
                    changes.Add(new ElementChange(e.UniqueId, ChangeKind.Modified, e.Category, attrs));
            }
            foreach (var e in older.Elements)
                if (!newer.Index.ContainsKey(e.UniqueId))
                    changes.Add(new ElementChange(e.UniqueId, ChangeKind.Removed, e.Category, Array.Empty<string>()));

            // Детерминированный порядок: вид, затем UniqueId (не зависит от порядка элементов в файлах).
            changes.Sort((a, b) =>
            {
                int k = a.Kind.CompareTo(b.Kind);
                return k != 0 ? k : string.CompareOrdinal(a.UniqueId, b.UniqueId);
            });
            return new ChangeSet(older.Version, newer.Version, changes);
        }

        static readonly List<string> NoChanges = new List<string>(0);

        internal static List<string> ChangedAttributes(ElementState a, ElementState b)
        {
            List<string> attrs = null;
            if (!string.Equals(a.Family, b.Family, StringComparison.Ordinal)) (attrs = attrs ?? new List<string>()).Add("Семейство");
            if (!string.Equals(a.Type, b.Type, StringComparison.Ordinal)) (attrs = attrs ?? new List<string>()).Add("Тип");
            if (!string.Equals(a.GeometryHash, b.GeometryHash, StringComparison.Ordinal)) (attrs = attrs ?? new List<string>()).Add("Геометрия");

            // Быстрый путь: один проход по параметрам без LINQ; сортировка только при найденных различиях.
            var pa = a.Parameters; var pb = b.Parameters;
            List<string> diff = null;
            if (pa != null)
                foreach (var kv in pa)
                {
                    string vb = null;
                    if (pb == null || !pb.TryGetValue(kv.Key, out vb) || !string.Equals(kv.Value, vb, StringComparison.Ordinal))
                        (diff = diff ?? new List<string>()).Add(kv.Key);
                }
            if (pb != null)
                foreach (var key in pb.Keys)
                    if (pa == null || !pa.ContainsKey(key))
                        (diff = diff ?? new List<string>()).Add(key);
            if (diff != null)
            {
                diff.Sort(StringComparer.Ordinal);
                attrs = attrs ?? new List<string>();
                foreach (var name in diff) attrs.Add("Параметр:" + name);
            }
            return attrs ?? NoChanges;
        }
    }
}
