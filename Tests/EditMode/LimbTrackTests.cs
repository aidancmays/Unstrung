using NUnit.Framework;
using UnityEngine;

namespace Unstrung.Tests
{
    public class LimbTrackTests
    {
        static LimbKey Key(float time, float x, float yaw = 0f) =>
            new LimbKey(time) { move = new Vector3(x, 0f, 0f), turn = Quaternion.Euler(0f, yaw, 0f) };

        static LimbTrack Track(params LimbKey[] keys)
        {
            var track = new LimbTrack();
            foreach (var key in keys) track.Set(key);
            return track;
        }

        [Test]
        public void KeysStayInOrderAndReplaceEachOther()
        {
            var track = Track(Key(1f, 1f), Key(0f, 0f), Key(0.5f, 3f), Key(0.5f, 2f));
            Assert.That(track.keys.Count, Is.EqualTo(3));
            Assert.That(track.keys[1].move.x, Is.EqualTo(2f));
            Assert.That(track.keys[2].time, Is.EqualTo(1f));
        }

        [Test]
        public void PassesThroughEveryKeyAndNeverBeyond([Values(false, true)] bool loop)
        {
            var track = Track(Key(0f, 0f), Key(0.4f, 1f, 90f), Key(0.5f, 1f, 90f), Key(1.2f, -0.5f, -120f));
            foreach (var key in track.keys)
            {
                var at = track.Sample(key.time, 2f, loop);
                Assert.That(at.move.x, Is.EqualTo(key.move.x).Within(1e-4f));
                Assert.That(Quaternion.Angle(at.turn, key.turn), Is.LessThan(0.1f));
            }
            for (float t = 0f; t <= 2f; t += 0.01f)
                Assert.That(track.Sample(t, 2f, loop).move.x, Is.InRange(-0.5001f, 1.0001f));
        }

        [Test]
        public void HoldsTheEndsUnlessLooped()
        {
            var track = Track(Key(0.5f, 1f), Key(1f, 2f));
            Assert.That(track.Sample(0f, 2f, false).move.x, Is.EqualTo(1f));
            Assert.That(track.Sample(2f, 2f, false).move.x, Is.EqualTo(2f));
            Assert.That(track.Sample(0f, 2f, true).move.x, Is.EqualTo(track.Sample(2f, 2f, true).move.x).Within(1e-4f));
        }

        [Test]
        public void NoKeysIsAtRest()
        {
            var at = new LimbTrack().Sample(1f, 2f, true);
            Assert.That(at.move, Is.EqualTo(Vector3.zero));
            Assert.That(at.turn, Is.EqualTo(Quaternion.identity));
        }
    }

    public class LimbOverlayTests
    {
        GameObject root;
        LimbRig rig;
        LimbOverlay overlay;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Rig");
            rig = root.AddComponent<LimbRig>();
            var fields = new[] { "body", "head", "leftHand", "rightHand", "leftFoot", "rightFoot" };
            foreach (string field in fields)
            {
                var part = new GameObject(field).transform;
                part.SetParent(root.transform, false);
                typeof(LimbRig).GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(rig, part);
            }
            overlay = root.AddComponent<LimbOverlay>();
            rig.Snap();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        [Test]
        public void NothingMovesWithoutWeight()
        {
            Vector3 head = rig.Head.position;
            overlay.Set(LimbPart.Head, Vector3.up, Quaternion.identity);
            overlay.Apply();
            Assert.That(rig.Head.position, Is.EqualTo(head));
        }

        [Test]
        public void TheBodyTakesHeadAndHandsAlongButNotTheFeet()
        {
            Vector3 head = rig.Head.position, hand = rig.LeftHand.position, foot = rig.LeftFoot.position;
            overlay.Weight = 1f;
            overlay.Set(LimbPart.Body, new Vector3(0f, -0.3f, 0f), Quaternion.identity);
            overlay.Apply();
            Assert.That(rig.Head.position.y, Is.EqualTo(head.y - 0.3f).Within(1e-4f));
            Assert.That(rig.LeftHand.position.y, Is.EqualTo(hand.y - 0.3f).Within(1e-4f));
            Assert.That(rig.LeftFoot.position, Is.EqualTo(foot));
        }

        [Test]
        public void AMovedHandWorksFromTheBodysSide()
        {
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            rig.Snap();
            overlay.Weight = 1f;
            overlay.Set(LimbPart.RightHand, new Vector3(0f, 0.5f, 0.2f), Quaternion.identity);
            overlay.Apply();
            Vector3 moved = rig.RightHand.position - rig.HandRest(LimbRig.Right);
            Assert.That(Vector3.Distance(moved, new Vector3(0.2f, 0.5f, 0f)), Is.LessThan(1e-3f));
        }
    }
}
