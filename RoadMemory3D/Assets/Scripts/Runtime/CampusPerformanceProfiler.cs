using RoadMemory.Vehicles;
using UnityEngine;
using UnityEngine.Profiling;

namespace RoadMemory.Runtime
{
    /// <summary>
    /// Lightweight runtime profiler monitor using UnityEngine.Profiling.Recorder
    /// to report real Play Mode FPS, CPU/Physics/Render timings, and memory usage.
    /// </summary>
    public class CampusPerformanceProfiler : MonoBehaviour
    {
        private Recorder _mainThreadRec;
        private Recorder _physicsRec;
        private Recorder _renderRec;

        private float _accumTime;
        private int _frames;
        private float _minFps = float.MaxValue;
        private float _reportTimer;
        private int _lastGc0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (FindFirstObjectByType<CampusPerformanceProfiler>() != null) return;
            var go = new GameObject("CampusPerformanceProfiler");
            DontDestroyOnLoad(go);
            go.AddComponent<CampusPerformanceProfiler>();
        }

        private void Awake()
        {
            _mainThreadRec = Recorder.Get("MainThread");
            _physicsRec = Recorder.Get("Physics.Processing");
            _renderRec = Recorder.Get("RenderLoop.Draw");
            if (_mainThreadRec != null) _mainThreadRec.enabled = true;
            if (_physicsRec != null) _physicsRec.enabled = true;
            if (_renderRec != null) _renderRec.enabled = true;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0.0001f) return;

            float fps = 1f / dt;
            if (fps < _minFps) _minFps = fps;
            _accumTime += dt;
            _frames++;

            _reportTimer += dt;
            if (_reportTimer >= 5.0f && _frames > 0)
            {
                float avgFps = _frames / _accumTime;
                float avgFrameMs = (_accumTime / _frames) * 1000f;
                float cpuMs = _mainThreadRec != null ? _mainThreadRec.elapsedNanoseconds * 1e-6f : avgFrameMs;
                float physMs = _physicsRec != null ? _physicsRec.elapsedNanoseconds * 1e-6f : 0f;
                float drawMs = _renderRec != null ? _renderRec.elapsedNanoseconds * 1e-6f : 0f;
                float memMb = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);

                int moving = 0;
                for (int i = 0; i < CarDriver.AllDrivers.Count; i++)
                {
                    if (CarDriver.AllDrivers[i] != null && CarDriver.AllDrivers[i].currentSpeedMps > 0.1f)
                        moving++;
                }

                int gc0 = System.GC.CollectionCount(0);
                int gcDelta = gc0 - _lastGc0;
                _lastGc0 = gc0;

                Debug.Log($"[Profiler] AvgFPS:{avgFps:F1} | MinFPS:{_minFps:F1} | Frame:{avgFrameMs:F2}ms | CPU:{cpuMs:F2}ms | Physics:{physMs:F2}ms | Render:{drawMs:F2}ms | Mem:{memMb:F1}MB | GC0:+{gcDelta} | Moving:{moving}/{CarDriver.AllDrivers.Count}");

                _accumTime = 0f;
                _frames = 0;
                _minFps = float.MaxValue;
                _reportTimer = 0f;
            }
        }
    }
}
