// Тесты приёмки ядра сравнения версий. Написаны ДО реализации (constitution, принцип V).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace BimVersions.Core.Tests
{
    [DataContract]
    public class ExpectedItem
    {
        [DataMember(Name = "kind")] public string Kind;
        [DataMember(Name = "attrs")] public List<string> Attrs;
    }

    public static class CoreTests
    {
        static readonly string Fx = Path.Combine("tests", "fixtures", "TEST-01");

        static ElementState El(string uid, string cat = "Стены", string type = "Наружная 640", string geom = "g1",
                               string[] p = null)
        {
            var e = new ElementState { UniqueId = uid, Category = cat, Family = "Базовая стена", Type = type, GeometryHash = geom,
                                       Parameters = new Dictionary<string, string>() };
            if (p != null) foreach (var kv in p) { var i = kv.IndexOf('='); e.Parameters[kv.Substring(0, i)] = kv.Substring(i + 1); }
            return e;
        }

        // Детерминированная синтетическая модель для тестов объёма и скорости.
        static List<ElementState> Synthetic(int n, int seed)
        {
            var r = new Random(seed);
            var cats = new[] { "Окна", "Двери", "Стены", "Колонны", "Перекрытия" };
            return Enumerable.Range(0, n).Select(i => El($"s-{i:D7}", cats[i % 5], $"Тип {r.Next(20)}", r.Next().ToString("x8"),
                new[] { $"ADSK_Марка=М-{r.Next(99)}", $"Уровень=Уровень {r.Next(9)}" })).ToList();
        }

        [Test("AC-05.1")]
        public static void T1_Etalon_AR_20000()
        {
            var v46 = SnapshotJson.Load(Path.Combine(Fx, "AR_K2_v46.json"));
            var v48 = SnapshotJson.Load(Path.Combine(Fx, "AR_K2_v48.json"));
            var ser = new DataContractJsonSerializer(typeof(Dictionary<string, ExpectedItem>),
                new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
            Dictionary<string, ExpectedItem> expected;
            using (var f = File.OpenRead(Path.Combine(Fx, "expected.json")))
                expected = (Dictionary<string, ExpectedItem>)ser.ReadObject(f);

            var cs = DiffEngine.Compare(v46, v48);
            Assert.Equal(120, cs.Count(ChangeKind.Added), "добавлено");
            Assert.Equal(35, cs.Count(ChangeKind.Removed), "удалено");
            Assert.Equal(410, cs.Count(ChangeKind.Modified), "изменено");
            Assert.Equal(expected.Count, cs.Changes.Count, "всего изменений (ложных быть не должно)");
            foreach (var c in cs.Changes)
            {
                Assert.True(expected.ContainsKey(c.UniqueId), $"ложное изменение {c.UniqueId}");
                var ex = expected[c.UniqueId];
                Assert.Equal(ex.Kind, c.Kind.ToString(), $"вид изменения {c.UniqueId}");
                Assert.Equal(string.Join("|", ex.Attrs), string.Join("|", c.Attributes.OrderBy(a => a, StringComparer.Ordinal)),
                             $"атрибуты {c.UniqueId}");
            }
        }

        [Test("AC-05.1")]
        public static void T2_Wall_Type_And_Thickness()
        {
            var a = new Snapshot("AR", 1, new[] { El("w1", type: "Наружная 640", p: new[] { "Толщина=640" }) });
            var b = new Snapshot("AR", 2, new[] { El("w1", type: "Наружная 510", p: new[] { "Толщина=510" }) });
            var c = DiffEngine.Compare(a, b).Changes.Single();
            Assert.Equal(ChangeKind.Modified, c.Kind, "вид");
            Assert.Equal("Параметр:Толщина|Тип", string.Join("|", c.Attributes.OrderBy(x => x, StringComparer.Ordinal)), "атрибуты");
        }

        [Test("AC-06.1")]
        public static void T3_Recreated_Element_Is_Removed_And_Added()
        {
            var a = new Snapshot("AR", 1, new[] { El("old-1", geom: "same") });
            var b = new Snapshot("AR", 2, new[] { El("new-1", geom: "same") });
            var cs = DiffEngine.Compare(a, b);
            Assert.Equal(1, cs.Count(ChangeKind.Removed), "удалений");
            Assert.Equal(1, cs.Count(ChangeKind.Added), "добавлений");
            Assert.Equal(0, cs.Count(ChangeKind.Modified), "изменений (сопоставление по геометрии запрещено)");
        }

        [Test("AC-26.1")]
        public static void T4_Delta_100k_5_percent()
        {
            var baseEls = Synthetic(100_000, 1);
            var next = baseEls.Select(e => e.Clone()).ToList();
            for (int i = 0; i < next.Count; i += 20) next[i].Parameters["ADSK_Марка"] += "*";   // 5% изменений
            var a = new Snapshot("AR", 1, baseEls);
            var b = new Snapshot("AR", 2, next);
            var d = DeltaStore.Build(a, b);
            Assert.Equal(5_000, d.Upserts.Count + d.Removed.Count, "записей в дельте");
            var restored = DeltaStore.Apply(a, d);
            Assert.Equal(0, DiffEngine.Compare(b, restored).Changes.Count, "восстановленная версия совпадает с исходной");
        }

        [Test("EARS-26")]
        public static void T5_Arbitrary_Pair_Through_Deltas()
        {
            var v1 = new Snapshot("AR", 1, Synthetic(5_000, 2));
            var e2 = v1.Elements.Select(e => e.Clone()).ToList();
            e2.RemoveAt(10); e2[20].Type = "Новый"; e2.Add(El("n-1"));
            var v2 = new Snapshot("AR", 2, e2);
            var e3 = v2.Elements.Select(e => e.Clone()).ToList();
            e3[30].GeometryHash = "moved"; e3.RemoveAt(40); e3.Add(El("n-2"));
            var v3 = new Snapshot("AR", 3, e3);
            var restored3 = DeltaStore.Apply(DeltaStore.Apply(v1, DeltaStore.Build(v1, v2)), DeltaStore.Build(v2, v3));
            var direct = DiffEngine.Compare(v1, v3);
            var viaDeltas = DiffEngine.Compare(v1, restored3);
            Assert.Equal(direct.Changes.Count, viaDeltas.Changes.Count, "число изменений v1→v3");
            Assert.Equal(string.Join(",", direct.Changes.Select(c => c.UniqueId + c.Kind)),
                         string.Join(",", viaDeltas.Changes.Select(c => c.UniqueId + c.Kind)), "состав изменений");
        }

        [Test("NFR-05")]
        public static void T6_Performance_300k()
        {
            var a = new Snapshot("OV", 1, Synthetic(300_000, 3));
            var nb = a.Elements.Select(e => e.Clone()).ToList();
            for (int i = 0; i < nb.Count; i += 50) nb[i].GeometryHash = "moved";
            var b = new Snapshot("OV", 2, nb);
            var sw = Stopwatch.StartNew();
            var cs = DiffEngine.Compare(a, b);
            sw.Stop();
            Assert.Equal(6_000, cs.Count(ChangeKind.Modified), "изменено");
            Assert.True(sw.Elapsed.TotalSeconds < 10, $"сравнение заняло {sw.Elapsed.TotalSeconds:F1} с (норма < 10 с)");
            Console.WriteLine($"      сравнение 300 000 элементов: {sw.ElapsedMilliseconds} мс");
        }

        [Test("целостность")]
        public static void T7_Duplicate_UniqueId_Is_Error()
        {
            Assert.Throws<ArgumentException>(() => new Snapshot("AR", 1, new[] { El("dup"), El("dup") }), "дубль UniqueId");
        }

        [Test("граничный")]
        public static void T8_Empty_And_No_Params()
        {
            var empty = new Snapshot("AR", 1, new ElementState[0]);
            Assert.Equal(0, DiffEngine.Compare(empty, empty).Changes.Count, "пустые версии");
            var noParams = new ElementState { UniqueId = "x", Category = "Стены" };
            var cs = DiffEngine.Compare(empty, new Snapshot("AR", 2, new[] { noParams }));
            Assert.Equal(1, cs.Count(ChangeKind.Added), "элемент без параметров");
            var stats = ChangeStats.From(cs);
            Assert.Equal(1, stats.ByCategory["Стены"], "статистика по категории");
        }
    }
}
