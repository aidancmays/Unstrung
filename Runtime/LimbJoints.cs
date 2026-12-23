using UnityEngine;

namespace Unstrung
{
    /// <summary>
    /// The arms and legs a <see cref="LimbRig"/>'s floating parts would hang from: a shoulder, elbow and wrist for each
    /// hand and a hip, knee and ankle for each foot, worked out from where the rig has put the parts. Read them
    /// (<see cref="Arm"/>, <see cref="Leg"/>) to turn a sleeve, a thigh or a skinned mesh.
    /// <para>With <see cref="Connected"/> above 0 the body also moves as if it hung on those limbs: the shoulders turn
    /// with the arms, it leans after a reach and shifts onto the standing foot. The hands and feet are never held back:
    /// a part further away than its limb is long stretches the limb and the body leans as far as it is let.</para>
    /// </summary>
    [DefaultExecutionOrder(510)] // right after the rig (500)
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LimbRig))]
    public sealed class LimbJoints : MonoBehaviour
    {
        [Header("Arms (right side; the left mirrors it)")]
        [Tooltip("The shoulder, in the body's space.")]
        [SerializeField] Vector3 shoulder = new Vector3(0.165f, 0.25f, -0.005f);
        [Tooltip("Where the wrist is on the hand, in the hand's space.")]
        [SerializeField] Vector3 wrist = new Vector3(0f, 0f, -0.06f);
        [Min(0.01f)] [SerializeField] float upperArm = 0.25f;
        [Min(0.01f)] [SerializeField] float forearm = 0.24f;
        [Tooltip("Which way the elbow points, in the body's space.")]
        [SerializeField] Vector3 elbowPole = new Vector3(0.5f, -0.35f, -0.8f);

        [Header("Legs (right side; the left mirrors it)")]
        [Tooltip("The hip, in the body's space.")]
        [SerializeField] Vector3 hip = new Vector3(0.09f, -0.28f, 0f);
        [Tooltip("Where the ankle is on the foot, in the foot's space.")]
        [SerializeField] Vector3 ankle = new Vector3(0f, 0.12f, -0.02f);
        [Min(0.01f)] [SerializeField] float thigh = 0.34f;
        [Min(0.01f)] [SerializeField] float shin = 0.33f;
        [Tooltip("Times as long as that the legs are.")]
        [Min(0.01f)] [SerializeField] float legLength = 1f;
        [Tooltip("Which way the knee points, in the body's space.")]
        [SerializeField] Vector3 kneePole = new Vector3(0.15f, 0.1f, 1f);
        [Tooltip("Knees and elbows stay at least this far above the lowest of their limb's part and root (they swing out to the side instead).")]
        [Min(0f)] [SerializeField] float clearance = 0.04f;

        [Header("Body")]
        [Tooltip("How much the body moves with its hidden arms and legs. 0 = not at all.")]
        [Range(0f, 1f)] [SerializeField] float connected = 1f;
        [Tooltip("How strongly the hands' pull tips the body forward, turns the shoulders and tips it sideways.")]
        [SerializeField] Vector3 pull = new Vector3(0.6f, 5f, 0.7f);
        [Tooltip("The furthest it goes each way (degrees), however far a hand reaches.")]
        [SerializeField] Vector3 most = new Vector3(18f, 28f, 14f);
        [Tooltip("A hand further than this from its rest place (metres) hardly pulls any harder.")]
        [Min(0.05f)] [SerializeField] float pullRange = 0.6f;
        [Tooltip("Metres the body slides after a reach, at most.")]
        [Min(0f)] [SerializeField] float reachShift = 0.07f;
        [Tooltip("Metres and degrees the body goes over the standing foot while the other steps.")]
        [Min(0f)] [SerializeField] float weightShift = 0.025f;
        [Min(0f)] [SerializeField] float weightTilt = 2.5f;
        [Tooltip("Metres the body sinks, at most, when the feet are further away than the legs are long.")]
        [Min(0f)] [SerializeField] float legSink = 0.05f;
        [Tooltip("How far the feet tip toward the knee above them (0 = always flat): up on the toe behind, on the heel in front.")]
        [Range(0f, 1f)] [SerializeField] float footRoll = 0.7f;
        [Tooltip("Degrees the shin leans before the foot starts to tip, and the most it tips.")]
        [SerializeField] Vector2 rollRange = new Vector2(18f, 45f);
        [Tooltip("Where the heel and toe touch the ground, metres ahead of the foot's pivot.")]
        [SerializeField] Vector2 heelToe = new Vector2(-0.08f, 0.13f);
        [Tooltip("How quickly the body follows.")]
        [Min(1f)] [SerializeField] float follow = 11f;

        Vector3 lean, shift;
        readonly Vector2[] tips = new Vector2[2];

        /// <summary>How much the body moves with its hidden arms and legs (0..1).</summary>
        public float Connected
        {
            get => connected;
            set => connected = Mathf.Clamp01(value);
        }

        /// <summary>Times as long as Thigh and Shin the legs are, on top of the rig's Size.</summary>
        public float LegLength
        {
            get => legLength;
            set => legLength = Mathf.Max(0.01f, value);
        }

        LimbRig rig;
        readonly LimbPose[] arms = new LimbPose[2], legs = new LimbPose[2];
        readonly Vector3[] bends = new Vector3[4];

        /// <summary>One arm (Left or Right) as of the last frame, in world space.</summary>
        public LimbPose Arm(int side) => arms[side < 0 ? 0 : 1];

        /// <summary>One leg (Left or Right) as of the last frame, in world space.</summary>
        public LimbPose Leg(int side) => legs[side < 0 ? 0 : 1];

        void LateUpdate()
        {
            Solve();
            Follow(Time.deltaTime);
        }

        void OnDisable()
        {
            lean = shift = Vector3.zero;
            if (rig == null) return;
            rig.SetBodyOffset(Vector3.zero, Quaternion.identity, Vector3.zero);
            for (int i = 0; i < 2; i++)
            {
                tips[i] = Vector2.zero;
                rig.SetFootTilt(i == 0 ? LimbRig.Left : LimbRig.Right, 0f, 0f, 0f);
            }
        }

        /// <summary>
        /// Moves the body after its limbs; the rig shows it the next time it moves. Called every frame. Works from where
        /// the pose alone puts the body, so the body's own lean never feeds back into it.
        /// </summary>
        public void Follow(float dt)
        {
            if (rig == null) rig = GetComponent<LimbRig>();
            if (rig.Body == null) return;
            Quaternion facing = rig.BodyRestRotation, toBody = Quaternion.Inverse(facing);
            Vector3 up = rig.Frame.up, hips = new Vector3(0f, hip.y, hip.z);
            Vector3 torque = Vector3.zero, reach = Vector3.zero, over = Vector3.zero;
            float far = 0f, tilt = 0f;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? LimbRig.Left : LimbRig.Right;
                Transform hand = i == 0 ? rig.LeftHand : rig.RightHand, foot = i == 0 ? rig.LeftFoot : rig.RightFoot;
                if (hand != null)
                {
                    Vector3 away = Soft(toBody * (hand.position - rig.HandRest(side)), pullRange);
                    torque += Vector3.Cross(LimbMath.Side(shoulder, side) - hips, away);
                    reach += away * 0.5f;
                }
                if (foot != null)
                {
                    float lift = rig.FootLift(side);
                    over -= rig.Frame.right * (side * lift * weightShift);
                    tilt += side * lift * weightTilt; // the hip of the lifted leg goes up, the body leans over the other
                    Vector3 joint = rig.BodyRest + facing * Vector3.Scale(LimbMath.Side(hip, side), rig.Body.localScale);
                    Vector3 end = rig.FootRest(side) + rig.FootRestRotation(side) * LimbMath.Side(ankle, side) * rig.Size;
                    Tip(i, side, end, dt);
                    far += Mathf.Max(0f, (end - joint).magnitude - (thigh + shin) * legLength * rig.Size) * 0.5f;
                }
            }
            if (rig.Airborne) far = 0f;
            Vector3 turn = Vector3.Scale(torque, pull) * Mathf.Rad2Deg;
            turn.z += tilt;
            for (int axis = 0; axis < 3; axis++) turn[axis] = most[axis] <= 0f ? 0f : most[axis] * (float)System.Math.Tanh(turn[axis] / most[axis]);
            Vector3 slide = Vector3.ProjectOnPlane(facing * Soft(reach * 0.3f, reachShift), up) + over - up * Soft(far, legSink);
            float k = LimbMath.Ease(follow, dt);
            lean = Vector3.Lerp(lean, turn * connected, k);
            shift = Vector3.Lerp(shift, slide * connected, k);
            Quaternion local = Quaternion.AngleAxis(lean.magnitude, lean.sqrMagnitude > 1e-8f ? lean : Vector3.up);
            rig.SetBodyOffset(shift, facing * local * toBody, Vector3.Scale(hips, rig.Body.localScale));
        }

        // Tips a foot toward its knee: the shin leaning forward lifts the heel, leaning back lifts the toe.
        void Tip(int i, int side, Vector3 from, float dt)
        {
            Vector3 shinWay = Quaternion.Inverse(rig.FootRestRotation(side)) * (legs[i].mid - from);
            float along = Mathf.Max(shinWay.y, 0.02f);
            float forward = Beyond(Mathf.Atan2(shinWay.z, along) * Mathf.Rad2Deg), sideways = Beyond(-Mathf.Atan2(shinWay.x, along) * Mathf.Rad2Deg);
            float strength = footRoll * connected;
            tips[i] = Vector2.Lerp(tips[i], new Vector2(forward, sideways * 0.4f) * strength, LimbMath.Ease(follow * 1.5f, dt));
            rig.SetFootTilt(side, tips[i].x, tips[i].y, tips[i].x > 0f ? heelToe.y : heelToe.x);
        }

        float Beyond(float degrees) => Mathf.Sign(degrees) * Soft(Mathf.Max(0f, Mathf.Abs(degrees) - rollRange.x), rollRange.y);

        // Full strength near zero, never more than `limit`.
        static float Soft(float value, float limit) => limit <= 0f ? 0f : limit * (float)System.Math.Tanh(value / limit);

        static Vector3 Soft(Vector3 value, float limit)
        {
            float length = value.magnitude;
            return length < 1e-6f ? Vector3.zero : value * (Soft(length, limit) / length);
        }

        /// <summary>Works the joints out again from the parts as they are now. Called every frame.</summary>
        public void Solve()
        {
            if (rig == null) rig = GetComponent<LimbRig>();
            if (rig.Body == null) return;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? LimbRig.Left : LimbRig.Right;
                arms[i] = Limb(i, side, i == 0 ? rig.LeftHand : rig.RightHand, shoulder, wrist, upperArm * rig.Size, forearm * rig.Size, elbowPole);
                legs[i] = Limb(2 + i, side, i == 0 ? rig.LeftFoot : rig.RightFoot, hip, ankle, thigh * legLength * rig.Size, shin * legLength * rig.Size, kneePole);
            }
        }

        LimbPose Limb(int index, int side, Transform part, Vector3 rootAt, Vector3 endAt, float upper, float lower, Vector3 pole)
        {
            if (part == null) return default;
            Transform body = rig.Body;
            Vector3 up = rig.Frame.up;
            Vector3 root = body.TransformPoint(LimbMath.Side(rootAt, side));
            Vector3 end = part.TransformPoint(LimbMath.Side(endAt, side));
            Vector3 bend = body.rotation * LimbMath.Side(pole, side);
            float floor = Mathf.Min(Vector3.Dot(root, up), Vector3.Dot(end, up)) + clearance;
            LimbPose pose = LimbSolver.Solve(root, end, upper, lower, bend, bends[index], rig.Frame.right * side, up, floor);
            bends[index] = pose.bend;
            return pose;
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying) Solve();
            for (int i = 0; i < 2; i++)
            {
                Draw(arms[i], Color.cyan);
                Draw(legs[i], Color.yellow);
            }
        }

        static void Draw(in LimbPose pose, Color colour)
        {
            Gizmos.color = pose.stretch > 1f ? Color.red : colour;
            Gizmos.DrawLine(pose.root, pose.mid);
            Gizmos.DrawLine(pose.mid, pose.end);
            Gizmos.DrawWireSphere(pose.root, 0.025f);
            Gizmos.DrawWireSphere(pose.mid, 0.02f);
            Gizmos.DrawWireSphere(pose.end, 0.015f);
        }
#endif
    }
}
