// 아이폰 햅틱 (UIFeedbackGenerator). Unity C# 에서 DllImport("__Internal") 로 호출
#import <UIKit/UIKit.h>

extern "C" {
    // 0 가벼움, 1 중간, 2 묵직, 3 딱딱, 4 부드러움
    void HF_Impact(int style, float intensity) {
        UIImpactFeedbackStyle s = UIImpactFeedbackStyleLight;
        switch (style) {
            case 1: s = UIImpactFeedbackStyleMedium; break;
            case 2: s = UIImpactFeedbackStyleHeavy; break;
            case 3: s = UIImpactFeedbackStyleRigid; break;
            case 4: s = UIImpactFeedbackStyleSoft; break;
        }
        UIImpactFeedbackGenerator *g = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
        [g prepare];
        [g impactOccurredWithIntensity:intensity];
    }

    // 0 성공, 1 경고, 2 실패
    void HF_Notify(int type) {
        UINotificationFeedbackGenerator *g = [[UINotificationFeedbackGenerator alloc] init];
        [g prepare];
        [g notificationOccurred:(UINotificationFeedbackType)type];
    }
}
