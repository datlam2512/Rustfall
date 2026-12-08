using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// =====================================================================
//  BUILDTOOLS.CS - export game bằng 1 cú bấm (chỉ chạy trong Unity Editor).
//  Menu "Rustfall > Build Windows": build bản Windows 64-bit vào thư mục Builds/Windows
//  (thư mục Builds/ đã nằm trong .gitignore nên không bị đẩy lên git).
//  Dùng đúng danh sách Scene trong Build Settings.
// =====================================================================
public static class BuildTools
{
    const string OutDir = "Builds/Windows";

    [MenuItem("Rustfall/Build Windows", priority = 200)]
    static void BuildWindows()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            EditorUtility.DisplayDialog("Rustfall", "Chưa có Scene nào trong Build Settings.", "OK");
            return;
        }

        // xoá bản build cũ để không lẫn file cũ
        if (Directory.Exists(OutDir)) Directory.Delete(OutDir, true);
        Directory.CreateDirectory(OutDir);

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(OutDir, PlayerSettings.productName + ".exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        var sum = report.summary;

        if (sum.result == BuildResult.Succeeded)
        {
            Debug.Log(string.Format("[Rustfall] Build xong: {0} ({1:0.0} MB, {2:0}s)",
                options.locationPathName, sum.totalSize / (1024f * 1024f), sum.totalTime.TotalSeconds));
            EditorUtility.RevealInFinder(options.locationPathName);
        }
        else
        {
            Debug.LogError("[Rustfall] Build thất bại: " + sum.result + " - xem chi tiết trong Console.");
        }
    }
}
