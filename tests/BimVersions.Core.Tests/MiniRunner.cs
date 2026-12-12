// Минимальный запускатель тестов (NUnit недоступен в песочнице без NuGet).
// Тест – публичный статический метод с атрибутом [Test]; провал – исключение.
using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

namespace BimVersions.Core.Tests
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute
    {
        public string Ac { get; }
        public TestAttribute(string ac) { Ac = ac; }
    }

    public static class Assert
    {
        public static void True(bool cond, string msg) { if (!cond) throw new Exception(msg); }
        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!Equals(expected, actual)) throw new Exception($"{what}: ожидалось {expected}, получено {actual}");
        }
        public static void Throws<TEx>(Action a, string what) where TEx : Exception
        {
            try { a(); } catch (TEx) { return; }
            throw new Exception($"{what}: ожидалось исключение {typeof(TEx).Name}");
        }
    }

    public static class MiniRunner
    {
        public static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            var tests = typeof(MiniRunner).Assembly.GetTypes()
                .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
                .Where(m => m.GetCustomAttribute<TestAttribute>() != null)
                .OrderBy(m => m.Name).ToList();
            int failed = 0;
            foreach (var m in tests)
            {
                var ac = m.GetCustomAttribute<TestAttribute>().Ac;
                var sw = Stopwatch.StartNew();
                try { m.Invoke(null, null); Console.WriteLine($"PASS  {m.Name,-40} {ac,-10} {sw.ElapsedMilliseconds,6} мс"); }
                catch (TargetInvocationException e)
                {
                    failed++;
                    Console.WriteLine($"FAIL  {m.Name,-40} {ac,-10} {e.InnerException?.Message}");
                }
            }
            Console.WriteLine($"Итого: {tests.Count - failed} из {tests.Count} пройдено");
            return failed == 0 ? 0 : 1;
        }
    }
}
