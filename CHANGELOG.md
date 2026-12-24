# Changelog

## 0.19.0

- Stepping sideways is its own step: the leading foot opens and the other closes up behind it, so the feet never pass through
  each other. The arms hardly swing then, and swing further in a run than in a walk.
- Changing direction or stopping in mid-step no longer throws a foot to its place, and the feet go round each other.
- `LimbJoints.SetSleeves` and `SleeveRange` are gone: sleeve ends stay part of the hand.

## 0.18.0

- `LimbJoints.SetSleeves`: sleeve ends turn about the wrist to point up the hidden forearm while the hand stays as it is, as far as
  `SleeveRange` lets them.
- A hidden elbow eases straight like the knee.

## 0.17.1
### Fixed
- Legs no longer jitter: a hidden knee eases into a straight leg instead of snapping, a foot eases into the end of its Foot Reach,
  and a striding foot leaves the ground gently.
- `LimbSolver.Solve` takes `soft`, the share of its length over which a limb eases into being straight.

## 0.17.0

- `LimbJoints.AnkleRange`: a foot tips with a shin that leans further over it than an ankle bends, about its toe, heel or side,
  so feet point at a knee they could hang from. `LimbJoints.FootReach`: feet further away than the leg is long are drawn in.
  Both are off unless set.
- Knees of a body that leans over (crouching) point ahead and may go down near the ground, where they swung out to the side.

## 0.16.0

- `LimbTrack`: keys for one part (moved and turned from its place, and a number for whatever the game wants), played smoothly
  from one to the next without swinging past them, once or looped.
- `LimbOverlay`: moves a rig's parts away from its pose for played animation. The body takes the head and hands along.

## 0.15.0

- `LimbRig` crawls in strides too: each hand reaches as the opposite foot is drawn up, both feet drag, and the chest rolls with
  the arms (Crawl on the component).
- `PoseData.footPitch`: feet that rest up on their toes, shins along the ground. `PoseData.softStep`: careful, quiet strides.

## 0.14.0

- `LimbRig.Size` sizes every part, with everything on it; the stance still places them in metres. Replaces `FootScale`.
- `LimbJoints.LegLength`: legs longer or shorter than Thigh and Shin say.
- `GripSurface` takes a hand of any size (the scale of the matrix it is given).

## 0.13.1

- `LimbRig`: in a stride each foot lands on its heel with the toe up, rolls flat and pushes off its toe (Heel Strike, Toe Off,
  Heel Off under Gait). `LimbRig.FootScale` sizes the feet. A run spends less time on the ground and lands closer in.

## 0.13.0

- `LimbRig` walks and runs in strides: each foot stands still for its share of the stride and swings through for the rest,
  longer steps the faster it goes. In a run both feet leave the ground between steps and the heels kick up behind. The body is
  highest over the standing leg in a walk and between steps in a run. Under Gait on the component; Strides off = as before.
  Crawling, turning on the spot and stopping still use the old steps.
- `LimbRig.Balance` (which foot the weight is over) and `Running`.

## 0.12.0

- `LimbRig.HandFrame` and `ViewHand`: View Hands can be placed from a frame of your own (the chest) instead of the aim.
- `LimbRig.ViewHandSwing` and `HandSwing(side)`: hands in view swing with the walk, and so can what they hold.

## 0.11.0

- `HandGrip.Point`, `ThumbUp` and `Curl(amount)`: poses for hand signals.

## 0.10.1

- `LimbRig`: arm swing and body bob keep time with the feet at any speed (one dip a footstep, one arm swing every two). They
  went with distance before, so a sprint bobbed more often than it stepped. The first-person view bob is unchanged.
- `LimbMath.StepPhase` and `FollowPhase` replace `AdvancePhase`.

## 0.10.0

- `LimbJoints`: the shoulder, elbow, wrist, hip, knee and ankle the floating parts would hang from, solved every frame from
  where the rig put them. For turning sleeves and thighs or driving a skinned mesh. Draws itself when selected.
  With Connected above 0 the body also turns, leans and shifts with its hidden limbs. Reach is never limited by it.
- `LimbRig.SetBodyOffset`: moves the body (and head) on top of its pose. Also `BodyRest`, `HandRest`, `FootLift`.
- Feet roll over the toe and heel toward the hidden knee (`LimbJoints` Foot Roll, `LimbRig.SetFootTilt`).
- `LimbSolver`: the two-bone solve behind it, free of scene state.

## 0.9.0

- `LimbRig.Treadmill`: walks on the spot at a given velocity while the root stays put, for character screens and menus.
- `LimbRig.Advance(dt)`: moves the rig on by hand, outside Play mode.

## 0.8.0

- `HandGrip`: a jointed floating hand that closes its fingers and thumb round whatever it holds, with no hand-made poses
  (each bone is a capsule, each joint bends until it touches). Also relaxed, fist, hooked and flat poses, and `Seat`,
  which places the palm on a handle of any thickness.
- `GripSurface`: the drawn meshes or the colliders near a hand, with distances and rays in the hand's space.

## 0.7.0

- `LimbRig.Frame`: pose in a child frame instead of the rig's own transform (null = own transform), so a tilted
  frame poses the character lying at an angle while the root stays upright.

## 0.6.0

- `LimbRig.Planted` event: a foot (or a hand walking as a paw) came down at the end of a step, with where, how far it
  stepped and whether it was a paw. For footstep sounds.

## 0.5.0

- Smoother, lazier walking bob: one dip every other footstep (Bob Cycle Length, default 1.4 m walked per dip) and a
  sway over two dips, both pure sines (a figure 8, no cusps). The bob has its own phase driven by a low-passed speed,
  separate from the feet's steps, and the final offset is low-passed too, so steps, speed changes and stances glide.
  Bob Ease default 3 (was 6); standing View Bob / View Sway defaults 0.02 / 0.01.
- `LimbMath.Bob` now takes a 0..2 bob phase; `LimbMath.AdvanceBobPhase`.

## 0.4.0

- Walking bob: each stance's View Bob (dip per footfall) and View Sway (side to side per stride), scaled by speed
  up to Max Bob Boost for running, eased in and out (Bob Ease), none in the air, Bob Scale 0 = off.
  `LimbRig.ViewBob` is the offset for a first-person camera (aim space); hands in view and `LimbRig.HeldBob` (for a
  held weapon's anchor) take View Hand Follow of it, replacing the hands' old separate sway in view, so both
  hands and a held weapon share one bob. The model's head and body bob with it too.
- `LimbMath.Bob`, `LimbMath.BobStrength`.

## 0.3.0

- In the air (ground further than Airborne Height below the root) feet drop the movement lead and tuck in under the body (Air Tuck, Air Lift); on landing they step down from there instead of snapping.
- Step lead is scaled (Lead Scale, default 0.5) and capped (Max Lead, default 0.25 m).
- `LimbMath.LeadClamped`, `LimbMath.Tucked`, `LimbRig.Airborne`.

## 0.2.0

- Hand goals can sit at an offset and turn in a transform's space (`SetHandGoal(side, target, localPosition, localRotation)`), for a hand wrapped round a grip.
- Free hands roll palm-in (Rest Roll); hands in view have their own pitch, yaw and roll (palms toward each other) and sit higher by default.

## 0.1.0

- `LimbRig`: body, head, hands and feet as separate floating parts. Planted feet that step in turn, hands that swing,
  paw along the ground or float in view, hand goals (grips), head following the aim, body bob and lean, snap on
  teleport.
- `StancePose` assets holding a `PoseData` (body, head, eyes, hands, feet, step settings) and a blend speed.
- `LimbMath` and EditMode tests.
