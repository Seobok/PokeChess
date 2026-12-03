using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace PokeChess.Editor
{
    public static class LocalServerBuild
    {
        [MenuItem("PokeChess/Build/Local Windows Server")]
        public static void Build()
        {
            var output=Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),"PokeChess","LocalServers","Build","PokeChessServer.exe");
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            if(scenes.Length==0)throw new System.InvalidOperationException("No enabled build scenes");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=scenes,locationPathName=output,target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
            if(report.summary.result!=BuildResult.Succeeded)throw new System.InvalidOperationException("Local server build failed: "+report.summary.result);
            Debug.Log("Local Windows server built: "+output);
        }
    }
}
