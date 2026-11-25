# Changelog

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
