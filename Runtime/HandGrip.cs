using System;
using UnityEngine;

namespace Unstrung
{
    /// <summary>
    /// A jointed floating hand that closes round whatever it holds, with no poses made by hand. Fingers are chains of
    /// joints, each bone a capsule. <see cref="Close"/> starts from an open hand and bends each joint, knuckle first,
    /// until that bone or one beyond it touches the <see cref="GripSurface"/>. The thumb comes round from the other side
    /// and keeps the angle that gets it furthest round; something too big for that gets the thumb spread over its side.
    /// <see cref="Relax"/>, <see cref="Fist"/>, <see cref="Hook"/>, <see cref="Flat"/>,
    /// <see cref="Point"/>, <see cref="ThumbUp"/> and <see cref="Curl"/> are for hands holding nothing
    /// solid. The joints ease to each new pose. Goes on the hand's root: palm down (-Y), fingers forward (+Z), thumb on
    /// the inside; every joint rests with its bone along its own +Z.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HandGrip : MonoBehaviour
    {
        [Serializable]
        public struct Bone
        {
            public Transform joint;
            [Tooltip("From this joint to the next, or to the fingertip.")]
            public float length;
            public float startRadius, endRadius;
        }

        [Serializable]
        public struct Finger
        {
            [Tooltip("From the knuckle out.")]
            public Bone[] bones;
        }

        [Tooltip("The right hand (1) or the left (-1): the thumb is on the other side of it.")]
        [SerializeField] int side = 1;
        [SerializeField] Finger[] fingers = Array.Empty<Finger>();
        [SerializeField] Finger thumb;
        [Tooltip("Where a held thing's surface meets the palm, in the hand's space.")]
        [SerializeField] Vector3 palm = new Vector3(0f, -0.0265f, 0.03f);
        [Tooltip("How quickly the fingers move to a new pose (higher is quicker).")]
        [Min(0f)] [SerializeField] float speed = 16f;

        // Degrees: how far a knuckle bends back before closing, the most each joint bends, and set poses.
        const float Open = -14f;
        static readonly float[] Limits = { 88f, 100f, 70f };
        static readonly float[] ThumbLimits = { 85f, 85f, 80f };
        static readonly float[] Relaxed = { 16f, 24f, 14f };
        static readonly float[] Closed = { 86f, 98f, 62f };
        static readonly float[] Hooked = { 34f, 82f, 44f };
        static readonly float[] Flattened = { 2f, 4f, 2f };
        const float Skin = 0.0006f;       // metres that count as touching
        const float FarSide = 0.042f;     // how far below the palm the thumb tip must get to be round a handle
        const int Samples = 4;            // points tested along each bone
        const int MaxSteps = 60;

        Quaternion[][] targets;           // fingers, then the thumb
        Pose[][] rest;                    // each joint's place under the one before (the first: under the hand)
        readonly Pose[] chain = new Pose[8];
        readonly Vector4[] fingerBalls = new Vector4[64];
        int ballCount;
        bool moving;

        /// <summary>Where a held thing's surface meets the palm, in the hand's space.</summary>
        public Vector3 Palm => palm;

        /// <summary>Set the hand up from code (a builder).</summary>
        public void SetUp(int handSide, Finger[] handFingers, Finger handThumb, Vector3 palmPoint)
        {
            side = handSide < 0 ? -1 : 1;
            fingers = handFingers;
            thumb = handThumb;
            palm = palmPoint;
            targets = null;
        }

        void Awake()
        {
            Initialise();
            Relax();
            Apply();
        }

        void Initialise()
        {
            if (targets != null) return;
            targets = new Quaternion[fingers.Length + 1][];
            rest = new Pose[fingers.Length + 1][];
            for (int f = 0; f < targets.Length; f++)
            {
                var bones = Chain(f);
                targets[f] = new Quaternion[bones.Length];
                rest[f] = new Pose[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    targets[f][i] = Quaternion.identity;
                    rest[f][i] = new Pose(bones[i].joint != null ? bones[i].joint.localPosition : Vector3.zero, Quaternion.identity);
                }
            }
        }

        Bone[] Chain(int finger) => (finger < fingers.Length ? fingers[finger].bones : thumb.bones) ?? Array.Empty<Bone>();

        void LateUpdate()
        {
            if (!moving) return;
            float k = LimbMath.Ease(speed, Time.deltaTime);
            bool more = false;
            for (int f = 0; f < targets.Length; f++)
            {
                var bones = Chain(f);
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i].joint == null) continue;
                    Quaternion now = Quaternion.Slerp(bones[i].joint.localRotation, targets[f][i], k);
                    if (Quaternion.Angle(now, targets[f][i]) < 0.2f) now = targets[f][i];
                    else more = true;
                    bones[i].joint.localRotation = now;
                }
            }
            moving = more;
        }

        /// <summary>Puts the joints at their pose at once, without easing.</summary>
        public void Apply()
        {
            Initialise();
            for (int f = 0; f < targets.Length; f++)
            {
                var bones = Chain(f);
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i].joint != null) bones[i].joint.localRotation = targets[f][i];
            }
            moving = false;
        }

        // ---- Set poses ----

        /// <summary>An empty hand, fingers a little curled.</summary>
        public void Relax() => Set(Relaxed, 30f, 32f, 12f);

        /// <summary>Flat on the ground or a wall.</summary>
        public void Flat() => Set(Flattened, 42f, 4f, 2f);

        /// <summary>Fingers hooked, as on a bowstring.</summary>
        public void Hook() => Set(Hooked, 20f, 40f, 20f);

        /// <summary>A closed fist, the thumb over the fingers.</summary>
        public void Fist()
        {
            Set(Closed, 30f, 32f, 12f);
            CollectBalls();
            var empty = emptySurface ??= new GripSurface();
            if (thumb.bones == null || thumb.bones.Length != 3) return;
            CloseThumb(empty);
        }

        /// <summary>The first finger out straight, the others closed with the thumb over them.</summary>
        public void Point()
        {
            Fist();
            if (fingers.Length > 0) Straighten(0);
        }

        /// <summary>A closed hand with the thumb out straight, away from the palm's inner side.</summary>
        public void ThumbUp() => Set(Closed, 90f, 0f, 0f);

        /// <summary>Every finger bent together: 0 = straight, 1 = closed. The thumb stays out beside the palm.</summary>
        public void Curl(float amount)
        {
            amount = Mathf.Clamp01(amount);
            for (int i = 0; i < curled.Length; i++) curled[i] = Mathf.Lerp(Flattened[i], Closed[i], amount);
            Set(curled, 42f, 4f, 2f);
        }

        readonly float[] curled = new float[3];

        void Straighten(int f)
        {
            for (int i = 0; i < targets[f].Length; i++) targets[f][i] = Flex(Flattened[Mathf.Min(i, Flattened.Length - 1)]);
        }

        GripSurface emptySurface;

        void Set(float[] angles, float spread, float down, float thumbBend)
        {
            Initialise();
            for (int f = 0; f < fingers.Length; f++)
                for (int i = 0; i < targets[f].Length; i++)
                    targets[f][i] = Flex(angles[Mathf.Min(i, angles.Length - 1)]);
            var t = targets[fingers.Length];
            for (int i = 0; i < t.Length; i++) t[i] = i == 0 ? Beside(spread, down) : Flex(thumbBend);
            moving = true;
        }

        // ---- Closing ----

        /// <summary>Bends every joint until it touches the surface (filled in for the pose this hand will hold at).</summary>
        public void Close(GripSurface surface)
        {
            Initialise();
            for (int f = 0; f < fingers.Length; f++) CloseFinger(f, surface);
            CollectBalls();
            if (thumb.bones != null && thumb.bones.Length == 3) CloseThumb(surface);
            moving = true;
        }

        /// <summary>
        /// Where the hand's origin goes for its palm to rest on a handle running through <paramref name="axis"/>, in the
        /// space of the thing held. <paramref name="surface"/> must be filled for a hand at the axis with this rotation.
        /// </summary>
        public Vector3 Seat(GripSurface surface, Vector3 axis, Quaternion rotation, float fallback = 0.016f)
        {
            // From out on the back of the hand's side, in towards the axis: how thick the handle is on the palm's side.
            const float from = 0.12f;
            float hit = surface.Raycast(new Vector3(0f, from, 0f), Vector3.down, from * 2f);
            float half = hit >= 0f ? Mathf.Clamp(from - hit, -0.03f, 0.08f) : fallback;
            return axis - rotation * new Vector3(palm.x, palm.y - half, palm.z);
        }

        /// <summary>How many of the hand's bones touch the surface in the pose it is going to, and how deep any sinks in.</summary>
        public int Touching(GripSurface surface, float within, out float deepest)
        {
            Initialise();
            int count = 0;
            deepest = 0f;
            for (int f = 0; f < targets.Length; f++)
                for (int i = 0; i < targets[f].Length; i++)
                {
                    float gap = BoneGap(f, i, surface);
                    if (gap <= within) count++;
                    deepest = Mathf.Max(deepest, -gap);
                }
            return count;
        }

        void CloseFinger(int f, GripSurface surface)
        {
            var bones = Chain(f);
            var pose = targets[f];
            int n = bones.Length;
            if (n == 0) return;
            // Start open, or as open as there is room for (behind a shield's face the fingers start half closed).
            float best = float.MinValue;
            int bestStep = 0;
            bool clear = false;
            for (int k = 0; k <= 20 && !clear; k++)
            {
                StartAt(pose, k);
                float room = Clearance(f, 0, surface, false);
                clear = room > Skin;
                if (room > best) { best = room; bestStep = k; }
            }
            if (!clear)
            {
                StartAt(pose, bestStep); // no room at all: the pose that sinks in least
                return;
            }
            for (int i = 0; i < n; i++) Bend(f, i, Limits[Mathf.Min(i, 2)], surface, false);
        }

        static void StartAt(Quaternion[] pose, int k)
        {
            for (int i = 0; i < pose.Length; i++)
                pose[i] = Flex(i == 0 ? Mathf.Lerp(Open, Closed[0], k / 20f) : Closed[Mathf.Min(i, 2)] * Mathf.Min(1f, i == 1 ? k / 14f : k / 20f));
        }

        // Turns one joint from where it is until something beyond it touches: each step is as far as the gap allows.
        void Bend(int f, int joint, float limit, GripSurface surface, bool avoidFingers)
        {
            var bones = Chain(f);
            var pose = targets[f];
            float arm = bones[bones.Length - 1].endRadius;
            for (int i = joint; i < bones.Length; i++) arm += bones[i].length;
            Quaternion start = pose[joint];
            float bent = f < fingers.Length ? Signed(start) : 0f;
            float angle = bent;
            Quaternion origin = start * Quaternion.Inverse(Flex(bent));
            for (int step = 0; step < MaxSteps && angle < limit; step++)
            {
                pose[joint] = origin * Flex(angle);
                float room = Clearance(f, joint, surface, avoidFingers);
                if (room <= Skin) break;
                angle = Mathf.Min(limit, angle + Mathf.Clamp(room / arm * Mathf.Rad2Deg, 0.25f, 20f));
            }
            pose[joint] = origin * Flex(angle);
            // The last step can land a hair too far; ease back out.
            for (int back = 0; back < 12 && angle > bent && Clearance(f, joint, surface, avoidFingers) < 0f; back++)
            {
                angle = Mathf.Max(bent, angle - 0.25f);
                pose[joint] = origin * Flex(angle);
            }
        }

        static float Signed(Quaternion flex)
        {
            float angle = 2f * Mathf.Atan2(flex.x, flex.w) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(0f, angle);
        }

        void CloseThumb(GripSurface surface)
        {
            int f = fingers.Length;
            var pose = targets[f];
            Quaternion b0 = pose[0], b1 = pose[1], b2 = pose[2];
            float best = float.MinValue;
            // Down past the handle, then under it and forward, meeting or crossing the fingertips.
            for (int lean = 0; lean <= 50; lean += 10)
            {
                for (int drop = 135; drop >= 90; drop -= 15)
                {
                    if (!Curl(Under(drop, lean), surface)) continue;
                    Vector3 tip = ThumbTip();
                    float score = tip.z - 0.0012f * lean;
                    bool held = surface.IsEmpty || BoneGap(f, 2, surface) < 0.02f;
                    if (-tip.y > FarSide && held && score > best)
                    {
                        best = score;
                        b0 = pose[0]; b1 = pose[1]; b2 = pose[2];
                    }
                    break;
                }
            }
            if (best == float.MinValue && !surface.IsEmpty)
            {
                // Too big to go round: spread over its side, bent round whatever edge it reaches.
                for (int spread = 30; spread <= 90; spread += 20)
                {
                    if (!Curl(Beside(spread, -35f), surface)) continue;
                    float score = -ThumbTip().y * 10f - spread * 0.002f;
                    for (int i = 0; i < 3; i++)
                        if (BoneGap(f, i, surface) < 0.003f) score += 1f;
                    if (score <= best) continue;
                    best = score;
                    b0 = pose[0]; b1 = pose[1]; b2 = pose[2];
                }
            }
            pose[0] = b0; pose[1] = b1; pose[2] = b2;
        }

        // Bends the thumb's joints in turn from a clear start; false when the start isn't clear.
        bool Curl(Quaternion start, GripSurface surface)
        {
            int f = fingers.Length;
            var pose = targets[f];
            pose[0] = start;
            pose[1] = pose[2] = Quaternion.identity;
            if (Clearance(f, 0, surface, true) <= Skin) return false;
            for (int i = 0; i < 3; i++) Bend(f, i, ThumbLimits[i], surface, true);
            return true;
        }

        Vector3 ThumbTip()
        {
            int f = fingers.Length;
            Solve(f);
            return chain[2].position + chain[2].rotation * new Vector3(0f, 0f, thumb.bones[2].length);
        }

        // ---- Measuring ----

        // A bend at a joint, towards the pad of the finger or thumb.
        static Quaternion Flex(float degrees) => Quaternion.AngleAxis(degrees, Vector3.right);

        // The thumb pointing down past a handle, its pad facing the fingers; lean tips it away from the first finger.
        Quaternion Under(float drop, float lean) =>
            Quaternion.AngleAxis(-side * lean, Vector3.forward) * Flex(drop) * Quaternion.AngleAxis(180f, Vector3.forward);

        // The thumb spread out beside the palm.
        Quaternion Beside(float spread, float down) => Quaternion.AngleAxis(-side * spread, Vector3.up) * Flex(down);

        // Each joint of a finger in the hand's space, in the pose it is going to.
        void Solve(int f)
        {
            var pose = targets[f];
            Vector3 position = Vector3.zero;
            Quaternion rotation = Quaternion.identity;
            for (int i = 0; i < pose.Length; i++)
            {
                position += rotation * rest[f][i].position;
                rotation *= pose[i];
                chain[i] = new Pose(position, rotation);
            }
        }

        // Room left between the bones from `first` out and the surface (and the other fingers, for the thumb).
        float Clearance(int f, int first, GripSurface surface, bool avoidFingers)
        {
            var bones = Chain(f);
            Solve(f);
            float room = float.MaxValue;
            for (int i = first; i < bones.Length; i++)
            {
                Vector3 along = chain[i].rotation * Vector3.forward;
                for (int s = 1; s <= Samples; s++)
                {
                    float t = (float)s / Samples;
                    Vector3 p = chain[i].position + along * (bones[i].length * t);
                    float r = Mathf.Lerp(bones[i].startRadius, bones[i].endRadius, t);
                    if (!surface.IsEmpty) room = Mathf.Min(room, surface.Distance(p) - r);
                    if (!avoidFingers || s == 1) continue;
                    for (int b = 0; b < ballCount; b++)
                    {
                        Vector4 ball = fingerBalls[b];
                        room = Mathf.Min(room, (p - (Vector3)ball).magnitude - (r + ball.w) * 0.9f);
                    }
                }
            }
            return room;
        }

        float BoneGap(int f, int i, GripSurface surface)
        {
            var bone = Chain(f)[i];
            Solve(f);
            float gap = float.MaxValue;
            for (int s = 0; s <= Samples; s++)
            {
                float t = (float)s / Samples;
                Vector3 p = chain[i].position + chain[i].rotation * new Vector3(0f, 0f, bone.length * t);
                gap = Mathf.Min(gap, surface.Distance(p) - Mathf.Lerp(bone.startRadius, bone.endRadius, t));
            }
            return gap;
        }

        // The closed fingers as balls, for the thumb to rest on.
        void CollectBalls()
        {
            ballCount = 0;
            for (int f = 0; f < fingers.Length; f++)
            {
                var bones = Chain(f);
                Solve(f);
                for (int i = 0; i < bones.Length; i++)
                    for (int s = 0; s <= 3 && ballCount < fingerBalls.Length; s++)
                    {
                        Vector3 p = chain[i].position + chain[i].rotation * new Vector3(0f, 0f, bones[i].length * s / 3f);
                        fingerBalls[ballCount++] = new Vector4(p.x, p.y, p.z, Mathf.Lerp(bones[i].startRadius, bones[i].endRadius, s / 3f));
                    }
            }
        }
    }
}
