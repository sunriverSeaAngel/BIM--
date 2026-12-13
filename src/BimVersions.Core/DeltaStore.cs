// Хранение версий дельтами (EARS-26, NFR-12): только изменившиеся состояния и удалённые UniqueId.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BimVersions.Core
{
    public sealed class Delta
    {
        public string ModelId { get; set; }
        public int BaseVersion { get; set; }
        public int Version { get; set; }
        public List<ElementState> Upserts { get; set; }
        public List<string> Removed { get; set; }

        public Delta() { Upserts = new List<ElementState>(); Removed = new List<string>(); }
    }

    public static class DeltaStore
    {
        public static Delta Build(Snapshot prev, Snapshot next)
        {
            var d = new Delta { ModelId = next.ModelId, BaseVersion = prev.Version, Version = next.Version };
            ElementState p;
            foreach (var e in next.Elements)
                if (!prev.Index.TryGetValue(e.UniqueId, out p) || DiffEngine.ChangedAttributes(p, e).Count > 0)
                    d.Upserts.Add(e.Clone());
            foreach (var e in prev.Elements)
                if (!next.Index.ContainsKey(e.UniqueId))
                    d.Removed.Add(e.UniqueId);
            return d;
        }

        public static Snapshot Apply(Snapshot baseSnapshot, Delta delta)
        {
            if (delta.BaseVersion != baseSnapshot.Version)
                throw new ArgumentException("Дельта построена от версии " + delta.BaseVersion + ", а не " + baseSnapshot.Version);
            var removed = new HashSet<string>(delta.Removed, StringComparer.Ordinal);
            var upserts = delta.Upserts.ToDictionary(e => e.UniqueId, StringComparer.Ordinal);
            var result = new List<ElementState>(baseSnapshot.Elements.Count + delta.Upserts.Count);
            ElementState u;
            foreach (var e in baseSnapshot.Elements)
            {
                if (removed.Contains(e.UniqueId)) continue;
                if (upserts.TryGetValue(e.UniqueId, out u)) { result.Add(u.Clone()); upserts.Remove(e.UniqueId); }
                else result.Add(e);
            }
            result.AddRange(upserts.Values.Select(x => x.Clone()));
            return new Snapshot(baseSnapshot.ModelId, delta.Version, result);
        }
    }
}
