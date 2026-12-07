using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RoadMemory.Runtime
{
    /// <summary>
    /// Simulates smooth movement of an Indian passenger train (locomotive + connected coaches)
    /// along the verified Katpadi-Villupuram railway corridor waypoints.
    /// </summary>
    public class IndianTrainSimulator : MonoBehaviour
    {
        [Header("Simulation Settings")]
        public bool isSimulated = true;
        public bool isRunning = true;
        public float speedMetersPerSecond = 22f;
        public float coachSpacingMeters = 19.5f;
        public bool reverseDirection = false;
        public bool showControlsHud = true;

        [SerializeField] private List<Vector3> _waypoints = new List<Vector3>();
        [SerializeField] private List<Transform> _consistUnits = new List<Transform>();

        private float[] _cumDist;
        private float _totalLength;
        private float _headDistance;
        private AudioSource _hornSource;

        public void Initialize(List<Vector3> trackWaypoints, List<Transform> consistUnits, float startDistance = 600f)
        {
            _waypoints = trackWaypoints ?? new List<Vector3>();
            _consistUnits = consistUnits ?? new List<Transform>();
            _headDistance = startDistance;
            BuildDistanceTable();
            UpdateConsistTransforms();
        }

        private void Awake()
        {
            BuildDistanceTable();
            SetupOptionalHornAudio();
        }

        private void SetupOptionalHornAudio()
        {
            _hornSource = GetComponent<AudioSource>();
            if (_hornSource == null)
            {
                _hornSource = gameObject.AddComponent<AudioSource>();
            }
            _hornSource.playOnAwake = false;
            _hornSource.spatialBlend = 0.7f;
            _hornSource.volume = 0.25f;
            _hornSource.clip = CreateSynthesizedHornClip();
        }

        private static AudioClip CreateSynthesizedHornClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.9f;
            int samples = Mathf.RoundToInt(sampleRate * duration);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / duration));
                // Dual-tone Indian Railways locomotive horn chord
                float tone = 0.5f * Mathf.Sin(2f * Mathf.PI * 311f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 392f * t);
                data[i] = tone * env * 0.35f;
            }
            var clip = AudioClip.Create("TrainHorn", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void BuildDistanceTable()
        {
            if (_waypoints == null || _waypoints.Count < 2)
            {
                _cumDist = null;
                _totalLength = 0f;
                return;
            }
            _cumDist = new float[_waypoints.Count];
            _cumDist[0] = 0f;
            for (int i = 1; i < _waypoints.Count; i++)
            {
                _cumDist[i] = _cumDist[i - 1] + Vector3.Distance(_waypoints[i - 1], _waypoints[i]);
            }
            _totalLength = _cumDist[_waypoints.Count - 1];
        }

        private void Update()
        {
            HandleKeyboardShortcuts();

            if (!isRunning || _totalLength < 10f || _consistUnits.Count == 0) return;

            float delta = speedMetersPerSecond * Time.deltaTime * (reverseDirection ? -1f : 1f);
            _headDistance += delta;

            float consistLen = (_consistUnits.Count - 1) * coachSpacingMeters + 40f;
            if (!reverseDirection && _headDistance > _totalLength + consistLen)
            {
                _headDistance = 0f;
            }
            else if (reverseDirection && _headDistance < -consistLen)
            {
                _headDistance = _totalLength;
            }

            UpdateConsistTransforms();
        }

        private void HandleKeyboardShortcuts()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.tKey.wasPressedThisFrame) isRunning = !isRunning;
            if (kb.hKey.wasPressedThisFrame && _hornSource != null && _hornSource.clip != null) _hornSource.Play();
#endif
        }

        public void UpdateConsistTransforms()
        {
            if (_cumDist == null || _totalLength < 1f) return;

            float dirSign = reverseDirection ? -1f : 1f;
            for (int i = 0; i < _consistUnits.Count; i++)
            {
                Transform unit = _consistUnits[i];
                if (unit == null) continue;

                float unitDist = Mathf.Clamp(_headDistance - i * coachSpacingMeters * dirSign, 0f, _totalLength);
                SampleTrack(unitDist, out Vector3 pos, out Vector3 fwd);
                if (reverseDirection) fwd = -fwd;

                unit.position = pos;
                if (fwd.sqrMagnitude > 0.0001f)
                {
                    unit.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                }
            }
        }

        private void SampleTrack(float dist, out Vector3 position, out Vector3 forward)
        {
            dist = Mathf.Clamp(dist, 0f, _totalLength);
            for (int i = 0; i < _waypoints.Count - 1; i++)
            {
                if (dist <= _cumDist[i + 1] || i == _waypoints.Count - 2)
                {
                    float segLen = Mathf.Max(0.001f, _cumDist[i + 1] - _cumDist[i]);
                    float t = Mathf.Clamp01((dist - _cumDist[i]) / segLen);
                    position = Vector3.Lerp(_waypoints[i], _waypoints[i + 1], t);
                    forward = (_waypoints[i + 1] - _waypoints[i]).normalized;
                    return;
                }
            }
            position = _waypoints[0];
            forward = Vector3.forward;
        }

        private void OnGUI()
        {
            if (!showControlsHud) return;
            GUILayout.BeginArea(new Rect(14f, Screen.height - 62f, 430f, 46f), GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Sim Train:", GUILayout.Width(68f));
            if (GUILayout.Button(isRunning ? "Pause [T]" : "Run [T]", GUILayout.Width(82f)))
            {
                isRunning = !isRunning;
            }
            if (GUILayout.Button("Horn [H]", GUILayout.Width(72f)))
            {
                if (_hornSource != null && _hornSource.clip != null) _hornSource.Play();
            }
            if (GUILayout.Button(reverseDirection ? "Dir: W->E" : "Dir: E->W", GUILayout.Width(86f)))
            {
                reverseDirection = !reverseDirection;
            }
            GUILayout.Label($"{speedMetersPerSecond:F0} m/s", GUILayout.Width(60f));
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
