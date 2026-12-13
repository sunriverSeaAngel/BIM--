// Надстройка Revit 2024 «BIM-Версии»: снимок версии модели и сравнение с последним снимком.
// Тонкая оболочка над ядром BimVersions.Core (рисунок A3). Только чтение модели, без транзакций.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimVersions.Core;

namespace BimVersions.Addin
{
    public class App : IExternalApplication
    {
        public Result OnStartup(UIControlledApplication application)
        {
            const string tab = "BIM-Версии";
            application.CreateRibbonTab(tab);
            RibbonPanel panel = application.CreateRibbonPanel(tab, "Версии модели");
            string asm = typeof(App).Assembly.Location;
            var snap = new PushButtonData("BimVersionsSnapshot", "Снимок\nверсии", asm, "BimVersions.Addin.CmdSnapshot");
            snap.ToolTip = "Сохранить текущее состояние модели как новую версию";
            var cmp = new PushButtonData("BimVersionsCompare", "Сравнить\nс прошлой", asm, "BimVersions.Addin.CmdCompare");
            cmp.ToolTip = "Сравнить текущую модель с последним сохранённым снимком";
            panel.AddItem(snap);
            panel.AddItem(cmp);
            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            return Result.Succeeded;
        }
    }

    /// <summary>Чтение модели Revit в состояния элементов ядра.</summary>
    internal static class ModelReader
    {
        public static List<ElementState> Read(Document doc)
        {
            var list = new List<ElementState>();
            var collector = new FilteredElementCollector(doc).WhereElementIsNotElementType();
            foreach (Element e in collector)
            {
                Category cat = e.Category;
                if (cat == null || cat.CategoryType != CategoryType.Model || e.ViewSpecific) continue;
                string family = null, type = null;
                ElementId typeId = e.GetTypeId();
                if (typeId != null && typeId != ElementId.InvalidElementId)
                {
                    var et = doc.GetElement(typeId) as ElementType;
                    if (et != null) { family = et.FamilyName; type = et.Name; }
                }
                list.Add(new ElementState
                {
                    UniqueId = e.UniqueId,
                    Category = cat.Name,
                    Family = family,
                    Type = type,
                    Parameters = ReadParams(e),
                    GeometryHash = Geom(e),
                });
            }
            return list;
        }

