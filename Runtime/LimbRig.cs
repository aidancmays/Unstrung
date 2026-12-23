using System;
using UnityEngine;

namespace Unstrung
{
    /// <summary>
    /// Moves a character made of separate floating parts: a body, a head, two hands and two feet, with nothing joining
    /// them. Put it on the character's root (on the ground, +Z forward) and give it the six parts; they can be children of
    /// the root, the rig places them in world space every frame.
    /// <list type="bullet">
    /// <item>The current <see cref="Stance"/> (a <see cref="StancePose"/>) is eased into, so stances blend smoothly.</item>
    /// <item>Feet plant on the ground (raycast) and step, one at a time, once their rest place has moved too far away.</item>
    /// <item>Hands float at rest and swing with the stride, or plant and step like feet when the pose puts them on the
    /// ground (crawling). <see cref="ViewHands"/> moves them in front of the aim instead (a first-person view).
    /// <see cref="SetHandGoal(int, Transform)"/> sends a hand to a grip (a weapon, something carried).</item>
    /// <item>The body bobs and leans into its movement; the head follows the aim.</item>
    /// </list>
    /// It reads only the root's movement and the aim, so every machine in a networked game can run it locally from the
    /// stance and the transforms it already syncs.
    /// </summary>
    [DefaultExecutionOrder(500)]
    [DisallowMultipleComponent]
    public class LimbRig : MonoBehaviour
    {
        public const int Left = -1;
        public const int Right = 1;

        [Header("Parts")]
        [SerializeField] Transform body;
        [SerializeField] Transform head;
        [SerializeField] Transform leftHand;
        [SerializeField] Transform rightHand;
        [SerializeField] Transform leftFoot;
        [SerializeField] Transform rightFoot;
        [Tooltip("Optional. Where the character looks (eyes, camera); the head turns after it.")]
        [SerializeField] Transform aim;

        [Header("Stance")]
        [SerializeField] StancePose stance;

        [Header("Ground")]
        [Tooltip("What feet (and crawling hands) stand on.")]
        [SerializeField] LayerMask groundMask = Physics.DefaultRaycastLayers;
        [Tooltip("How far above and below its rest place a foot looks for ground.")]
        [Min(0.05f)] [SerializeField] float groundProbe = 0.7f;

        [Header("Motion")]
        [Tooltip("Speed (m/s) at which the stride (bob, hand swing) is at its fullest.")]
        [Min(0.1f)] [SerializeField] float fullStrideSpeed = 4f;
        [Tooltip("How quickly the body and head follow their targets.")]
        [Min(1f)] [SerializeField] float bodyFollow = 14f;
        [Min(1f)] [SerializeField] float headFollow = 18f;
        [Tooltip("How quickly free hands follow their rest places.")]
        [Min(1f)] [SerializeField] float handFollow = 16f;
        [Tooltip("How quickly a hand moves onto (or off) a goal.")]
        [Min(1f)] [SerializeField] float goalBlend = 14f;
        [Tooltip("Standing still, a foot this far from its rest place shuffles back after Settle Delay seconds.")]
        [Min(0f)] [SerializeField] float settleDistance = 0.06f;
        [Min(0f)] [SerializeField] float settleDelay = 0.15f;
        [Tooltip("Share of the movement over one step that a step lands ahead, and the most it ever lands ahead (metres).")]
        [Range(0f, 1f)] [SerializeField] float leadScale = 0.5f;
        [Min(0f)] [SerializeField] float maxLead = 0.25f;
        [Tooltip("In the air: how far the feet pull in under the body (0 = stay apart, 1 = under the centre) and lift.")]
        [Range(0f, 1f)] [SerializeField] float airTuck = 0.5f;
        [Min(0f)] [SerializeField] float airLift = 0.08f;
        [Tooltip("The character counts as in the air once the ground is this far below its root.")]
        [Min(0.01f)] [SerializeField] float airborneHeight = 0.2f;
        [Tooltip("Moving further than this in one frame (a teleport) puts every part straight back in place.")]
        [Min(0.1f)] [SerializeField] float snapDistance = 2.5f;
        [Tooltip("Furthest (degrees) the head turns away from the body to follow the aim.")]
        [Range(0f, 180f)] [SerializeField] float maxHeadYaw = 70f;
        [Tooltip("Furthest a hand on a goal reaches from the body.")]
        [Min(0f)] [SerializeField] float maxReach = 1.2f;

