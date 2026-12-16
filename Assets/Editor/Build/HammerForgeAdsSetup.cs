using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HammerForge.EditorTools
{
    /// Google Mobile Ads 설정에 AdMob 앱 ID 넣기 (설정 클래스가 internal이라 리플렉션으로 접근)
    public static class HammerForgeAdsSetup
    {
        const string IOSAppId = "ca-app-pub-5099368754095730~8484019195";
        const string Log = "Logs/ads_setup.txt";

        [MenuItem("HammerForge/광고 설정 (AdMob 앱 ID)")]
        public static void Setup()
        {
            try
            {
                Type t = null;
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    t = a.GetType("GoogleMobileAds.Editor.GoogleMobileAdsSettings");
                    if (t != null) break;
                }
                if (t == null) { File.WriteAllText(Log, "FAILED: GoogleMobileAdsSettings 타입 없음\n"); return; }
                var load = t.GetMethod("LoadInstance", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                var inst = (ScriptableObject)load.Invoke(null, null);
                t.GetProperty("GoogleMobileAdsIOSAppId").SetValue(inst, IOSAppId);
                var ut = t.GetProperty("UserTrackingUsageDescription");
                if (ut != null) ut.SetValue(inst, "맞춤 광고를 보여주는 데 사용돼요. 허용하지 않아도 게임은 그대로 할 수 있어요.");
                EditorUtility.SetDirty(inst); AssetDatabase.SaveAssets();
                File.WriteAllText(Log, "OK " + DateTime.Now + " iOS=" + t.GetProperty("GoogleMobileAdsIOSAppId").GetValue(inst) + " path=" + AssetDatabase.GetAssetPath(inst) + "\n");
            }
            catch (Exception e) { File.WriteAllText(Log, "EXCEPTION " + e + "\n"); }
        }
    }
}
