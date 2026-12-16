using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RoadsterRace.Runtime.Newport
{
    public enum RenderTier { Low, Medium, High }

    // Both venues share one scene. Never serialize a measurement setting into
    // the project asset or change the device's screen / touch coordinate space.
    public sealed class MobileRendering : System.IDisposable
    {
        private readonly RenderPipelineAsset _previous = QualitySettings.renderPipeline;
        private readonly UniversalRenderPipelineAsset _pipeline =
            Object.Instantiate((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline);
        private readonly Light _sun = Object.FindAnyObjectByType<Light>();
        public RenderTier Tier { get; private set; }
        public float Scale => _pipeline.renderScale;

        public MobileRendering()
        {
            _pipeline.hideFlags = HideFlags.DontSave;
            QualitySettings.renderPipeline = _pipeline;
            // Match the direction used by the baked parcel shades and car contacts.
            _sun.transform.rotation = Quaternion.LookRotation(new Vector3(.5f,-1,.6f));
            _sun.shadows = LightShadows.Hard;
            _sun.shadowStrength = .55f;
            Apply(RenderTier.Medium);
        }

        public void Apply(RenderTier tier)
        {
            Tier = tier;
            _pipeline.renderScale = tier == RenderTier.Low ? 1f/3 : tier == RenderTier.Medium ? .5f : 2f/3;
            _pipeline.msaaSampleCount = tier == RenderTier.High ? 4 : 1;
            _pipeline.mainLightShadowmapResolution = tier == RenderTier.Low ? 1024 : 2048;
        }

        public void Fit(Camera camera, Course course)
        {
            // The default 50 m frustum ends well above even the nearest road.
            float far = 0;
            foreach (var point in course.FitPoints())
                far = Mathf.Max(far, camera.WorldToScreenPoint(point).z);
            _pipeline.shadowDistance = Mathf.Min(camera.farClipPlane, (far + 30) / (1 - _pipeline.cascadeBorder));
        }

        public void Dispose()
        {
            if (QualitySettings.renderPipeline == _pipeline) QualitySettings.renderPipeline = _previous;
            Object.Destroy(_pipeline);
        }
    }
}
