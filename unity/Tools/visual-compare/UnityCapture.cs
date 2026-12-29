// Run by unity/Tools/visual-compare.mjs through `unity command script run` while the Editor is in Play Mode.
// It lives outside Assets/, so it is never part of the app. Nothing here is saved: leaving Play Mode undoes it.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using RoadsterRace.Core;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.Effects;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Vehicles;
using RoadsterRace.Runtime.Venues;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class UnityCapture
{
    [Serializable] public sealed class View
    {
        public string circuit, tier, phase;
        public int width, height, tick;
        public float fov, start;
        public float[] eye, target;
        // x, y, z and heading of the ghost, or nothing.
        public float[] ghost;
        // The recorded moment (visual-compare/stage.mjs): every tick of car 1, then car 2, ... Plain arrays, because
        // JsonUtility does not see nested classes of a script that is compiled on the fly.
        public int cars, ticks;
        public float[] car_x, car_y, car_z, car_heading, car_speed, car_distance, car_steering, car_acceleration, car_hopAge, car_sand, car_thrust, car_drift, car_ground, car_airborne, car_pitch;
        public double[] stroke_x, stroke_z, stroke_time, route_x, route_y, route_z, route_speed;
    }

    [Serializable] public sealed class Report
    {
        public string circuit, tier;
        public float[] eye, forward;
        public float fov, aspect, renderScale, shadowDistance, timeScale;
        public int msaa, shadowMap, frame, meshes, triangles, cars;
        public bool line, still, ghost;
        public string[] scenery;
    }

    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private static BootstrapInfo Scene => UnityEngine.Object.FindAnyObjectByType<BootstrapInfo>()
        ?? throw new InvalidOperationException("The app is not running: enter Play Mode first");
    private static object Test => typeof(BootstrapInfo).GetField("_test",Hidden).GetValue(Scene);
    private static T Field<T>(string name) => (T)Test.GetType().GetField(name,Hidden).GetValue(Test);

    /// <summary>Edit Mode: opens the app's scene. Unsaved work in the Editor is never closed.</summary>
    public static string Open()
    {
        const string path = "Assets/RoadsterRace/Scenes/Bootstrap.unity";
        var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (active.isDirty) throw new InvalidOperationException("The open scene has unsaved changes. Save or close it first");
        if (active.path != path) UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path);
        return "true";
    }

    /// <summary>Opens the circuit, holds time and places the camera. The pose is checked again after the picture.</summary>
    public static string Pose(string file)
    {
        var view = JsonUtility.FromJson<View>(File.ReadAllText(file));
        if (Scene.Course.id != view.circuit)
        {
            Test.GetType().GetMethod("LoadCircuit",Hidden).Invoke(Test,new object[] { view.circuit });
            // The app fits its own camera once after a change of circuit. Let it do so before this one is placed.
            Test.GetType().GetMethod("Reframe",Hidden).Invoke(Test,null);
        }
        var rendering = Field<MobileRendering>("_rendering");
        rendering.Apply((RenderTier)Enum.Parse(typeof(RenderTier),view.tier));
        Time.timeScale = 0;
        // Venue motion at time zero, as the web shows it with reduced motion. Leaving Play Mode reloads the code and resets it.
        VenueMotion.ReducedMotion = true;
        Scene.enabled = true;
        var gate = Field<Transform>("_gate");
        if (gate) foreach (var part in gate.GetComponentsInChildren<Renderer>(true)) part.enabled = false;

        var camera = Camera.main;
        var eye = new Vector3(view.eye[0],view.eye[1],view.eye[2]);
        var forward = (new Vector3(view.target[0],view.target[1],view.target[2]) - eye).normalized;
        camera.aspect = (float)view.width / view.height;
        camera.fieldOfView = view.fov * Mathf.Rad2Deg;
        camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(forward));
        rendering.Fit(camera,Scene.Course);
        Stage(view,camera);
        return Read();
    }

    // The recorded moment, tick by tick, so that wheels, lean and effects build up as they do in a race.
    private static void Stage(View view, Camera camera)
    {
        // Let the scene settle once, then hold it: without focus it would clear the line again.
        Test.GetType().GetMethod("Update").Invoke(Test,null);
        Scene.enabled = false;
        var cars = Field<VehicleView[]>("_views");
        for (int i = 0; i < cars.Length; i++) { cars[i].Rest(); cars[i].Show(i < view.cars); }
        var effects = Field<RaceEffects>("_effects");
        effects.Clear();
        for (int t = 0; t < view.ticks; t++)
        {
            effects.Begin(view.start+t/60f);
            for (int i = 0; i < view.cars; i++)
            {
                int k = i*view.ticks+t;
                cars[i].Present(new CarPose(view.car_x[k],view.car_y[k],view.car_z[k],view.car_heading[k],view.car_speed[k],view.car_distance[k]),Scene.Course,i,0,new CarMotion
                {
                    Time = view.start+t/60f, Steering = view.car_steering[k], Acceleration = view.car_acceleration[k], Sand = view.car_sand[k], HopAge = view.car_hopAge[k],
                    Thrust = view.car_thrust[k] > 0, Drifting = view.car_drift[k] > 0, Airborne = view.car_airborne[k] > 0,
                    Ground = view.car_ground[k], Pitch = view.car_pitch[k],
                });
            }
        }
        effects.Flush();
        Haunt(view);
        var route = Field<RouteLine>("_route");
        Scene.Touches.Discard();
        for (int i = 0; view.stroke_x != null && i < view.stroke_x.Length; i++)
        {
            Scene.Touches.Ink.Add(new Vector3((float)view.stroke_x[i],.15f,(float)view.stroke_z[i]));
            route.Stamp(Scene.Touches,view.stroke_time[i]/1000);
        }
        route.Fit(camera,3f*camera.pixelHeight/view.height);
        route.Refresh(Scene.Touches,Scene.Course.Length());
        if (view.route_x == null || view.route_x.Length == 0) return;
        // The route is the web compiler's own. The game's constructor for one is internal to Core.
        var path = new CompiledRoute();
        typeof(CompiledRoute).GetProperty("Points").SetValue(path,Enumerable.Range(0,view.route_x.Length)
            .Select(i => new RoutePoint(new TrackPoint(view.route_x[i],view.route_z[i],view.route_y != null && view.route_y.Length > 0 ? view.route_y[i] : (double?)null),0,view.route_speed[i],0)).ToArray());
        route.Show(path);
    }

    // No screen of the app shows the ghost yet (U3.3.7), so the tool makes its own.
    // Each call of this script is a new program, so the ghost of the last view is found by its name.
    private static void Haunt(View view)
    {
        var old = Scene.transform.Find("Ghost");
        if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
        if (view.ghost == null || view.ghost.Length != 4) return;
        var meshes = Field<SceneMeshes>("_assets");
        var parts = meshes.Read("Roadster","Body","Fixed brakes","Front left","Front right","Rear left","Rear right");
        new GhostCar(Scene.transform,Scene.Course,meshes,parts,CarMesh.Join(meshes,parts)).Present(true,new RoadsterRace.Game.TimeTrial.ReplayFrame { X = view.ghost[0], Y = view.ghost[1], Z = view.ghost[2], Heading = view.ghost[3] });
    }

    /// <summary>
    /// A picture as the phone shows it. URP ignores the tier's render scale and smoothing when a camera draws to a texture,
    /// so this one has the tier's real size and samples. It is then enlarged with the filter that URP would use.
    /// `seconds` moves only the scenery: 0 is the still picture that the web game is compared with.
    /// </summary>
    public static string Shoot(string picture, int width, int height, float seconds)
    {
        var camera = Camera.main;
        var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        float scale = pipeline.renderScale;
        var small = Target(width,height,pipeline);
        var full = RenderTexture.GetTemporary(width,height,0,small.graphicsFormat);
        var active = RenderTexture.active;
        try
        {
            pipeline.renderScale = 1;
            camera.targetTexture = small;
            foreach (var motion in UnityEngine.Object.FindObjectsByType<VenueMotion>(FindObjectsSortMode.None)) motion.Show(seconds);
            camera.Render();
            bool whole = pipeline.upscalingFilter == UpscalingFilterSelection.Auto && small.width * Mathf.RoundToInt(1/scale) == width && small.height * Mathf.RoundToInt(1/scale) == height;
            small.filterMode = whole ? FilterMode.Point : FilterMode.Bilinear;
            Graphics.Blit(small,full);
            RenderTexture.active = full;
            var pixels = new Texture2D(width,height,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,width,height),0,0);
            File.WriteAllBytes(picture,pixels.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(pixels);
            return $"[{small.width},{small.height},{small.antiAliasing}]";
        }
        finally
        {
            RenderTexture.active = active;
            camera.targetTexture = null;
            pipeline.renderScale = scale;
            RenderTexture.ReleaseTemporary(full);
            small.Release();
        }
    }

    private static RenderTexture Target(int width, int height, UniversalRenderPipelineAsset pipeline)
    {
        // URP rounds down, and never below one pixel.
        return new RenderTexture(Mathf.Max(1,(int)(width*pipeline.renderScale)),Mathf.Max(1,(int)(height*pipeline.renderScale)),24,
            UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB) { antiAliasing = pipeline.msaaSampleCount };
    }

    /// <summary>
    /// What a view costs while the replay runs at this number of cars: median draw calls, and median and p95 CPU and GPU
    /// milliseconds. It draws to a picture of the tier's real size for this view, so the Editor's window does not matter;
    /// the last enlargement to the screen is not in it. `whole` draws every pixel once instead, as before U3.2.4.3.
    /// </summary>
    public static async Task<string> Cost(string file, int cars, bool whole)
    {
        // The app opens on Home, where the camera draws no circuit.
        if (Scene.Flow.Current != RoadsterRace.Game.Flow.GamePhase.Diagnostics && !Scene.Flow.Go(RoadsterRace.Game.Flow.GamePhase.Diagnostics))
            throw new InvalidOperationException("The test scene cannot be opened from " + Scene.Flow.Current);
        Pose(file);
        var view = JsonUtility.FromJson<View>(File.ReadAllText(file));
        var camera = Camera.main;
        var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        float scale = pipeline.renderScale;
        var target = whole ? new RenderTexture(view.width,view.height,24,UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB) : Target(view.width,view.height,pipeline);
        int rate = Application.targetFrameRate, sync = QualitySettings.vSyncCount;
        try
        {
            camera.targetTexture = target;
            pipeline.renderScale = 1;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            Time.timeScale = 1;
            VenueMotion.ReducedMotion = false;
            Scene.enabled = true;
            Test.GetType().GetMethod("SetCars",Hidden).Invoke(Test,new object[] { cars });
            const int warm = 60, count = 300;
            int triangles = int.MaxValue;
            var draws = new double[count]; var cpu = new double[count]; var gpu = new double[count];
            var timing = new FrameTiming[1];
            for (int i = -warm; i < count; i++)
            {
                await Awaitable.EndOfFrameAsync();
                FrameTimingManager.CaptureFrameTimings();
                if (i < 0 || FrameTimingManager.GetLatestTimings(1,timing) == 0) continue;
                draws[i] = UnityEditor.UnityStats.drawCalls;
                triangles = Math.Min(triangles,UnityEditor.UnityStats.triangles);
                cpu[i] = timing[0].cpuMainThreadFrameTime + timing[0].cpuRenderThreadFrameTime;
                gpu[i] = timing[0].gpuFrameTime;
            }
            if (triangles < 10000) throw new InvalidOperationException($"Only {triangles} triangles: the circuit was not drawn");
            string At(double[] all, double share) => all.OrderBy(v => v).ElementAt((int)(share*(count-1))).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
            return $"{{\"cars\":{cars},\"draws\":{At(draws,.5)},\"drawsMax\":{At(draws,1)},\"cpuMs\":{At(cpu,.5)},\"cpuP95\":{At(cpu,.95)},\"gpuMs\":{At(gpu,.5)},\"gpuP95\":{At(gpu,.95)}}}";
        }
        finally
        {
            camera.targetTexture = null;
            pipeline.renderScale = scale;
            Application.targetFrameRate = rate;
            QualitySettings.vSyncCount = sync;
            target.Release();
        }
    }

    /// <summary>What the scene really shows, read back from its own objects.</summary>
    public static string Read()
    {
        var camera = Camera.main;
        var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        var shown = Scene.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray();
        float[] Array(Vector3 v) => new[] { v.x,v.y,v.z };
        return JsonUtility.ToJson(new Report
        {
            circuit = Scene.Course.id,
            tier = Field<MobileRendering>("_rendering").Tier.ToString(),
            eye = Array(camera.transform.position), forward = Array(camera.transform.forward),
            fov = camera.fieldOfView * Mathf.Deg2Rad, aspect = camera.aspect,
            renderScale = pipeline.renderScale, msaa = pipeline.msaaSampleCount,
            shadowMap = pipeline.mainLightShadowmapResolution, shadowDistance = pipeline.shadowDistance,
            timeScale = Time.timeScale, frame = Time.frameCount,
            meshes = shown.Length, triangles = shown.Sum(m => (int)(m.GetIndexCount(0) / 3)),
            still = Time.timeScale == 0 && VenueMotion.ReducedMotion,
            // Baked scenery only, named as the web game names it. Snowy Tahoe is not baked yet (U3.2).
            scenery = Scene.GetComponentsInChildren<VenueScene>().SelectMany(v => v.GetComponentsInChildren<MeshRenderer>())
                .Select(r => r.name + " / " + r.sharedMaterial.name + ": " + r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3).ToArray(),
            cars = Enumerable.Range(1,4).Count(i => Scene.transform.Find("Roadster " + i).gameObject.activeSelf),
            line = Field<RouteLine>("_route").Points > 1,
            ghost = Scene.transform.Find("Ghost") is { } ghost && ghost.gameObject.activeSelf,
        });
    }
}