        [Header("Bob")]
        [Tooltip("Scales every stance's View Bob and View Sway (0 = no bob at all).")]
        [Min(0f)] [SerializeField] float bobScale = 1f;
        [Tooltip("Running bobs up to this many times as hard as a full walk (Full Stride Speed).")]
        [Min(0f)] [SerializeField] float maxBobBoost = 1.5f;
        [Tooltip("How quickly the bob fades in and out as movement starts and stops.")]
        [Min(0.1f)] [SerializeField] float bobEase = 3f;
        [Tooltip("Metres walked per dip (one dip every other footstep at a walk). Longer = lazier bob.")]
        [Min(0.1f)] [SerializeField] float bobCycleLength = 1.4f;
        [Tooltip("Share of the view's bob that hands in view (and a held weapon's anchor) take, so they move a little "
            + "against the view instead of sitting still on screen.")]
        [Range(0f, 1f)] [SerializeField] float viewHandFollow = 0.5f;

        [Header("View Hands")]
        [Tooltip("The right hand's place in front of the aim while View Hands is on (the left mirrors it).")]
        [SerializeField] Vector3 viewHand = new Vector3(0.26f, -0.24f, 0.45f);
        [Tooltip("How the hands in view are turned, for the right hand (the left mirrors it): degrees tipped down, turned "
            + "in and rolled in (palms toward each other). Hands are modelled palm down (-Y), fingers forward (+Z).")]
        [SerializeField] float viewHandPitch = 10f;
        [SerializeField] float viewHandYaw = 12f;
        [SerializeField] float viewHandRoll = 50f;
        [Tooltip("Degrees free hands at the body's sides roll palm-in.")]
        [SerializeField] float restRoll = 70f;

        struct Limb
        {
            public Transform part;
            public int side;
            public Vector3 planted;
            public Quaternion rotation;
            public Vector3 from, to;
            public Quaternion fromRotation;
            public float t;
            public bool stepping;
            public bool grounded;
        }

        struct Goal
        {
            public Transform target;
            public Vector3 localPosition;
            public Quaternion localRotation;
            public Vector3 position;
            public Quaternion rotation;
            public bool active;
            public float weight;
        }

        readonly Limb[] feet = new Limb[2];
        readonly Limb[] paws = new Limb[2];
        readonly Goal[] goals = new Goal[2];
        readonly Vector3[] freeHands = new Vector3[2];
        readonly Quaternion[] freeHandRotations = new Quaternion[2];
        static readonly RaycastHit[] hits = new RaycastHit[8];

        PoseData current;
        bool hasCurrent;
        Vector3 bodyBaseScale = Vector3.one;
        Vector3 lastRoot;
        Vector3 velocity;
        float phase;
        float idleTime;
        float viewHands;
        bool initialised;
        bool airborne;
        float bobStrength;
        float bobSpeed;
        float bobPhase;
        Vector3 viewBobOffset;

        /// <summary>
        /// The walking bob for a first-person view, in the aim's space (x side, y up): put the camera here. Zero when
        /// standing still or in the air.
        /// </summary>
        public Vector3 ViewBob => viewBobOffset;

        /// <summary>Where a weapon held in view should sit (aim space): the view's bob times View Hand Follow.</summary>
        public Vector3 HeldBob => viewBobOffset * viewHandFollow;

        /// <summary>Scales the bob (0 = off).</summary>
        public float BobScale
        {
            get => bobScale;
            set => bobScale = Mathf.Max(0f, value);
        }

        /// <summary>True while the ground is further below the root than Airborne Height (jumping, falling).</summary>
        public bool Airborne => airborne;

        /// <summary>
        /// A foot (or, with paw = true, a hand walking as a paw) came down at the end of a step: where, how far it
        /// stepped (metres, small for an idle shuffle), and whether it was a paw. For footstep sounds and dust.
        /// </summary>
        public event Action<Vector3, float, bool> Planted;

        public Transform Body => body;
        public Transform Head => head;
        public Transform LeftHand => leftHand;
        public Transform RightHand => rightHand;
        public Transform LeftFoot => leftFoot;
        public Transform RightFoot => rightFoot;

        /// <summary>Where the character looks; the head follows it. Null = straight ahead of the root.</summary>
        public Transform Aim
        {
            get => aim;
            set => aim = value;
        }

