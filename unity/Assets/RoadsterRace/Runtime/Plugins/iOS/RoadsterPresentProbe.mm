// U2.0 display times: when each frame actually appeared on the screen (MTLDrawable.presentedTime).
// Uses Unity's own RenderPluginDelegate hook. onFrameResolved runs on the main thread just before presentDrawable, with
// CADisplayLink and CAMetalDisplayLink alike, so nothing in the trampoline is patched and no render command is added.
// Metal calls the presented handler later on its own thread; C# drains the buffer once per Update.

#import <Foundation/Foundation.h>
#import <Metal/Metal.h>
#import <QuartzCore/QuartzCore.h>
#include <os/lock.h>
#include <stdint.h>
#import "UnityAppController.h"
#include "Unity/DisplayManager.h"

namespace
{
    struct RRPresent
    {
        double submittedMs;
        double presentedMs;
    };

    // About four seconds at 120 Hz; C# reads it every frame.
    const int kCapacity = 512;
    RRPresent s_ring[kCapacity];
    int s_first = 0;
    int s_count = 0;
    int s_lost = 0;
    os_unfair_lock s_lock = OS_UNFAIR_LOCK_INIT;

    void RRPush(double submittedMs, double presentedMs)
    {
        os_unfair_lock_lock(&s_lock);
        if (s_count < kCapacity)
        {
            RRPresent& slot = s_ring[(s_first + s_count) % kCapacity];
            slot.submittedMs = submittedMs;
            slot.presentedMs = presentedMs;
            s_count++;
        }
        else
        {
            s_lost++;
        }
        os_unfair_lock_unlock(&s_lock);
    }
}

@interface RRPresentProbe : NSObject<RenderPluginDelegate>
@end

@implementation RRPresentProbe
{
    NSUInteger _lastDrawable;
    BOOL _hasLast;
}

- (void)mainDisplayInited:(struct UnityDisplaySurfaceBase*)surface
{
}

// Unity calls this twice per frame on the main display; the drawable's ID makes the second call a no-op.
- (void)onFrameResolved
{
    UnityDisplaySurfaceMTL* surface = (UnityDisplaySurfaceMTL*)GetMainDisplaySurface();
    if (surface == NULL)
    {
        return;
    }
    id<CAMetalDrawable> drawable = surface->swapchain.drawable;
    if (drawable == nil || (_hasLast && drawable.drawableID == _lastDrawable))
    {
        return;
    }
    _hasLast = YES;
    _lastDrawable = drawable.drawableID;
    const double submittedMs = CACurrentMediaTime() * 1000.0;
    // presentedTime is on the CACurrentMediaTime clock, and 0 when the frame was never shown.
    [drawable addPresentedHandler:^(id<MTLDrawable> shown) {
        RRPush(submittedMs, shown.presentedTime * 1000.0);
    }];
}

@end

static RRPresentProbe* s_probe = nil;

extern "C"
{
    // 1 when the probe is in place. 0 without Metal, or when something else already owns Unity's single render delegate.
    int RRDiag_PresentStart(void)
    {
        UnityAppController* controller = GetAppController();
        if (controller == nil || UnitySelectedRenderingAPI() != apiMetal)
        {
            return 0;
        }
        if (s_probe == nil)
        {
            if (controller.renderDelegate != nil)
            {
                return 0;
            }
            s_probe = [[RRPresentProbe alloc] init];
            controller.renderDelegate = s_probe;
        }
        return controller.renderDelegate == s_probe ? 1 : 0;
    }

    // Now on the clock presentedTime uses (ms).
    double RRDiag_HostTimeMs(void)
    {
        return CACurrentMediaTime() * 1000.0;
    }

    // Copies up to capacity reports, oldest first, as submitted/presented pairs. lost: reports dropped since the last call.
    int RRDiag_PresentDrain(double* pairs, int capacity, int* lost)
    {
        if (pairs == NULL || lost == NULL)
        {
            return 0;
        }
        os_unfair_lock_lock(&s_lock);
        const int count = s_count < capacity ? s_count : capacity;
        for (int i = 0; i < count; i++)
        {
            const RRPresent& slot = s_ring[(s_first + i) % kCapacity];
            pairs[2 * i] = slot.submittedMs;
            pairs[2 * i + 1] = slot.presentedMs;
        }
        s_first = (s_first + count) % kCapacity;
        s_count -= count;
        // The losses come after everything buffered, so report them only once the buffer is empty.
        *lost = s_count == 0 ? s_lost : 0;
        if (s_count == 0)
        {
            s_lost = 0;
        }
        os_unfair_lock_unlock(&s_lock);
        return count;
    }
}
