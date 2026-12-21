# Unity Games

Unity 6000.7.1f1 · Universal Render Pipeline · Android ARM64 · IL2CPP

## Test the first APK

Launch the app in landscape. A ring of twelve pieces should rotate around a gold sphere. Tap once to reverse it, then tap again to restore its direction. The bottom line shows the app version and graphics API. This scene checks startup, rendering and touch input before gameplay assets are added.

## Build

Open the repository root with the editor version in `ProjectSettings/ProjectVersion.txt` and Android Build Support, including the SDK, NDK and OpenJDK. Switch the active platform to Android. Run the Edit Mode tests in Test Runner and select **Build → Android test APK**. The output is `Builds/UnityGames.apk`.

For a licensed command-line editor on Linux or macOS, set `UNITY_EDITOR` to the editor executable and run from this directory.

```sh
"$UNITY_EDITOR" -batchmode -nographics -projectPath "$PWD" -buildTarget Android -runTests -testPlatform EditMode -testResults "$PWD/Logs/editmode.xml" -logFile -
"$UNITY_EDITOR" -batchmode -nographics -quit -projectPath "$PWD" -buildTarget Android -executeMethod AndroidApk.Build -logFile -
```

Unity Build Automation can use its standard Android builder with branch `main`, the project at the repository root, APK output, and debug signing for test installations. Keep signing credentials outside Git. This repository is public.
