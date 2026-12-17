using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RoadsterRace.Core.Diagnostics;
using RoadsterRace.Runtime.Determinism;
using RoadsterRace.Runtime.Diagnostics;
using UnityEngine;
using UnityEngine.TestTools;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>The retired U1.6 overlay still runs on request when explicitly mounted.</summary>
    public sealed class MathProbeOverlayTests
    {
        [Serializable]
        private sealed class Header
        {
            public int schema;
            public string source;
            public RuntimeInfo runtime;
        }

        [Serializable]
        private sealed class RuntimeInfo
        {
            public string label;
            public string os;
        }

        private sealed class FakePlatform : IDiagnosticsPlatform
        {
            public readonly List<string> Shared = new List<string>();

            public DeviceInfo ReadDevice()
            {
                return new DeviceInfo { Machine = "iPhone17,2", SystemName = "iOS", SystemVersion = "27.2.1", UnityVersion = "6000.3", ScriptingBackend = "il2cpp" };
            }

            public PlatformReading Read()
            {
                return new PlatformReading();
            }

            public DisplayMetrics ReadDisplay()
            {
                return new DisplayMetrics();
            }

            public long? ProcessStartEpochMs()
            {
                return null;
            }

            public bool Share(string path)
            {
                Shared.Add(path);
                return true;
            }
            public IPresentSource StartPresentSource() => null;
            public IFrameWorkSource StartFrameWorkSource() => null;
        }

        [UnityTest]
        public IEnumerator OneRequestWritesAndSharesOneExport()
        {
            MathProbeOverlay overlay = new GameObject("Math probe test").AddComponent<MathProbeOverlay>();
            var platform = new FakePlatform();
            overlay.SetPlatform(platform);
            overlay.Request();
            overlay.Request();
            StringAssert.StartsWith("Running", overlay.Status);
            for (int i = 0; i < 5; i++)
            {
                yield return null;
            }
            try
            {
                StringAssert.StartsWith("Done", overlay.Status);
                CollectionAssert.AreEqual(new[] { overlay.LastPath }, platform.Shared);
                var header = JsonUtility.FromJson<Header>(File.ReadAllText(overlay.LastPath));
                Assert.AreEqual(1, header.schema);
                Assert.AreEqual("u1.6-math-probe", header.source);
                Assert.AreEqual("unity-il2cpp-iPhone17,2", header.runtime.label);
                Assert.AreEqual("iOS 27.2.1", header.runtime.os);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (overlay.LastPath != null) File.Delete(overlay.LastPath);
                UnityEngine.Object.Destroy(overlay.gameObject);
            }
        }
    }
}
