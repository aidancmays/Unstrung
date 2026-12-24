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

        [Tooltip("Degrees the shin can lean forward and back over the foot before the foot tips with it. 0 = a foot is never turned.")]
        [SerializeField] Vector2 ankleRange;
        [Tooltip("Times the leg's length a foot can be from the hip before it is drawn in. 0 = as far as it likes.")]
        [Min(0f)] [SerializeField] float footReach;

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

        /// <summary>
        /// Degrees the shin can lean forward (x) and back (y) over the foot. Further than that the foot tips with it, about the
        /// toe or heel, so that it always points at a knee it could hang from. Zero = feet are never turned.
        /// </summary>
        public Vector2 AnkleRange
        {
            get => ankleRange;
            set => ankleRange = Vector2.Max(Vector2.zero, value);
        }

        /// <summary>Times the leg's length a foot can be from the hip before it is drawn in. 0 = as far as it likes.</summary>
        public float FootReach
        {
            get => footReach;
            set => footReach = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Sleeve ends on a hand (Left or Right): they turn about the wrist to point up the forearm, while the hand stays as it
        /// is. The way they are turned when given is straight on the hand (its -Z up the arm). Null = none.
        /// </summary>
        public void SetSleeves(int side, Transform[] sleeves)
        {
            int i = side < 0 ? 0 : 1;
            TurnSleeves(i, Quaternion.identity);
            this.sleeves[i] = sleeves ?? System.Array.Empty<Transform>();
            sleeveRests[i] = System.Array.ConvertAll(this.sleeves[i], s => new Pose(s.localPosition, s.localRotation));
        }

        /// <summary>Degrees a sleeve turns with the forearm all the way, and the most it turns however far the wrist bends.</summary>
        public Vector2 SleeveRange { get; set; } = FreeSleeves;

        /// <summary>What <see cref="SleeveRange"/> is unless set.</summary>
        public static readonly Vector2 FreeSleeves = new Vector2(35f, 55f);

        readonly Transform[][] sleeves = { System.Array.Empty<Transform>(), System.Array.Empty<Transform>() };
        readonly Pose[][] sleeveRests = { System.Array.Empty<Pose>(), System.Array.Empty<Pose>() };

        const float Straightening = 0.05f; // share of a limb's length over which its elbow or knee eases straight

        LimbRig rig;
        readonly LimbPose[] arms = new LimbPose[2], legs = new LimbPose[2];
        readonly Vector3[] bends = new Vector3[4];
        readonly Quaternion[] shinTips = { Quaternion.identity, Quaternion.identity };
        float lastDt;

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
            lastDt = 0f;
            if (rig == null) return;
            rig.SetBodyOffset(Vector3.zero, Quaternion.identity, Vector3.zero);
            for (int i = 0; i < 2; i++)
            {
                TurnSleeves(i, Quaternion.identity);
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
            lastDt = dt;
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
                arms[i] = Limb(i, side, i == 0 ? rig.LeftHand : rig.RightHand, shoulder, wrist, upperArm * rig.Size, forearm * rig.Size, rig.Body.rotation * LimbMath.Side(elbowPole, side));
                legs[i] = Leg(i, side, i == 0 ? rig.LeftFoot : rig.RightFoot);
                if (sleeves[i].Length > 0) TurnSleeves(i, SleeveTurn(i == 0 ? rig.LeftHand : rig.RightHand, arms[i]));
            }
        }

        Quaternion SleeveTurn(Transform hand, in LimbPose arm)
        {
            if (hand == null || connected <= 0f) return Quaternion.identity;
            Vector3 upArm = hand.InverseTransformDirection(arm.mid - arm.end);
            float angle = Vector3.Angle(Vector3.back, upArm);
            Vector3 axis = Vector3.Cross(Vector3.back, upArm);
            if (axis.sqrMagnitude < 1e-10f) return Quaternion.identity;
            float turn = angle, free = SleeveRange.x, more = SleeveRange.y - free;
            if (turn > free) turn = more <= 0f ? free : free + Soft(turn - free, more);
            // A hand folded right back on its arm has no one way to turn; it goes back to straight before that.
            turn *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(120f, 175f, angle));
            return Quaternion.AngleAxis(turn * connected, axis);
        }

        void TurnSleeves(int i, Quaternion turn)
        {
            // A little up the arm from the wrist, where the end of the hand stays inside the sleeve however far it turns.
            Vector3 about = LimbMath.Side(wrist, i == 0 ? LimbRig.Left : LimbRig.Right) + Vector3.back * 0.022f;
            for (int s = 0; s < sleeves[i].Length; s++)
            {
                if (sleeves[i][s] == null) continue;
                Pose rest = sleeveRests[i][s];
                sleeves[i][s].SetLocalPositionAndRotation(about + turn * (rest.position - about), turn * rest.rotation);
            }
        }

        LimbPose Leg(int i, int side, Transform foot)
        {
            float upper = thigh * legLength * rig.Size, lower = shin * legLength * rig.Size;
            LimbPose leg = Limb(2 + i, side, foot, hip, ankle, upper, lower, KneeWay(side), Kneel(side));
            if (foot == null) return leg;
            float free = footReach - ReachSoft;
            if (footReach > 0f && leg.stretch > free)
            {
                // Eased over the last of the reach, so that a foot doesn't run into the end of its leg.
                float reach = free + ReachSoft * (1f - Mathf.Exp((free - leg.stretch) / ReachSoft));
                foot.position += (leg.root - leg.end) * (1f - reach / leg.stretch);
                leg = Limb(2 + i, side, foot, hip, ankle, upper, lower, KneeWay(side), Kneel(side));
            }
            if (ankleRange == Vector2.zero) return leg;
            // Tipping the foot moves the ankle and so the knee a little; twice is close enough.
            Vector3 at = foot.position;
            Quaternion flat = foot.rotation, tip = Quaternion.identity;
            for (int pass = 0; pass < 2; pass++)
            {
                Quaternion more = TipWithShin(foot, leg);
                if (more == Quaternion.identity) break;
                tip *= more;
                Place(foot, at, flat, tip);
                leg = Limb(2 + i, side, foot, hip, ankle, upper, lower, KneeWay(side), Kneel(side));
            }
            // Eased, so a foot swinging through under a low body doesn't snap round.
            if (lastDt > 0f) tip = Quaternion.Slerp(shinTips[i], tip, LimbMath.Ease(TipRate, lastDt));
            shinTips[i] = tip;
            Place(foot, at, flat, tip);
            leg = Limb(2 + i, side, foot, hip, ankle, upper, lower, KneeWay(side), Kneel(side));
            return leg;
        }

        const float ReachSoft = 0.04f, TipRate = 30f, SoleHalfWidth = 0.045f, ToeTip = 0.035f, KneeHalfWidth = 0.07f;

        // Which way a knee points: ahead of the body, but not down into the ground because the body leans over it. Lying
        // down, ahead of the body is the ground, and the leg swings out to the side from there.
        Vector3 KneeWay(int side)
        {
            Vector3 way = rig.Body.rotation * LimbMath.Side(kneePole, side), up = rig.Frame.up;
            return way - up * (Mathf.Min(0f, Vector3.Dot(way, up)) * Upright);
        }

        // 1 = on its feet, however far it leans, 0 = lying down.
        float Upright => Mathf.InverseLerp(0.35f, 0.7f, Vector3.Dot(rig.Body.up, rig.Frame.up));

        // How low a knee may go: on its feet, down to the ground the foot stands on, below an ankle that is up on its toe.
        float Kneel(int side) =>
            Vector3.Dot(rig.FootRest(side), rig.Frame.up) + KneeHalfWidth * rig.Size + (1f - Upright);

        // How much further a foot must turn, in its own space, after a shin that leans further over it than an ankle bends.
        Quaternion TipWithShin(Transform foot, in LimbPose leg)
        {
            Vector3 shinWay = foot.InverseTransformDirection(leg.mid - leg.end);
            float angle = Vector3.Angle(Vector3.up, shinWay);
            Vector3 lean = new Vector3(shinWay.x, 0f, shinWay.z).normalized;
            // Between straight ahead or back and straight sideways the range goes smoothly; an ankle hardly bends sideways.
            float range = Mathf.Lerp(Mathf.Min(ankleRange.x, ankleRange.y) * 0.5f, lean.z > 0f ? ankleRange.x : ankleRange.y, lean.z * lean.z);
            return angle <= range ? Quaternion.identity : Quaternion.AngleAxis(angle - range, Vector3.Cross(Vector3.up, lean));
        }

        // Tips a foot about the edge of the sole it tips over, so what touches the ground stays there.
        void Place(Transform foot, Vector3 at, Quaternion flat, Quaternion tip)
        {
            Vector3 up = tip * Vector3.up, lean = new Vector3(up.x, 0f, up.z).normalized;
            Vector3 edge = new Vector3(lean.x * SoleHalfWidth, 0f, Mathf.Lerp(heelToe.x, heelToe.y, 0.5f + lean.z * 0.5f) + ToeTip * Mathf.Max(0f, lean.z));
            foot.SetPositionAndRotation(at + flat * Vector3.Scale(edge - tip * edge, foot.lossyScale), flat * tip);
        }

        LimbPose Limb(int index, int side, Transform part, Vector3 rootAt, Vector3 endAt, float upper, float lower, Vector3 pole, float lowest = float.MaxValue)
        {
            if (part == null) return default;
            Transform body = rig.Body;
            Vector3 up = rig.Frame.up;
            Vector3 root = body.TransformPoint(LimbMath.Side(rootAt, side));
            Vector3 end = part.TransformPoint(LimbMath.Side(endAt, side));
            float floor = Mathf.Min(Vector3.Dot(root, up), Vector3.Dot(end, up)) + clearance;
            floor = Mathf.Min(floor, lowest);
            LimbPose pose = LimbSolver.Solve(root, end, upper, lower, pole, bends[index], rig.Frame.right * side, up, floor, Straightening);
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
