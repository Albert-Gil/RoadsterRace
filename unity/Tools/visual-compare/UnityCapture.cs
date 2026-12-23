// Run by unity/Tools/visual-compare.mjs through `unity command script run` while the Editor is in Play Mode.
// It lives outside Assets/, so it is never part of the app. Nothing here is saved: leaving Play Mode undoes it.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Venues;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class UnityCapture
{
    [Serializable] public sealed class View
    {
        public string circuit, tier;
        public int width, height;
        public float fov;
        public float[] eye, target;
    }

    [Serializable] public sealed class Report
    {
        public string circuit, tier;
        public float[] eye, forward;
        public float fov, aspect, renderScale, shadowDistance, timeScale;
        public int msaa, shadowMap, frame, meshes, triangles;
        public bool carsHidden, still;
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
            if (view.circuit != "coastal-launch" && view.circuit != "snowy-tahoe")
                throw new InvalidOperationException(view.circuit + " cannot be opened in the app yet");
            Test.GetType().GetMethod("LoadCircuit",Hidden).Invoke(Test,new object[] { view.circuit == "snowy-tahoe" });
            // The app fits its own camera once after a change of circuit. Let it do so before this one is placed.
            Test.GetType().GetMethod("Reframe",Hidden).Invoke(Test,null);
        }
        var rendering = Field<MobileRendering>("_rendering");
        rendering.Apply((RenderTier)Enum.Parse(typeof(RenderTier),view.tier));
        Time.timeScale = 0;
        // Venue motion at time zero, as the web shows it with reduced motion. Leaving Play Mode reloads the code and resets it.
        VenueMotion.ReducedMotion = true;
        foreach (var car in Field<VehicleView[]>("_views")) car.Show(false);
        var gate = Field<Transform>("_gate");
        if (gate) foreach (var part in gate.GetComponentsInChildren<Renderer>(true)) part.enabled = false;

        var camera = Camera.main;
        var eye = new Vector3(view.eye[0],view.eye[1],view.eye[2]);
        var forward = (new Vector3(view.target[0],view.target[1],view.target[2]) - eye).normalized;
        camera.aspect = (float)view.width / view.height;
        camera.fieldOfView = view.fov * Mathf.Rad2Deg;
        camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(forward));
        rendering.Fit(camera,Scene.Course);
        return Read();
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
            carsHidden = Enumerable.Range(1,4).All(i => !Scene.transform.Find("Roadster " + i).gameObject.activeSelf),
        });
    }
}