        /// <summary>
        /// The frame the rig poses in (its position, up and facing). Null (the default) is the rig's own transform. Point
        /// it at a child that tilts to pose the character lying at an angle (crawling up a slope or along a twisted
        /// passage) while the root stays upright.
        /// </summary>
        public Transform Frame
        {
            get => frame != null ? frame : transform;
            set => frame = value;
        }

        Transform frame;

        Vector3 bodyRest, headRest, offsetShift, offsetPivot;
        Quaternion bodyRestRotation = Quaternion.identity, offsetTurn = Quaternion.identity;

        /// <summary>Where the pose alone puts the body, before <see cref="SetBodyOffset"/>.</summary>
        public Vector3 BodyRest => bodyRest;
        public Quaternion BodyRestRotation => bodyRestRotation;

        /// <summary>
        /// Moves and turns the body (and carries the head along) on top of its pose, from the next frame until set again:
        /// <paramref name="turn"/> is in world space, about <paramref name="pivot"/> in the body's space (the hips, say).
        /// Hands and feet stay where they are.
        /// </summary>
        public void SetBodyOffset(Vector3 shift, Quaternion turn, Vector3 pivot)
        {
            offsetShift = shift;
            offsetTurn = turn;
            offsetPivot = pivot;
        }

        readonly Vector3[] footTilt = new Vector3[2];

        /// <summary>
        /// Tips a foot (Left or Right) on top of its step, from the next frame until set again: degrees forward (heel up)
        /// and sideways, about a point <paramref name="edge"/> metres ahead of its pivot (the toe, or the heel behind it).
        /// </summary>
        public void SetFootTilt(int side, float forward, float sideways, float edge) =>
            footTilt[Index(side)] = new Vector3(forward, sideways, edge);

        /// <summary>Where a foot (Left or Right) is standing or stepping, before <see cref="SetFootTilt"/>.</summary>
        public Vector3 FootRest(int side) => feet[Index(side)].planted;
        public Quaternion FootRestRotation(int side) => feet[Index(side)].rotation;

        /// <summary>Where a hand (Left or Right) rests in the current pose, with no swing, step or goal (world space).</summary>
        public Vector3 HandRest(int side) => Frame.TransformPoint(LimbMath.Side(Current.hand, side));

        /// <summary>How far a foot (Left or Right) is off the ground in a step, 0..1 of a full step's height.</summary>
        public float FootLift(int side)
        {
            ref Limb foot = ref feet[Index(side)];
            return foot.stepping ? LimbMath.StepArc(foot.t) : 0f;
        }

        /// <summary>
        /// Walks on the spot: the velocity (world space) the character should look like it is moving at while its root
        /// stays put. The ground slides away under the feet as on a treadmill, so stride, lean and bob are the ones real
        /// movement gives. Zero (the default) = off. For previews: a character screen, a menu.
        /// </summary>
        public Vector3 Treadmill { get; set; }

        /// <summary>The stance the rig eases into. Null keeps the current pose.</summary>
        public StancePose Stance
        {
            get => stance;
            set => stance = value;
        }

        /// <summary>The pose as it is now, part way between stances.</summary>
        public PoseData Current => hasCurrent ? current : stance != null ? stance.Pose : PoseData.Standing;

        /// <summary>Where the eyes go now (root space), for a first-person camera to follow the stance.</summary>
        public Vector3 Eye => Current.eye;

        /// <summary>The root's smoothed velocity (world space).</summary>
        public Vector3 Velocity => velocity;

        /// <summary>
        /// What View Hands are placed from. Null (the default) is the aim, with the walking bob added; a frame of your own (the
        /// chest, say) is taken as it is, bob and all.
        /// </summary>
        public Transform HandFrame { get; set; }

        /// <summary>The right hand's place while View Hands is on (the left mirrors it), in the Hand Frame or the aim.</summary>
        public Vector3 ViewHand
        {
            get => viewHand;
            set => viewHand = value;
        }

        /// <summary>Share of the stance's Hand Swing that hands in view take as they walk (0, the default, is none).</summary>
        public float ViewHandSwing { get; set; }

        /// <summary>
        /// The walking swing a hand in view (Left or Right) has now: forward and a little up, then back. Add it to something held
        /// so that a full hand walks like an empty one.
        /// </summary>
        public Vector3 HandSwing(int side) => LimbMath.CarriedSwing(-side * armSwing) * ViewHandSwing;

