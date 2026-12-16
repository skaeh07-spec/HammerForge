using System.Runtime.InteropServices;

namespace HammerForge
{
    /// 아이폰 진동. 에디터·다른 플랫폼에서는 아무것도 안 함
    public static class Haptics
    {
        public const int Light = 0, Medium = 1, Heavy = 2, Rigid = 3, Soft = 4;
        public const int Success = 0, Warning = 1, Error = 2;
        public static bool Enabled = true;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void HF_Impact(int style, float intensity);
        [DllImport("__Internal")] static extern void HF_Notify(int type);
#endif

        public static void Impact(int style, float intensity = 1f)
        {
            if (!Enabled) return;
#if UNITY_IOS && !UNITY_EDITOR
            HF_Impact(style, intensity);
#endif
        }

        public static void Notify(int type)
        {
            if (!Enabled) return;
#if UNITY_IOS && !UNITY_EDITOR
            HF_Notify(type);
#endif
        }
    }
}
