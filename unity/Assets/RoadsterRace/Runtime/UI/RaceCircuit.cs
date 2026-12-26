using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Track;
using RoadsterRace.Runtime.Cameras;
using UnityEngine;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>What the race screens need of a circuit: its track, the drawing rules on it, and the camera that fits it.</summary>
    public sealed class RaceCircuit
    {
        public TrackDefinition Track { get; private set; }
        public DrawingQueries Drawing { get; private set; }
        public CourseCamera Camera { get; private set; }

        /// <summary>Reads it off the main thread, from the same recorded file as the determinism test.</summary>
        public static Task<RaceCircuit> Load(string id, Camera camera)
        {
            var bytes = Resources.Load<TextAsset>("Corpus/" + id).bytes;
            return Task.Run(() =>
            {
                using var stream = new GZipStream(new MemoryStream(bytes),CompressionMode.Decompress);
                var script = RaceScript.Read(stream);
                return new RaceCircuit
                {
                    Track = script.Track, Drawing = new DrawingQueries(script.Track,script.Queries), Camera = new CourseCamera(camera,script.Track,script.Queries),
                };
            });
        }
    }
}