        float armSwing;

        /// <summary>0..1: free hands float in front of the aim instead of at the body's sides (first person).</summary>
        public float ViewHands
        {
            get => viewHands;
            set => viewHands = Mathf.Clamp01(value);
        }

        static int Index(int side) => side < 0 ? 0 : 1;

        /// <summary>Sends a hand (Left or Right) to a transform: it matches its position and rotation until cleared.</summary>
        public void SetHandGoal(int side, Transform target) => SetHandGoal(side, target, Vector3.zero, Quaternion.identity);

        /// <summary>
        /// Sends a hand (Left or Right) to a place fixed to a transform, given in that transform's space (a grip on a
        /// weapon: where the hand sits and how it is turned). It follows the transform until cleared.
        /// </summary>
        public void SetHandGoal(int side, Transform target, Vector3 localPosition, Quaternion localRotation)
        {
            ref Goal goal = ref goals[Index(side)];
            goal.target = target;
            goal.localPosition = localPosition;
            goal.localRotation = localRotation;
            goal.active = target != null;
        }

        /// <summary>Sends a hand (Left or Right) to a world position and rotation until cleared or set again.</summary>
        public void SetHandGoal(int side, Vector3 position, Quaternion rotation)
        {
            ref Goal goal = ref goals[Index(side)];
            goal.target = null;
            goal.position = position;
            goal.rotation = rotation;
            goal.active = true;
        }

        /// <summary>Lets a hand go back to its own pose.</summary>
        public void ClearHandGoal(int side)
        {
            ref Goal goal = ref goals[Index(side)];
            goal.active = false;
            goal.target = null;
        }

        /// <summary>How far onto its goal a hand is now (0..1).</summary>
        public float HandGoalWeight(int side) => goals[Index(side)].weight;

        void Awake() => Initialise();

        void OnEnable()
        {
            if (initialised) Snap();
        }

        void Initialise()
        {
            if (initialised) return;
            initialised = true;
            if (body != null) bodyBaseScale = body.localScale;
            feet[0] = new Limb { part = leftFoot, side = Left };
            feet[1] = new Limb { part = rightFoot, side = Right };
            paws[0] = new Limb { part = leftHand, side = Left };
            paws[1] = new Limb { part = rightHand, side = Right };
            Snap();
        }

        /// <summary>Puts every part straight into the current stance's rest pose here (after a teleport, on spawn).</summary>
        public void Snap()
        {
            current = stance != null ? stance.Pose : PoseData.Standing;
            hasCurrent = true;
            lastRoot = Frame.position;
            velocity = Vector3.zero;
            idleTime = 0f;
            Vector3 up = Frame.up;
            for (int i = 0; i < 2; i++)
            {
                SnapLimb(ref feet[i], current.foot, current.foot.y, up);
                SnapLimb(ref paws[i], current.hand, 0.04f, up);
                freeHands[i] = Frame.TransformPoint(LimbMath.Side(current.hand, feet[i].side));
                freeHandRotations[i] = Frame.rotation;
                goals[i].weight = goals[i].active ? 1f : 0f;
            }
            Pose(0f, true);
        }

        void SnapLimb(ref Limb limb, Vector3 rest, float lift, Vector3 up)
        {
            limb.planted = Home(rest, limb.side, lift, up, Vector3.zero, out limb.grounded);
            limb.rotation = Frame.rotation;
            limb.stepping = false;
            limb.t = 0f;
        }

        void LateUpdate() => Advance(Time.deltaTime);

        /// <summary>Moves the rig on by some seconds. Called every frame; only call it yourself outside Play mode.</summary>
        public void Advance(float dt)
        {
            if (!initialised) Initialise();
            if (dt <= 0f) return;

            Vector3 root = Frame.position;
            if ((root - lastRoot).sqrMagnitude > snapDistance * snapDistance)
            {
                Snap();
                return;
            }
            velocity = Vector3.Lerp(velocity, (root - lastRoot) / dt + Treadmill, LimbMath.Ease(12f, dt));
            lastRoot = root;

            if (stance != null)
                current = PoseData.Lerp(current, stance.Pose, LimbMath.Ease(stance.BlendSpeed, dt));

            Pose(dt, false);
        }

