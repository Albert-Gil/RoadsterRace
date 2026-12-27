using System;
using System.IO;
using System.Text;

namespace RoadsterRace.Game.Saves
{
    /// <summary>
    /// One small text file per save. A new text replaces the old one whole: closing the app at any point leaves one of the two.
    /// ".new" is a text that may be half written, so nothing reads it; ".old" is the last good text while the new one takes its
    /// place. Nothing throws: without storage the game goes on with what it has in memory.
    /// </summary>
    public sealed class SaveFolder
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private readonly string _path;

        public SaveFolder(string path) => _path = path;

        /// <summary>The stored text, or null when there is none or it cannot be read.</summary>
        public string Read(string name)
        {
            try
            {
                string file = Path.Combine(_path, name);
                // Closed in the middle of Write: the last good text has not been replaced yet.
                if (!File.Exists(file)) file += ".old";
                // Not File.ReadAllText: it hides a byte order mark, which the web's reader rejects.
                return File.Exists(file) ? Utf8.GetString(File.ReadAllBytes(file)) : null;
            }
            catch (Exception e) when (IsStorage(e)) { return null; }
        }

        /// <summary>False when the text could not be stored; the last good text is then still there.</summary>
        public bool Write(string name, string text)
        {
            try
            {
                Directory.CreateDirectory(_path);
                string file = Path.Combine(_path, name), next = file + ".new", old = file + ".old";
                using (var stream = new FileStream(next, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = Utf8.GetBytes(text);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                // Without a file, ".old" is the only good text: it stays until the new one is in place.
                if (File.Exists(file))
                {
                    File.Delete(old);
                    File.Move(file, old);
                }
                File.Move(next, file);
            }
            catch (Exception e) when (IsStorage(e)) { return false; }
            try { File.Delete(Path.Combine(_path, name + ".old")); }
            catch (Exception e) when (IsStorage(e)) { } // The new text counts; the next write tries again.
            return true;
        }

        /// <summary>
        /// Removes a save. Closing the app at any point leaves it whole or gone: an older ".old" goes before the text that
        /// replaced it. False when a readable text is left.
        /// </summary>
        public bool Delete(string name)
        {
            string file = Path.Combine(_path, name);
            foreach (string part in File.Exists(file) ? new[] { ".new", ".old", "" } : new[] { ".new", ".old" })
                try { File.Delete(file + part); }
                catch (DirectoryNotFoundException) { }
                catch (Exception e) when (IsStorage(e)) { if (part != ".new") return false; }
            return true;
        }

        /// <summary>False when the folder cannot be used. It creates the folder.</summary>
        public bool CanWrite()
        {
            try { return Directory.CreateDirectory(_path).Exists; }
            catch (Exception e) when (IsStorage(e)) { return false; }
        }

        private static bool IsStorage(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is NotSupportedException || e is ArgumentException || e is System.Security.SecurityException;
    }
}
