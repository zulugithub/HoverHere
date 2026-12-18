// ##################################################################################
// https://forum.unity.com/threads/get-build-number-from-a-script.641725/
// see file Assets/Editor/PlotBuildTools.cs
// see file Assets/Scripting/PlotBuildSettings.cs
// they generate - Build_Settings.asset (Scriptable Object) that can be accessed in game to show the version/build info
//               - Build/Version.txt that is used by InnoSetup when creating an installer (see InnoSetup.iss)
// ##################################################################################
#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using PlotKids.Infra;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class PlotBuildTools : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        Debug.Log("[PlotBuildTools] Preparing build...");
        string[] guids = AssetDatabase.FindAssets("t:PlotBuildSettings");
        if (guids.Length == 0) { Debug.LogError("[PlotBuildTools] Build_Settings.asset not found!"); return; }
        if (guids.Length > 1) Debug.LogWarning("[PlotBuildTools] Multiple Build Settings found. Using first one.");
        string path = AssetDatabase.GUIDToAssetPath(guids[0]);
        var settings = AssetDatabase.LoadAssetAtPath<PlotBuildSettings>(path);
        if (settings == null) { Debug.LogError("[PlotBuildTools] Could not load Build Settings!"); return; }

        settings.LastBuildTime = DateTime.Now.ToString("yyyy/MM/dd (HH:mm)");
        var group = BuildPipeline.GetBuildTargetGroup(report.summary.platform);
        var namedBuildTarget = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(report.summary.platform));
        settings.ScriptingBackend = PlayerSettings.GetScriptingBackend(namedBuildTarget).ToString();
        settings.RepositoryVersion = GetGitVersion();
#if UNITY_CLOUD_BUILD
        settings.RepositoryVersion += "-cloud";
#endif
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory("Build");
        File.WriteAllText(Path.Combine("Build", "Version.txt"), $"version = '{settings.LastBuildTime}'");
        Debug.Log($"[PlotBuildTools] Build information updated: {settings.RepositoryVersion}");
    }


    private static string GetGitVersion()
    {
        try
        {
            var info = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = "rev-parse --short HEAD",
                WorkingDirectory = Path.GetFullPath("."),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using (var process = Process.Start(info))
            {
                string version = process.StandardOutput.ReadToEnd().Trim();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();

                if (process.ExitCode != 0)
                {
                    Debug.LogWarning("[PlotBuildTools] Git error: " + error);
                    return "unknown";
                }

                return version;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[PlotBuildTools] Unable to get Git version: " + e.Message);
            return "unknown";
        }
    }

}
#endif
