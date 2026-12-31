using System;
using UnityEngine;

namespace BDSMGame.Core.Physiology
{
    public sealed class GagReflexScheduler
    {
        private readonly PhysiologyConfig _config;
        private readonly Func<float> _nextRandom01;

        public GagReflexScheduler(PhysiologyConfig config, Func<float> nextRandom01 = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            if (nextRandom01 != null)
            {
                _nextRandom01 = nextRandom01;
            }
            else
            {
                var rng = new System.Random();
                _nextRandom01 = () => (float)rng.NextDouble();
            }
        }

        public bool Step(float dt, float breathingIntensity, bool interiorInstalled, bool isUnconscious)
        {
            if (!(dt > 0f) || float.IsInfinity(dt) || !interiorInstalled || isUnconscious)
            {
                return false;
            }

            float lambda = Mathf.Max(0f, Mathf.Lerp(
                _config.IdleGagRatePerSec,
                _config.HeavyBreathingGagRatePerSec,
                Mathf.Clamp01(breathingIntensity / 100f)));

            float p = 1f - Mathf.Exp(-lambda * dt);
            return _nextRandom01() < p;
        }
    }
}
