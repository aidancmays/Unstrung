using NUnit.Framework;
using UnityEngine;

namespace Unstrung.Tests
{
    public class TreadmillTests
    {
        // Far from anything in an open scene.
        static readonly Vector3 Place = new Vector3(0f, 4000f, 0f);
        const float Dt = 1f / 60f;

        GameObject ground, character;
        LimbRig rig;
        int steps;

        [SetUp]
        public void SetUp()
        {
            ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = Place + Vector3.down * 0.5f;
            ground.transform.localScale = new Vector3(20f, 1f, 20f);
            character = new GameObject("Character");
            character.transform.position = Place;
            rig = character.AddComponent<LimbRig>();
            var so = new UnityEditor.SerializedObject(rig);
            foreach (string part in new[] { "body", "head", "leftHand", "rightHand", "leftFoot", "rightFoot" })
            {
                var t = new GameObject(part).transform;
                t.SetParent(character.transform, false);
                so.FindProperty(part).objectReferenceValue = t;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Physics.SyncTransforms();
            steps = 0;
            rig.Planted += (at, far, paw) => { if (!paw && far > 0.06f) steps++; };
            Run(0.5f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(character);
            Object.DestroyImmediate(ground);
        }

        void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) rig.Advance(Dt);
        }

        [Test]
        public void FeetStepButStayUnderACharacterThatGoesNowhere()
        {
            Assert.AreEqual(0, steps, "standing still");
            rig.Treadmill = Vector3.forward * 2.4f;
            for (int i = 0; i < 180; i++)
            {
                rig.Advance(Dt);
                Assert.That(Mathf.Abs(rig.LeftFoot.position.z), Is.LessThan(1f));
                Assert.That(Mathf.Abs(rig.RightFoot.position.z), Is.LessThan(1f));
            }
            Assert.That(steps, Is.GreaterThan(4));
            Assert.That(rig.Velocity.z, Is.EqualTo(2.4f).Within(0.01f));
            Assert.AreEqual(Place, character.transform.position);
        }

        [Test]
        public void CrawlingAHandReachesAsTheOppositeFootIsDrawnUp()
        {
            var pose = ScriptableObject.CreateInstance<StancePose>();
            try
            {
                var so = new UnityEditor.SerializedObject(pose);
                so.FindProperty("pose.handsOnGround").floatValue = 1f;
                so.FindProperty("pose.footPitch").floatValue = 78f;
                so.FindProperty("pose.stepDistance").floatValue = 0.21f;
                so.FindProperty("pose.hand").vector3Value = new Vector3(0.24f, 0.04f, 0.44f);
                so.FindProperty("pose.foot").vector3Value = new Vector3(0.15f, 0f, -0.8f);
                so.ApplyModifiedPropertiesWithoutUndo();
                rig.Stance = pose;
                Run(2f);
                Assert.That(rig.LeftFoot.forward.y, Is.LessThan(-0.9f), "lying on its toes");
                int hands = 0;
                rig.Planted += (at, far, paw) => { if (paw && far > 0.06f) hands++; };
                rig.Treadmill = Vector3.forward * 0.75f;
                Run(2f);
                hands = steps = 0;
                float together = 0f, apart = 0f;
                Vector3 hand = rig.RightHand.position, left = rig.LeftFoot.position, right = rig.RightFoot.position;
                for (int i = 0; i < 240; i++)
                {
                    rig.Advance(Dt);
                    float reach = Mathf.Max(0f, rig.RightHand.position.z - hand.z);
                    together += reach * Mathf.Max(0f, rig.LeftFoot.position.z - left.z);
                    apart += reach * Mathf.Max(0f, rig.RightFoot.position.z - right.z);
                    hand = rig.RightHand.position;
                    left = rig.LeftFoot.position;
                    right = rig.RightFoot.position;
                }
                Assert.That(together, Is.GreaterThan(apart * 4f));
                Assert.That(hands, Is.EqualTo(steps).Within(1));
                Assert.That(steps, Is.InRange(4, 16));
            }
            finally { Object.DestroyImmediate(pose); }
        }

        [Test]
        public void StandsStillAgainWhenItStops()
        {
            rig.Treadmill = Vector3.forward * 2.4f;
            Run(2f);
            rig.Treadmill = Vector3.zero;
            Run(2f);
            int before = steps;
            Run(1f);
            Assert.AreEqual(before, steps);
            Assert.That(rig.Velocity.magnitude, Is.LessThan(0.01f));
        }

