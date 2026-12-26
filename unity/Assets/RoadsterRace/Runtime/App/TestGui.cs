using System;
using UnityEngine;

namespace RoadsterRace.Runtime.App
{
    /// <summary>
    /// The old immediate-mode display of the test scene. It is a component of its own so that it can be off: a component with OnGUI
    /// costs memory in every frame, and a racing frame may not (Q216 A).
    /// </summary>
    internal sealed class TestGui : MonoBehaviour
    {
        public Action Draw;

        private void OnGUI() => Draw?.Invoke();
    }
}
