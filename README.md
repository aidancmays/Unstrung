# Unstrung

A procedural rig for characters made of separate floating parts: a body, a head, two hands and two feet, with nothing
joining them. No bones, no animation clips.

## Use

1. Put `LimbRig` on the character's root (its origin on the ground, +Z forward).
2. Give it the six parts (they can be children of the root; the rig places them in world space every frame) and,
   optionally, an `Aim` (eyes or camera) for the head to follow.
3. Make a `StancePose` asset per stance (Create > Unstrung > Stance Pose) and set `LimbRig.Stance` when the stance
   changes. The rig eases between them at the new stance's Blend Speed.

What it does each frame:

- **Feet** plant on the ground (a raycast against Ground Mask) and step, one of the pair at a time, once their rest
  place has moved more than Step Distance away. Steps land a little ahead when moving. Standing still, small
  leftovers shuffle back into place. In the air the feet dangle under the body.
- **Hands** float at rest and swing with the stride. A pose with Hands On Ground 1 plants them and steps them like
  feet (crawling): moving, each hand reaches as the opposite foot is drawn up. `ViewHands` (0..1) floats them in front of the aim instead, for a first-person view.
  `SetHandGoal(side, transform)` or `SetHandGoal(side, position, rotation)` sends a hand to a grip (a weapon's handle,
  something carried); `ClearHandGoal(side)` lets it go.
- **Body** bobs and leans into its movement, takes the pose's height, pitch (90 lies it flat) and scale.
- **Head** floats at the pose's head offset and turns part way (Aim Follow) toward the aim.
- `Eye` reports where the pose puts the eyes, so a first-person camera can follow the stance.

Teleports (moving further than Snap Distance in a frame) put everything straight back in place; `Snap()` does it on
demand.

## Walking on the spot

Set `LimbRig.Treadmill` to a velocity and the character walks at that speed without going anywhere (a character screen).
For a jump, point `Frame` at a child transform and raise it. Set both back when done.

## Arms and legs that aren't drawn

Add `LimbJoints` beside the rig and it works out the shoulder, elbow, hip and knee each hand and foot would hang from,
after the rig has moved them. With Connected above 0 the body turns, leans and shifts as if it hung on them; hands and
feet still go as far as they are sent. Read `Arm(side)` and `Leg(side)` to turn a sleeve or a thigh, or
to drive a skinned mesh. Set the shoulder, hip and bone lengths to suit the character (gizmos show them when selected).

Set Ankle Range and Foot Reach to keep the feet believable too: a foot then tips with a shin that leans further over it
than an ankle bends, and one sent further away than the leg is long is drawn in. Both are off at 0.

## Networking

The rig only reads the root's movement, the aim and the stance, so in a networked game sync those (a transform and
one small stance value) and let every machine run the rig locally.

## Pure maths

`LimbMath` (step arcs, which foot steps, lead, stride phase, aim pitch/yaw, reach clamping) and `PoseData.Lerp` are
free of scene state and covered by the EditMode tests.

## Hands that grip

`HandGrip` goes on a jointed hand (palm -Y, fingers +Z, every joint's bone along its own +Z). Fill a `GripSurface` with
the drawn meshes or colliders of what is held, for the pose the hand will hold at, then call `Close(surface)`: each
joint bends until it touches, and the thumb comes round the far side. `Seat` places the palm on a handle of any
thickness. `Relax`, `Fist`, `Hook` and `Flat` are for hands holding nothing solid. Call `Close` when what is held or how
it is held changes, not every frame. Meshes need Read/Write on in a build, or they count as their bounding box.
