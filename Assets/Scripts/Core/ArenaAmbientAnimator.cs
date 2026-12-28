using System.Collections.Generic;
using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Brings the Sun-Forge Arena to life: gently floats & spins Mirror Pillar prism finials,
    /// Corner Brazier beacon crystals, and drifts the distant Sky Monolith spires!
    /// </summary>
    public class ArenaAmbientAnimator : MonoBehaviour
    {
        struct FloatItem
        {
            public Transform t;
            public Vector3 basePos;
            public float phase;
            public float bobAmp;
            public float bobFreq;
            public float spinDeg;
        }

        readonly List<FloatItem> _items = new();

        void Start()
        {
            var env = GameObject.Find("Arena_Environment");
            if (env == null) return;

            int idx = 0;
            foreach (var t in env.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "MirrorPillar_Prism")
                {
                    _items.Add(new FloatItem { t = t, basePos = t.localPosition, phase = idx++ * 1.1f, bobAmp = 0.14f, bobFreq = 2.1f, spinDeg = 72f });
                }
                else if (t.name == "CornerBrazier_Beacon")
                {
                    _items.Add(new FloatItem { t = t, basePos = t.localPosition, phase = idx++ * 0.85f, bobAmp = 0.18f, bobFreq = 1.7f, spinDeg = 46f });
                }
                else if (t.name.StartsWith("SkyMonolith_"))
                {
                    _items.Add(new FloatItem { t = t, basePos = t.localPosition, phase = idx++ * 1.37f, bobAmp = 0.65f, bobFreq = 0.35f, spinDeg = 0f });
                }
            }
        }

        void Update()
        {
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                if (it.t == null) continue;
                it.t.localPosition = it.basePos + Vector3.up * (Mathf.Sin(now * it.bobFreq + it.phase) * it.bobAmp);
                if (it.spinDeg != 0f)
                    it.t.Rotate(Vector3.up, it.spinDeg * dt, Space.World);
            }
        }
    }
}
