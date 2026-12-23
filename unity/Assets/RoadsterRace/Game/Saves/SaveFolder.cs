using System;
using System.IO;
using System.Text;

namespace RoadsterRace.Game.Saves
{
    /// <summary>
    /// One small text file per save. A new text replaces the old one whole: closing the app or losing power at any point leaves
    /// one of the two. Nothing throws: without storage the game goes on with what it has in memory.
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
                // Only the fallback of Write leaves a complete new text without the old one.
                if (!File.Exists(file)) file += ".new";
                // Not File.ReadAllText: it hides a byte order mark, which the web's reader rejects.
                return File.Exists(file) ? Utf8.GetString(File.ReadAllBytes(file)) : null;
            }
            catch (Exception e) when (IsStorage(e)) { return null; }
        }

        /// <summary>False when the text could not be stored; the old text is then still there.</summary>
        public bool Write(string name, string text)
        {
            try
            {
                Directory.CreateDirectory(_path);
                string file = Path.Combine(_path, name), next = file + ".new";
                using (var stream = new FileStream(next, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = Utf8.GetBytes(text);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (!File.Exists(file)) File.Move(next, file);
                else
                {
                    try { File.Replace(next, file, null); }
                    catch (Exception e) when (IsStorage(e) && File.Exists(next))
                    {
                        File.Delete(file);
                        File.Move(next, file);
                    }
                }
                return true;
            }
            catch (Exception e) when (IsStorage(e)) { return false; }
        }

        private static bool IsStorage(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is NotSupportedException || e is ArgumentException || e is System.Security.SecurityException;
    }
}