        [TestCase(1f, 0f)]
        [TestCase(-1f, 0f)]
        [TestCase(0.7f, 0.7f)]
        [TestCase(-0.7f, -0.7f)]
        public void SteppingSidewaysTheFeetNeverMeetAndTheArmsHardlySwing(float x, float z)
        {
            float rest = rig.RightFoot.position.x - rig.LeftFoot.position.x;
            rig.Treadmill = new Vector3(x, 0f, z) * 2.4f;
            Run(1f);
            float near = float.MaxValue, back = float.MaxValue, ahead = float.MinValue;
            for (int i = 0; i < 300; i++)
            {
                rig.Advance(Dt);
                Vector3 apart = rig.RightFoot.position - rig.LeftFoot.position;
                if (z == 0f) Assert.That(apart.x, Is.GreaterThan(0f), "the feet never cross");
                apart.y = 0f;
                near = Mathf.Min(near, apart.magnitude);
                back = Mathf.Min(back, rig.RightHand.position.z);
                ahead = Mathf.Max(ahead, rig.RightHand.position.z);
            }
            Assert.That(near, Is.GreaterThan(rest * 0.8f), "nor touch");
            if (z == 0f) Assert.That(ahead - back, Is.LessThan(0.1f), "arms");
        }

        [Test]
        public void TheFeetKeepClearOfEachOtherWhileTheDirectionChanges()
        {
            float rest = rig.RightFoot.position.x - rig.LeftFoot.position.x;
            for (int i = 0; i < 900; i++)
            {
                rig.Treadmill = Quaternion.Euler(0f, i * 1.3f, 0f) * Vector3.forward * 2.4f;
                rig.Advance(Dt);
                Vector3 apart = rig.RightFoot.position - rig.LeftFoot.position;
                apart.y = 0f;
                Assert.That(apart.magnitude, Is.GreaterThan(rest * 0.6f), $"frame {i}");
            }
        }

