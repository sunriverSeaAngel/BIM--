// Модель данных ядра «BIM-Версии» (CR-03…CR-05). Не зависит от Revit API.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace BimVersions.Core
{
    /// <summary>Состояние элемента модели в одной версии.</summary>
    [DataContract]
    public sealed class ElementState
    {
        [DataMember(Name = "uid")] public string UniqueId { get; set; }
        [DataMember(Name = "cat")] public string Category { get; set; }
        [DataMember(Name = "family")] public string Family { get; set; }
        [DataMember(Name = "type")] public string Type { get; set; }
        [DataMember(Name = "params")] public Dictionary<string, string> Parameters { get; set; }
        [DataMember(Name = "geom")] public string GeometryHash { get; set; }

        public ElementState Clone() => new ElementState
        {
            UniqueId = UniqueId, Category = Category, Family = Family, Type = Type, GeometryHash = GeometryHash,
            Parameters = Parameters == null ? null : new Dictionary<string, string>(Parameters),
        };
    }

    /// <summary>Версия модели: набор состояний элементов с уникальными UniqueId.</summary>
    public sealed class Snapshot
    {
        public string ModelId { get; }
        public int Version { get; }
        public IReadOnlyList<ElementState> Elements { get; }
        internal Dictionary<string, ElementState> Index { get; }

        public Snapshot(string modelId, int version, IEnumerable<ElementState> elements)
        {
            ModelId = modelId;
            Version = version;
            var list = elements?.ToList() ?? throw new ArgumentNullException(nameof(elements));
            var index = new Dictionary<string, ElementState>(list.Count, StringComparer.Ordinal);
            foreach (var e in list)
            {
                if (string.IsNullOrEmpty(e.UniqueId))
                    throw new ArgumentException("Элемент без UniqueId");
                if (index.ContainsKey(e.UniqueId))
                    throw new ArgumentException($"Повтор UniqueId в версии {version}: {e.UniqueId}");
                index.Add(e.UniqueId, e);
            }
            Elements = list;
            Index = index;
        }
    }

    public enum ChangeKind { Added, Removed, Modified }

    /// <summary>Изменение одного элемента между двумя версиями.</summary>
    public sealed class ElementChange
    {
        public string UniqueId { get; }
        public ChangeKind Kind { get; }
        public string Category { get; }
        /// <summary>«Семейство», «Тип», «Геометрия», «Параметр:&lt;имя&gt;».</summary>
        public IReadOnlyList<string> Attributes { get; }

        public ElementChange(string uniqueId, ChangeKind kind, string category, IReadOnlyList<string> attributes)
        {
            UniqueId = uniqueId; Kind = kind; Category = category; Attributes = attributes;
        }
    }

    /// <summary>Результат сравнения пары версий.</summary>
    public sealed class ChangeSet
    {
        public int FromVersion { get; }
        public int ToVersion { get; }
        public IReadOnlyList<ElementChange> Changes { get; }

        public ChangeSet(int from, int to, IReadOnlyList<ElementChange> changes)
        {
            FromVersion = from; ToVersion = to; Changes = changes;
        }

        public int Count(ChangeKind kind) => Changes.Count(c => c.Kind == kind);
    }
}
