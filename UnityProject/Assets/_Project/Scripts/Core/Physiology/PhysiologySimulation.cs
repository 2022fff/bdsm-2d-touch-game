using System;
using UnityEngine;

namespace BDSMGame.Core.Physiology
{
    public sealed class PhysiologySimulation
    {
        private readonly PhysiologyConfig _config;

        private float _arousal;
        private float _edgeTension;
        private int _edgeCount;
        private float _breathingIntensity;
        private float _airflowCapacity = 1f;
        private float _asphyxiation;
        private float _lastSensitivityMultiplier = 1f;
        private float _climaxTotalDuration;
        private float _climaxRemainingSeconds;
        private float _climaxIntensity;
        private float _afterglowRemainingSeconds;
        private float _breathingPhaseRad;
        private ArousalState _arousalState = ArousalState.Calm;
        private ConsciousnessState _consciousnessState = ConsciousnessState.Normal;
        private bool _lastEdgeLockEnabled;
        private bool _wasStimulatingInEdge;

        public PhysiologySnapshot Current { get; private set; }

        public PhysiologySimulation(PhysiologyConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            Current = BuildSnapshot();
        }

        public PhysiologySnapshot Tick(float dt, in PhysiologyInput input)
        {
            if (!(dt > 0f) || float.IsInfinity(dt))
            {
                return Current;
            }

            float rawStim = Mathf.Max(0f, input.RawStimulation);
            float exertion = Mathf.Clamp(input.VoluntaryExertion, 0f, 100f);
            _airflowCapacity = Mathf.Clamp01(input.AirflowCapacity);
            _lastSensitivityMultiplier = Mathf.Max(0f, input.SensitivityMultiplier);
            _lastEdgeLockEnabled = input.EdgeLockEnabled;

            float effectiveSensitivity = ComputeEffectiveSensitivity(_lastSensitivityMultiplier);
            UpdateArousalAndState(dt, rawStim, effectiveSensitivity, input.EdgeLockEnabled);
            UpdateBreathingAndOxygen(dt, rawStim, exertion);
            UpdateConsciousness(input.ReviveRequested);

            Current = BuildSnapshot();
            return Current;
        }

        public void ApplyInstantStimulus(float amount, float startleBreathSpike)
        {
            float stim = Mathf.Max(0f, amount);
            float spike = Mathf.Max(0f, startleBreathSpike);

            float effectiveSensitivity = ComputeEffectiveSensitivity(_lastSensitivityMultiplier);
            _arousal = Mathf.Clamp(_arousal + stim * effectiveSensitivity, 0f, 100f);
            _breathingIntensity = Mathf.Clamp(_breathingIntensity + spike, 0f, 100f);

            if (_arousalState != ArousalState.Climax)
            {
                if (_lastEdgeLockEnabled && _arousal >= _config.EdgeZoneMin)
                {
                    if (_arousalState != ArousalState.EdgeZone)
                    {
                        _edgeCount++;
                    }
                    _arousal = Mathf.Min(_arousal, _config.EdgeZoneMax);
                    _arousalState = ArousalState.EdgeZone;
                }
                else if (_arousal >= 100f && !_lastEdgeLockEnabled)
                {
                    EnterClimax();
                }
                else if (_arousal >= _config.EdgeZoneMin)
                {
                    _arousalState = ArousalState.EdgeZone;
                }
                else if (_arousal > 0f && _arousalState == ArousalState.Calm)
                {
                    _arousalState = ArousalState.Stimulated;
                }
            }

            Current = BuildSnapshot();
        }

        private void UpdateArousalAndState(float dt, float rawStim, float effectiveSensitivity, bool edgeLockEnabled)
        {
            if (_arousalState == ArousalState.Climax)
            {
                _climaxRemainingSeconds -= dt;
                _arousal = Mathf.MoveTowards(_arousal, 25f, (75f / _climaxTotalDuration) * dt);
                if (_climaxRemainingSeconds <= 0f)
                {
                    _climaxRemainingSeconds = 0f;
                    _climaxIntensity = 0f;
                    _edgeTension = 0f;
                    _arousal = Mathf.Min(_arousal, 25f);
                    _afterglowRemainingSeconds = _config.AfterglowDuration;
                    _arousalState = ArousalState.Afterglow;
                }
                return;
            }

            if (rawStim > 0f)
            {
                _arousal += rawStim * effectiveSensitivity * dt;
            }
            else
            {
                _arousal = Mathf.Max(0f, _arousal - _config.ArousalDecayRate * dt);
            }

            if (_arousalState == ArousalState.Afterglow)
            {
                _afterglowRemainingSeconds -= dt;
                if (_afterglowRemainingSeconds > 0f && _arousal < _config.EdgeZoneMin)
                {
                    _edgeTension = Mathf.Max(0f, _edgeTension - _config.EdgeTensionDecayRate * dt);
                    return;
                }
                _afterglowRemainingSeconds = 0f;
            }

            if (edgeLockEnabled && _arousal >= _config.EdgeZoneMin)
            {
                _arousal = Mathf.Clamp(_arousal, _config.EdgeZoneMin, _config.EdgeZoneMax);
                if (_arousalState != ArousalState.EdgeZone)
                {
                    _edgeCount++;
                    _wasStimulatingInEdge = rawStim > 0f;
                }
                else if (_wasStimulatingInEdge && rawStim <= 0f)
                {
                    _edgeCount++;
                    _wasStimulatingInEdge = false;
                }
                else if (rawStim > 0f)
                {
                    _wasStimulatingInEdge = true;
                }

                if (rawStim > 0f)
                {
                    _edgeTension = Mathf.Min(100f, _edgeTension + _config.EdgeTensionGainRate * dt);
                }
                _arousalState = ArousalState.EdgeZone;
                return;
            }

            _wasStimulatingInEdge = false;

            if (!edgeLockEnabled && _arousal >= 100f)
            {
                EnterClimax();
                return;
            }

            if (_arousal < _config.EdgeZoneMin)
            {
                _edgeTension = Mathf.Max(0f, _edgeTension - _config.EdgeTensionDecayRate * dt);
            }

            if (_arousal >= _config.EdgeZoneMin)
            {
                _arousalState = ArousalState.EdgeZone;
            }
            else if (_arousal > 10f || rawStim > 0f)
            {
                _arousalState = ArousalState.Stimulated;
            }
            else
            {
                _arousalState = ArousalState.Calm;
            }
        }

