#import <AVFoundation/AVFoundation.h>

// 무음 스위치가 켜져 있어도 게임 소리가 나게 (다른 앱 음악은 끊지 않음)
extern "C" void HFAudio_Playback()
{
    AVAudioSession *s = [AVAudioSession sharedInstance];
    [s setCategory:AVAudioSessionCategoryPlayback withOptions:AVAudioSessionCategoryOptionMixWithOthers error:nil];
    [s setActive:YES error:nil];
}
