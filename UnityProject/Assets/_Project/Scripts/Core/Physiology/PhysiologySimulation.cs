using System;
using UnityEngine;

namespace BDSMGame.Core.Physiology
{
    public sealed class PhysiologySimulation
    {
        private const float BeggingPulseIntervalSeconds = 3.0f;

        private readonly PhysiologyConfig _config;
        private readonly GagReflexScheduler _gagScheduler;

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
        private float _edgePauseGraceRemaining;
        private bool _isBegging;
        private bool _wasBegging;
        private float _beggingPulseTimer;
        private bool _gagTriggeredThisStep;

        public event Action<float> OnBeggingPulse;
        public event Action<float> OnGagReflex;
        public event Action OnBecameUnconscious;
        public event Action OnRecoveredConsciousness;
        public event Action<float> OnClimaxStarted;

        public PhysiologySnapshot Current { get; private set; }

        public PhysiologySimulation(PhysiologyConfig config, Func<float> nextRandom01 = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _gagScheduler = new GagReflexScheduler(_config, nextRandom01);
            Current = BuildSnapshot();
        }

        public PhysiologySnapshot Tick(float dt, in PhysiologyInput input)
        {
            if (!(dt > 0f) || float.IsInfinity(dt))
            {
                return Current;
            }

            _gagTriggeredThisStep = false;
            float rawStim = Mathf.Max(0f, input.RawStimulation);
            float exertion = Mathf.Clamp(input.VoluntaryExertion, 0f, 100f);
            _airflowCapacity = Mathf.Clamp01(input.AirflowCapacity);
            _lastSensitivityMultiplier = Mathf.Max(0f, input.SensitivityMultiplier);
            _lastEdgeLockEnabled = input.EdgeLockEnabled;

            var prevArousalState = _arousalState;
            var prevConsciousnessState = _consciousnessState;

            float effectiveSensitivity = ComputeEffectiveSensitivity(_lastSensitivityMultiplier);
            UpdateArousalAndState(dt, rawStim, effectiveSensitivity, input.EdgeLockEnabled);
            bool preBegging = ShouldBeg();
            UpdateBreathingAndOxygen(dt, rawStim, exertion, preBegging);
            UpdateConsciousness(input.ReviveRequested);

            float? gagIntensity = StepGagReflex(dt, input.HasMaskInteriorTrigger);
            bool fireBeggingPulse = UpdateBegging(dt);

            Current = BuildSnapshot();

            if (prevArousalState != ArousalState.Climax && _arousalState == ArousalState.Climax)
            {
                OnClimaxStarted?.Invoke(_climaxIntensity);
            }
            if (prevConsciousnessState != ConsciousnessState.Unconscious && _consciousnessState == ConsciousnessState.Unconscious)
            {
                OnBecameUnconscious?.Invoke();
            }
            else if (prevConsciousnessState == ConsciousnessState.Unconscious && _consciousnessState != ConsciousnessState.Unconscious)
            {
                OnRecoveredConsciousness?.Invoke();
            }
            if (fireBeggingPulse)
            {
                OnBeggingPulse?.Invoke(_edgeTension / 100f);
            }
            if (gagIntensity.HasValue)
            {
                OnGagReflex?.Invoke(gagIntensity.Value);
            }

            return Current;
        }

        public void ApplyInstantStimulus(float amount, float startleBreathSpike)
        {
            float stim = Mathf.Max(0f, amount);
            float spike = Mathf.Max(0f, startleBreathSpike);
            var prevArousalState = _arousalState;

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
                    if (_arousalState != ArousalState.EdgeZone)
                    {
                        _edgeCount++;
                    }
                    _arousalState = ArousalState.EdgeZone;
                }
                else if (_arousal > 0f && _arousalState == ArousalState.Calm)
                {
                    _arousalState = ArousalState.Stimulated;
                }
            }

            _gagTriggeredThisStep = false;
            Current = BuildSnapshot();
            if (prevArousalState != ArousalState.Climax && _arousalState == ArousalState.Climax)
            {
                OnClimaxStarted?.Invoke(_climaxIntensity);
            }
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

            if (!edgeLockEnabled && _arousal >= 100f)
            {
                EnterClimax();
                return;
            }

            if (_arousal >= _config.EdgeZoneMin)
            {
                if (edgeLockEnabled)
                {
                    _arousal = Mathf.Clamp(_arousal, _config.EdgeZoneMin, _config.EdgeZoneMax);
                }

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
                    _edgePauseGraceRemaining = 1.5f;
                }
                else if (_edgePauseGraceRemaining > 0f)
                {
                    float graceDt = Mathf.Min(dt, _edgePauseGraceRemaining);
                    _edgePauseGraceRemaining -= graceDt;
                    float edgePauseHoldBonus = _config.EdgeTensionGainRate * 0.85f * graceDt;
                    _edgeTension = Mathf.Min(100f, _edgeTension + edgePauseHoldBonus);
                }