        static Dictionary<string, string> ReadParams(Element e)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Parameter p in e.Parameters)
            {
                if (p == null || p.Definition == null || !p.HasValue) continue;
                string v = p.StorageType == StorageType.String ? p.AsString() : p.AsValueString();
                if (v == null) continue;
                string name = p.Definition.Name;
                string key = name;
                for (int i = 2; d.ContainsKey(key); i++) key = name + " (" + i + ")";
                d[key] = v;
            }
            return d;
        }

        static string Geom(Element e)
        {
            BoundingBoxXYZ bb = e.get_BoundingBox(null);
            if (bb == null) return "";
            return Mm(bb.Min.X) + ";" + Mm(bb.Min.Y) + ";" + Mm(bb.Min.Z) + ";" + Mm(bb.Max.X) + ";" + Mm(bb.Max.Y) + ";" + Mm(bb.Max.Z);
        }

        // Футы → мм с округлением до 1 мм: мелкий шум вычислений не считается изменением.
        static string Mm(double feet)
        {
            return Math.Round(feet * 304.8).ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Папка версий модели: рядом с файлом модели, «BIM-Версии\имя модели\vNNN.json».</summary>
    internal static class Store
    {
        public static string Folder(Document doc)
        {
            string root = string.IsNullOrEmpty(doc.PathName)
                ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
                : Path.GetDirectoryName(doc.PathName);
            string name = Path.GetFileNameWithoutExtension(doc.Title);
            string dir = Path.Combine(Path.Combine(root, "BIM-Версии"), name);
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static int LastVersion(string dir)
        {
            int last = 0;
            foreach (string f in Directory.GetFiles(dir, "v*.json"))
            {
                int n;
                if (int.TryParse(Path.GetFileNameWithoutExtension(f).Substring(1), out n) && n > last) last = n;
            }
            return last;
        }

        public static string FileOf(string dir, int version)
        {
            return Path.Combine(dir, "v" + version.ToString("000") + ".json");
        }
    }

    [Transaction(TransactionMode.ReadOnly)]
    public class CmdSnapshot : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                Document doc = commandData.Application.ActiveUIDocument.Document;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var states = ModelReader.Read(doc);
                string dir = Store.Folder(doc);
                int v = Store.LastVersion(dir) + 1;
                var snapshot = new Snapshot(doc.Title, v, states);
                string file = Store.FileOf(dir, v);
                SnapshotJson.Save(snapshot, file);
                sw.Stop();
                var td = new TaskDialog("BIM-Версии");
                td.MainInstruction = "Сохранена версия v" + v.ToString("000");
                td.MainContent = "Элементов: " + states.Count + "\nВремя: " + sw.ElapsedMilliseconds + " мс\nФайл: " + file;
                td.Show();
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }
    }

    [Transaction(TransactionMode.ReadOnly)]
    public class CmdCompare : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                Document doc = commandData.Application.ActiveUIDocument.Document;
                string dir = Store.Folder(doc);
                int last = Store.LastVersion(dir);
                if (last == 0)
                {
                    TaskDialog.Show("BIM-Версии", "Снимков этой модели ещё нет. Сначала нажмите «Снимок версии».");
                    return Result.Cancelled;
                }
                var sw = System.Diagnostics.Stopwatch.StartNew();
                Snapshot older = SnapshotJson.Load(Store.FileOf(dir, last));
                var current = new Snapshot(doc.Title, last + 1, ModelReader.Read(doc));
                ChangeSet cs = DiffEngine.Compare(older, current);
                ChangeStats st = ChangeStats.From(cs);
                sw.Stop();

                int added = cs.Count(ChangeKind.Added), removed = cs.Count(ChangeKind.Removed), modified = cs.Count(ChangeKind.Modified);
                string report = Path.Combine(dir, "сравнение_v" + last.ToString("000") + "_текущая.txt");
                File.WriteAllText(report, Report(cs, st, last, current.Elements.Count), new UTF8Encoding(true));

                var td = new TaskDialog("BIM-Версии");
                td.MainInstruction = "Текущая модель против v" + last.ToString("000");
                td.MainContent = "Добавлено: " + added + "\nУдалено: " + removed + "\nИзменено: " + modified
                    + "\n\nПо категориям:\n" + Top(st.ByCategory, 5)
                    + "\nПо атрибутам:\n" + Top(st.ByAttribute, 5)
                    + "\nВремя: " + sw.ElapsedMilliseconds + " мс";
                td.FooterText = "Полный список: " + report;
                td.Show();
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }

        static string Top(Dictionary<string, int> d, int n)
        {
            if (d.Count == 0) return "  –\n";
            var sb = new StringBuilder();
            foreach (var kv in d.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(n))
                sb.Append("  ").Append(kv.Key).Append(": ").Append(kv.Value).Append('\n');
            return sb.ToString();
        }

        static string Report(ChangeSet cs, ChangeStats st, int last, int count)
        {
            var sb = new StringBuilder();
            sb.AppendLine("BIM-Версии: сравнение текущей модели с v" + last.ToString("000") + ", " + DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
            sb.AppendLine("Элементов в текущей модели: " + count);
            sb.AppendLine("Добавлено: " + cs.Count(ChangeKind.Added) + "; удалено: " + cs.Count(ChangeKind.Removed) + "; изменено: " + cs.Count(ChangeKind.Modified));
            sb.AppendLine();
            sb.AppendLine("Вид\tКатегория\tUniqueId\tЧто изменилось");
            foreach (var c in cs.Changes)
            {
                string kind = c.Kind == ChangeKind.Added ? "добавлен" : c.Kind == ChangeKind.Removed ? "удалён" : "изменён";
                sb.AppendLine(kind + "\t" + c.Category + "\t" + c.UniqueId + "\t" + string.Join(", ", c.Attributes));
            }
            return sb.ToString();
        }
    }
}
