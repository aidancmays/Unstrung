using UnityEngine;

namespace Unstrung
{
    /// <summary>One arm or leg in world space: where its three joints are and how its two bones are turned.</summary>
    public struct LimbPose
    {
        /// <summary>The shoulder or hip, the elbow or knee, and the wrist or ankle.</summary>
        public Vector3 root, mid, end;
        /// <summary>Which way the elbow or knee points, square to the line from root to end.</summary>
        public Vector3 bend;
        /// <summary>The bones' rotations: +Z along the bone toward the hand or foot, +Y the way the joint points.</summary>
        public Quaternion upper, lower;
        /// <summary>How far away the end is against how long the limb is. Over 1 the limb is straight and stretched.</summary>
        public float stretch;
    }

    /// <summary>Bends a two-bone limb so that it reaches from its root to its end. Free of scene state.</summary>
    public static class LimbSolver
    {
        /// <param name="pole">Which way the joint should point (any length).</param>
        /// <param name="last">Which way it pointed last frame, for when the limb lies along the pole. Zero = none.</param>
        /// <param name="outward">The way it swings instead when it would go through the floor.</param>
        /// <param name="floor">Height along <paramref name="up"/> the joint stays above, where it can.</param>
        /// <param name="soft">Share of its length over which the limb eases into being straight, so that the joint doesn't snap
        /// in and out as the end passes the limb's full reach. It then keeps a slight bend. 0 = off.</param>
        public static LimbPose Solve(Vector3 root, Vector3 end, float upper, float lower, Vector3 pole, Vector3 last,
            Vector3 outward, Vector3 up, float floor, float soft = 0f)
        {
            Vector3 line = end - root;
            float distance = line.magnitude;
            Vector3 along = distance > 1e-5f ? line / distance : -up;
            float length = upper + lower;
            float stretch = distance / length;

            // Near the pole's own direction the bend is undefined, so it leans on last frame's there.
            Vector3 bend = Vector3.ProjectOnPlane(pole.normalized, along);
            float sure = Mathf.Clamp01(bend.magnitude / 0.3f);
            if (sure < 1f && last != Vector3.zero) bend += Vector3.ProjectOnPlane(last, along) * (1f - sure);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(outward, along);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right);
            bend.Normalize();

            float near = upper / length * distance, off = 0f;
            // Straightening, the last of the bend goes ever faster with the distance; softened, it never quite goes.
            float bent = soft > 0f && stretch > 1f - soft ? 1f - soft * Mathf.Exp(-(stretch - 1f + soft) / soft) : stretch;
            if (bent < 1f)
            {
                // Closer than the bones can fold to, the joint sits as far out as the longer bone.
                float reach = Mathf.Max(bent * length, Mathf.Abs(upper - lower) + 1e-4f);
                near = (reach * reach + upper * upper - lower * lower) / (2f * reach);
                off = Mathf.Sqrt(Mathf.Max(0f, upper * upper - near * near));
                if (bent < stretch) near *= stretch / bent;
            }
            Vector3 foot = root + along * near;
            if (off > 0f && Vector3.Dot(foot + bend * off, up) < floor)
                bend = Lift(foot, bend, off, along, outward, up, floor);

            var pose = new LimbPose { root = root, end = end, mid = foot + bend * off, bend = bend, stretch = stretch };
            pose.upper = Look(pose.mid - root, along, bend);
            pose.lower = Look(end - pose.mid, along, bend);
            return pose;
        }

        // Turns the bend toward the outside only as far as it takes to clear the floor.
        static Vector3 Lift(Vector3 foot, Vector3 bend, float off, Vector3 along, Vector3 outward, Vector3 up, float floor)
        {
            Vector3 high = Vector3.ProjectOnPlane(up, along);
            Vector3 side = Vector3.ProjectOnPlane(outward, along);
            // Out to the side if that clears it, else up.
            Vector3 clear = side.sqrMagnitude > 1e-6f ? side.normalized : high.normalized;
            if (Vector3.Dot(foot + clear * off, up) < floor)
            {
                if (high.sqrMagnitude < 1e-6f) return bend;
                clear = (clear * 0.05f + high.normalized).normalized;
            }
            float angle = Vector3.SignedAngle(bend, clear, along), from = 0f, to = 1f;
            for (int i = 0; i < 12; i++)
            {
                float mid = (from + to) * 0.5f;
                if (Vector3.Dot(foot + Quaternion.AngleAxis(angle * mid, along) * bend * off, up) < floor) from = mid;
                else to = mid;
            }
            return Quaternion.AngleAxis(angle * to, along) * bend;
        }

        static Quaternion Look(Vector3 bone, Vector3 along, Vector3 bend) =>
            Quaternion.LookRotation(bone.sqrMagnitude > 1e-8f ? bone : along, bend);
    }
}
