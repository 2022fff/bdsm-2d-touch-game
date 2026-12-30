using BDSMGame.Core.Physics;
using NUnit.Framework;
using UnityEngine;

namespace BDSMGame.Tests.EditMode
{
    public class MaskPhysicsSimulationTests
    {
        [Test]
        public void SoftMaskMeshSim_HangsLimpUnderGravityBeforeDonning_AndFitsTautOnHead()
        {
            var sim = new SoftMaskMeshSim(width: 1.1f, height: 1.25f, cols: 5, rows: 5);
            Assert.That(sim.Cols, Is.EqualTo(5));
            Assert.That(sim.Rows, Is.EqualTo(5));
            Assert.That(sim.NodeCount, Is.EqualTo(25));

            var trayGrabPos = new Vector2(-2.5f, 1.2f);
            var headCenter = new Vector2(0f, 1.5f);
            var headRadii = new Vector2(0.55f, 0.7f);

            sim.ResetAt(trayGrabPos);

            for (int i = 0; i < 60; i++)
            {
                sim.Step(1f / 60f, trayGrabPos, isGrabbingTop: true, fitProgress01: 0f, headCenter, headRadii, rollFromBottom: false);
            }

            Assert.That(sim.HasAnyNaN(), Is.False);
            Assert.That(sim.DroopAmount, Is.GreaterThan(0.25f));

            // Bottom row (row 0, indices 0..4) must sag clearly below the grab anchor.
            float bottomAvgY = 0f;
            for (int c = 0; c < sim.Cols; c++)
            {
                bottomAvgY += sim.Positions[c].y;
            }
            bottomAvgY /= sim.Cols;
            Assert.That(bottomAvgY, Is.LessThan(trayGrabPos.y - 0.8f));

            // Pull mask onto head (fitProgress = 1).
            var crownGrabPos = new Vector2(headCenter.x, headCenter.y + headRadii.y);
            for (int i = 0; i < 60; i++)
            {
                sim.Step(1f / 60f, crownGrabPos, isGrabbingTop: true, fitProgress01: 1f, headCenter, headRadii, rollFromBottom: false);
            }

            Assert.That(sim.HasAnyNaN(), Is.False);
            Assert.That(sim.DroopAmount, Is.LessThan(0.1f));

            for (int i = 0; i < sim.NodeCount; i++)
            {
                Vector2 rel = sim.Positions[i] - headCenter;
                float normalizedRadius = Mathf.Sqrt(
                    (rel.x * rel.x) / (headRadii.x * headRadii.x) +
                    (rel.y * rel.y) / (headRadii.y * headRadii.y));
                Assert.That(normalizedRadius, Is.LessThanOrEqualTo(1.12f));
            }
        }

        [Test]
        public void SoftMaskMeshSim_RigidKigurumi_DoesNotDroopLimp()
        {
            const float expectedWidth = 1.2f;
            const float expectedHeight = 1.35f;
            var sim = new SoftMaskMeshSim(width: expectedWidth, height: expectedHeight, cols: 5, rows: 5)
            {
                IsRigid = true
            };

            var grabPos = new Vector2(-1.5f, 1.0f);
            var headCenter = new Vector2(0f, 1.5f);
            var headRadii = new Vector2(0.55f, 0.7f);

            sim.ResetAt(grabPos);
            for (int i = 0; i < 60; i++)
            {
                sim.Step(1f / 60f, grabPos, isGrabbingTop: true, fitProgress01: 0f, headCenter, headRadii, rollFromBottom: false);
            }

            Assert.That(sim.HasAnyNaN(), Is.False);
            Assert.That(sim.DroopAmount, Is.EqualTo(0f));

            // Rigid shell preserves full width and height between opposite corners.
            Vector2 bottomLeft = sim.Positions[0];
            Vector2 bottomRight = sim.Positions[sim.Cols - 1];
            Vector2 topLeft = sim.Positions[(sim.Rows - 1) * sim.Cols];
            Assert.That(Vector2.Distance(bottomLeft, bottomRight), Is.EqualTo(expectedWidth).Within(0.01f));
            Assert.That(Vector2.Distance(bottomLeft, topLeft), Is.EqualTo(expectedHeight).Within(0.01f));
        }

        [Test]
        public void SoftMaskMeshSim_SupportsTopDownAndRimRollOverDonning()
        {
            var headCenter = new Vector2(0f, 1.5f);
            var headRadii = new Vector2(0.55f, 0.7f);
            var startPos = new Vector2(-1.8f, 1.5f);

            var topDown = new SoftMaskMeshSim();
            var rimRoll = new SoftMaskMeshSim();
            topDown.ResetAt(startPos);
            rimRoll.ResetAt(startPos);

            for (int i = 0; i < 20; i++)
            {
                topDown.Step(1f / 60f, startPos, isGrabbingTop: true, fitProgress01: 0.45f, headCenter, headRadii, rollFromBottom: false);
                rimRoll.Step(1f / 60f, startPos, isGrabbingTop: false, fitProgress01: 0.45f, headCenter, headRadii, rollFromBottom: true);
            }

            Assert.That(topDown.HasAnyNaN(), Is.False);
            Assert.That(rimRoll.HasAnyNaN(), Is.False);

            // In top-down mode, top center node is closer to head crown than bottom center is to chin.
            int topCenterIdx = (topDown.Rows - 1) * topDown.Cols + (topDown.Cols / 2);
            int botCenterIdx = topDown.Cols / 2;
            var crownTarget = new Vector2(headCenter.x, headCenter.y + headRadii.y);
            var chinTarget = new Vector2(headCenter.x, headCenter.y - headRadii.y);

            float topCrownDist = Vector2.Distance(topDown.Positions[topCenterIdx], crownTarget);
            float topChinDist = Vector2.Distance(topDown.Positions[botCenterIdx], chinTarget);
            Assert.That(topCrownDist, Is.LessThan(topChinDist));

            // In rim roll-over mode, bottom rim is closer to chin target than top crown is to crown target.
            float rimChinDist = Vector2.Distance(rimRoll.Positions[botCenterIdx], chinTarget);
            float rimCrownDist = Vector2.Distance(rimRoll.Positions[topCenterIdx], crownTarget);
            Assert.That(rimChinDist, Is.LessThan(rimCrownDist));
        }

