using NUnit.Framework;
using UnityEngine;

namespace Unstrung.Tests
{
    public class LimbMathTests
    {
        const float Tolerance = 1e-4f;

        [Test]
        public void MirrorFlipsOnlyX()
        {
            Assert.AreEqual(new Vector3(-0.4f, 1f, 0.2f), LimbMath.Mirror(new Vector3(0.4f, 1f, 0.2f)));
            Assert.AreEqual(new Vector3(0.4f, 1f, 0.2f), LimbMath.Side(new Vector3(0.4f, 1f, 0.2f), LimbRig.Right));
            Assert.AreEqual(new Vector3(-0.4f, 1f, 0.2f), LimbMath.Side(new Vector3(0.4f, 1f, 0.2f), LimbRig.Left));
        }

        [Test]
        public void StepArcIsZeroAtEndsAndOneInTheMiddle()
        {
            Assert.AreEqual(0f, LimbMath.StepArc(0f), Tolerance);
            Assert.AreEqual(1f, LimbMath.StepArc(0.5f), Tolerance);
            Assert.AreEqual(0f, LimbMath.StepArc(1f), Tolerance);
            Assert.AreEqual(0f, LimbMath.StepArc(2f), Tolerance, "clamped past the end");
        }

        [Test]
        public void StepPointStartsAndEndsOnTheGroundAndLiftsInBetween()
        {
            var from = new Vector3(0f, 0f, 0f);
            var to = new Vector3(0f, 0f, 1f);
            Assert.That(Vector3.Distance(from, LimbMath.StepPoint(from, to, 0f, 0.2f, Vector3.up)), Is.LessThan(Tolerance));
            Assert.That(Vector3.Distance(to, LimbMath.StepPoint(from, to, 1f, 0.2f, Vector3.up)), Is.LessThan(Tolerance));
            Vector3 middle = LimbMath.StepPoint(from, to, 0.5f, 0.2f, Vector3.up);
            Assert.AreEqual(0.2f, middle.y, Tolerance);
            Assert.AreEqual(0.5f, middle.z, Tolerance);
        }

        [Test]
        public void FlatDistanceIgnoresHeight()
        {
            Assert.AreEqual(1f, LimbMath.FlatDistance(new Vector3(0f, 5f, 0f), new Vector3(1f, 0f, 0f), Vector3.up), Tolerance);
            Assert.IsFalse(LimbMath.NeedsStep(Vector3.zero, new Vector3(0f, 3f, 0.1f), Vector3.up, 0.25f), "a step down isn't a step away");
            Assert.IsTrue(LimbMath.NeedsStep(Vector3.zero, new Vector3(0f, 0f, 0.3f), Vector3.up, 0.25f));
        }

        [Test]
        public void OnlyOneOfAPairStepsAtATime()
        {
            Assert.AreEqual(0, LimbMath.ChooseStepper(0.1f, 0.1f, 0.25f, false, false), "neither far enough");
            Assert.AreEqual(1, LimbMath.ChooseStepper(0.1f, 0.3f, 0.25f, false, false));
            Assert.AreEqual(-1, LimbMath.ChooseStepper(0.4f, 0.3f, 0.25f, false, false), "the furthest goes first");
            Assert.AreEqual(0, LimbMath.ChooseStepper(0.4f, 0.3f, 0.25f, false, true), "the other is still in the air");
            Assert.AreEqual(0, LimbMath.ChooseStepper(0.4f, 0.3f, 0.25f, true, false));
        }

        [Test]
        public void LeadIsTheGroundCoveredInAStepFlattened()
        {
            Vector3 lead = LimbMath.Lead(new Vector3(0f, -10f, 4f), 0.25f, Vector3.up);
            Assert.AreEqual(0f, lead.y, Tolerance, "falling doesn't push feet down");
            Assert.AreEqual(1f, lead.z, Tolerance);
        }

        [Test]
        public void LeadIsScaledAndCapped()
        {
            Vector3 lead = LimbMath.LeadClamped(new Vector3(0f, 0f, 4f), 0.25f, Vector3.up, 0.5f, 0.25f);
            Assert.AreEqual(0.25f, lead.magnitude, Tolerance, "4 m/s for a quarter second, halved, capped at 0.25");
            Assert.AreEqual(0.1f, LimbMath.LeadClamped(new Vector3(0.8f, 0f, 0f), 0.25f, Vector3.up, 0.5f, 0.25f).x, Tolerance);
        }

