using System;
using UnityEngine;

namespace Unstrung
{
    /// <summary>
    /// One stance's resting pose, in the rig root's space: the root sits on the ground between the feet, +Z is forward,
    /// +Y is up, metres and degrees. Hands and feet are given for the right side; the left side mirrors them across X.
    /// Every field blends linearly, so the rig can ease from one stance to another (see <see cref="Lerp"/>).
    /// </summary>
    [Serializable]
    public struct PoseData
    {
        [Header("Body")]
        [Tooltip("Height of the body's pivot above the ground.")]
        public float bodyHeight;
        [Tooltip("How far forward (+) or back (-) of the root the body sits.")]
        public float bodyForward;
        [Tooltip("Degrees the body leans forward. 90 lies it flat, face down.")]
        public float bodyPitch;
        [Tooltip("Scale of the body (squash it into a ball, stretch it out).")]
        public Vector3 bodyScale;
        [Tooltip("Metres the body bobs up and down at a full stride.")]
        public float bob;
        [Tooltip("Degrees the body leans into its movement at 1 m/s.")]
        public float leanPerSpeed;

        [Header("Head")]
        [Tooltip("Where the head floats.")]
        public Vector3 head;
        [Tooltip("Degrees the head is tipped down on top of the aim (a tucked chin).")]
        public float headPitch;
        [Tooltip("0 = the head ignores where the owner aims, 1 = it looks exactly there.")]
        [Range(0f, 1f)] public float aimFollow;

        [Header("Eyes")]
        [Tooltip("Where the eyes (a first-person camera, an aim point) go in this stance. The rig only reports it.")]
        public Vector3 eye;
        [Tooltip("Metres the view (and head and body) dips at each footfall at a full stride. 0 = no bob.")]
        public float viewBob;
        [Tooltip("Metres the view (and head and body) sways to each side over a stride. 0 = no sway.")]
        public float viewSway;

        [Header("Hands")]
        [Tooltip("The right hand's resting place (the left mirrors it).")]
        public Vector3 hand;
        [Tooltip("Metres each hand swings forward and back over a stride.")]
        public float handSwing;
        [Tooltip("0 = hands float at rest and swing, 1 = hands plant on the ground and step like feet (crawling).")]
        [Range(0f, 1f)] public float handsOnGround;

        [Header("Feet")]
        [Tooltip("The right foot's resting place (the left mirrors it). Y is height above the ground.")]
        public Vector3 foot;
        [Tooltip("A planted foot steps once its rest place is this far away.")]
        public float stepDistance;
        [Tooltip("How high a step lifts the foot.")]
        public float stepHeight;
        [Tooltip("Seconds a step takes.")]
        public float stepTime;
        [Tooltip("0 = an ordinary stride, 1 = a careful one: feet are set down almost flat and stay down longer, and the body hardly bobs.")]
        [Range(0f, 1f)] public float softStep;
        [Tooltip("Degrees the feet rest tipped up on their toes. 80 lies the shins along the ground, for crawling flat.")]
        public float footPitch;

        /// <summary>A plain standing pose for a body about 1.8 m tall.</summary>
        public static PoseData Standing => new PoseData
        {
            bodyHeight = 1.05f,
            bodyScale = Vector3.one,
            bob = 0.03f,
            leanPerSpeed = 2f,
            head = new Vector3(0f, 1.58f, 0f),
            aimFollow = 0.8f,
            eye = new Vector3(0f, 1.6f, 0f),
            viewBob = 0.02f,
            viewSway = 0.01f,
            hand = new Vector3(0.42f, 0.95f, 0.08f),
            handSwing = 0.18f,
            foot = new Vector3(0.15f, 0f, 0f),
            stepDistance = 0.28f,
            stepHeight = 0.12f,
            stepTime = 0.22f,
        };

        /// <summary>Blends every field from <paramref name="a"/> to <paramref name="b"/> (t clamped to 0..1).</summary>
        public static PoseData Lerp(in PoseData a, in PoseData b, float t)
        {
            t = Mathf.Clamp01(t);
            return new PoseData
            {
                bodyHeight = Mathf.Lerp(a.bodyHeight, b.bodyHeight, t),
                bodyForward = Mathf.Lerp(a.bodyForward, b.bodyForward, t),
                bodyPitch = Mathf.Lerp(a.bodyPitch, b.bodyPitch, t),
                bodyScale = Vector3.Lerp(a.bodyScale, b.bodyScale, t),
                bob = Mathf.Lerp(a.bob, b.bob, t),
                leanPerSpeed = Mathf.Lerp(a.leanPerSpeed, b.leanPerSpeed, t),
                head = Vector3.Lerp(a.head, b.head, t),
                headPitch = Mathf.Lerp(a.headPitch, b.headPitch, t),
                aimFollow = Mathf.Lerp(a.aimFollow, b.aimFollow, t),
                eye = Vector3.Lerp(a.eye, b.eye, t),
                viewBob = Mathf.Lerp(a.viewBob, b.viewBob, t),
                viewSway = Mathf.Lerp(a.viewSway, b.viewSway, t),
                hand = Vector3.Lerp(a.hand, b.hand, t),
                handSwing = Mathf.Lerp(a.handSwing, b.handSwing, t),
                handsOnGround = Mathf.Lerp(a.handsOnGround, b.handsOnGround, t),
                foot = Vector3.Lerp(a.foot, b.foot, t),
                stepDistance = Mathf.Lerp(a.stepDistance, b.stepDistance, t),
                stepHeight = Mathf.Lerp(a.stepHeight, b.stepHeight, t),
                stepTime = Mathf.Lerp(a.stepTime, b.stepTime, t),
                softStep = Mathf.Lerp(a.softStep, b.softStep, t),
                footPitch = Mathf.Lerp(a.footPitch, b.footPitch, t),
            };
        }
    }
}
