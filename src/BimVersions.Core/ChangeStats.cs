// Статистика изменений – основа отчётов и ИИ-сводки (EARS-19, EARS-27). Считает код, а не ИИ.
using System.Collections.Generic;

namespace BimVersions.Core
{
    public sealed class ChangeStats
    {
        public Dictionary<ChangeKind, int> ByKind { get; } = new Dictionary<ChangeKind, int>();
        public Dictionary<string, int> ByCategory { get; } = new Dictionary<string, int>();
        public Dictionary<string, int> ByAttribute { get; } = new Dictionary<string, int>();

        public static ChangeStats From(ChangeSet cs)
        {
            var s = new ChangeStats();
            foreach (var c in cs.Changes)
            {
                Inc(s.ByKind, c.Kind);
                Inc(s.ByCategory, c.Category ?? "(без категории)");
                foreach (var a in c.Attributes) Inc(s.ByAttribute, a);
            }
            return s;
        }

        static void Inc<T>(Dictionary<T, int> d, T key) => d[key] = d.TryGetValue(key, out var v) ? v + 1 : 1;
    }
}
