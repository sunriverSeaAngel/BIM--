// Хранилище версий в общей папке (рисунок A1): <корень>\<модель>\versions\vNNN.json, journal.json, _log\.
// Корень задаётся файлом config.txt рядом со сборкой (его пишет build.bat), иначе «Документы\BIM-Версии».
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using BimVersions.Core;

namespace BimVersions.Addin
{
    [DataContract]
    public sealed class VersionInfo
    {
        [DataMember(Name = "version")] public int Number { get; set; }
        [DataMember(Name = "date")] public string Date { get; set; }
        [DataMember(Name = "author")] public string Author { get; set; }
        [DataMember(Name = "comment")] public string Comment { get; set; }
        [DataMember(Name = "elements")] public int Elements { get; set; }
        [DataMember(Name = "file")] public string File { get; set; }
        [DataMember(Name = "ms")] public long ReadMs { get; set; }
        /// <summary>Формат снимка: 2 – положение по линии/точке расположения (0.2.1 и новее).</summary>
        [DataMember(Name = "fmt")] public int Format { get; set; }
        public const int CurrentFormat = 2;

        public DateTime When
        {
            get
            {
                DateTime d;
                return DateTime.TryParse(Date, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind, out d) ? d : DateTime.MinValue;
            }
        }

        public string Label
        {
            get { return "Версия " + Number; }
        }

        public string Short
        {
            get { return When == DateTime.MinValue ? "" : When.ToString("d MMM, HH:mm", Ui.Theme.Ru); }
        }
    }

    [DataContract]
    internal sealed class JournalDto
    {
        [DataMember(Name = "model")] public string Model;
        [DataMember(Name = "versions")] public List<VersionInfo> Versions;
    }

    /// <summary>Одна модель в хранилище.</summary>
    public sealed class ModelStore
    {
        static readonly DataContractJsonSerializer JournalSer = new DataContractJsonSerializer(typeof(JournalDto));

        public string Name { get; private set; }
        public string Folder { get; private set; }
        public List<VersionInfo> Versions { get; private set; }

        readonly Dictionary<int, Snapshot> cache = new Dictionary<int, Snapshot>();

        public ModelStore(string root, string modelName)
        {
            Name = modelName;
            Folder = Path.Combine(root, Storage.Safe(modelName));
            Versions = new List<VersionInfo>();
            string j = Path.Combine(Folder, "journal.json");
            if (File.Exists(j))
            {
                using (var f = File.OpenRead(j))
                {
                    var dto = (JournalDto)JournalSer.ReadObject(f);
                    if (dto.Versions != null) Versions = dto.Versions.OrderBy(v => v.Number).ToList();
                }
            }
        }

        public VersionInfo Last
        {
            get { return Versions.Count == 0 ? null : Versions[Versions.Count - 1]; }
        }

        public VersionInfo Get(int number)
        {
            return Versions.FirstOrDefault(v => v.Number == number);
        }

        public Snapshot Load(int number)
        {
            Snapshot s;
            if (cache.TryGetValue(number, out s)) return s;
            var vi = Get(number);
            if (vi == null) throw new ArgumentException("Нет версии " + number);
            s = SnapshotJson.Load(Path.Combine(Folder, vi.File));
            cache[number] = s;
            return s;
        }

        /// <summary>Фиксирует новую версию. Версии неизменяемы: файл не перезаписывается.</summary>
        public VersionInfo Commit(List<ElementState> states, string author, string comment, long readMs)
        {
            Directory.CreateDirectory(Path.Combine(Folder, "versions"));
            int n = Last == null ? 1 : Last.Number + 1;
            string rel = Path.Combine("versions", "v" + n.ToString("000") + ".json");
            // Версии неизменяемы: если файл с таким номером уже есть (журнал пересоздан), берём следующий свободный номер.
            while (File.Exists(Path.Combine(Folder, rel)))
            {
                n++;
                rel = Path.Combine("versions", "v" + n.ToString("000") + ".json");
            }
            string full = Path.Combine(Folder, rel);
            var snap = new Snapshot(Name, n, states);
            SnapshotJson.Save(snap, full);
            var vi = new VersionInfo
            {
                Number = n, Date = DateTime.Now.ToString("s"), Author = author, Comment = comment,
                Elements = states.Count, File = rel, ReadMs = readMs, Format = VersionInfo.CurrentFormat,
            };
            Versions.Add(vi);
            cache[n] = snap;
            SaveJournal();
            Storage.Log(this, "Версия v" + n.ToString("000") + ": " + states.Count + " эл., чтение " + readMs + " мс, автор " + author);
            return vi;
        }

        void SaveJournal()
        {
            Directory.CreateDirectory(Folder);
            string tmp = Path.Combine(Folder, "journal.json.tmp");
            using (var f = File.Create(tmp))
                JournalSer.WriteObject(f, new JournalDto { Model = Name, Versions = Versions });
            string j = Path.Combine(Folder, "journal.json");
            if (File.Exists(j)) File.Delete(j);
            File.Move(tmp, j);
        }

        public string LogFolder
        {
            get
            {
                string d = Path.Combine(Folder, "_log");
                Directory.CreateDirectory(d);
                return d;
            }
        }
    }

    public static class Storage
    {
        public static string Root { get; private set; }

        static Storage()
        {
            string root = null;
            try
            {
                string cfg = Path.Combine(Path.GetDirectoryName(typeof(Storage).Assembly.Location), "config.txt");
                if (File.Exists(cfg))
                {
                    foreach (string line in File.ReadAllLines(cfg, Encoding.UTF8))
                        if (line.StartsWith("root=")) root = line.Substring(5).Trim();
                }
            }
            catch { root = null; }
            if (string.IsNullOrEmpty(root))
                root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "BIM-Версии");
            Root = root;
        }

        public static void SetRoot(string root)
        {
            Root = root;
        }

        public static string Safe(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name;
        }

        /// <summary>Модели в хранилище (экран U1).</summary>
        public static List<ModelStore> Models()
        {
            var list = new List<ModelStore>();
            if (!Directory.Exists(Root)) return list;
            foreach (string d in Directory.GetDirectories(Root))
                if (File.Exists(Path.Combine(d, "journal.json")))
                    list.Add(new ModelStore(Root, Path.GetFileName(d)));
            return list.OrderByDescending(m => m.Last == null ? DateTime.MinValue : m.Last.When).ToList();
        }

        public static void Log(ModelStore m, string text)
        {
            try
            {
                string dir = m != null ? m.LogFolder : Root;
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "plugin.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + text + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }
    }
}
