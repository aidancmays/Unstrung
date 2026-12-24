using UnityEngine;

namespace Unstrung
{
    /// <summary>The rig's arithmetic, kept free of scene state so it can be tested.</summary>
    public static class LimbMath
    {
        /// <summary>The left-hand twin of a right-side offset (X flipped).</summary>
        public static Vector3 Mirror(Vector3 right) => new Vector3(-right.x, right.y, right.z);

        /// <summary>An arm swing for a hand carried in front: <paramref name="forward"/> metres ahead (behind below 0), rising as it
        /// comes forward since the elbow is bent.</summary>
        public static Vector3 CarriedSwing(float forward) => new Vector3(0f, Mathf.Max(0f, forward) * 0.4f, forward);

        /// <summary>Offset for one side: +1 = right (as given), -1 = left (mirrored).</summary>
        public static Vector3 Side(Vector3 right, int side) => side < 0 ? Mirror(right) : right;

        /// <summary>Frame-rate independent ease factor: how far to move toward a target this frame.</summary>
        public static float Ease(float rate, float deltaTime) => rate <= 0f ? 0f : 1f - Mathf.Exp(-rate * Mathf.Max(0f, deltaTime));

        /// <summary>Lift over a step: 0 at both ends, 1 at the middle (a parabola). t is clamped to 0..1.</summary>
        public static float StepArc(float t)
        {
            t = Mathf.Clamp01(t);
            return 4f * t * (1f - t);
        }

        /// <summary>Where a stepping foot is: eased from <paramref name="from"/> to <paramref name="to"/> and lifted by the arc.</summary>
        public static Vector3 StepPoint(Vector3 from, Vector3 to, float t, float height, Vector3 up)
        {
            t = Mathf.Clamp01(t);
            float eased = t * t * (3f - 2f * t);
            return Vector3.Lerp(from, to, eased) + up * (StepArc(t) * height);
        }

        /// <summary>As <see cref="StepArc"/>, but it leaves the ground gently, and is highest sooner the nearer <paramref name="early"/> is to 1.</summary>
        public static float EarlyArc(float t, float early)
        {
            t = Mathf.Clamp01(t);
            return StepArc(Mathf.Lerp(t, t * (2f - t), early)) * Mathf.SmoothStep(0f, 1f, t / Mathf.Lerp(0.12f, 0.25f, early));
        }

        /// <summary>A foot swinging through in a stride; running (1) it comes up high behind, walking (0) it passes low.</summary>
        public static Vector3 StridePoint(Vector3 from, Vector3 to, float t, float height, float run, Vector3 up)
        {
            t = Mathf.Clamp01(t);
            float eased = t * t * (3f - 2f * t);
            return Vector3.Lerp(from, to, eased) + up * (EarlyArc(t, run) * height);
        }

        /// <summary>
        /// How far a foot is through its swing (0..1) at a stride phase, or -1 while it stands. It lands where
        /// <see cref="StepPhase"/> says and stands for <paramref name="contact"/> of the stride.
        /// </summary>
        public static float SwingTime(float phase, int side, float contact)
        {
            float since = Mathf.Repeat(phase - (side > 0 ? 0.25f : 0.75f), 1f);
            return since < contact ? -1f : (since - contact) / (1f - contact);
        }

        /// <summary>How far a foot is through its time on the ground (0..1) at a stride phase; 1 or more once it is off it.</summary>
        public static float StandTime(float phase, int side, float contact) =>
            Mathf.Repeat(phase - (side > 0 ? 0.25f : 0.75f), 1f) / contact;

        /// <summary>
        /// Degrees a foot is tipped forward in a stride (+ = heel up, about the toe; - = toe up, about the heel). It lands on the
        /// heel tipped back by <paramref name="strike"/>, slaps flat, lifts its heel from <paramref name="heelOff"/> of the
        /// <paramref name="stand"/> on until it pushes off the toe at <paramref name="push"/>, kicks up a further
        /// <paramref name="kick"/> in the <paramref name="swing"/> (-1 = standing) and brings the toe up again to land.
        /// </summary>
        public static float FootRoll(float stand, float swing, float strike, float push, float kick, float heelOff)
        {
            if (swing < 0f)
            {
                float down = 1f - Mathf.Clamp01(stand / 0.22f);
                float rise = Mathf.Clamp01((stand - heelOff) / (1f - heelOff));
                return push * Mathf.Pow(rise, 1.5f) - strike * down;
            }
            return push * (1f - Mathf.SmoothStep(0f, 1f, swing / 0.65f)) + kick * StepArc(swing / 0.6f)
                - strike * Mathf.SmoothStep(0f, 1f, (swing - 0.5f) / 0.4f);
        }

