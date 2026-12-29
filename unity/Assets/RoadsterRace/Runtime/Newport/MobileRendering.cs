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
        private readonly UniversalAdditionalCameraData _view = Camera.main ? Camera.main.GetUniversalAdditionalCameraData() : null;
        /// <summary>Bloom, for High only. A prefab, so that a build keeps the shaders it needs.</summary>
        private readonly GameObject _bloom = Object.Instantiate(Resources.Load<GameObject>("Newport/HighLook"));
        public RenderTier Tier { get; private set; }
        public float Scale => _pipeline.renderScale;

        public MobileRendering()
        {
            _pipeline.hideFlags = HideFlags.DontSave;
            // Auto doubles every pixel at half size, which makes steps of all edges. Smooth enlargement costs the same.
            _pipeline.upscalingFilter = UpscalingFilterSelection.Linear;
            QualitySettings.renderPipeline = _pipeline;
            Sun(Coast);
            _sun.shadows = LightShadows.Hard;
            _sun.shadowStrength = .55f;
            Apply(RenderTier.Medium);
        }

        /// <summary>The direction used by Newport's baked parcel shades and by the car contacts.</summary>
        public static readonly Vector3 Coast = new Vector3(.5f,-1,.6f);

        /// <summary>Each circuit has its own time of day.</summary>
        public void Sun(Vector3 direction) => _sun.transform.rotation = Quaternion.LookRotation(direction);

        public void Apply(RenderTier tier)
        {
            Tier = tier;
            _pipeline.renderScale = tier == RenderTier.Low ? 1f/3 : tier == RenderTier.Medium ? .5f : 2f/3;
            _pipeline.msaaSampleCount = tier == RenderTier.High ? 4 : 1;
            _pipeline.mainLightShadowmapResolution = tier == RenderTier.Low ? 1024 : 2048;
            // The venue shaders read the tier: soft shadows, cloud shade, sheltered corners and reflections start at Medium.
            Shader.SetGlobalVector("_VenueTier",new Vector4((int)tier,1f/_pipeline.mainLightShadowmapResolution));
            bool high = tier == RenderTier.High;
            _bloom.SetActive(high);
            if (!_view) return;
            _view.renderPostProcessing = high;
            // The second renderer adds ambient occlusion.
            _view.SetRenderer(high ? 1 : 0);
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
            Object.Destroy(_bloom);
        }
    }
}
