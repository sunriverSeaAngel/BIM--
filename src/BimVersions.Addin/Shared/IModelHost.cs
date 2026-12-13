// Граница между окнами плагина и Revit: окна не знают о Revit API (их можно проверять без Revit).
using System.Collections.Generic;
using BimVersions.Core;

namespace BimVersions.Addin
{
    public enum ShowMode { Select = 0, Isolate = 1, Colorize = 2 }

    public interface IModelHost
    {
        /// <summary>Имя открытой модели (папка в хранилище).</summary>
        string ModelName { get; }
        string ModelFile { get; }
        string User { get; }
        /// <summary>Состояние открытой модели (читается один раз при открытии окна).</summary>
        List<ElementState> ReadCurrent(out long ms);
        /// <summary>Показать группы элементов на виде: выделить, изолировать или раскрасить (EARS-07).</summary>
        string Show(ICollection<string> created, ICollection<string> modified, ICollection<string> param, ShowMode mode, bool view3d);
        string Reset(ICollection<string> uids, bool view3d);
        string SaveSelection(string name, ICollection<string> uids);
    }
}
