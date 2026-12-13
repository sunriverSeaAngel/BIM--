// Журнал решений по предложениям (M3, EARS-30): _log/ai-decisions.jsonl – одна запись JSON в строке.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace BimVersions.Addin
{
    [DataContract]
    public sealed class Decision
    {
        [DataMember(Name = "time")] public string Time { get; set; }
        [DataMember(Name = "user")] public string User { get; set; }
        [DataMember(Name = "range")] public string Range { get; set; }
        [DataMember(Name = "item")] public string Item { get; set; }
        [DataMember(Name = "source")] public string Source { get; set; }      // «шаблон» или «ИИ»
        [DataMember(Name = "text")] public string Text { get; set; }
        [DataMember(Name = "check")] public string Check { get; set; }
        [DataMember(Name = "decision")] public string Result { get; set; }   // принято / принято с правкой / отклонено
        [DataMember(Name = "edited")] public string Edited { get; set; }
        [DataMember(Name = "to")] public string To { get; set; }
        [DataMember(Name = "comment")] public string Comment { get; set; }
    }

    public static class Decisions
    {
        static readonly DataContractJsonSerializer Ser = new DataContractJsonSerializer(typeof(Decision));

        static string FileOf(ModelStore m)
        {
            return Path.Combine(m.LogFolder, "ai-decisions.jsonl");
        }

        public static void Add(ModelStore m, Decision d)
        {
            using (var ms = new MemoryStream())
            {
                Ser.WriteObject(ms, d);
                File.AppendAllText(FileOf(m), Encoding.UTF8.GetString(ms.ToArray()) + "\n", new UTF8Encoding(false));
            }
            Storage.Log(m, "Решение: " + d.Item + " – " + d.Result + " (" + d.User + ")");
        }

        public static List<Decision> All(ModelStore m)
        {
            var list = new List<Decision>();
            string f = FileOf(m);
            if (!File.Exists(f)) return list;
            foreach (string line in File.ReadAllLines(f, Encoding.UTF8))
            {
                if (line.Trim().Length == 0) continue;
                try
                {
                    using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(line)))
                        list.Add((Decision)Ser.ReadObject(ms));
                }
                catch { }
            }
            return list;
        }
    }
}
