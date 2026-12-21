# Apex Coast

Unity 6.7 Android ARM64 driving prototype. Choose a paint colour, drag the car to look around and select Circuit, Sprint or Time Trial. The two-lap circuit is the default. The player uses the same car mesh in the garage and in races. Rivals have a lower polygon budget.

## Driving

Hold GAS on the right. Tap the left or right arrow to change lines and brake before tight bends. With assist on, steering helps follow the road. DRIFT reduces grip while steering. Tap CHASE to cycle through the cockpit and wide camera. II pauses. Finishing earns credits for engine and tyre upgrades. Personal bests and purchases are local.

In the editor use Enter, WASD or arrow keys, Space to drift, C for the camera and Escape to pause.

## Build

Open the root in Unity 6000.7 with Android Build Support, SDK, NDK and OpenJDK. Switch to Android, run Edit Mode tests and choose Build → Android test APK. Unity Build Automation uses the root project on main and the Android APK configuration. Debug signing is for device tests.

The route is a 1.75 km closed spline. The planar handling model uses grip-limited yaw, slip and drag. Pitch and roll are visual. Audio is synthesized. The landscape and buildings use procedural geometry. Reflections use a fixed environment map. Phone rendering will differ from a path-traced Blender studio render.

See [CREDITS.md](CREDITS.md) for the car, environment maps, font and terms.
