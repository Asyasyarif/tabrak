#import <UIKit/UIKit.h>

extern "C" void TabrakImpact(float intensity)
{
    if (UIApplication.sharedApplication.applicationState != UIApplicationStateActive) return;
    static UIImpactFeedbackGenerator *feedback;
    if (!feedback) feedback = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
    [feedback impactOccurredWithIntensity:intensity];
}