        /// <summary>
        /// Share of a stride by which the second foot lands after the first. Half ahead or back; a side step's trailing foot closes up
        /// right after the leading one, so the two never have to pass. <paramref name="sideways"/>: 0 = ahead or back, 1 = straight to the side.
        /// </summary>
        public static float FollowStep(float sideways) => Mathf.Lerp(0.5f, 0.2f, Mathf.Abs(sideways));

        /// <summary>
        /// How far from the middle a foot steps so that it keeps clear of the other one, moving <paramref name="way"/> (in the
        /// character's space) in strides of <paramref name="stride"/> metres. At rest it is <paramref name="rest"/> out.
        /// </summary>
        public static float StepWidth(float rest, Vector3 way, float stride)
        {
            way.y = 0f;
            if (way.sqrMagnitude < 1e-6f) return rest;
            way.Normalize();
            float across = Mathf.Abs(way.x), closing = 0.5f * stride * across * FollowStep(across * across);
            // Diagonally the feet pass each other at an angle; straight to the side they only close up.
            return Mathf.Min(rest / Mathf.Max(0.01f, Mathf.Abs(way.z)), rest + closing);
        }

        /// <summary>
        /// <paramref name="foot"/> moved along the ground so that it is at least <paramref name="clear"/> metres from
        /// <paramref name="other"/>, going round it on the <paramref name="outward"/> side.
        /// </summary>
        public static Vector3 KeepApart(Vector3 foot, Vector3 other, float clear, Vector3 outward, Vector3 up)
        {
            Vector3 apart = Vector3.ProjectOnPlane(foot - other, up);
            float distance = apart.magnitude;
            if (distance >= clear) return foot;
            // Leaning outward, so that a foot heading straight over the other one doesn't flip from one side of it to the other.
            Vector3 way = apart + outward * (0.5f * (clear - distance));
            return foot - apart + (way.sqrMagnitude > 1e-8f ? way.normalized : outward) * clear;
        }

        /// <summary>
        /// Metres a full stride covers: longer the faster, shorter going backwards (<paramref name="way"/>, in the character's
        /// space) and shorter still sideways.
        /// </summary>
        public static float StrideLength(float speed, float still, float perSpeed, float extra, Vector3 way)
        {
            float length = still + perSpeed * speed + extra;
            way.y = 0f;
            if (way.sqrMagnitude < 1e-6f) return Mathf.Max(0.1f, length);
            way.Normalize();
            float share = Mathf.Lerp(way.z < 0f ? 0.75f : 1f, 0.6f, way.x * way.x);
            return Mathf.Max(0.1f, length * share);
        }

        /// <summary>Distance between two points ignoring height along <paramref name="up"/>.</summary>
        public static float FlatDistance(Vector3 a, Vector3 b, Vector3 up) => Vector3.ProjectOnPlane(a - b, up).magnitude;

        /// <summary>True when a planted limb has fallen far enough behind its rest place to step.</summary>
        public static bool NeedsStep(Vector3 planted, Vector3 home, Vector3 up, float stepDistance) =>
            FlatDistance(planted, home, up) > stepDistance;

        /// <summary>
        /// Which of a pair steps now: -1 = left, +1 = right, 0 = neither. Only one of a pair is in the air at a time, and
        /// the one furthest beyond the threshold goes first.
        /// </summary>
        public static int ChooseStepper(float leftDistance, float rightDistance, float threshold, bool leftStepping, bool rightStepping)
        {
            if (leftStepping || rightStepping) return 0;
            bool left = leftDistance > threshold;
            bool right = rightDistance > threshold;
            if (left && right) return leftDistance >= rightDistance ? -1 : 1;
            return left ? -1 : right ? 1 : 0;
        }

        /// <summary>
        /// How far ahead of its rest place a step should land so the foot ends up beside the body rather than behind
        /// it: the ground the body covers in about one step, flattened along <paramref name="up"/>.
        /// </summary>
        public static Vector3 Lead(Vector3 velocity, float stepTime, Vector3 up) => Vector3.ProjectOnPlane(velocity, up) * stepTime;

        /// <summary>
        /// <see cref="Lead"/> scaled and held to at most <paramref name="max"/>, so fast movement doesn't throw feet far
        /// out in front.
        /// </summary>
        public static Vector3 LeadClamped(Vector3 velocity, float stepTime, Vector3 up, float scale, float max) =>
            Vector3.ClampMagnitude(Lead(velocity, stepTime, up) * scale, Mathf.Max(0f, max));

