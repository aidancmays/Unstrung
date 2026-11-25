# Changelog

## 0.2.0

- Hand goals can sit at an offset and turn in a transform's space (`SetHandGoal(side, target, localPosition, localRotation)`), for a hand wrapped round a grip.
- Free hands roll palm-in (Rest Roll); hands in view have their own pitch, yaw and roll (palms toward each other) and sit higher by default.

## 0.1.0

- `LimbRig`: body, head, hands and feet as separate floating parts. Planted feet that step in turn, hands that swing,
  paw along the ground or float in view, hand goals (grips), head following the aim, body bob and lean, snap on
  teleport.
- `StancePose` assets holding a `PoseData` (body, head, eyes, hands, feet, step settings) and a blend speed.
- `LimbMath` and EditMode tests.
