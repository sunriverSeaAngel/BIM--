// Демонстрация прототипа (HG-4): сравнение версий 46 → 48 эталонной модели АР и статистика для ИИ-сводки.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using BimVersions.Core;

public static class Demo
{
    public static void Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var dir = args.Length > 0 ? args[0] : Path.Combine("tests", "fixtures", "TEST-01");
        var sw = Stopwatch.StartNew();
        var v46 = SnapshotJson.Load(Path.Combine(dir, "AR_K2_v46.json"));
        var v48 = SnapshotJson.Load(Path.Combine(dir, "AR_K2_v48.json"));
        var load = sw.ElapsedMilliseconds; sw.Restart();
        var cs = DiffEngine.Compare(v46, v48);
        var cmp = sw.ElapsedMilliseconds; sw.Restart();
        var delta = DeltaStore.Build(v46, v48);
        var stats = ChangeStats.From(cs);

        Console.WriteLine($"Модель {v48.ModelId}: версия {v46.Version} ({v46.Elements.Count} эл.) → версия {v48.Version} ({v48.Elements.Count} эл.)");
        Console.WriteLine($"Чтение: {load} мс, сравнение: {cmp} мс");
        Console.WriteLine($"Добавлено: {cs.Count(ChangeKind.Added)}, удалено: {cs.Count(ChangeKind.Removed)}, изменено: {cs.Count(ChangeKind.Modified)}");
        Console.WriteLine($"Дельта для хранения: {delta.Upserts.Count + delta.Removed.Count} записей вместо {v48.Elements.Count}");
        Console.WriteLine("По категориям:");
        foreach (var kv in stats.ByCategory.OrderByDescending(k => k.Value)) Console.WriteLine($"  {kv.Key,-12} {kv.Value,5}");
        Console.WriteLine("По изменённым атрибутам:");
        foreach (var kv in stats.ByAttribute.OrderByDescending(k => k.Value)) Console.WriteLine($"  {kv.Key,-32} {kv.Value,5}");
        Console.WriteLine("Первые 5 изменений:");
        foreach (var c in cs.Changes.Where(c => c.Kind == ChangeKind.Modified).Take(5))
            Console.WriteLine($"  {c.UniqueId}  {c.Category,-10} {string.Join(", ", c.Attributes)}");
    }
}
