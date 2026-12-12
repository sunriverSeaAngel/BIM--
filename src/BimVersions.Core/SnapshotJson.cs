// Чтение и запись версии в JSON (формат папки версии, рисунок A1).
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace BimVersions.Core
{
    [DataContract]
    internal sealed class SnapshotDto
    {
        [DataMember(Name = "model")] public string Model;
        [DataMember(Name = "version")] public int Version;
        [DataMember(Name = "elements")] public List<ElementState> Elements;
    }

    public static class SnapshotJson
    {
        static readonly DataContractJsonSerializer Ser = new DataContractJsonSerializer(typeof(SnapshotDto),
            new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });

        public static Snapshot Load(string path)
        {
            using (var f = File.OpenRead(path))
            {
                var dto = (SnapshotDto)Ser.ReadObject(f);
                return new Snapshot(dto.Model, dto.Version, dto.Elements ?? new List<ElementState>());
            }
        }

        public static void Save(Snapshot s, string path)
        {
            using (var f = File.Create(path))
                Ser.WriteObject(f, new SnapshotDto { Model = s.ModelId, Version = s.Version, Elements = new List<ElementState>(s.Elements) });
        }
    }
}
