using BDSMGame.Core.Physiology;
using NUnit.Framework;
using UnityEngine;

namespace BDSMGame.Tests.EditMode
{
    public class PhysiologySimulationTests
    {
        private PhysiologyConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = PhysiologyConfig.CreateDefault();
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null)
            {
                Object.DestroyImmediate(_config);
            }
        }

        [Test]
        public void HighArousalAndStruggle_RaiseBreathingIntensity_AndRaiseAsphyxiation_WhenAirflowRestricted()
        {
            var sim = new PhysiologySimulation(_config);
            var calmInput = new PhysiologyInput
            {
                RawStimulation = 0f,
                VoluntaryExertion = 0f,
                AirflowCapacity = 0.35f,
                SensitivityMultiplier = 1f
            };

            for (int i = 0; i < 100; i++)
            {
                sim.Tick(0.1f, calmInput);
            }

            Assert.That(sim.Current.Asphyxiation, Is.LessThan(1f), "Calm breathing at 0.35 airflow should stay safe.");

            var heavyInput = new PhysiologyInput
            {
                RawStimulation = 25f,
                VoluntaryExertion = 60f,
                AirflowCapacity = 0.35f,
                SensitivityMultiplier = 1f
            };

            for (int i = 0; i < 60; i++)
            {
                sim.Tick(0.1f, heavyInput);
            }

            Assert.That(sim.Current.BreathingIntensity, Is.GreaterThan(45f));
            Assert.That(sim.Current.Asphyxiation, Is.GreaterThan(10f));
        }

        [Test]
        public void SufficientAirflow_DoesNotRaiseAsphyxiation_EvenUnderHeavyBreathing()
        {
            var sim = new PhysiologySimulation(_config);
            var input = new PhysiologyInput
            {
                RawStimulation = 30f,
                VoluntaryExertion = 80f,
                AirflowCapacity = 1f,
                SensitivityMultiplier = 1f
            };

            for (int i = 0; i < 100; i++)
            {
                sim.Tick(0.1f, input);
            }

            Assert.That(sim.Current.BreathingIntensity, Is.GreaterThan(45f));
            Assert.That(sim.Current.Asphyxiation, Is.LessThan(0.01f));
        }

        [Test]
        public void EdgeLock_HoldsArousalInEdgeZone_AndAccumulatesEdgeTension()
        {
            var sim = new PhysiologySimulation(_config);
            var input = new PhysiologyInput
            {
                RawStimulation = 25f,
                VoluntaryExertion = 0f,
                AirflowCapacity = 1f,
                SensitivityMultiplier = 1f,
                EdgeLockEnabled = true
            };

            for (int i = 0; i < 100; i++)
            {
                sim.Tick(0.1f, input);
            }

            Assert.That(sim.Current.ArousalState, Is.EqualTo(ArousalState.EdgeZone));
            Assert.That(sim.Current.Arousal, Is.InRange(_config.EdgeZoneMin, _config.EdgeZoneMax));
            Assert.That(sim.Current.EdgeTension, Is.GreaterThan(30f));
            Assert.That(sim.Current.EdgeCount, Is.GreaterThanOrEqualTo(1));

            // Pausing stimulation inside EdgeZone increments EdgeCount once and lets arousal decay slowly.
            var pauseInput = input;
            pauseInput.RawStimulation = 0f;
            int countBeforePause = sim.Current.EdgeCount;
            sim.Tick(0.1f, pauseInput);
            sim.Tick(0.1f, pauseInput);
            Assert.That(sim.Current.EdgeCount, Is.EqualTo(countBeforePause + 1));
        }

        [Test]
        public void ReleasingEdgeLock_TriggersStrongerLongerClimax_ScaledByEdgeTension()
        {
            // Baseline climax without accumulated EdgeTension
            var baselineSim = new PhysiologySimulation(_config);
            var directInput = new PhysiologyInput
            {
                RawStimulation = 30f,
                AirflowCapacity = 1f,
                SensitivityMultiplier = 1f,
                EdgeLockEnabled = false
            };

            for (int i = 0; i < 100 && baselineSim.Current.ArousalState != ArousalState.Climax; i++)
            {
                baselineSim.Tick(0.1f, directInput);
            }

            Assert.That(baselineSim.Current.ArousalState, Is.EqualTo(ArousalState.Climax));
            float baseDuration = baselineSim.Current.ClimaxRemainingSeconds;
            float baseIntensity = baselineSim.Current.ClimaxIntensity;

            // Edged climax with high accumulated EdgeTension
            var edgedSim = new PhysiologySimulation(_config);
            var edgeInput = directInput;
            edgeInput.EdgeLockEnabled = true;

            for (int i = 0; i < 100; i++)
            {
                edgedSim.Tick(0.1f, edgeInput);
            }

            Assert.That(edgedSim.Current.EdgeTension, Is.GreaterThan(40f));

            edgeInput.EdgeLockEnabled = false;
            for (int i = 0; i < 50 && edgedSim.Current.ArousalState != ArousalState.Climax; i++)
            {
                edgedSim.Tick(0.1f, edgeInput);
            }

            Assert.That(edgedSim.Current.ArousalState, Is.EqualTo(ArousalState.Climax));
            Assert.That(edgedSim.Current.ClimaxRemainingSeconds, Is.GreaterThan(baseDuration));
            Assert.That(edgedSim.Current.ClimaxIntensity, Is.GreaterThan(baseIntensity));

            // Advance through climax into Afterglow and verify EdgeTension is consumed
            var restInput = new PhysiologyInput
            {
                RawStimulation = 0f,
                AirflowCapacity = 1f,
                SensitivityMultiplier = 1f
            };
            float remaining = edgedSim.Current.ClimaxRemainingSeconds;
            int steps = Mathf.CeilToInt((remaining + 0.5f) / 0.1f);
            for (int i = 0; i < steps; i++)
            {
                edgedSim.Tick(0.1f, restInput);
            }

            Assert.That(edgedSim.Current.ArousalState, Is.EqualTo(ArousalState.Afterglow));
            Assert.That(edgedSim.Current.EdgeTension, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(edgedSim.Current.ClimaxRemainingSeconds, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(edgedSim.Current.Arousal, Is.LessThan(50f));
        }

        [Test]
        public void ApplyInstantStimulus_BoostsArousalAndBreathingIntensity()
        {
            var sim = new PhysiologySimulation(_config);
            var before = sim.Current;

            sim.ApplyInstantStimulus(20f, 35f);

            Assert.That(sim.Current.Arousal, Is.GreaterThan(before.Arousal));
            Assert.That(sim.Current.BreathingIntensity, Is.GreaterThan(before.BreathingIntensity));
            Assert.That(sim.Current.Arousal, Is.EqualTo(20f).Within(1e-3f));
            Assert.That(sim.Current.BreathingIntensity, Is.EqualTo(35f).Within(1e-3f));
        }

        [Test]
        public void NonPositiveDeltaTime_IsIgnoredSafely()
        {
            var sim = new PhysiologySimulation(_config);
            sim.ApplyInstantStimulus(25f, 30f);
            var before = sim.Current;

            var afterZero = sim.Tick(0f, new PhysiologyInput { RawStimulation = 100f, AirflowCapacity = 0f, SensitivityMultiplier = 1f });
            var afterNeg = sim.Tick(-0.5f, new PhysiologyInput { RawStimulation = 100f, AirflowCapacity = 0f, SensitivityMultiplier = 1f });

            Assert.That(afterZero.Arousal, Is.EqualTo(before.Arousal));
            Assert.That(afterZero.BreathingIntensity, Is.EqualTo(before.BreathingIntensity));
            Assert.That(afterNeg.Asphyxiation, Is.EqualTo(before.Asphyxiation));
        }

        [Test]
        public void EffectiveSensitivity_AppliesEdgeTensionAndMildAsphyxiationBonuses()
        {
            var sim = new PhysiologySimulation(_config);
            var edgeInput = new PhysiologyInput
            {
                RawStimulation = 30f,
                VoluntaryExertion = 60f,
                AirflowCapacity = 0.35f,
                SensitivityMultiplier = 1.5f,
                EdgeLockEnabled = true
            };

            for (int i = 0; i < 40; i++)
            {
                sim.Tick(0.1f, edgeInput);
            }

            Assert.That(sim.Current.EdgeTension, Is.GreaterThan(0f));
            Assert.That(sim.Current.Asphyxiation, Is.InRange(10f, 70f));
            Assert.That(sim.Current.EffectiveSensitivity, Is.GreaterThan(1.5f));
            Assert.That(sim.Current.BreathingPhaseRad, Is.GreaterThan(0f));
        }
    }
}
