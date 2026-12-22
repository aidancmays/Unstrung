using NUnit.Framework;
using UnityEngine;

namespace Unstrung.Tests
{
    public class LimbSolverTests
    {
        const float NoFloor = -1000f;

        static LimbPose Solve(Vector3 end, Vector3 pole, float floor = NoFloor, Vector3 last = default) =>
            LimbSolver.Solve(Vector3.zero, end, 0.34f, 0.33f, pole, last, Vector3.right, Vector3.up, floor);

        [Test]
        public void BonesKeepTheirLengthsAndMeetTheEnds()
        {
            foreach (var end in new[] { new Vector3(0.05f, -0.6f, 0.1f), new Vector3(0f, -0.2f, 0.1f), new Vector3(0.1f, -0.4f, -0.4f) })
            {
                var pose = Solve(end, Vector3.forward);
                Assert.That((pose.mid - pose.root).magnitude, Is.EqualTo(0.34f).Within(0.001f));
                Assert.That((pose.end - pose.mid).magnitude, Is.EqualTo(0.33f).Within(0.001f));
                Assert.That(pose.end, Is.EqualTo(end));
                Assert.That(Vector3.Dot(pose.mid, Vector3.forward), Is.GreaterThan(Vector3.Dot(end * 0.5f, Vector3.forward)), "the knee points forward");
                Assert.That(Vector3.Angle(pose.upper * Vector3.forward, pose.mid - pose.root), Is.LessThan(0.1f));
                Assert.That(Vector3.Angle(pose.lower * Vector3.forward, pose.end - pose.mid), Is.LessThan(0.1f));
            }
        }

        [Test]
        public void TooFarStretchesStraight()
        {
            var pose = Solve(new Vector3(0f, -1f, 0f), Vector3.forward);
            Assert.That(pose.stretch, Is.GreaterThan(1f));
            Assert.That(Vector3.Angle(pose.mid - pose.root, pose.end - pose.mid), Is.LessThan(0.1f));
        }

        [Test]
        public void GoingStraightDoesNotJump()
        {
            Vector3 last = default;
            for (float d = 0.6f; d < 0.74f; d += 0.0005f)
            {
                Vector3 mid = Solve(Vector3.down * d, Vector3.forward).mid;
                if (last != default) Assert.That((mid - last).magnitude, Is.LessThan(0.02f), $"at {d}");
                last = mid;
            }
        }

        [Test]
        public void AJointPointingIntoTheFloorSwingsOut()
        {
            // Lying down: the hip just off the ground, the foot close behind it, the knee pole straight down.
            var end = new Vector3(0f, -0.1f, -0.35f);
            Assert.That(Solve(end, Vector3.down).mid.y, Is.LessThan(-0.2f));
            var pose = Solve(end, Vector3.down, -0.06f);
            Assert.That(pose.mid.y, Is.GreaterThanOrEqualTo(-0.061f));
            Assert.That(pose.mid.x, Is.GreaterThan(0.1f), "out to the side");
            Assert.That((pose.mid - pose.root).magnitude, Is.EqualTo(0.34f).Within(0.001f));
        }

        [Test]
        public void ALimbAlongItsPoleKeepsLastFramesBend()
        {
            var pose = Solve(Vector3.forward * 0.5f, Vector3.forward, NoFloor, Vector3.up);
            Assert.That(Vector3.Angle(pose.bend, Vector3.up), Is.LessThan(1f));
            foreach (var end in new[] { Vector3.zero, Vector3.up * 0.0001f, Vector3.forward * 0.5f })
                Assert.That(float.IsNaN(Solve(end, Vector3.forward).mid.x), Is.False, $"{end}");
        }
    }
}
