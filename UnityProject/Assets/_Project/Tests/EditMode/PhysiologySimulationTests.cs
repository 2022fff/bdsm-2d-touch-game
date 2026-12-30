using System;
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
                UnityEngine.Object.DestroyImmediate(_config);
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

        [Test]
        public void HighEdgeTension_TriggersBegging_AndAddsBreathingLoad()
        {
            var baselineSim = new PhysiologySimulation(_config);
            var beggingSim = new PhysiologySimulation(_config);
            int pulseCount = 0;
            float lastPulseIntensity = 0f;
            beggingSim.OnBeggingPulse += intensity =>
            {
                pulseCount++;
                lastPulseIntensity = intensity;
                Assert.That(intensity, Is.EqualTo(beggingSim.Current.EdgeTension / 100f).Within(1e-4f));
            };

            // Bring both sims to identical EdgeZone arousal, then pause stimulation so EdgeTension only builds on beggingSim.
            var buildInput = PhysiologyInput.Default;
            buildInput.RawStimulation = 30f;
            buildInput.EdgeLockEnabled = true;

            for (int i = 0; i < 35; i++)
            {
                baselineSim.Tick(0.1f, buildInput);
                beggingSim.Tick(0.1f, buildInput);
            }

            // Continue edging on beggingSim until EdgeTension >= BeggingEdgeThreshold, while baselineSim holds EdgeZone without tension.
            var edgeHoldNoGain = PhysiologyInput.Default;
            edgeHoldNoGain.RawStimulation = 0f;
            edgeHoldNoGain.EdgeLockEnabled = true;

            for (int i = 0; i < 80; i++)
            {
                baselineSim.Tick(0.1f, edgeHoldNoGain);
                beggingSim.Tick(0.1f, buildInput);
            }

            // Settle both with identical zero stimulation inside EdgeZone so only EdgeTension + IsBegging differ.
            for (int i = 0; i < 40; i++)
            {
                baselineSim.Tick(0.1f, edgeHoldNoGain);
                beggingSim.Tick(0.1f, edgeHoldNoGain);
            }

            Assert.That(beggingSim.Current.EdgeTension, Is.GreaterThanOrEqualTo(_config.BeggingEdgeThreshold));
            Assert.That(beggingSim.Current.IsBegging, Is.True);
            Assert.That(baselineSim.Current.IsBegging, Is.False);
            Assert.That(pulseCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(lastPulseIntensity, Is.InRange(_config.BeggingEdgeThreshold / 100f, 1f));
            Assert.That(beggingSim.Current.BreathingIntensity, Is.GreaterThan(baselineSim.Current.BreathingIntensity));
        }

        [Test]
        public void AsphyxiationStages_ProgressThroughGasping_Struggling_AndFreezeAtUnconscious100()
        {
            // Deterministic RNG returning 0f so gag would always fire if not blocked by Unconscious.
            var sim = new PhysiologySimulation(_config, () => 0f);
            int unconsciousEvents = 0;
            int beggingEventsWhileUnconscious = 0;
            int gagEventsWhileUnconscious = 0;

            sim.OnBecameUnconscious += () => unconsciousEvents++;
            sim.OnBeggingPulse += _ =>
            {
                if (sim.Current.ConsciousnessState == ConsciousnessState.Unconscious)
                {
                    beggingEventsWhileUnconscious++;
                }
            };
            sim.OnGagReflex += _ =>
            {
                if (sim.Current.ConsciousnessState == ConsciousnessState.Unconscious)
                {
                    gagEventsWhileUnconscious++;
                }
            };

            // Build high EdgeTension first with open airflow so begging conditions would otherwise hold.
            var edgeInput = PhysiologyInput.Default;
            edgeInput.RawStimulation = 30f;
            edgeInput.EdgeLockEnabled = true;
            for (int i = 0; i < 80; i++)
            {
                sim.Tick(0.1f, edgeInput);
            }

            Assert.That(sim.Current.EdgeTension, Is.GreaterThanOrEqualTo(_config.BeggingEdgeThreshold));

            // Cut airflow completely and verify Gasping -> Struggling -> Unconscious progression.
            var suffocateInput = PhysiologyInput.Default;
            suffocateInput.AirflowCapacity = 0f;
            suffocateInput.RawStimulation = 10f;
            suffocateInput.EdgeLockEnabled = true;

            bool sawGasping = false;
            bool sawStruggling = false;
            for (int i = 0; i < 120 && sim.Current.ConsciousnessState != ConsciousnessState.Unconscious; i++)
            {
                sim.Tick(0.1f, suffocateInput);
                if (sim.Current.ConsciousnessState == ConsciousnessState.Gasping)
                {
                    Assert.That(sim.Current.Asphyxiation, Is.GreaterThanOrEqualTo(_config.GaspingThreshold));
                    sawGasping = true;
                }
                else if (sim.Current.ConsciousnessState == ConsciousnessState.Struggling)
                {
                    Assert.That(sim.Current.Asphyxiation, Is.GreaterThanOrEqualTo(_config.StrugglingThreshold));
                    sawStruggling = true;
                }
            }

            Assert.That(sawGasping, Is.True);
            Assert.That(sawStruggling, Is.True);
            Assert.That(sim.Current.ConsciousnessState, Is.EqualTo(ConsciousnessState.Unconscious));
            Assert.That(sim.Current.Asphyxiation, Is.EqualTo(100f).Within(1e-3f));
            Assert.That(unconsciousEvents, Is.EqualTo(1));

            float frozenPhase = sim.Current.BreathingPhaseRad;
            float breathingAtFreeze = sim.Current.BreathingIntensity;

            // Tick while unconscious with interior gag trigger, high edge tension, and voluntary exertion.
            var unconsciousStressInput = PhysiologyInput.Default;
            unconsciousStressInput.AirflowCapacity = 0f;
            unconsciousStressInput.HasMaskInteriorTrigger = true;
            unconsciousStressInput.VoluntaryExertion = 100f;
            unconsciousStressInput.EdgeLockEnabled = true;

            for (int i = 0; i < 30; i++)
            {
                var snap = sim.Tick(0.1f, unconsciousStressInput);
                Assert.That(snap.ConsciousnessState, Is.EqualTo(ConsciousnessState.Unconscious));
                Assert.That(snap.IsBegging, Is.False);
                Assert.That(snap.GagTriggeredThisStep, Is.False);
                Assert.That(snap.BreathingPhaseRad, Is.EqualTo(frozenPhase));
            }

            Assert.That(sim.Current.BreathingIntensity, Is.LessThan(breathingAtFreeze));
            Assert.That(unconsciousEvents, Is.EqualTo(1));
            Assert.That(beggingEventsWhileUnconscious, Is.EqualTo(0));
            Assert.That(gagEventsWhileUnconscious, Is.EqualTo(0));
        }

        [Test]
        public void UnconsciousRecovery_RestoresAirflowCleanly_WithoutInstantRelapse()
        {
            var sim = new PhysiologySimulation(_config);
            int recoveredCount = 0;
            sim.OnRecoveredConsciousness += () => recoveredCount++;

            var suffocateInput = PhysiologyInput.Default;
            suffocateInput.AirflowCapacity = 0f;
            suffocateInput.VoluntaryExertion = 50f;
            for (int i = 0; i < 120 && sim.Current.ConsciousnessState != ConsciousnessState.Unconscious; i++)
            {
                sim.Tick(0.1f, suffocateInput);
            }

            Assert.That(sim.Current.ConsciousnessState, Is.EqualTo(ConsciousnessState.Unconscious));

            var openAirflowInput = PhysiologyInput.Default;
            openAirflowInput.AirflowCapacity = 1.0f;

            bool everRelapsed = false;
            bool recoveredSeen = false;
            for (int i = 0; i < 100; i++)
            {
                var snap = sim.Tick(0.1f, openAirflowInput);
                if (snap.ConsciousnessState != ConsciousnessState.Unconscious)
                {
                    recoveredSeen = true;
                }
                else if (recoveredSeen)
                {
                    everRelapsed = true;
                }
            }

            Assert.That(recoveredSeen, Is.True);
            Assert.That(everRelapsed, Is.False);
            Assert.That(recoveredCount, Is.EqualTo(1));
            Assert.That(sim.Current.Asphyxiation, Is.LessThan(1f));
            Assert.That(sim.Current.ConsciousnessState, Is.EqualTo(ConsciousnessState.Normal));

            // Also verify ReviveRequested recovers immediately from Unconscious without relapse.
            var reviveSim = new PhysiologySimulation(_config);
            int reviveRecoveredCount = 0;
            reviveSim.OnRecoveredConsciousness += () => reviveRecoveredCount++;

            for (int i = 0; i < 120 && reviveSim.Current.ConsciousnessState != ConsciousnessState.Unconscious; i++)
            {
                reviveSim.Tick(0.1f, suffocateInput);
            }

            Assert.That(reviveSim.Current.ConsciousnessState, Is.EqualTo(ConsciousnessState.Unconscious));

            var reviveInput = PhysiologyInput.Default;
            reviveInput.AirflowCapacity = 1.0f;
            reviveInput.ReviveRequested = true;

            reviveSim.Tick(0.1f, reviveInput);
            Assert.That(reviveSim.Current.ConsciousnessState, Is.Not.EqualTo(ConsciousnessState.Unconscious));
            Assert.That(reviveSim.Current.Asphyxiation, Is.LessThanOrEqualTo(_config.RecoveryConsciousThreshold));
            Assert.That(reviveRecoveredCount, Is.EqualTo(1));

            for (int i = 0; i < 20; i++)
            {
                reviveSim.Tick(0.1f, reviveInput);
                Assert.That(reviveSim.Current.ConsciousnessState, Is.Not.EqualTo(ConsciousnessState.Unconscious));
            }

            Assert.That(reviveRecoveredCount, Is.EqualTo(1));
        }

        [Test]
        public void GagReflexScheduler_FiresOccasionallyAtRest_AndMoreFrequentlyWithHeavyBreathing()
        {
            const float dt = 0.1f;
            const int steps = 1200; // 120s

            int RunSequence(float breathingIntensity, bool interiorInstalled, bool isUnconscious)
            {
                var rng = new System.Random(12345);
                var scheduler = new GagReflexScheduler(_config, () => (float)rng.NextDouble());
                int count = 0;
                for (int i = 0; i < steps; i++)
                {
                    if (scheduler.Step(dt, breathingIntensity, interiorInstalled, isUnconscious))
                    {
                        count++;
                    }
                }
                return count;
            }

            int restCount = RunSequence(0f, interiorInstalled: true, isUnconscious: false);
            int heavyCount = RunSequence(90f, interiorInstalled: true, isUnconscious: false);
            int unconsciousCount = RunSequence(90f, interiorInstalled: true, isUnconscious: true);
            int noInteriorCount = RunSequence(90f, interiorInstalled: false, isUnconscious: false);

            Assert.That(restCount, Is.GreaterThan(0));
            Assert.That(heavyCount, Is.GreaterThan(restCount * 2));
            Assert.That(unconsciousCount, Is.EqualTo(0));
            Assert.That(noInteriorCount, Is.EqualTo(0));

            // Also verify PhysiologySimulation fires OnGagReflex and adds breath/asphyxiation spike when conscious.
            var sim = new PhysiologySimulation(_config, () => 0f);
            float gagIntensity = 0f;
            sim.OnGagReflex += intensity => gagIntensity = intensity;
            var gagInput = PhysiologyInput.Default;
            gagInput.HasMaskInteriorTrigger = true;
            gagInput.AirflowCapacity = 0.5f;
            var snap = sim.Tick(0.1f, gagInput);
            Assert.That(snap.GagTriggeredThisStep, Is.True);
            Assert.That(gagIntensity, Is.InRange(0.3f, 1.0f));
            Assert.That(snap.BreathingIntensity, Is.GreaterThanOrEqualTo(5f));
            Assert.That(snap.Asphyxiation, Is.GreaterThanOrEqualTo(1.5f));
        }

        [Test]
        public void OnClimaxStarted_FiresOncePerClimax()
        {
            var sim = new PhysiologySimulation(_config);
            int climaxCount = 0;
            float reportedIntensity = 0f;
            sim.OnClimaxStarted += intensity =>
            {
                climaxCount++;
                reportedIntensity = intensity;
            };

            var input = PhysiologyInput.Default;
            input.RawStimulation = 35f;
            input.EdgeLockEnabled = false;

            for (int i = 0; i < 60 && sim.Current.ArousalState != ArousalState.Climax; i++)
            {
                sim.Tick(0.1f, input);
            }

            Assert.That(sim.Current.ArousalState, Is.EqualTo(ArousalState.Climax));
            float expectedIntensity = sim.Current.ClimaxIntensity;

            var rest = PhysiologyInput.Default;
            for (int i = 0; i < 50; i++)
            {
                sim.Tick(0.1f, rest);
            }

            Assert.That(sim.Current.ArousalState, Is.EqualTo(ArousalState.Afterglow));
            Assert.That(climaxCount, Is.EqualTo(1));
            Assert.That(reportedIntensity, Is.EqualTo(expectedIntensity).Within(1e-4f));
        }

        [Test]
        public void ManualEdgingWithoutEdgeLock_AccumulatesEdgeTensionAndTriggersBegging()
        {
            var sim = new PhysiologySimulation(_config);
            int beggingPulses = 0;
            sim.OnBeggingPulse += _ => beggingPulses++;

            var stimInput = PhysiologyInput.Default;
            stimInput.RawStimulation = 24f;
            stimInput.EdgeLockEnabled = false;

            var pauseInput = PhysiologyInput.Default;
            pauseInput.RawStimulation = 0f;
            pauseInput.EdgeLockEnabled = false;

            // Manually edge repeatedly inside [85, 97] with EdgeLock OFF (stop before 100, let cool slightly, resume)
            for (int cycle = 0; cycle < 8; cycle++)
            {
                for (int i = 0; i < 60 && sim.Current.Arousal < 95f; i++)
                {
                    sim.Tick(0.1f, stimInput);
                    Assert.That(sim.Current.ArousalState, Is.Not.EqualTo(ArousalState.Climax));
                }

                // Pause right at the edge until arousal drops near EdgeZoneMin
                for (int i = 0; i < 25 && sim.Current.Arousal > 86f; i++)
                {
                    sim.Tick(0.1f, pauseInput);
                }
            }

            Assert.That(sim.Current.ArousalState, Is.Not.EqualTo(ArousalState.Climax));
            Assert.That(sim.Current.EdgeCount, Is.GreaterThanOrEqualTo(2), "Manual edging without EdgeLock should increment EdgeCount.");
            Assert.That(sim.Current.EdgeTension, Is.GreaterThanOrEqualTo(_config.BeggingEdgeThreshold), "Manual edging without EdgeLock should build EdgeTension to begging threshold.");
            Assert.That(sim.Current.IsBegging, Is.True, "Manual edging without EdgeLock should trigger begging.");
            Assert.That(beggingPulses, Is.GreaterThanOrEqualTo(1));

            // Pushing past 100 without EdgeLock still naturally enters Climax
            for (int i = 0; i < 30 && sim.Current.ArousalState != ArousalState.Climax; i++)
            {
                sim.Tick(0.1f, stimInput);
            }
            Assert.That(sim.Current.ArousalState, Is.EqualTo(ArousalState.Climax));
        }
    }
}
