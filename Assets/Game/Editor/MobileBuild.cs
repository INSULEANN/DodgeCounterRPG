using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace DodgeCounter.EditorTools
{
    /// <summary>
    /// Makes an Xcode project for a test on an iPhone. From a terminal:
    /// Unity -batchmode -quit -projectPath . -buildTarget iOS -executeMethod DodgeCounter.EditorTools.MobileBuild.IOS
    /// Signing is left to Xcode or xcodebuild, so no Apple team is stored in the project.
    /// </summary>
    public static class MobileBuild
    {
        public const string IosFolder = "Builds/iOS";

        [MenuItem("Tools/Dodge Counter/Build iOS Xcode Project", priority = 40)]
        public static void IOS()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = IosFolder,
                target = BuildTarget.iOS,
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("iOS build " + report.summary.result + ", errors: " + report.summary.totalErrors);
        }
    }
}