                _arousalState = ArousalState.EdgeZone;
                return;
            }

            _wasStimulatingInEdge = false;
            _edgePauseGraceRemaining = 0f;
            _edgeTension = Mathf.Max(0f, _edgeTension - _config.EdgeTensionDecayRate * dt);

            if (_arousal > 10f || rawStim > 0f)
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
            _edgePauseGraceRemaining = 0f;
        }

        private void UpdateBreathingAndOxygen(float dt, float rawStim, float exertion, bool isBegging)
        {
            float blend = 1f - Mathf.Exp(-Mathf.Max(0f, _config.BreathingApproachSpeed) * dt);

            if (_consciousnessState == ConsciousnessState.Unconscious)
            {
                // Unconscious freeze: phase halts, breathing decays to 0, oxygen uses resting demand only.
                _breathingIntensity = Mathf.Clamp(Mathf.Lerp(_breathingIntensity, 0f, blend), 0f, 100f);

                float supplyUnconscious = _airflowCapacity * _config.MaxOxygenSupply;
                float balanceUnconscious = supplyUnconscious - _config.BaseOxygenDemand;
                ApplyOxygenBalance(dt, balanceUnconscious);
                return;
            }

            float arousalDrive = (_arousal / 100f) * 45f;
            float edgeDrive = (_edgeTension / 100f) * 10f;
            float stimDrive = Mathf.Min(18f, rawStim * 0.6f);
            float exertionDrive = (exertion / 100f) * 18f;
            float climaxDrive = _arousalState == ArousalState.Climax ? 15f : 0f;
            float beggingDrive = isBegging ? 6f : 0f;
            float struggleDrive = _consciousnessState == ConsciousnessState.Struggling ? 22f : 0f;

            // Cap non-struggle drive at 78% so open airflow (1.0) remains oxygen-positive; struggle adds escalation load.
            float baseTarget = Mathf.Min(78f, arousalDrive + edgeDrive + stimDrive + exertionDrive + climaxDrive + beggingDrive);
            float targetBreathing = Mathf.Min(100f, baseTarget + struggleDrive);
            _breathingIntensity = Mathf.Clamp(Mathf.Lerp(_breathingIntensity, targetBreathing, blend), 0f, 100f);

            float breathHz = Mathf.Lerp(_config.BaseBreathHz, _config.MaxBreathHz, _breathingIntensity / 100f);
            _breathingPhaseRad = Mathf.Repeat(_breathingPhaseRad + 2f * Mathf.PI * breathHz * dt, 2f * Mathf.PI);

            float supply = _airflowCapacity * _config.MaxOxygenSupply;
            float demand = _config.BaseOxygenDemand + (_breathingIntensity / 100f) * _config.MaxBreathingOxygenDemand;
            ApplyOxygenBalance(dt, supply - demand);
        }

        private void ApplyOxygenBalance(float dt, float balance)
        {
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
            bool wasUnconscious = _consciousnessState == ConsciousnessState.Unconscious;
            if (wasUnconscious && reviveRequested)
            {
                _asphyxiation = Mathf.Min(_asphyxiation, 35f);
            }

            if (_asphyxiation >= _config.UnconsciousThreshold)
            {
                _consciousnessState = ConsciousnessState.Unconscious;
                return;
            }

            if (wasUnconscious && _asphyxiation > _config.RecoveryConsciousThreshold)
            {
                return;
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

            if (wasUnconscious)
            {
                // Keep recovery gasp <= 75% so open airflow stays oxygen-positive without instant relapse.
                _breathingIntensity = Mathf.Clamp(Mathf.Max(_breathingIntensity + 40f, 55f), 0f, 75f);
            }
        }

        private bool ShouldBeg()
        {
            return _consciousnessState != ConsciousnessState.Unconscious
                && _arousalState != ArousalState.Climax
                && _edgeTension >= _config.BeggingEdgeThreshold
                && (_arousalState == ArousalState.EdgeZone || _arousal >= 65f);
        }

        private bool UpdateBegging(float dt)
        {
            _isBegging = ShouldBeg();
            bool firePulse = false;

            if (_isBegging)
            {
                if (!_wasBegging)
                {
                    _beggingPulseTimer = BeggingPulseIntervalSeconds;
                    firePulse = true;
                }
                else
                {
                    _beggingPulseTimer -= dt;
                    if (_beggingPulseTimer <= 0f)
                    {
                        _beggingPulseTimer += BeggingPulseIntervalSeconds;
                        if (_beggingPulseTimer <= 0f)
                        {
                            _beggingPulseTimer = BeggingPulseIntervalSeconds;
                        }
                        firePulse = true;
                    }
                }
            }
            else
            {
                _beggingPulseTimer = 0f;
            }

            _wasBegging = _isBegging;
            return firePulse;
        }

        private float? StepGagReflex(float dt, bool interiorInstalled)
        {
            if (_consciousnessState == ConsciousnessState.Unconscious ||
                !_gagScheduler.Step(dt, _breathingIntensity, interiorInstalled, isUnconscious: false))
            {
                return null;
            }

            _gagTriggeredThisStep = true;
            _breathingIntensity = Mathf.Clamp(_breathingIntensity + 5f, 0f, 100f);
            if (_airflowCapacity < 0.8f)
            {
                _asphyxiation = Mathf.Min(100f, _asphyxiation + 1.5f);
                if (_asphyxiation >= _config.UnconsciousThreshold)
                {
                    _consciousnessState = ConsciousnessState.Unconscious;
                }
            }

            return Mathf.Lerp(0.3f, 1.0f, Mathf.Clamp01(_breathingIntensity / 100f));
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
                isBegging: _isBegging,
                _breathingPhaseRad,
                gagTriggeredThisStep: _gagTriggeredThisStep);
        }
    }
}
