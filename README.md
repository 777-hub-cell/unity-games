# Apex Coast

Unity 6.7 Android ARM64 driving prototype. Choose a paint colour, drag the car to look around and select Circuit, Sprint or Time Trial. The two-lap circuit is the default. The player uses the same car mesh in the garage and in races. Rivals have a lower polygon budget.

## Driving

Version 0.5 defaults to a forward camera just ahead of the bumper. Tap the camera name to cycle through the four views. Open Settings in the garage or pause menu for buttons, a virtual stick or accelerometer steering. Hold the phone naturally and set neutral before using tilt. The direction can be inverted. Road following (off by default), brake assistance, sensitivity, automatic acceleration, pad size and position are saved locally.


Use LINE to toggle the ideal path. Mint means accelerate, amber means ease off and red means brake. The number beside the corner cue is the current recommended speed in km/h. LOOK AHEAD lets the bumper and chase views turn slightly into the bend. Hold REAR (R on keyboard) to check behind. On the radar your car is white, opponents are gold and close overlaps are orange. Stay in a rival’s wake for reduced drag, then pull out to pass. RIVALS cycles through Club, Sport and Pro. Time Trial compares your splits at 100 points against a personal best recorded from version 0.4 onward.

Hold GAS on the right. Tap an arrow for a nudge or hold for more steering. Brake before tight bends. With assist on, steering helps follow the road. DRIFT reduces grip while steering. Tap BUMPER to switch to chase. II pauses. Finishing earns credits for engine and tyre upgrades. Personal bests and purchases are local.

In the editor use Enter, WASD or arrow keys, Space to drift, C for the camera and Escape to pause.

## Build

Open the root in Unity 6000.7 with Android Build Support, SDK, NDK and OpenJDK. Switch to Android, run Edit Mode tests and choose Build → Android test APK. Unity Build Automation uses the root project on main and the Android APK configuration. Debug signing is for device tests.

The route is a 1.75 km closed spline. Drivers share a planar grip model with contact impulses, impact yaw and tangential rail sliding. Pitch and roll are visual. The original V8 sound blends coast and throttle tones, with distinct shift, road, tyre and contact sounds. The landscape and villas use procedural geometry, crossed foliage and directional shadows. Reflections use a fixed environment map. Phone rendering will differ from a path-traced Blender studio render.

See [CREDITS.md](CREDITS.md) for the car, environment maps, font and terms.

## Wheel Trial (0.6 comparison build)

This build installs separately from 0.5.0. From the garage select **Time
Trial**, then toggle **Handling / Wheel Trial** or **Handling / Original**.
The trial uses four physical wheel colliders, rear-wheel drive, brake bias,
anti-roll and simulated barrier contact. It uses the same Ferrari, coastal
road, camera mounts, touch layout and engine audio; no automatic corner
steering or braking is applied in Wheel Trial. The legacy controller stays
available and is still used for Circuit/Sprint. Trial records are separate
from the legacy records, and no demo media is distributed.
