using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HammerForge.EditorTools
{
    /// 메뉴 HammerForge > iOS 빌드 : Builds/iOS 에 Xcode 프로젝트를 만든다. 결과는 Logs/build_result.txt
    static class HammerForgeBuild
    {
        const string Log = "Logs/build_result.txt";

        [MenuItem("HammerForge/iOS 빌드")]
        static void BuildIOS()
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Log, "빌드 시작 " + DateTime.Now + "\n");
            try
            {
                if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
                {
                    File.AppendAllText(Log, "FAILED: iOS Build Support 모듈이 이 유니티 버전에 설치돼 있지 않음 (Unity Hub > Installs > 6000.3.28f1 > Add modules > iOS Build Support)\n");
                    return;
                }
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);

                PlayerSettings.iOS.targetOSVersionString = "15.0";
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
                PlayerSettings.statusBarHidden = true;
                // 서명: 자동 서명 + 네 Apple 팀 (Xcode에서 매번 고를 필요 없게)
                PlayerSettings.iOS.appleEnableAutomaticSigning = true;
                PlayerSettings.iOS.appleDeveloperTeamID = "SCS89UL624";
                PlayerSettings.iOS.microphoneUsageDescription = "";
                // TestFlight용: 앱 이름 · 버전 · 빌드 번호(올릴 때마다 +1) · 아이콘
                PlayerSettings.productName = "망치 대장간";
                PlayerSettings.bundleVersion = "1.0.1";
                int bn; int.TryParse(PlayerSettings.iOS.buildNumber, out bn);
                PlayerSettings.iOS.buildNumber = (bn + 1).ToString();
                var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon/AppIcon.png");
                if (icon != null) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                File.AppendAllText(Log, "버전 " + PlayerSettings.bundleVersion + " (" + PlayerSettings.iOS.buildNumber + ")" + (icon != null ? " · 아이콘 OK" : " · 아이콘 없음") + "\n");

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/Main.unity" },
                    locationPathName = "Builds/iOS",
                    target = BuildTarget.iOS,
                    options = BuildOptions.None
                });
                var sb = new StringBuilder();
                sb.AppendLine(report.summary.result + " · 에러 " + report.summary.totalErrors + " · " + DateTime.Now);
                foreach (var step in report.steps)
                    foreach (var m in step.messages)
                        if (m.type == LogType.Error || m.type == LogType.Exception) sb.AppendLine(m.content);
                File.AppendAllText(Log, sb.ToString());
            }
            catch (Exception e)
            {
                File.AppendAllText(Log, "EXCEPTION " + e + "\n");
            }
        }

#if UNITY_IOS
        // 수출 규정(암호화) 질문 자동 처리: 표준 HTTPS 외 암호화 안 씀
        [UnityEditor.Callbacks.PostProcessBuild]
        static void OnPostBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            var plistPath = Path.Combine(path, "Info.plist");
            var plist = new UnityEditor.iOS.Xcode.PlistDocument(); plist.ReadFromFile(plistPath);
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            plist.WriteToFile(plistPath);

            // Game Center 켜기 (순위표용): 권한(entitlement) + GameKit
            var projPath = UnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(path);
            var proj = new UnityEditor.iOS.Xcode.PBXProject(); proj.ReadFromFile(projPath);
            var cap = new UnityEditor.iOS.Xcode.ProjectCapabilityManager(projPath, "Unity-iPhone/HammerForge.entitlements", null, proj.GetUnityMainTargetGuid());
            cap.AddGameCenter();
            cap.WriteToFile();
        }
#endif
    }
}