        void Pose(float dt, bool snap)
        {
            Vector3 up = Frame.up;
            float speed = Vector3.ProjectOnPlane(velocity, up).magnitude;
            float stride = LimbMath.Stride(speed, fullStrideSpeed);
            // Arms and bob keep time with the feet: a faster run is longer steps, not more of them.
            if (feet[0].stepping != feet[1].stepping)
            {
                ref Limb step = ref feet[feet[0].stepping ? 0 : 1];
                phase = LimbMath.FollowPhase(phase, LimbMath.StepPhase(step.side, step.t), 4f * dt);
            }
            idleTime = speed < 0.1f ? idleTime + dt : 0f;
            float twoPi = Mathf.PI * 2f;
            float bob = Mathf.Sin(phase * twoPi * 2f) * current.bob * stride;

            // Feet, then hands planted as paws (their pose is kept up to date even while they float, so crawling
            // starts from where they are).
            float stepTime = Mathf.Max(0.05f, current.stepTime);
            airborne = !snap && !GroundWithin(Frame.position, up, airborneHeight);

            // The view's walking bob: its own smooth phase (from a low-passed speed, not the feet's steps), one dip every other
            // footstep and a sway over two dips, its strength eased in and out, none in the air.
            bobSpeed = snap ? speed : Mathf.Lerp(bobSpeed, speed, LimbMath.Ease(bobEase, dt));
            bobPhase = LimbMath.AdvanceBobPhase(bobPhase, bobSpeed, bobCycleLength, dt);
            float targetStrength = LimbMath.BobStrength(bobSpeed, fullStrideSpeed, maxBobBoost, airborne) * bobScale;
            bobStrength = snap ? targetStrength : Mathf.Lerp(bobStrength, targetStrength, LimbMath.Ease(bobEase, dt));
            Vector3 bobTarget = LimbMath.Bob(bobPhase, current.viewBob, current.viewSway) * bobStrength;
            viewBobOffset = snap ? bobTarget : Vector3.Lerp(viewBobOffset, bobTarget, LimbMath.Ease(12f, dt));
            // The body and head dip after each footfall and sway over the foot that stands, in time with the body's bob.
            Vector3 modelBob = Frame.TransformVector(LimbMath.Bob(Mathf.Repeat(phase - 0.125f, 1f) * 2f, current.viewBob, current.viewSway) * (bobStrength * 0.8f));
            StepPair(feet, false, current.foot, current.foot.y, current.stepDistance, current.stepHeight, stepTime, up, dt, snap);
            StepPair(paws, true, current.hand, 0.04f, current.stepDistance * 0.8f, current.stepHeight * 0.8f, stepTime * 0.9f, up, dt, snap);
            for (int i = 0; i < 2; i++)
                if (feet[i].part != null)
                {
                    // Tipped about the toe or heel, so what touches the ground stays put.
                    Quaternion tilt = Quaternion.Euler(footTilt[i].x, 0f, footTilt[i].y);
                    Vector3 edge = new Vector3(0f, 0f, footTilt[i].z);
                    feet[i].part.SetPositionAndRotation(feet[i].planted + feet[i].rotation * (edge - tilt * edge), feet[i].rotation * tilt);
                }

            // Body.
            Vector3 localVelocity = Frame.InverseTransformDirection(velocity);
            float leanPitch = Mathf.Clamp(localVelocity.z * current.leanPerSpeed, -15f, 15f);
            float leanRoll = Mathf.Clamp(-localVelocity.x * current.leanPerSpeed, -15f, 15f);
            Vector3 pivot = Vector3.zero;
            if (body != null)
            {
                Vector3 bodyTarget = Frame.TransformPoint(new Vector3(0f, current.bodyHeight, current.bodyForward)) + up * bob + modelBob * 0.7f;
                Quaternion bodyRotation = Frame.rotation * Quaternion.Euler(current.bodyPitch + leanPitch, 0f, leanRoll);
                float k = snap ? 1f : LimbMath.Ease(bodyFollow, dt);
                bodyRest = Vector3.Lerp(bodyRest, bodyTarget, k);
                bodyRestRotation = Quaternion.Slerp(bodyRestRotation, bodyRotation, k);
                pivot = bodyRest + bodyRestRotation * offsetPivot;
                body.SetPositionAndRotation(Offset(bodyRest, pivot), offsetTurn * bodyRestRotation);
                body.localScale = Vector3.Scale(bodyBaseScale, current.bodyScale);
            }

            // Head: follows the aim, part way.
            float aimPitch = 0f, aimYaw = 0f;
            if (aim != null)
            {
                Vector3 look = Frame.InverseTransformDirection(aim.forward);
                aimPitch = LimbMath.PitchOf(look);
                aimYaw = Mathf.Clamp(LimbMath.YawOf(look), -maxHeadYaw, maxHeadYaw);
            }
            if (head != null)
            {
                Vector3 headTarget = Frame.TransformPoint(current.head) + up * (bob * 0.6f) + modelBob;
                Quaternion headRotation = Frame.rotation
                    * Quaternion.Euler(aimPitch * current.aimFollow + current.headPitch, aimYaw * current.aimFollow, 0f);
                float k = snap ? 1f : LimbMath.Ease(headFollow, dt);
                headRest = Vector3.Lerp(headRest, headTarget, k);
                head.SetPositionAndRotation(body != null ? Offset(headRest, pivot) : headRest, Quaternion.Slerp(head.rotation, headRotation, k));
            }

            // Hands.
            float swing = Mathf.Sin(phase * twoPi) * current.handSwing * stride;
            armSwing = swing;
            Transform handFrame = HandFrame != null ? HandFrame : aim;
            Vector3 bodyCentre = body != null ? bodyRest : Frame.TransformPoint(new Vector3(0f, current.bodyHeight, 0f));
            for (int i = 0; i < 2; i++)
            {
                Transform hand = i == 0 ? leftHand : rightHand;
                int side = i == 0 ? Left : Right;
                if (hand == null) continue;

                // Floating at the body's sides, swinging against the feet (right hand forward with the left foot).
                Vector3 rest = LimbMath.Side(current.hand, side) + new Vector3(0f, Mathf.Sin(Time.time * 1.7f + i) * 0.01f, -side * swing);
                Vector3 air = Frame.TransformPoint(rest);
                Quaternion airRotation = Frame.rotation * Quaternion.Euler(aimPitch * 0.3f, 0f, -side * restRoll);
                if (viewHands > 0f && handFrame != null)
                {
                    // One shared bob for both hands in view (and, through HeldBob, a held weapon and the hand on it).
                    Vector3 inView = handFrame.TransformPoint(LimbMath.Side(viewHand, side) + HandSwing(side)
                        + (HandFrame != null ? Vector3.zero : HeldBob));
                    air = Vector3.Lerp(air, inView, viewHands);
                    airRotation = Quaternion.Slerp(airRotation, handFrame.rotation * Quaternion.Euler(viewHandPitch, -side * viewHandYaw, -side * viewHandRoll), viewHands);
                }
                Vector3 free = Vector3.Lerp(air, paws[i].planted, current.handsOnGround);
                Quaternion freeRotation = Quaternion.Slerp(airRotation, paws[i].rotation * Quaternion.Euler(20f, 0f, 0f), current.handsOnGround);
                float kh = snap ? 1f : LimbMath.Ease(handFollow, dt);
                // Planted paws stay put exactly; floating hands drift after their place.
                freeHands[i] = current.handsOnGround > 0.99f ? free : Vector3.Lerp(freeHands[i], free, kh);
                freeHandRotations[i] = Quaternion.Slerp(freeHandRotations[i], freeRotation, kh);

                ref Goal goal = ref goals[i];
                float targetWeight = goal.active ? 1f : 0f;
                goal.weight = snap ? targetWeight : Mathf.MoveTowards(goal.weight, targetWeight, LimbMath.Ease(goalBlend, dt) + dt * 0.5f);
                Vector3 position = freeHands[i];
                Quaternion rotation = freeHandRotations[i];
                if (goal.weight > 0f)
                {
                    Vector3 goalPosition = goal.target != null ? goal.target.TransformPoint(goal.localPosition) : goal.position;
                    Quaternion goalRotation = goal.target != null ? goal.target.rotation * goal.localRotation : goal.rotation;
                    goalPosition = LimbMath.ClampReach(bodyCentre, goalPosition, maxReach);
                    position = Vector3.Lerp(position, goalPosition, goal.weight);
                    rotation = Quaternion.Slerp(rotation, goalRotation, goal.weight);
                }
                hand.SetPositionAndRotation(position, rotation);
            }
        }

