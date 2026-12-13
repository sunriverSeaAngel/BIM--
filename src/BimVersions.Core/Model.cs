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
        // Поля для показа человеку; в сравнении не участвуют.
        [DataMember(Name = "name", EmitDefaultValue = false)] public string Name { get; set; }
        [DataMember(Name = "id", EmitDefaultValue = false)] public string ElementId { get; set; }
        [DataMember(Name = "level", EmitDefaultValue = false)] public string Level { get; set; }

        public ElementState Clone()
        {
            return new ElementState
            {
                UniqueId = UniqueId, Category = Category, Family = Family, Type = Type, GeometryHash = GeometryHash,
                Name = Name, ElementId = ElementId, Level = Level,
                Parameters = Parameters == null ? null : new Dictionary<string, string>(Parameters),
            };
        }
    }

    /// <summary>Версия модели: набор состояний элементов с уникальными UniqueId.</summary>
    public sealed class Snapshot
    {
        public string ModelId { get; private set; }
        public int Version { get; private set; }
        public IReadOnlyList<ElementState> Elements { get; private set; }
        internal Dictionary<string, ElementState> Index { get; private set; }

        public Snapshot(string modelId, int version, IEnumerable<ElementState> elements)
        {
            ModelId = modelId;
            Version = version;
            if (elements == null) throw new ArgumentNullException("elements");
            var list = elements.ToList();
            var index = new Dictionary<string, ElementState>(list.Count, StringComparer.Ordinal);
            foreach (var e in list)
            {
                if (string.IsNullOrEmpty(e.UniqueId))
                    throw new ArgumentException("Элемент без UniqueId");
                if (index.ContainsKey(e.UniqueId))
                    throw new ArgumentException("Повтор UniqueId в версии " + version + ": " + e.UniqueId);
                index.Add(e.UniqueId, e);
            }
            Elements = list;
            Index = index;
        }

        /// <summary>Элемент по UniqueId или null.</summary>
        public ElementState Find(string uniqueId)
        {
            ElementState e;
            return uniqueId != null && Index.TryGetValue(uniqueId, out e) ? e : null;
        }
    }

    public enum ChangeKind { Added, Removed, Modified }

    /// <summary>Изменение одного элемента между двумя версиями.</summary>
    public sealed class ElementChange
    {
        public string UniqueId { get; private set; }
        public ChangeKind Kind { get; private set; }
        public string Category { get; private set; }
        /// <summary>«Семейство», «Тип», «Геометрия», «Параметр:&lt;имя&gt;».</summary>
        public IReadOnlyList<string> Attributes { get; private set; }

        public ElementChange(string uniqueId, ChangeKind kind, string category, IReadOnlyList<string> attributes)
        {
            UniqueId = uniqueId; Kind = kind; Category = category; Attributes = attributes;
        }
    }

    /// <summary>Результат сравнения пары версий.</summary>
    public sealed class ChangeSet
    {
        public int FromVersion { get; private set; }
        public int ToVersion { get; private set; }
        public IReadOnlyList<ElementChange> Changes { get; private set; }

        public ChangeSet(int from, int to, IReadOnlyList<ElementChange> changes)
        {
            FromVersion = from; ToVersion = to; Changes = changes;
        }

        public int Count(ChangeKind kind) { return Changes.Count(c => c.Kind == kind); }
    }
}
