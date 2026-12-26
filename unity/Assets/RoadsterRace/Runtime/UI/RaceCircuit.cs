using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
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
        /// <summary>A lap that is always accepted; the warm-up races it.</summary>
        public IReadOnlyList<DrawSample> Example { get; private set; }

        /// <summary>
        /// Reads it off the main thread, from the same recorded file as the determinism test, and calculates its fixed views for this
        /// screen, upright and on its side.
        /// </summary>
        /// <param name="zoom">The player's stored race zoom.</param>
        public static Task<RaceCircuit> Load(string id, Camera camera, UiFrame frame, double zoom)
        {
            var file = Resources.Load<TextAsset>("Corpus/" + id);
            var bytes = file.bytes;
            Resources.UnloadAsset(file);
            return Task.Run(() =>
            {
                using var stream = new GZipStream(new MemoryStream(bytes),CompressionMode.Decompress);
                var script = RaceScript.Read(stream);
                var circuit = new RaceCircuit
                {
                    Track = script.Track, Drawing = new DrawingQueries(script.Track,script.Queries), Camera = new CourseCamera(camera,script.Track,script.Queries,zoom),
                };
                circuit.Camera.Prepare(frame.Screen,frame.Safe,frame.Scale);
                circuit.Example = circuit.Drawing.ExampleLine();
                return circuit;
            });
        }
    }
}