        Vector3 Offset(Vector3 point, Vector3 pivot) => pivot + offsetTurn * (point - pivot) + offsetShift;

        void StepPair(Limb[] pair, bool paw, Vector3 rest, float lift, float stepDistance, float stepHeight, float stepTime, Vector3 up, float dt, bool snap)
        {
            Vector3 lead = LimbMath.LeadClamped(velocity, stepTime, up, leadScale, maxLead);
            Vector3 homeL = Home(rest, Left, lift, up, lead, out bool groundL);
            Vector3 homeR = Home(rest, Right, lift, up, lead, out bool groundR);
            if (snap) return;

            // On a treadmill, what stands on the ground goes with it.
            Vector3 slide = Vector3.ProjectOnPlane(Treadmill, up) * -dt;
            if (!airborne && slide != Vector3.zero)
                for (int i = 0; i < 2; i++)
                {
                    pair[i].planted += slide;
                    pair[i].from += slide;
                }

            // Standing still a while, small leftovers shuffle back into place.
            float threshold = idleTime > settleDelay ? Mathf.Min(settleDistance, stepDistance) : stepDistance;
            int stepper = LimbMath.ChooseStepper(
                LimbMath.FlatDistance(pair[0].planted, homeL, up), LimbMath.FlatDistance(pair[1].planted, homeR, up),
                threshold, pair[0].stepping, pair[1].stepping);
            for (int i = 0; i < 2; i++)
            {
                ref Limb limb = ref pair[i];
                Vector3 home = i == 0 ? homeL : homeR;
                bool grounded = (i == 0 ? groundL : groundR) && !airborne;
                if (!grounded)
                {
                    // In the air (jumping, falling): tucked in under the body, no lead, so they don't swing out ahead.
                    Vector3 hang = Frame.TransformPoint(LimbMath.Tucked(LimbMath.Side(new Vector3(rest.x, 0f, rest.z), limb.side), airTuck, airLift));
                    limb.stepping = false;
                    limb.planted = Vector3.Lerp(limb.planted, hang, LimbMath.Ease(14f, dt));
                    limb.rotation = Quaternion.Slerp(limb.rotation, Frame.rotation, LimbMath.Ease(12f, dt));
                    limb.grounded = false;
                    continue;
                }
                if (!limb.grounded)
                {
                    // Landing: step down from where it hangs to its place on the ground, no snap.
                    limb.grounded = true;
                    limb.stepping = true;
                    limb.t = 0f;
                    limb.from = limb.planted;
                    limb.fromRotation = limb.rotation;
                }
                if (!limb.stepping && stepper == limb.side)
                {
                    limb.stepping = true;
                    limb.t = 0f;
                    limb.from = limb.planted;
                    limb.fromRotation = limb.rotation;
                }
                if (!limb.stepping) continue;

                limb.to = home;
                limb.t += dt / stepTime;
                limb.planted = LimbMath.StepPoint(limb.from, limb.to, limb.t, stepHeight, up);
                limb.rotation = Quaternion.Slerp(limb.fromRotation, Frame.rotation, Mathf.Clamp01(limb.t));
                if (limb.t >= 1f)
                {
                    limb.stepping = false;
                    limb.planted = limb.to;
                    limb.rotation = Frame.rotation;
                    Planted?.Invoke(limb.planted, LimbMath.FlatDistance(limb.from, limb.to, up), paw);
                }
            }
        }

        /// <summary>True when there is ground (not this character) within <paramref name="height"/> below <paramref name="point"/>.</summary>
        bool GroundWithin(Vector3 point, Vector3 up, float height)
        {
            float start = 0.3f;
            int count = Physics.RaycastNonAlloc(point + up * start, -up, hits, start + height, groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!hits[i].collider.transform.IsChildOf(transform)) return true;
            return false;
        }

        /// <summary>A limb's rest place on the ground: the pose offset (plus lead), dropped onto whatever is below.</summary>
        Vector3 Home(Vector3 rest, int side, float lift, Vector3 up, Vector3 lead, out bool grounded)
        {
            Vector3 flat = LimbMath.Side(rest, side);
            flat.y = 0f;
            Vector3 point = Frame.TransformPoint(flat) + lead;
            int count = Physics.RaycastNonAlloc(point + up * groundProbe, -up, hits, groundProbe * 2f, groundMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            grounded = false;
            Vector3 ground = point;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.transform.IsChildOf(transform)) continue;
                if (hits[i].distance < best)
                {
                    best = hits[i].distance;
                    ground = hits[i].point;
                    grounded = true;
                }
            }
            return ground + up * lift;
        }
    }
}
