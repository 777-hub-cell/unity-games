using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.SceneManagement;

public class BuildChecks
{
    [Test] public void LaunchSceneIsFirst()
    {
        Assert.AreEqual("Assets/Scenes/Launch.unity", SceneUtility.GetScenePathByBuildIndex(0));
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Launch.unity"));
    }

    [Test] public void AndroidUsesArm64AndIl2Cpp()
    {
        Assert.AreEqual(AndroidArchitecture.ARM64, PlayerSettings.Android.targetArchitectures);
        Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android));
        Assert.AreEqual("com.hubcell777.apexcoast.wheeltrial", PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android));
    }
}