        [Test]
        public void AFootNeverJumpsWhenTheDirectionChanges([Values(0, 20, 40, 60)] int late)
        {
            Vector3[] ways = { Vector3.forward, Vector3.right, Vector3.left, Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
            Vector3 velocity = Vector3.zero, before = rig.RightFoot.position;
            for (int i = 0; i < 100 * ways.Length; i++)
            {
                velocity = Vector3.Lerp(velocity, ways[(i + late) / 100 % ways.Length] * 2.4f, 1f - Mathf.Exp(-12f * Dt));
                rig.Treadmill = velocity;
                rig.Advance(Dt);
                // A long step swings at up to about 10 m/s; a foot thrown to its place went at 20 and more.
                Assert.That((rig.RightFoot.position - before).magnitude, Is.LessThan(12f * Dt), $"frame {i}");
                before = rig.RightFoot.position;
            }
        }

        [TestCase(2.4f)]
        [TestCase(3.9f)]
        public void TheBodyDipsOnceAndAnArmSwingsForwardForEachFootstep(float speed)
        {
            rig.Treadmill = Vector3.forward * speed;
            Run(2f);
            steps = 0;
            int dips = 0, swings = 0;
            float y = rig.BodyRest.y, z = rig.LeftHand.position.z, dy = 0f, dz = 0f;
            for (int i = 0; i < 600; i++)
            {
                rig.Advance(Dt);
                float ny = rig.BodyRest.y - y, nz = rig.LeftHand.position.z - z;
                if (dy < 0f && ny >= 0f) dips++;
                if (dz > 0f && nz <= 0f) swings++;
                y += ny; z += nz; dy = ny; dz = nz;
            }
            Assert.That(dips, Is.EqualTo(steps).Within(2), "dips");
            Assert.That(swings * 2, Is.EqualTo(steps).Within(3), "swings");
        }

        [Test]
        public void HandsInViewSwingAlikeAndAgainstEachOtherWhenAsked([Values(0f, 0.6f)] float share)
        {
            var frame = new GameObject("Frame").transform;
            frame.SetParent(character.transform, false);
            frame.localPosition = Vector3.up * 1.25f;
            rig.HandFrame = frame;
            rig.ViewHands = 1f;
            rig.ViewHandSwing = share;
            rig.Treadmill = Vector3.forward * 2.4f;
            Run(2f);
            var low = new Vector2(float.MaxValue, float.MaxValue);
            var high = -low;
            for (int i = 0; i < 300; i++)
            {
                rig.Advance(Dt);
                var z = new Vector2(rig.LeftHand.position.z, rig.RightHand.position.z);
                low = Vector2.Min(low, z);
                high = Vector2.Max(high, z);
                Assert.That(rig.HandSwing(LimbRig.Left).z, Is.EqualTo(-rig.HandSwing(LimbRig.Right).z).Within(1e-4f));
            }
            Vector2 range = high - low;
            Assert.That(range.x, Is.EqualTo(range.y).Within(0.02f));
            if (share > 0f) Assert.That(range.x, Is.GreaterThan(0.08f));
            else Assert.That(range.x, Is.LessThan(0.01f));
        }

        [TestCase(1.4f, 1f)]
        [TestCase(2.4f, 1f)]
        [TestCase(3.9f, 1f)]
        [TestCase(3.9f, 0.6f)]
        public void LandsOnTheHeelAndPushesOffTheToe(float speed, float size)
        {
            rig.Size = size;
            rig.Treadmill = Vector3.forward * speed;
            Run(2f);
            float landed = 90f, left = -90f, ahead = 0f, deepest = 0f, flat = 0f, stood = 0f, before = 0f;
            bool was = false;
            for (int i = 0; i < 300; i++)
            {
                rig.Advance(Dt);
                Transform foot = rig.RightFoot;
                float pitch = Mathf.DeltaAngle(0f, foot.eulerAngles.x);
                bool stands = rig.FootLift(LimbRig.Right) <= 0f;
                if (stands && !was) { landed = Mathf.Min(landed, pitch); ahead = Mathf.Max(ahead, foot.position.z); }
                if (!stands && was) left = Mathf.Max(left, before);
                if (stands)
                {
                    stood += Dt;
                    if (Mathf.Abs(pitch) < 4f) flat += Dt;
                    foreach (float z in new[] { -0.08f, 0.13f })
                        deepest = Mathf.Min(deepest, foot.TransformPoint(0f, 0f, z).y - Place.y);
                }
                was = stands;
                before = pitch;
            }
            Debug.Log($"{speed} m/s: lands at {landed:0} degrees {ahead:0.00} m ahead, leaves at {left:0}, flat {flat / stood:0.00} of the time it stands");
            Assert.That(landed, Is.LessThan(-10f), "toe up as it lands");
            Assert.That(left, Is.GreaterThan(25f), "heel up as it leaves");
            Assert.That(flat / stood, Is.LessThan(0.5f), "flat");
            Assert.That(deepest, Is.GreaterThan(-0.002f), "never through the ground");
        }

        [Test]
        public void WalksTheSameAsRealMovement()
        {
            rig.Treadmill = Vector3.forward * 2.4f;
            Run(3f);
            int onTheSpot = steps;
            rig.Treadmill = Vector3.zero;
            Run(1f);
            steps = 0;
            for (float t = 0f; t < 3f; t += Dt)
            {
                character.transform.position += Vector3.forward * (2.4f * Dt);
                rig.Advance(Dt);
            }
            Assert.That(steps, Is.EqualTo(onTheSpot).Within(1));
        }

        [TestCase(1.4f, false, 2.8f)]
        [TestCase(2.4f, false, 3.3f)]
        [TestCase(3.9f, true, 3.6f)]
        public void WalksWithAFootDownAndRunsWithBothOffTheGround(float speed, bool flies, float mostStepsPerSecond)
        {
            Run(0.5f);
            Vector3 at = Vector3.zero;
            float slid = 0f, flight = 0f;
            Vector3[] last = new Vector3[2];
            bool[] down = new bool[2];
            for (int i = 0; i < 360; i++)
            {
                character.transform.position += Vector3.forward * (speed * Dt);
                if (character.transform.position.z > Place.z + 8f)
                    ground.transform.position = new Vector3(Place.x, ground.transform.position.y, character.transform.position.z);
                Physics.SyncTransforms();
                rig.Advance(Dt);
                if (i == 60) steps = 0;
                if (i < 60) continue;
                bool any = false;
                for (int f = 0; f < 2; f++)
                {
                    int side = f == 0 ? LimbRig.Left : LimbRig.Right;
                    bool stands = rig.FootLift(side) <= 0f;
                    if (stands && down[f]) slid = Mathf.Max(slid, (rig.FootRest(side) - last[f]).magnitude);
                    down[f] = stands;
                    last[f] = rig.FootRest(side);
                    any |= stands;
                }
                if (!any) flight += Dt;
            }
            Assert.That(slid, Is.LessThan(0.001f), "a standing foot stays put");
            Assert.That(steps / 5f, Is.InRange(1.5f, mostStepsPerSecond), "steps a second");
            if (flies) Assert.That(flight, Is.GreaterThan(0.8f), "seconds off the ground in 5");
            else Assert.That(flight, Is.Zero, "never leaves the ground");
        }
    }
}
