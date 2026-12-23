using NUnit.Framework;
using UnityEngine;

namespace Unstrung.Tests
{
    public class HandGripTests
    {
        GameObject root;
        GameObject held;
        HandGrip hand;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Hand");
            hand = root.AddComponent<HandGrip>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            if (held != null) Object.DestroyImmediate(held);
        }

        // Three fingers and a thumb about the size of a chunky cartoon hand's.
        void Build(int side)
        {
            HandGrip.Bone[] Chain(string name, Vector3 at, float[] lengths, float[] radii)
            {
                var bones = new HandGrip.Bone[lengths.Length];
                Transform parent = root.transform;
                for (int i = 0; i < lengths.Length; i++)
                {
                    var joint = new GameObject(name + i).transform;
                    joint.SetParent(parent, false);
                    joint.localPosition = i == 0 ? at : new Vector3(0f, 0f, lengths[i - 1]);
                    bones[i] = new HandGrip.Bone { joint = joint, length = lengths[i], startRadius = radii[i], endRadius = radii[i + 1] };
                    parent = joint;
                }
                return bones;
            }
            var lengths = new[] { 0.043f, 0.031f, 0.021f };
            var radii = new[] { 0.017f, 0.016f, 0.015f, 0.0135f };
            hand.SetUp(side, new[]
            {
                new HandGrip.Finger { bones = Chain("Index", new Vector3(-0.0345f * side, -0.0085f, 0.05f), lengths, radii) },
                new HandGrip.Finger { bones = Chain("Middle", new Vector3(0f, -0.0085f, 0.055f), lengths, radii) },
                new HandGrip.Finger { bones = Chain("Ring", new Vector3(0.0345f * side, -0.0085f, 0.047f), lengths, radii) },
            }, new HandGrip.Finger
            {
                bones = Chain("Thumb", new Vector3(-0.04f * side, -0.008f, -0.014f), new[] { 0.04f, 0.032f, 0.023f }, new[] { 0.019f, 0.0172f, 0.016f, 0.014f }),
            }, new Vector3(0f, -0.0265f, 0.03f));
        }

        GripSurface Hold(PrimitiveType type, Vector3 position, Vector3 size, bool colliders)
        {
            held = GameObject.CreatePrimitive(type);
            held.transform.position = position;
            held.transform.localScale = size;
            var surface = new GripSurface();
            if (colliders) surface.AddColliders(held.GetComponents<Collider>(), root.transform.localToWorldMatrix);
            else surface.AddMeshes(held.transform, root.transform.localToWorldMatrix);
            return surface;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DistanceIsInTheHandsOwnUnitsWhateverItsSize(bool colliders)
        {
            Build(1);
            root.transform.localScale = Vector3.one * 0.5f;
            var surface = Hold(PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.1f, colliders);
            Physics.SyncTransforms();
            Assert.AreEqual(0.03f, surface.Distance(new Vector3(0.13f, 0f, 0f)), 1e-4f);
        }

        [Test]
        public void DistanceIsSignedForMeshes()
        {
            Build(1);
            var surface = Hold(PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.1f, false);
            Assert.AreEqual(0.03f, surface.Distance(new Vector3(0.08f, 0f, 0f)), 1e-4f);
            Assert.AreEqual(-0.01f, surface.Distance(new Vector3(0.04f, 0f, 0f)), 1e-4f);
            Assert.AreEqual(Mathf.Sqrt(3f) * 0.05f, surface.Distance(Vector3.one * 0.1f), 1e-4f);
            Assert.AreEqual(0.05f, surface.Raycast(new Vector3(0f, 0.1f, 0f), Vector3.down, 1f), 1e-4f);
        }

        [TestCase(1, 0.022f)]
        [TestCase(1, 0.032f)]
        [TestCase(-1, 0.032f)]
        [TestCase(-1, 0.05f)]
        public void WrapsAHandleWithTheThumbRoundTheFarSide(int side, float thickness)
        {
            Build(side);
            var surface = Hold(PrimitiveType.Cube, new Vector3(0f, -0.0265f - thickness * 0.5f, 0.03f),
                new Vector3(0.6f, thickness, thickness), false);
            hand.Close(surface);
            hand.Apply();
            int touching = hand.Touching(surface, 0.004f, out float deepest);
            Assert.GreaterOrEqual(touching, 9, "bones on the handle");
            Assert.Less(deepest, 0.002f, "nothing sinks in");
            var tip = root.GetComponentsInChildren<Transform>()[^1];
            Assert.AreEqual("Thumb2", tip.name);
            Vector3 end = tip.TransformPoint(0f, 0f, 0.023f);
            Assert.Less(end.y, -0.0265f - thickness, "the thumb's tip is past the handle's far side");
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void LiesOnABigFlatSideWithoutSinkingIn(int side)
        {
            Build(side);
            var surface = Hold(PrimitiveType.Cube, new Vector3(0f, -0.0265f - 0.25f, 0.03f), Vector3.one * 0.5f, true);
            Physics.SyncTransforms();
            hand.Close(surface);
            hand.Touching(surface, 0.004f, out float deepest);
            Assert.Less(deepest, 0.004f);
            Assert.GreaterOrEqual(hand.Touching(surface, 0.006f, out _), 9);
        }

        [Test]
        public void SeatPutsThePalmOnTheHandlesNearSide()
        {
            Build(1);
            var surface = Hold(PrimitiveType.Cube, Vector3.zero, new Vector3(0.6f, 0.04f, 0.04f), false);
            Vector3 origin = hand.Seat(surface, Vector3.zero, Quaternion.identity);
            Assert.AreEqual(0f, Vector3.Distance(origin + hand.Palm, new Vector3(0f, 0.02f, 0f)), 1e-4f);
        }

        Vector3 Tip(string finger) => root.transform.InverseTransformPoint(Joint(finger + 2).TransformPoint(0f, 0f, 0.02f));

        Transform Joint(string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>())
                if (t.name == name) return t;
            return null;
        }

        [Test]
        public void PointsWithTheFirstFingerOnly()
        {
            Build(1);
            hand.Point();
            hand.Apply();
            Assert.That(Tip("Index").z, Is.GreaterThan(0.13f));
            Assert.That(Tip("Middle").z, Is.LessThan(0.09f));
            Assert.That(Tip("Ring").z, Is.LessThan(0.09f));
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void ThumbUpSticksOutOnTheInside(int side)
        {
            Build(side);
            hand.ThumbUp();
            hand.Apply();
            Assert.That(Tip("Thumb").x * -side, Is.GreaterThan(0.11f));
            Assert.That(Tip("Index").z, Is.LessThan(0.09f));
        }

        [Test]
        public void CurlGoesFromStraightToClosed()
        {
            Build(1);
            hand.Curl(0f);
            hand.Apply();
            float straight = Tip("Middle").z;
            hand.Curl(1f);
            hand.Apply();
            Assert.That(straight, Is.GreaterThan(0.13f));
            Assert.That(Tip("Middle").z, Is.LessThan(0.09f));
        }
    }
}