        /// <summary>
        /// Where a foot hangs in the air, in root space: its rest place pulled in toward the middle by
        /// <paramref name="tuck"/> (0 = where it stands, 1 = right under the centre) and lifted by <paramref name="lift"/>.
        /// No movement lead, so a jump forward keeps the feet under the body.
        /// </summary>
        public static Vector3 Tucked(Vector3 rest, float tuck, float lift)
        {
            float keep = 1f - Mathf.Clamp01(tuck);
            return new Vector3(rest.x * keep, rest.y + lift, rest.z * keep);
        }

        /// <summary>
        /// Walking bob at bob phase <paramref name="phase"/> (0..2, see <see cref="AdvanceBobPhase"/>): a smooth dip once
        /// per cycle (y, down to -<paramref name="dip"/>, i.e. once every other footstep) and a sway to one side and back
        /// over two cycles (x, by <paramref name="sway"/>), together a lazy figure 8. Pure sines: no cusps anywhere,
        /// including where the phase wraps, and zero at phase 0 so it starts and stops from rest.
        /// </summary>
        public static Vector3 Bob(float phase, float dip, float sway)
        {
            float a = phase * Mathf.PI;
            return new Vector3(Mathf.Sin(a) * sway, -dip * 0.5f * (1f - Mathf.Cos(a * 2f)), 0f);
        }

        /// <summary>
        /// Advances the bob phase with distance walked: one dip per <paramref name="cycleLength"/> metres, wrapping at 2
        /// (one full sway). Feed it a smoothed speed so speed changes never jump the phase.
        /// </summary>
        public static float AdvanceBobPhase(float phase, float speed, float cycleLength, float deltaTime)
        {
            if (cycleLength <= 0f) return phase;
            phase += Mathf.Max(0f, speed) * Mathf.Max(0f, deltaTime) / cycleLength;
            return phase - 2f * Mathf.Floor(phase * 0.5f);
        }

        /// <summary>
        /// How strong the bob is (0 = none): speed against the speed a stride is tuned for, up to
        /// <paramref name="maxBoost"/> times for running, and none in the air.
        /// </summary>
        public static float BobStrength(float speed, float fullSpeed, float maxBoost, bool airborne)
        {
            if (airborne || fullSpeed <= 0f) return 0f;
            return Mathf.Clamp(speed / fullSpeed, 0f, Mathf.Max(0f, maxBoost));
        }

        /// <summary>
        /// The stride phase (0..1, two steps) that goes with a foot <paramref name="t"/> of the way through its step: the
        /// right foot lands at 0.25 and the left at 0.75, so arms and bob keep time with the feet at any speed.
        /// </summary>
        public static float StepPhase(int side, float t) =>
            Mathf.Repeat((side > 0 ? 0.25f : 0.75f) - 0.5f * (1f - Mathf.Clamp01(t)), 1f);

        /// <summary>Moves the stride phase forward (never back) to <paramref name="target"/>, by at most <paramref name="most"/>.</summary>
        public static float FollowPhase(float phase, float target, float most)
        {
            float ahead = Mathf.Repeat(target - phase + 0.25f, 1f) - 0.25f;
            return Mathf.Repeat(phase + Mathf.Clamp(ahead, 0f, most), 1f);
        }

        /// <summary>
        /// How much a stride shows (0 standing still, 1 at a full walk): speed against the speed a stride is tuned for.
        /// </summary>
        public static float Stride(float speed, float fullSpeed) => fullSpeed <= 0f ? 0f : Mathf.Clamp01(speed / fullSpeed);

        /// <summary>Pitch in degrees (+ = down) of a direction given in some root's local space.</summary>
        public static float PitchOf(Vector3 localForward)
        {
            if (localForward.sqrMagnitude < 1e-8f) return 0f;
            localForward.Normalize();
            return -Mathf.Asin(Mathf.Clamp(localForward.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        /// <summary>Yaw in degrees (+ = right) of a direction given in some root's local space.</summary>
        public static float YawOf(Vector3 localForward)
        {
            if (localForward.x * localForward.x + localForward.z * localForward.z < 1e-8f) return 0f;
            return Mathf.Atan2(localForward.x, localForward.z) * Mathf.Rad2Deg;
        }

        /// <summary>Pulls <paramref name="target"/> back toward <paramref name="origin"/> so it is at most <paramref name="reach"/> away.</summary>
        public static Vector3 ClampReach(Vector3 origin, Vector3 target, float reach)
        {
            Vector3 offset = target - origin;
            float length = offset.magnitude;
            if (reach < 0f || length <= reach || length < 1e-6f) return target;
            return origin + offset * (reach / length);
        }
    }
}
