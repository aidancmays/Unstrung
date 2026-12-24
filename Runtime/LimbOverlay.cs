using UnityEngine;

namespace Unstrung
{
    /// <summary>The parts a <see cref="LimbOverlay"/> moves.</summary>
    public enum LimbPart { Body, Head, LeftHand, RightHand, LeftFoot, RightFoot }

    /// <summary>
    /// Moves a <see cref="LimbRig"/>'s parts away from where its pose puts them, for played animation (<see cref="LimbTrack"/>).
    /// Head and hands go with the body as it moves and turns; feet stay on the ground unless moved themselves. A hand that is
    /// moved works from its place at the body's side, wherever the rig has it; the others from where the rig has them.
    /// Nothing here is remembered by the rig: at <see cref="Weight"/> 0 it is as if this wasn't there.
    /// </summary>
    [DefaultExecutionOrder(505)] // after LimbRig, before LimbJoints and whatever follows the parts
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LimbRig))]
    public sealed class LimbOverlay : MonoBehaviour
    {
        public const int Parts = 6;

        [Tooltip("What the body turns about (the hips), in the body's space.")]
        [SerializeField] Vector3 hips = new Vector3(0f, -0.25f, 0f);
        [Tooltip("Degrees a hand hanging at the side is rolled palm in. The same as the rig's Rest Roll.")]
        [SerializeField] float restRoll = 70f;

        struct Offset
        {
            public bool on;
            public Vector3 move;
            public Quaternion turn;
        }

        readonly Offset[] offsets = new Offset[Parts];
        LimbRig rig;
        Quaternion headRotation;
        bool headMoved;

        /// <summary>0 = the rig's own pose, 1 = all the way to what is set.</summary>
        public float Weight { get; set; }

        /// <summary>What the body turns about, in the body's space.</summary>
        public Vector3 Hips
        {
            get => hips;
            set => hips = value;
        }

        void Awake() => rig = GetComponent<LimbRig>();

        /// <summary>
        /// Moves a part (metres) and turns it: the body and feet along the rig's own directions, the head and hands along the body's as it is turned.
        /// </summary>
        public void Set(LimbPart part, Vector3 move, Quaternion turn) =>
            offsets[(int)part] = new Offset { on = true, move = move, turn = turn };

        /// <summary>Leaves a part to the rig.</summary>
        public void Clear(LimbPart part) => offsets[(int)part] = default;

        /// <summary>The directions a part is moved and turned along, in world space.</summary>
        public Quaternion Space(LimbPart part) =>
            part is LimbPart.Head or LimbPart.LeftHand or LimbPart.RightHand && offsets[0].on
                ? Rig.Frame.rotation * Quaternion.Slerp(Quaternion.identity, offsets[0].turn, Weight)
                : Rig.Frame.rotation;

        public Transform Transform(LimbPart part) => part switch
        {
            LimbPart.Body => Rig.Body,
            LimbPart.Head => Rig.Head,
            LimbPart.LeftHand => Rig.LeftHand,
            LimbPart.RightHand => Rig.RightHand,
            LimbPart.LeftFoot => Rig.LeftFoot,
            _ => Rig.RightFoot,
        };

        LimbRig Rig => rig != null ? rig : rig = GetComponent<LimbRig>();

        // The rig eases the head on from how it is turned, so it gets its own back first.
        void Update() => Restore();

        void OnDisable() => Restore();

        void Restore()
        {
            if (headMoved && Rig.Head != null) Rig.Head.rotation = headRotation;
            headMoved = false;
        }

        void LateUpdate() => Apply();

        /// <summary>Moves the parts. Called every frame; only call it yourself outside Play mode, after <see cref="LimbRig.Advance"/>.</summary>
        public void Apply()
        {
            float w = Mathf.Clamp01(Weight);
            if (w <= 0f || Rig.Body == null) return;
            Quaternion frame = Rig.Frame.rotation;
            Offset body = offsets[0];
            Vector3 shift = body.on ? frame * body.move * w : Vector3.zero;
            Quaternion turn = body.on ? About(frame, body.turn, w) : Quaternion.identity;
            Vector3 pivot = Rig.Body.TransformPoint(hips);
            Vector3 Carried(Vector3 at) => pivot + turn * (at - pivot) + shift;

            if (Rig.Head != null)
            {
                headRotation = Rig.Head.rotation;
                headMoved = true;
                Offset head = offsets[(int)LimbPart.Head];
                Vector3 at = Carried(Rig.Head.position);
                Quaternion facing = turn * headRotation;
                if (head.on)
                {
                    at += turn * frame * head.move * w;
                    facing = turn * About(frame, head.turn, w) * headRotation;
                }
                Rig.Head.SetPositionAndRotation(at, facing);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Transform hand = side < 0 ? Rig.LeftHand : Rig.RightHand, foot = side < 0 ? Rig.LeftFoot : Rig.RightFoot;
                if (hand != null)
                {
                    Offset o = offsets[(int)(side < 0 ? LimbPart.LeftHand : LimbPart.RightHand)];
                    if (o.on)
                    {
                        Vector3 at = Carried(Rig.HandRest(side)) + turn * frame * o.move;
                        Quaternion facing = turn * frame * o.turn * Quaternion.Euler(0f, 0f, -side * restRoll);
                        hand.SetPositionAndRotation(Vector3.Lerp(hand.position, at, w), Quaternion.Slerp(hand.rotation, facing, w));
                    }
                    else hand.SetPositionAndRotation(Carried(hand.position), turn * hand.rotation);
                }
                if (foot != null)
                {
                    Offset o = offsets[(int)(side < 0 ? LimbPart.LeftFoot : LimbPart.RightFoot)];
                    if (o.on) foot.SetPositionAndRotation(foot.position + frame * o.move * w, About(frame, o.turn, w) * foot.rotation);
                }
            }
            Rig.Body.SetPositionAndRotation(Carried(Rig.Body.position), turn * Rig.Body.rotation);
        }

        static Quaternion About(Quaternion frame, Quaternion turn, float weight) =>
            frame * Quaternion.Slerp(Quaternion.identity, turn, weight) * Quaternion.Inverse(frame);
    }
}
