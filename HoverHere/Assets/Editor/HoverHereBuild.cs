// ##################################################################################
// Command line build of the Windows game, used by WorkflowHelper\6_Build_Game.bat:
//   Unity.exe -batchmode -quit -projectPath <HoverHere> -buildTarget Win64
//             -executeMethod HoverHereBuild.BuildWindows -hhOutput <folder> [-hhDevelopment]
// Builds the enabled scenes of the build settings to <folder>\HoverHere.exe. The launcher reads the
// log lines "[HoverHereBuild] ERROR ..." and "[HoverHereBuild] RESULT <result> ...".
// ##################################################################################
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class HoverHereBuild
{
    public const string Exe_Name = "HoverHere.exe";
    public const string Default_Output = "Build/Win";

    // entry point of the command line build: builds, then quits Unity with exit code 0 (success) or 1
    public static void BuildWindows()
    {
        bool ok = false;
        try
        {
            string output = Get_Argument("-hhOutput");
            ok = Build(string.IsNullOrEmpty(output) ? Default_Output : output, Has_Argument("-hhDevelopment"));
        }
        catch (Exception e)
        {
            Debug.Log("[HoverHereBuild] ERROR " + e);
            Debug.Log("[HoverHereBuild] RESULT Failed");
        }
        EditorApplication.Exit(ok ? 0 : 1);
    }

    // builds the game to <output>\HoverHere.exe (a relative output is relative to the Unity project), true on success
    public static bool Build(string output, bool development)
    {
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            Debug.Log("[HoverHereBuild] ERROR no enabled scene in File > Build Profiles > Scene List");
            Debug.Log("[HoverHereBuild] RESULT Failed");
            return false;
        }

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(Path.GetFullPath(output), Exe_Name),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = development ? BuildOptions.Development : BuildOptions.None
        };
        Debug.Log("[HoverHereBuild] building " + string.Join(", ", scenes) + " to " + options.locationPathName +
                  (development ? " (development build)" : ""));

        BuildReport report = BuildPipeline.BuildPlayer(options);
        foreach (BuildStep step in report.steps)
        {
            foreach (BuildStepMessage message in step.messages)
            {
                if (message.type == LogType.Error || message.type == LogType.Exception)
                    Debug.Log("[HoverHereBuild] ERROR " + message.content);
            }
        }
        BuildSummary summary = report.summary;
        Debug.Log("[HoverHereBuild] RESULT " + summary.result + " errors=" + summary.totalErrors + " warnings=" +
                  summary.totalWarnings + " seconds=" + (int)summary.totalTime.TotalSeconds + " path=" + options.locationPathName);
        return summary.result == BuildResult.Succeeded;
    }

    private static string Get_Argument(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        }
        return null;
    }

    private static bool Has_Argument(string name)
    {
        return Environment.GetCommandLineArgs().Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
    }
}
#endif
