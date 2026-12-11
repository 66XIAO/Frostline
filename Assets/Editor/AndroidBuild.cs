using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class AndroidBuild
{
    internal const string Scene = "Assets/Scenes/Downhill.unity";

    [MenuItem("Frostline/Build Android APK")]
    public static void Build()
    {
        CompanionBuildCheck.Run();
        BuildVerified();
    }

    internal static string BuildVerified()
    {
        EditorUserBuildSettings.buildAppBundle=false;
        string output=Path.GetFullPath($"Builds/Android/Frostline-{PlayerSettings.bundleVersion}.apk");
        string pending=Path.Combine(Path.GetDirectoryName(output),".staging",Path.GetFileName(output));
        Directory.CreateDirectory(Path.GetDirectoryName(pending));
        File.Delete(pending);
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            scenes=new[]{Scene},locationPathName=pending,target=BuildTarget.Android,options=BuildOptions.None
        });
        if(result.summary.result!=BuildResult.Succeeded)
            throw new Exception("Android build failed: "+result.summary.result);
        if(File.Exists(output))File.Replace(pending,output,null);else File.Move(pending,output);
        Debug.Log("APK: "+output);
        return output;
    }
}
