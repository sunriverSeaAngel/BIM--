// Лента Revit «BIM-Версии» и команды. Окна открываются модально внутри команды – так все вызовы Revit API
// (выделение, изоляция, раскраска) выполняются в допустимом контексте.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimVersions.Addin.Ui;
using Rectangle = System.Drawing.Rectangle;
using Font = System.Drawing.Font;
using FontStyle = System.Drawing.FontStyle;
using Bitmap = System.Drawing.Bitmap;
using Graphics = System.Drawing.Graphics;
using Application = System.Windows.Forms.Application;

namespace BimVersions.Addin.Revit
{
    public class App : IExternalApplication
    {
        public Result OnStartup(UIControlledApplication application)
        {
            const string tab = "BIM-Версии";
            try { application.CreateRibbonTab(tab); } catch { }
            RibbonPanel panel = application.CreateRibbonPanel(tab, "Версии модели");
            string asm = typeof(App).Assembly.Location;
            Add(panel, "BvCommit", "Зафиксировать\nверсию", asm, typeof(CmdCommit), "Сохранить текущее состояние модели как новую версию", '+', Theme.Accent);
            Add(panel, "BvJournal", "Журнал\nизменений", asm, typeof(CmdJournal), "Сравнить версии, журнал событий и выбор в модели", '≡', Theme.Modified);
            Add(panel, "BvStats", "Статистика", asm, typeof(CmdStats), "Статистика изменений между версиями", '▮', Theme.Created);
            Add(panel, "BvAi", "ИИ-сводка", asm, typeof(CmdAi), "Сводка изменений и повторяющиеся действия (предлагает система – решает человек)", '✦', Theme.Ai);
            Add(panel, "BvProjects", "Проекты", asm, typeof(CmdProjects), "Модели в хранилище и выбор режима проверки", '▤', Theme.Muted);
            return Result.Succeeded;
        }

        static void Add(RibbonPanel panel, string name, string text, string asm, Type cmd, string tip, char glyph, System.Drawing.Color color)
        {
            var d = new PushButtonData(name, text, asm, cmd.FullName);
            d.ToolTip = tip;
            try
            {
                d.LargeImage = Icons.Make(glyph, color, 32);
                d.Image = Icons.Make(glyph, color, 16);
            }
            catch { }
            panel.AddItem(d);
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            return Result.Succeeded;
        }
    }

    internal static class Icons
    {
        public static System.Windows.Media.ImageSource Make(char glyph, System.Drawing.Color color, int size)
        {
            using (var bmp = new Bitmap(size, size))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(System.Drawing.Color.Transparent);
                    using (var path = Theme.Round(new Rectangle(1, 1, size - 3, size - 3), size / 6))
                    using (var b = new SolidBrush(color)) g.FillPath(b, path);
                    using (var f = new Font("Segoe UI Symbol", size * 0.5f, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(glyph.ToString(), f, Brushes.White, new RectangleF(0, 0, size - 1, size - 1), sf);
                }
                IntPtr h = bmp.GetHbitmap();
                return System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, System.Windows.Int32Rect.Empty,
                    System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            }
        }
    }

    internal static class Run
    {
        public static Result Window(ExternalCommandData data, ref string message, int tab, bool projects)
        {
            try
            {
                Application.EnableVisualStyles();
                var host = new RevitHost(data.Application);
                var store = new ModelStore(Storage.Root, host.ModelName);
                if (projects)
                {
                    using (var pf = new ProjectForm(store.Name, host.ModelName))
                    {
                        if (pf.ShowDialog(new RevitWindow()) != DialogResult.OK || pf.Chosen == null) return Result.Cancelled;
                        store = pf.Chosen;
                        using (var f = new MainForm(host, store, 0))
                        {
                            f.Shown += delegate
                            {
                                if (pf.Mode == 1 && store.Versions.Count >= 2)
                                    f.SelectRange(store.Versions[store.Versions.Count - 2].Number, store.Last.Number);
                            };
                            f.ShowDialog(new RevitWindow());
                        }
                        return Result.Succeeded;
                    }
                }
                if (store.Versions.Count == 0)
                {
                    var td = new TaskDialog("BIM-Версии");
                    td.MainInstruction = "У этой модели ещё нет версий";
                    td.MainContent = "Сначала нажмите «Зафиксировать версию» – с неё начнётся история. Потом внесите изменения и откройте журнал: он покажет разницу между версией и текущей моделью.";
                    td.Show();
                    return Result.Cancelled;
                }
                using (var f = new MainForm(host, store, tab)) f.ShowDialog(new RevitWindow());
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Storage.Log(null, "Ошибка: " + ex);
                message = ex.Message;
                return Result.Failed;
            }
        }
    }

    /// <summary>Главное окно Revit как владелец модальных окон плагина.</summary>
    internal sealed class RevitWindow : IWin32Window
    {
        public IntPtr Handle
        {
            get { return System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle; }
        }
    }

    [Transaction(TransactionMode.Manual)]
    public class CmdCommit : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                Application.EnableVisualStyles();
                var host = new RevitHost(commandData.Application);
                var store = new ModelStore(Storage.Root, host.ModelName);
                long ms;
                var states = host.ReadCurrent(out ms);
                using (var f = new CommitForm(store, states.Count, host.User))
                {
                    if (f.ShowDialog(new RevitWindow()) != DialogResult.OK) return Result.Cancelled;
                    var vi = store.Commit(states, f.Author, f.Comment, ms);
                    var td = new TaskDialog("BIM-Версии");
                    td.MainInstruction = "Сохранена " + vi.Label.ToLower();
                    td.MainContent = "Элементов: " + vi.Elements + "\nЧтение модели: " + ms + " мс\nХранилище: " + store.Folder;
                    td.Show();
                }
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Storage.Log(null, "Ошибка фиксации: " + ex);
                message = ex.Message;
                return Result.Failed;
            }
        }
    }

    [Transaction(TransactionMode.Manual)]
    public class CmdJournal : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            return Run.Window(commandData, ref message, 0, false);
        }
    }

    [Transaction(TransactionMode.Manual)]
    public class CmdStats : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            return Run.Window(commandData, ref message, 3, false);
        }
    }

    [Transaction(TransactionMode.Manual)]
    public class CmdAi : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            return Run.Window(commandData, ref message, 4, false);
        }
    }

    [Transaction(TransactionMode.Manual)]
    public class CmdProjects : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            return Run.Window(commandData, ref message, 0, true);
        }
    }
}
