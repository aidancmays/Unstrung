using NUnit.Framework;
using UnityEngine;

namespace Unstrung.Tests
{
    public class LimbJointsTests
    {
        static readonly Vector3 Place = new Vector3(0f, 4100f, 0f);
        const float Dt = 1f / 60f;

        GameObject ground, character;
        LimbRig rig;
        LimbJoints joints;

        [SetUp]
        public void SetUp()
        {
            ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = Place + Vector3.down * 0.5f;
            ground.transform.localScale = new Vector3(20f, 1f, 20f);
            character = new GameObject("Character");
            character.transform.position = Place;
            rig = character.AddComponent<LimbRig>();
            joints = character.AddComponent<LimbJoints>();
            var so = new UnityEditor.SerializedObject(rig);
            foreach (string part in new[] { "body", "head", "leftHand", "rightHand", "leftFoot", "rightFoot" })
            {
                var t = new GameObject(part).transform;
                t.SetParent(character.transform, false);
                so.FindProperty(part).objectReferenceValue = t;
            }
            so.FindProperty("maxReach").floatValue = 50f;
            so.ApplyModifiedPropertiesWithoutUndo();
            Physics.SyncTransforms();
            Run(1f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(character);
            Object.DestroyImmediate(ground);
        }

        void Run(float seconds, System.Action each = null)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                rig.Advance(Dt);
                joints.Solve();
                joints.Follow(Dt);
                each?.Invoke();
            }
        }

        float Yaw => Mathf.DeltaAngle(0f, rig.Body.eulerAngles.y);
        float Pitch => Mathf.DeltaAngle(0f, rig.Body.eulerAngles.x);

        [Test]
        public void StandingStillTheBodyKeepsItsPose()
        {
            Assert.That(Quaternion.Angle(rig.Body.rotation, rig.BodyRestRotation), Is.LessThan(1f));
            Assert.That((rig.Body.position - rig.BodyRest).magnitude, Is.LessThan(0.01f));
            Assert.That(Quaternion.Angle(rig.LeftFoot.rotation, rig.FootRestRotation(LimbRig.Left)), Is.LessThan(0.5f), "feet flat");
        }

        [Test]
        public void TheShoulderFollowsTheHandThatReaches()
        {
            rig.SetHandGoal(LimbRig.Right, Place + new Vector3(0.3f, 1.3f, 0.6f), Quaternion.identity);
            Run(1f);
            Assert.That(Yaw, Is.LessThan(-4f), "right shoulder forward");
            Assert.That(Pitch, Is.GreaterThan(3f), "leaning after it");
            rig.ClearHandGoal(LimbRig.Right);
            rig.SetHandGoal(LimbRig.Left, Place + new Vector3(-0.3f, 1.3f, 0.6f), Quaternion.identity);
            Run(1f);
            Assert.That(Yaw, Is.GreaterThan(4f), "left shoulder forward");
        }

        [Test]
        public void AFarHandStillGetsThereAndTheBodyKeepsItsLimits()
        {
            Vector3 far = Place + new Vector3(0.4f, 1.6f, 6f);
            rig.SetHandGoal(LimbRig.Right, far, Quaternion.identity);
            Run(1.5f);
            Assert.That((rig.RightHand.position - far).magnitude, Is.LessThan(0.001f));
            Assert.That(joints.Arm(LimbRig.Right).stretch, Is.GreaterThan(5f));
            Assert.That(Quaternion.Angle(rig.Body.rotation, rig.BodyRestRotation), Is.InRange(8f, 36f));
            Assert.That((rig.Body.position - rig.BodyRest).magnitude, Is.LessThan(0.3f));
        }

        [Test]
        public void WalkingTurnsTheShouldersBothWaysWithoutJumps()
        {
            rig.Treadmill = Vector3.forward * 3.9f;
            Run(1.5f);
            float least = 0f, greatest = 0f;
            Quaternion last = rig.Body.rotation;
            Run(3f, () =>
            {
                least = Mathf.Min(least, Yaw);
                greatest = Mathf.Max(greatest, Yaw);
                Assert.That(Quaternion.Angle(last, rig.Body.rotation), Is.LessThan(4f));
                last = rig.Body.rotation;
                var knee = joints.Leg(LimbRig.Left);
                Assert.That(knee.mid.z, Is.GreaterThan(Mathf.Min(knee.root.z, knee.end.z) - 0.05f), "knees bend forward");
            });
            Assert.That(least, Is.LessThan(-3f));
            Assert.That(greatest, Is.GreaterThan(3f));
        }

        [Test]
        public void ATrailingFootGoesUpOnItsToeAndNothingSinksIntoTheGround()
        {
            rig.Treadmill = Vector3.forward * 3.9f;
            Run(1f);
            float most = 0f;
            Run(2f, () =>
            {
                foreach (var foot in new[] { rig.LeftFoot, rig.RightFoot })
                {
                    most = Mathf.Max(most, Mathf.DeltaAngle(0f, foot.eulerAngles.x));
                    foreach (float z in new[] { -0.08f, 0.13f })
                        Assert.That(foot.TransformPoint(new Vector3(0f, 0f, z)).y - Place.y, Is.GreaterThan(-0.005f));
                }
            });
            Assert.That(most, Is.GreaterThan(10f));
        }

        [Test]
        public void AFootOnlyTipsAndComesInWhenToldTo()
        {
            var overlay = character.AddComponent<LimbOverlay>();
            overlay.Weight = 1f;
            overlay.Set(LimbPart.RightFoot, new Vector3(0f, 0.5f, 1.2f), Quaternion.identity);
            void Step()
            {
                rig.Advance(Dt);
                overlay.Apply();
                joints.Solve();
            }
            float OffKnee()
            {
                LimbPose leg = joints.Leg(LimbRig.Right);
                return Vector3.Angle(rig.RightFoot.up, leg.mid - leg.end);
            }
            Step();
            Assert.That(joints.Leg(LimbRig.Right).stretch, Is.GreaterThan(1.2f), "as far as it is sent");
            Assert.That(OffKnee(), Is.GreaterThan(45f), "and as it is turned");
            joints.AnkleRange = new Vector2(25f, 30f);
            joints.FootReach = 1f;
            for (int i = 0; i < 40; i++) Step();
            Assert.That(joints.Leg(LimbRig.Right).stretch, Is.LessThan(1.03f));
            Assert.That(OffKnee(), Is.LessThan(33f));
        }

        [Test]
        public void SwitchedOffItLeavesTheBodyAlone()
        {
            joints.Connected = 0f;
            rig.SetHandGoal(LimbRig.Right, Place + new Vector3(0.3f, 1.3f, 1f), Quaternion.identity);
            Run(1f);
            Assert.That(Quaternion.Angle(rig.Body.rotation, rig.BodyRestRotation), Is.LessThan(0.5f));
        }
    }
}
