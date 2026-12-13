// Чтение модели Revit в состояния элементов ядра.
// Сравниваются только физические элементы модели и только параметры, которые человек может менять:
// вычисляемые (Объём, Площадь, Длина…) – следствие других изменений и давали ложные «изменения».
using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.Revit.DB;
using BimVersions.Core;

namespace BimVersions.Addin.Revit
{
    internal static class ModelReader
    {
        public static List<ElementState> Read(Document doc)
        {
            var list = new List<ElementState>();
            var collector = new FilteredElementCollector(doc).WhereElementIsNotElementType().WhereElementIsViewIndependent();
            foreach (Element e in collector)
            {
                Category cat = e.Category;
                if (cat == null || cat.CategoryType != CategoryType.Model) continue;
                if (e is View) continue;
                BoundingBoxXYZ bb = e.get_BoundingBox(null);
                if (bb == null) continue;   // служебные элементы шаблона без геометрии
                string family = null, type = null;
                ElementId typeId = e.GetTypeId();
                if (typeId != null && typeId != ElementId.InvalidElementId)
                {
                    var et = doc.GetElement(typeId) as ElementType;
                    if (et != null) { family = et.FamilyName; type = et.Name; }
                }
                string level = null;
                ElementId lid = e.LevelId;
                if (lid != null && lid != ElementId.InvalidElementId)
                {
                    var lv = doc.GetElement(lid);
                    if (lv != null) level = lv.Name;
                }
                list.Add(new ElementState
                {
                    UniqueId = e.UniqueId,
                    Category = cat.Name,
                    Family = family,
                    Type = type,
                    Name = Title(cat.Name, e.Name, type),
                    ElementId = e.Id.ToString(),
                    Level = level,
                    Parameters = ReadParams(e),
                    GeometryHash = Geom(bb),
                });
            }
            return list;
        }

        static string Title(string cat, string name, string type)
        {
            if (!string.IsNullOrEmpty(type)) return type;
            return string.IsNullOrEmpty(name) ? cat : name;
        }

        static Dictionary<string, string> ReadParams(Element e)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Parameter p in e.Parameters)
            {
                if (p == null || p.Definition == null || p.IsReadOnly) continue;
                string v = p.StorageType == StorageType.String ? p.AsString() : (p.HasValue ? p.AsValueString() : null);
                string name = p.Definition.Name;
                string key = name;
                for (int i = 2; d.ContainsKey(key); i++) key = name + " (" + i + ")";
                d[key] = v ?? "";
            }
            return d;
        }

        static string Geom(BoundingBoxXYZ bb)
        {
            return Mm(bb.Min.X) + ";" + Mm(bb.Min.Y) + ";" + Mm(bb.Min.Z) + ";" + Mm(bb.Max.X) + ";" + Mm(bb.Max.Y) + ";" + Mm(bb.Max.Z);
        }

        // Футы → мм с округлением до 1 мм: шум вычислений не считается изменением.
        static string Mm(double feet)
        {
            return Math.Round(feet * 304.8).ToString(CultureInfo.InvariantCulture);
        }
    }
}
