using UnityEngine;

namespace Unstrung
{
    /// <summary>
    /// A stance (standing, crouching, curled up, crawling...) as an asset: the pose the rig eases into while it is the
    /// rig's <see cref="LimbRig.Stance"/>, and how quickly it gets there.
    /// </summary>
    [CreateAssetMenu(menuName = "Unstrung/Stance Pose", fileName = "Stance Pose")]
    public class StancePose : ScriptableObject
    {
        [SerializeField] PoseData pose = PoseData.Standing;
        [Tooltip("How quickly the rig eases into this stance (higher = snappier).")]
        [Min(0.1f)] [SerializeField] float blendSpeed = 8f;

        public PoseData Pose
        {
            get => pose;
            set => pose = value;
        }

        public float BlendSpeed
        {
            get => blendSpeed;
            set => blendSpeed = Mathf.Max(0.1f, value);
        }
    }
}
