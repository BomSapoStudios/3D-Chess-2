// Screen facts Unity doesn't give: pixels per point and whether this is an iPad, so the menus
// and in-game controls can be sized in points like a native app (ScreenFit.cs).

#import <UIKit/UIKit.h>

extern "C" float _ScreenPixelsPerPoint()
{
    return (float)[UIScreen mainScreen].nativeScale;
}

extern "C" bool _ScreenIsPad()
{
    return [UIDevice currentDevice].userInterfaceIdiom == UIUserInterfaceIdiomPad;
}
