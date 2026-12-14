using RoadsterRace.Core;
using UnityEngine;

namespace RoadsterRace.Runtime
{
    /// <summary>
    /// U1.2 skeleton marker. Shows that this is the Roadster Race U1 build, outlines the safe area and
    /// reports the screen size and orientation, so a device launch can be checked at a glance.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BootstrapInfo : MonoBehaviour
    {
        private const float OutlineWidth = 2f;
        private const float Padding = 12f;

        private GUIStyle _style;
        private string _text;
        private Rect _lastSafeArea;
        private int _lastWidth;
        private int _lastHeight;
        private ScreenOrientation _lastOrientation;

        private void Awake()
        {
            // Mobile players default to 30 fps; the web client renders at display rate.
            Application.targetFrameRate = 60;
        }

        private void OnGUI()
        {
            Rect safe = Screen.safeArea;
            RefreshText(safe);

            // Screen.safeArea starts bottom-left; IMGUI starts top-left.
            var area = new Rect(safe.x, Screen.height - safe.yMax, safe.width, safe.height);
            DrawOutline(area);

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { wordWrap = true };
                _style.normal.textColor = Color.white;
            }
            _style.fontSize = Mathf.Max(14, Mathf.RoundToInt(Mathf.Min(Screen.width, Screen.height) / 28f));
            GUI.Label(new Rect(area.x + Padding, area.y + Padding, area.width - 2f * Padding, area.height - 2f * Padding),
                _text, _style);
        }

        private void RefreshText(Rect safe)
        {
            if (_text != null && safe == _lastSafeArea && Screen.width == _lastWidth && Screen.height == _lastHeight
                && Screen.orientation == _lastOrientation)
            {
                return;
            }
            _lastSafeArea = safe;
            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            _lastOrientation = Screen.orientation;
            _text = $"{Application.productName} {Application.version}\n"
                + $"{CoreInfo.Name} · Unity {Application.unityVersion}\n"
                + $"{Screen.width}×{Screen.height} · {Screen.orientation}\n"
                + $"Safe area {safe.x:0},{safe.y:0} {safe.width:0}×{safe.height:0}";
        }

        private static void DrawOutline(Rect r)
        {
            Texture2D t = Texture2D.whiteTexture;
            Color previous = GUI.color;
            GUI.color = new Color(1f, 0.25f, 0.2f, 0.9f);
            GUI.DrawTexture(new Rect(r.xMin, r.yMin, r.width, OutlineWidth), t);
            GUI.DrawTexture(new Rect(r.xMin, r.yMax - OutlineWidth, r.width, OutlineWidth), t);
            GUI.DrawTexture(new Rect(r.xMin, r.yMin, OutlineWidth, r.height), t);
            GUI.DrawTexture(new Rect(r.xMax - OutlineWidth, r.yMin, OutlineWidth, r.height), t);
            GUI.color = previous;
        }
    }
}