        [Test]
        public void HangingAttachmentChainSim_DanglesBelowAnchor_SwingsWithCarryMotion_AndGuidesIntoEntryTarget()
        {
            var chain = new HangingAttachmentChainSim(HangingAttachmentKind.NasalTube, segments: 6);
            Assert.That(chain.Nodes.Length, Is.EqualTo(7));
            Assert.That(chain.Kind, Is.EqualTo(HangingAttachmentKind.NasalTube));

            var anchor = new Vector2(0f, 2.0f);
            chain.ResetAtAnchor(anchor);

            // Let settle at rest under gravity.
            for (int i = 0; i < 30; i++)
            {
                chain.Step(1f / 60f, anchor, insertionBlend01: 0f, anchor, anchor);
            }

            Assert.That(chain.Nodes[chain.Nodes.Length - 1].y, Is.LessThan(anchor.y - 0.5f));
            Assert.That(Mathf.Abs(chain.SwingAngleDeg), Is.LessThan(2f));

            // Move anchor laterally to induce pendulum swing.
            for (int i = 0; i < 20; i++)
            {
                anchor.x += 0.08f;
                chain.Step(1f / 60f, anchor, insertionBlend01: 0f, anchor, anchor);
            }

            Assert.That(Mathf.Abs(chain.SwingAngleDeg), Is.GreaterThan(5f));
            Assert.That(chain.HasAnyNaN(), Is.False);

            // Guide into nostril -> deep nasal target.
            var entryPoint = new Vector2(anchor.x, anchor.y - 0.35f);
            var deepTarget = new Vector2(anchor.x + 0.05f, anchor.y - 0.72f);
            for (int i = 0; i < 45; i++)
            {
                chain.Step(1f / 60f, anchor, insertionBlend01: 1f, entryPoint, deepTarget);
            }

            Assert.That(chain.InsertionGuideBlend, Is.EqualTo(1f).Within(0.001f));
            Assert.That(Vector2.Distance(chain.Nodes[chain.Nodes.Length - 1], deepTarget), Is.LessThanOrEqualTo(0.08f));
            Assert.That(chain.HasAnyNaN(), Is.False);
        }

        [Test]
        public void HangingAttachmentChainSim_DifferentiatesNasalTubeMouthpieceAndInnerDildoLengths()
        {
            float MeasureHangingLength(HangingAttachmentKind kind)
            {
                var chain = new HangingAttachmentChainSim(kind, segments: 6);
                var anchor = new Vector2(0f, 3.0f);
                chain.ResetAtAnchor(anchor);
                for (int i = 0; i < 40; i++)
                {
                    chain.Step(1f / 60f, anchor, 0f, anchor, anchor);
                }

                float total = 0f;
                for (int i = 1; i < chain.Nodes.Length; i++)
                {
                    total += Vector2.Distance(chain.Nodes[i - 1], chain.Nodes[i]);
                }
                return total;
            }

            float nasalLen = MeasureHangingLength(HangingAttachmentKind.NasalTube);
            float mouthpieceLen = MeasureHangingLength(HangingAttachmentKind.Mouthpiece);
            float dildoLen = MeasureHangingLength(HangingAttachmentKind.InnerDildo);

            Assert.That(nasalLen, Is.GreaterThan(dildoLen));
            Assert.That(dildoLen, Is.GreaterThan(mouthpieceLen));
            Assert.That(nasalLen, Is.EqualTo(0.95f).Within(0.12f));
            Assert.That(dildoLen, Is.EqualTo(0.68f).Within(0.10f));
            Assert.That(mouthpieceLen, Is.EqualTo(0.38f).Within(0.08f));
        }

        [Test]
        public void PhysicsSims_HandleZeroNegativeAndNaNDeltaTimeWithoutNaN()
        {
            var mask = new SoftMaskMeshSim();
            var chain = new HangingAttachmentChainSim(HangingAttachmentKind.InnerDildo);

            var anchor = new Vector2(0.2f, 1.8f);
            var head = new Vector2(0f, 1.5f);
            var radii = new Vector2(0.55f, 0.7f);

            mask.ResetAt(anchor);
            chain.ResetAtAnchor(anchor);

            float[] badDts = { 0f, -0.016f, float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            for (int i = 0; i < badDts.Length; i++)
            {
                mask.Step(badDts[i], anchor, true, 0.3f, head, radii, false);
                chain.Step(badDts[i], anchor, 0.5f, anchor, head);
                Assert.That(mask.HasAnyNaN(), Is.False);
                Assert.That(chain.HasAnyNaN(), Is.False);
            }

            // Very large dt should substep safely without exploding or NaN.
            mask.Step(0.5f, anchor, true, 0f, head, radii, false);
            chain.Step(0.5f, anchor + Vector2.right * 0.5f, 0f, anchor, head);
            Assert.That(mask.HasAnyNaN(), Is.False);
            Assert.That(chain.HasAnyNaN(), Is.False);
        }
    }
}