        [Test]
        public void AirborneFeetTuckUnderTheBodyWithNoLead()
        {
            var rest = new Vector3(0.15f, 0f, 0.1f);
            Vector3 tucked = LimbMath.Tucked(rest, 0.5f, 0.08f);
            Assert.AreEqual(0.075f, tucked.x, Tolerance);
            Assert.AreEqual(0.05f, tucked.z, Tolerance);
            Assert.AreEqual(0.08f, tucked.y, Tolerance, "lifted a little");
            Assert.AreEqual(Vector3.zero, LimbMath.Tucked(new Vector3(0.15f, 0f, 0.1f), 1f, 0f), "fully tucked = under the centre");
            Assert.That(LimbMath.Tucked(rest, 0.5f, 0f).magnitude, Is.LessThan(rest.magnitude), "never further out than standing");
        }

        [Test]
        public void BobDipsOncePerCycleAndSwaysOverTwo()
        {
            Assert.That(LimbMath.Bob(0f, 0.03f, 0.01f).magnitude, Is.LessThan(Tolerance), "starts from rest");
            Assert.AreEqual(-0.03f, LimbMath.Bob(0.5f, 0.03f, 0.01f).y, Tolerance, "one dip in the first cycle");
            Assert.AreEqual(0f, LimbMath.Bob(1f, 0.03f, 0.01f).y, Tolerance, "back up between dips");
            Assert.AreEqual(-0.03f, LimbMath.Bob(1.5f, 0.03f, 0.01f).y, Tolerance, "one dip in the second");
            Assert.AreEqual(0.01f, LimbMath.Bob(0.5f, 0.03f, 0.01f).x, Tolerance, "sways one way over the first dip...");
            Assert.AreEqual(-0.01f, LimbMath.Bob(1.5f, 0.03f, 0.01f).x, Tolerance, "...and back over the second");
            Assert.AreEqual(Vector3.zero, LimbMath.Bob(0.3f, 0f, 0f), "0 amplitude = off");
            for (float p = 0f; p < 2f; p += 0.05f)
                Assert.That(LimbMath.Bob(p, 0.03f, 0.01f).y, Is.LessThanOrEqualTo(Tolerance), "never rises above rest");
        }

        [Test]
        public void BobIsSmoothEverywhereIncludingTheWrap()
        {
            // No jumps and no cusps: the slope just before a point matches the slope just after it.
            const float h = 0.001f;
            foreach (float p in new[] { 0f, 0.25f, 0.5f, 1f, 1.5f, 2f })
            {
                Vector3 before = (LimbMath.Bob(p, 0.03f, 0.01f) - LimbMath.Bob(p - h, 0.03f, 0.01f)) / h;
                Vector3 after = (LimbMath.Bob(p + h, 0.03f, 0.01f) - LimbMath.Bob(p, 0.03f, 0.01f)) / h;
                Assert.That((before - after).magnitude, Is.LessThan(0.01f), $"slope continuous at {p}");
            }
            Assert.That((LimbMath.Bob(1.999f, 0.03f, 0.01f) - LimbMath.Bob(0.001f, 0.03f, 0.01f)).magnitude, Is.LessThan(0.001f),
                "the wrap from 2 back to 0 is seamless");
        }

        [Test]
        public void BobPhaseAdvancesOneDipPerCycleLengthAndWrapsAtTwo()
        {
            Assert.AreEqual(1f, LimbMath.AdvanceBobPhase(0f, 1.4f, 1.4f, 1f), Tolerance, "1.4 m walked = one dip");
            Assert.AreEqual(0.5f, LimbMath.AdvanceBobPhase(1.9f, 1f, 1f, 0.6f), Tolerance, "wraps at 2");
            Assert.AreEqual(0.7f, LimbMath.AdvanceBobPhase(0.7f, 0f, 1.4f, 1f), Tolerance, "standing still holds it");
            Assert.AreEqual(0.7f, LimbMath.AdvanceBobPhase(0.7f, -3f, 1.4f, 1f), Tolerance, "never runs backwards");
        }

        [Test]
        public void BobStrengthFollowsSpeedUpToABoostAndStopsInTheAir()
        {
            Assert.AreEqual(0f, LimbMath.BobStrength(0f, 2.4f, 1.5f, false), Tolerance);
            Assert.AreEqual(0.5f, LimbMath.BobStrength(1.2f, 2.4f, 1.5f, false), Tolerance);
            Assert.AreEqual(1.5f, LimbMath.BobStrength(9f, 2.4f, 1.5f, false), Tolerance, "sprinting is capped");
            Assert.That(LimbMath.BobStrength(3.9f, 2.4f, 1.5f, false), Is.GreaterThan(LimbMath.BobStrength(2.4f, 2.4f, 1.5f, false)));
            Assert.AreEqual(0f, LimbMath.BobStrength(3f, 2.4f, 1.5f, true), Tolerance, "none in the air");
        }

