using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HammerForge.EditorTools
{
    /// 프로젝트를 처음 열 때 한 번: 빈 메인 씬을 만들어 빌드 목록에 넣고 세로 화면으로 맞춘다.
    [InitializeOnLoad]
    static class HammerForgeSetup
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        static HammerForgeSetup() { EditorApplication.delayCall += Run; }

        static void Run()
        {
            if (File.Exists(ScenePath) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.companyName = "Dogeon";
            PlayerSettings.productName = "HammerForge";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.dogeon.hammerforge");
            AssetDatabase.SaveAssets();
            Debug.Log("[HammerForge] 메인 씬 생성 완료. 플레이 버튼을 누르면 게임이 시작돼.");
        }
    }
}
