// Реализация IModelHost для Revit: чтение модели и показ элементов на виде (EARS-07).
using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimVersions.Core;

namespace BimVersions.Addin.Revit
{
    internal sealed class RevitHost : IModelHost
    {
        const string View3DName = "BIM-Версии: проверка изменений";
        readonly UIApplication app;
        readonly UIDocument uidoc;
        readonly Document doc;
        List<ElementState> cache;
        long cacheMs;

        public RevitHost(UIApplication app)
        {
            this.app = app;
            uidoc = app.ActiveUIDocument;
            doc = uidoc.Document;
        }

        public string ModelName
        {
            get { return Storage.Safe(System.IO.Path.GetFileNameWithoutExtension(doc.Title)); }
        }

        public string ModelFile
        {
            get { return string.IsNullOrEmpty(doc.PathName) ? doc.Title + " (не сохранена)" : doc.PathName; }
        }

        public string User
        {
            get
            {
                string u = app.Application.Username;
                return string.IsNullOrEmpty(u) ? Environment.UserName : u;
            }
        }

        public List<ElementState> ReadCurrent(out long ms)
        {
            if (cache == null)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                cache = ModelReader.Read(doc);
                sw.Stop();
                cacheMs = sw.ElapsedMilliseconds;
            }
            ms = cacheMs;
            return cache;
        }

        List<ElementId> Ids(IEnumerable<string> uids)
        {
            var res = new List<ElementId>();
            foreach (string u in uids.Distinct())
            {
                Element e = doc.GetElement(u);
                if (e != null) res.Add(e.Id);
            }
            return res;
        }

        View Target(bool view3d)
        {
            if (!view3d) return doc.ActiveView;
            View3D v = new FilteredElementCollector(doc).OfClass(typeof(View3D)).Cast<View3D>()
                .FirstOrDefault(x => !x.IsTemplate && x.Name == View3DName);
            if (v == null)
            {
                ViewFamilyType vft = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
                    .First(x => x.ViewFamily == ViewFamily.ThreeDimensional);
                using (var t = new Transaction(doc, "BIM-Версии: 3D-вид проверки"))
                {
                    t.Start();
                    v = View3D.CreateIsometric(doc, vft.Id);
                    v.Name = View3DName;
                    t.Commit();
                }
            }
            if (uidoc.ActiveView.Id != v.Id) uidoc.ActiveView = v;
            return v;
        }

        static ElementId SolidFill(Document doc)
        {
            foreach (FillPatternElement f in new FilteredElementCollector(doc).OfClass(typeof(FillPatternElement)))
                if (f.GetFillPattern().IsSolidFill) return f.Id;
            return ElementId.InvalidElementId;
        }

        static OverrideGraphicSettings Paint(Color c, ElementId solid)
        {
            var o = new OverrideGraphicSettings();
            o.SetProjectionLineColor(c);
            o.SetCutLineColor(c);
            if (solid != ElementId.InvalidElementId)
            {
                o.SetSurfaceForegroundPatternId(solid);
                o.SetSurfaceForegroundPatternColor(c);
                o.SetCutForegroundPatternId(solid);
                o.SetCutForegroundPatternColor(c);
            }
            return o;
        }

        public string Show(ICollection<string> created, ICollection<string> modified, ICollection<string> param, ShowMode mode, bool view3d)
        {
            var c = Ids(created);
            var m = Ids(modified);
            var p = Ids(param);
            var all = c.Concat(m).Concat(p).Distinct().ToList();
            if (all.Count == 0) return "Нет элементов для показа в текущей модели.";
            View view = Target(view3d);
            if (mode == ShowMode.Isolate)
            {
                using (var t = new Transaction(doc, "BIM-Версии: изолировать изменения"))
                {
                    t.Start();
                    if (view.IsInTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate))
                        view.DisableTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate);
                    view.IsolateElementsTemporary(all);
                    t.Commit();
                }
            }
            else if (mode == ShowMode.Colorize)
            {
                ElementId solid = SolidFill(doc);
                using (var t = new Transaction(doc, "BIM-Версии: раскрасить изменения"))
                {
                    t.Start();
                    foreach (var id in c) view.SetElementOverrides(id, Paint(new Color(46, 139, 87), solid));
                    foreach (var id in m) view.SetElementOverrides(id, Paint(new Color(214, 150, 40), solid));
                    foreach (var id in p) view.SetElementOverrides(id, Paint(new Color(91, 78, 168), solid));
                    t.Commit();
                }
            }
            uidoc.Selection.SetElementIds(all);
            try { uidoc.ShowElements(all); } catch { }
            string how = mode == ShowMode.Select ? "Выделено" : mode == ShowMode.Isolate ? "Изолировано" : "Раскрашено";
            return how + " на виде «" + view.Name + "»: " + all.Count + " эл. (созданные " + c.Count + ", изменённые " + m.Count + ", параметры " + p.Count + ")";
        }

        public string Reset(ICollection<string> uids, bool view3d)
        {
            View view = view3d ? Target(true) : doc.ActiveView;
            var ids = Ids(uids);
            using (var t = new Transaction(doc, "BIM-Версии: сбросить показ"))
            {
                t.Start();
                foreach (var id in ids) view.SetElementOverrides(id, new OverrideGraphicSettings());
                if (view.IsInTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate))
                    view.DisableTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate);
                t.Commit();
            }
            uidoc.Selection.SetElementIds(new List<ElementId>());
            return "Показ сброшен на виде «" + view.Name + "»";
        }

        public string SaveSelection(string name, ICollection<string> uids)
        {
            var ids = Ids(uids);
            using (var t = new Transaction(doc, "BIM-Версии: набор выбора"))
            {
                t.Start();
                var set = SelectionFilterElement.Create(doc, name);
                set.SetElementIds(ids);
                t.Commit();
            }
            return "Сохранён набор выбора «" + name + "» (" + ids.Count + " эл.): Управление → Выбор → Загрузить";
        }
    }
}
