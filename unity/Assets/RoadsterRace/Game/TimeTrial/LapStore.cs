using System.Collections.Generic;
using System.Threading.Tasks;
using RoadsterRace.Game.Saves;

namespace RoadsterRace.Game.TimeTrial
{
    /// <summary>
    /// The fastest lap of each circuit (src/presentation/lap-storage.ts), one file per circuit. The memory answers at once and goes on
    /// without storage; the file, a few hundred kilobytes, is read and written off the calling thread. Nothing throws.
    /// </summary>
    public sealed class LapStore
    {
        private readonly SaveFolder _folder;
        private readonly Dictionary<string, LapRecord> _memory = new Dictionary<string, LapRecord>();
        private readonly object _disk = new object();

        public LapStore(SaveFolder folder) => _folder = folder;

        /// <summary>The fastest lap known so far, without reading the file.</summary>
        public LapRecord Best(string key)
        {
            lock (_memory) return _memory.TryGetValue(key, out var record) ? record : null;
        }

        /// <summary>The fastest lap, or null. Call it when the circuit is chosen, before the race needs it.</summary>
        public Task<LapRecord> Load(string key) => Task.Run(() =>
        {
            LapRecord stored;
            lock (_disk) stored = LapRecord.Parse(_folder.Read(FileOf(key)), key);
            if (stored != null) Keep(stored);
            return Best(key);
        });

        /// <summary>Keeps a lap that is faster than the known one. The record may be reused after this call. The task tells when the file is done.</summary>
        public Task Save(LapRecord record)
        {
            var known = Best(record.Key);
            if (known != null && known.Duration <= record.Duration) return Task.CompletedTask;
            var copy = record.Copy();
            Keep(copy);
            return Task.Run(() =>
            {
                lock (_disk)
                {
                    string file = FileOf(copy.Key);
                    // A file that was never loaded can hold a faster lap.
                    var stored = LapRecord.Parse(_folder.Read(file), copy.Key);
                    if (stored == null || stored.Duration > copy.Duration) _folder.Write(file, copy.ToJson());
                }
            });
        }

        private void Keep(LapRecord record)
        {
            lock (_memory)
                if (!_memory.TryGetValue(record.Key, out var old) || record.Duration < old.Duration) _memory[record.Key] = record;
        }

        // The key has characters that a file name must not have. Its version stays in the file, so a lap of old rules is replaced.
        private static string FileOf(string key) => "lap-" + key.Substring(0, key.IndexOf(':')) + ".v1.json";
    }
}