        private void EnterClimax()
        {
            _climaxTotalDuration = Mathf.Max(0.01f, _config.BaseClimaxDuration + _config.MaxExtraClimaxDuration * (_edgeTension / 100f));
            _climaxRemainingSeconds = _climaxTotalDuration;
            _climaxIntensity = 1f + (_edgeTension / 100f);
            _arousal = 100f;
            _arousalState = ArousalState.Climax;
            _wasStimulatingInEdge = false;
        }

        private void UpdateBreathingAndOxygen(float dt, float rawStim, float exertion)
        {
            float arousalDrive = (_arousal / 100f) * 45f;
            float edgeDrive = (_edgeTension / 100f) * 10f;
            float stimDrive = Mathf.Min(18f, rawStim * 0.6f);
            float exertionDrive = (exertion / 100f) * 18f;
            float climaxDrive = _arousalState == ArousalState.Climax ? 15f : 0f;

            // Cap sustained breathing drive at 78% so unblocked airflow (1.0) remains oxygen-positive.
            float targetBreathing = Mathf.Min(78f, arousalDrive + edgeDrive + stimDrive + exertionDrive + climaxDrive);
            float blend = 1f - Mathf.Exp(-Mathf.Max(0f, _config.BreathingApproachSpeed) * dt);
            _breathingIntensity = Mathf.Clamp(Mathf.Lerp(_breathingIntensity, targetBreathing, blend), 0f, 100f);

            float breathHz = Mathf.Lerp(_config.BaseBreathHz, _config.MaxBreathHz, _breathingIntensity / 100f);
            _breathingPhaseRad = Mathf.Repeat(_breathingPhaseRad + 2f * Mathf.PI * breathHz * dt, 2f * Mathf.PI);

            float supply = _airflowCapacity * _config.MaxOxygenSupply;
            float demand = _config.BaseOxygenDemand + (_breathingIntensity / 100f) * _config.MaxBreathingOxygenDemand;
            float balance = supply - demand;

            if (balance < 0f)
            {
                _asphyxiation = Mathf.Min(100f, _asphyxiation + (-balance) * _config.AsphyxiationRiseRate * dt);
            }
            else
            {
                _asphyxiation = Mathf.Max(0f, _asphyxiation - balance * _config.AsphyxiationRecoveryRate * dt);
            }
        }

        private void UpdateConsciousness(bool reviveRequested)
        {
            if (_asphyxiation >= _config.UnconsciousThreshold)
            {
                _consciousnessState = ConsciousnessState.Unconscious;
                return;
            }

            if (_consciousnessState == ConsciousnessState.Unconscious)
            {
                if (_asphyxiation > _config.RecoveryConsciousThreshold && !reviveRequested)
                {
                    return;
                }
            }

            if (_asphyxiation >= _config.StrugglingThreshold)
            {
                _consciousnessState = ConsciousnessState.Struggling;
            }
            else if (_asphyxiation >= _config.GaspingThreshold)
            {
                _consciousnessState = ConsciousnessState.Gasping;
            }
            else
            {
                _consciousnessState = ConsciousnessState.Normal;
            }
        }

        private float ComputeEffectiveSensitivity(float sensitivityMultiplier)
        {
            float edgeBonus = _config.EdgeTensionSensitivityBonus * (_edgeTension / 100f);

            float mildAsphyxBonus = 0f;
            if (_asphyxiation > 10f && _asphyxiation < 70f)
            {
                float normalizedPeak = 1f - Mathf.Abs(_asphyxiation - 40f) / 30f;
                mildAsphyxBonus = _config.MildAsphyxiationSensitivityBonus * Mathf.Clamp01(normalizedPeak);
            }

            float afterglowBonus = _arousalState == ArousalState.Afterglow ? _config.AfterglowSensitivityBonus : 0f;
            return sensitivityMultiplier * (1f + edgeBonus + mildAsphyxBonus + afterglowBonus);
        }

        private PhysiologySnapshot BuildSnapshot()
        {
            return new PhysiologySnapshot(
                _arousal,
                _edgeTension,
                _edgeCount,
                _breathingIntensity,
                _airflowCapacity,
                _asphyxiation,
                ComputeEffectiveSensitivity(_lastSensitivityMultiplier),
                _climaxRemainingSeconds,
                _climaxIntensity,
                _arousalState,
                _consciousnessState,
                isBegging: false,
                _breathingPhaseRad,
                gagTriggeredThisStep: false);
        }
    }
}
