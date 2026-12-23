using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MentumLauncher
{
    public class SpeedTestEntry
    {
        public DateTime Timestamp { get; set; }
        public double DownloadMbps { get; set; }
        public double UploadMbps { get; set; }
        public int PingMs { get; set; }
    }

    public static class SpeedTestHistory
    {
        private const int MaxEntries = 50;

        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Mentum", "speed-history.json");

        public static List<SpeedTestEntry> Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new List<SpeedTestEntry>();
                string json = File.ReadAllText(FilePath);
                var list = JsonSerializer.Deserialize<List<SpeedTestEntry>>(json);
                return list ?? new List<SpeedTestEntry>();
            }
            catch
            {
                return new List<SpeedTestEntry>();
            }
        }

        public static void Add(SpeedTestEntry entry)
        {
            try
            {
                var list = Load();
                list.Add(entry);

                if (list.Count > MaxEntries)
                    list = list.Skip(list.Count - MaxEntries).ToList();

                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                string json = JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(FilePath, json);
            }
            catch { }
        }

        public static void Clear()
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); }
            catch { }
        }
    }
}