        [Test]
        public void PoseLerpBlendsTheBob()
        {
            PoseData a = PoseData.Standing, b = PoseData.Standing;
            a.viewBob = 0f; b.viewBob = 0.02f; a.viewSway = 0f; b.viewSway = 0.01f;
            Assert.AreEqual(0.01f, PoseData.Lerp(a, b, 0.5f).viewBob, Tolerance);
            Assert.AreEqual(0.005f, PoseData.Lerp(a, b, 0.5f).viewSway, Tolerance);
        }

        [Test]
        public void PhaseAdvancesWithDistanceAndWraps()
        {
            // 4 step distances = one cycle.
            Assert.AreEqual(0.25f, LimbMath.StepPhase(1, 1f), Tolerance, "right lands");
            Assert.AreEqual(0.75f, LimbMath.StepPhase(1, 0f), Tolerance, "and lifts as the left lands");
            Assert.AreEqual(0.1f, LimbMath.FollowPhase(0.9f, 0.1f, 0.5f), Tolerance);
            Assert.AreEqual(0.3f, LimbMath.FollowPhase(0.3f, 0.2f, 1f), Tolerance, "never back");
        }

        [Test]
        public void StrideIsClampedSpeedOverFullSpeed()
        {
            Assert.AreEqual(0f, LimbMath.Stride(0f, 4f), Tolerance);
            Assert.AreEqual(0.5f, LimbMath.Stride(2f, 4f), Tolerance);
            Assert.AreEqual(1f, LimbMath.Stride(9f, 4f), Tolerance);
        }

        [Test]
        public void PitchAndYawOfLocalDirections()
        {
            Assert.AreEqual(0f, LimbMath.PitchOf(Vector3.forward), Tolerance);
            Assert.AreEqual(45f, LimbMath.PitchOf(new Vector3(0f, -1f, 1f)), Tolerance, "looking down is positive, like Euler X");
            Assert.AreEqual(-90f, LimbMath.PitchOf(Vector3.up), Tolerance);
            Assert.AreEqual(90f, LimbMath.YawOf(Vector3.right), Tolerance);
            Assert.AreEqual(-90f, LimbMath.YawOf(Vector3.left), Tolerance);
            Assert.AreEqual(0f, LimbMath.YawOf(Vector3.up), Tolerance, "straight up has no yaw");
        }

        [Test]
        public void ClampReachShortensOnlyWhatIsTooFar()
        {
            Assert.AreEqual(new Vector3(0f, 0f, 0.5f), LimbMath.ClampReach(Vector3.zero, new Vector3(0f, 0f, 0.5f), 1f));
            Vector3 clamped = LimbMath.ClampReach(Vector3.zero, new Vector3(0f, 0f, 3f), 1f);
            Assert.AreEqual(1f, clamped.z, Tolerance);
        }

        [Test]
        public void EaseIsFrameRateIndependent()
        {
            float once = LimbMath.Ease(10f, 0.1f);
            float twice = 1f - (1f - LimbMath.Ease(10f, 0.05f)) * (1f - LimbMath.Ease(10f, 0.05f));
            Assert.AreEqual(once, twice, Tolerance);
            Assert.AreEqual(0f, LimbMath.Ease(10f, 0f), Tolerance);
        }

        [Test]
        public void PoseLerpBlendsEveryFieldAndClamps()
        {
            PoseData stand = PoseData.Standing;
            PoseData low = stand;
            low.bodyHeight = 0.25f;
            low.bodyPitch = 90f;
            low.eye = new Vector3(0f, 0.3f, 0.2f);
            low.handsOnGround = 1f;
            low.bodyScale = new Vector3(1f, 0.5f, 1f);

            PoseData half = PoseData.Lerp(stand, low, 0.5f);
            Assert.AreEqual((stand.bodyHeight + 0.25f) * 0.5f, half.bodyHeight, Tolerance);
            Assert.AreEqual(45f, half.bodyPitch, Tolerance);
            Assert.AreEqual(0.5f, half.handsOnGround, Tolerance);
            Assert.AreEqual(0.75f, half.bodyScale.y, Tolerance);
            Assert.AreEqual((stand.eye.y + 0.3f) * 0.5f, half.eye.y, Tolerance);

            Assert.AreEqual(0.25f, PoseData.Lerp(stand, low, 5f).bodyHeight, Tolerance);
            Assert.AreEqual(stand.bodyHeight, PoseData.Lerp(stand, low, -1f).bodyHeight, Tolerance);
        }
    }
}
