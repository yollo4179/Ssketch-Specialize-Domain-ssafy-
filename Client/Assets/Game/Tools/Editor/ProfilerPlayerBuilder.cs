using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>기존 ProfilerMarker를 수집할 Windows Development Player를 만드는 도구입니다.</summary>
public static class ProfilerPlayerBuilder
{
    private const string OutputArgument = "-profiler-build-output";
    private const string DefaultOutputPath = "Build/fallback-4player-profiler/SSketch.exe";

    /// <summary>Deep Profiling 없이 Profiler가 활성화된 Windows 개발 빌드를 만드는 과정입니다.</summary>
    public static void BuildWindowsDevelopmentPlayer()
    {
        string outputPath = ReadOutputPath();
        string fullOutputPath = Path.GetFullPath(outputPath);
        string outputDirectory = Path.GetDirectoryName(fullOutputPath);
        if (string.IsNullOrWhiteSpace(outputDirectory))
            throw new InvalidOperationException("Profiler 빌드 출력 디렉터리가 필요합니다.");

        Directory.CreateDirectory(outputDirectory);

        List<string> scenePaths = new List<string>();
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int index = 0; index < scenes.Length; index++)
        {
            if (scenes[index].enabled) scenePaths.Add(scenes[index].path);
        }

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenePaths.ToArray(),
            locationPathName = fullOutputPath,
            target = BuildTarget.StandaloneWindows64,
            // Development는 ProfilerMarker 수집을 활성화합니다. Deep Profiling은 포함하지 않습니다.
            options = BuildOptions.Development | BuildOptions.StrictMode,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Profiler Development Build 실패: {report.summary.result}, " +
                $"errors={report.summary.totalErrors}");
        }

        string manifestPath = Path.Combine(outputDirectory, "profiler-build.json");
        File.WriteAllText(
            manifestPath,
            "{\n" +
            "  \"developmentBuild\": true,\n" +
            "  \"deepProfiling\": false,\n" +
            $"  \"unityVersion\": \"{Application.unityVersion}\",\n" +
            $"  \"builtAt\": \"{DateTime.Now:O}\"\n" +
            "}\n");

        Debug.Log(
            $"[ProfilerPlayerBuilder] Build succeeded path={fullOutputPath} " +
            $"size={report.summary.totalSize} duration={report.summary.totalTime}");
    }

    private static string ReadOutputPath()
    {
        string[] arguments = Environment.GetCommandLineArgs();
        for (int index = 0; index < arguments.Length - 1; index++)
        {
            if (string.Equals(arguments[index], OutputArgument, StringComparison.OrdinalIgnoreCase))
                return arguments[index + 1];
        }

        return DefaultOutputPath;
    }
}
