// U2.0 display times: when each frame actually appeared on the screen (MTLDrawable.presentedTime).
// Uses Unity's own RenderPluginDelegate hook. onFrameResolved runs on the main thread just before presentDrawable, with
// CADisplayLink and CAMetalDisplayLink alike, so nothing in the trampoline is patched and no render command is added.
// Metal calls the presented handler later on its own thread; C# drains the buffer once per Update.
// U2.0.2 keeps the first frames of the launch as well, raw and in submission order, for the first stable frame
// (unity/Tools/first-stable-frame.mjs). That buffer fills once and is never drained.

#import <Foundation/Foundation.h>
#import <Metal/Metal.h>
#import <QuartzCore/QuartzCore.h>
#include <os/lock.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>
#include <sys/sysctl.h>
#include <sys/time.h>
#include <sys/types.h>
#include <unistd.h>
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

    // One instant on both clocks: presentedTime's (CACurrentMediaTime) and the wall clock process start is given in.
    struct RRClockPair
    {
        double hostMs;
        double epochMs;
        double spreadMs;
    };

    // The host clock is read on both sides of the wall clock. The tightest of a few tries wins.
    RRClockPair RRReadClocks(void)
    {
        RRClockPair best = { 0, 0, -1 };
        for (int i = 0; i < 5; i++)
        {
            struct timeval wall;
            const double before = CACurrentMediaTime() * 1000.0;
            gettimeofday(&wall, NULL);
            const double after = CACurrentMediaTime() * 1000.0;
            if (best.spreadMs < 0 || after - before < best.spreadMs)
            {
                best.hostMs = (before + after) / 2.0;
                best.epochMs = (double)wall.tv_sec * 1000.0 + (double)wall.tv_usec / 1000.0;
                best.spreadMs = after - before;
            }
        }
        return best;
    }

    struct RRLaunchFrame
    {
        double drawable;
        double submittedMs;
        // -1 until Metal reports the frame, 0 when it was never shown.
        double presentedMs;
    };

    // Twenty seconds at 60 Hz.
    const int kLaunchCapacity = 1200;
    RRLaunchFrame s_launch[kLaunchCapacity];
    int s_launchCount = 0;
    int s_readyFrame = -1;
    bool s_readyMarked = false;
    bool s_prewarmed = false;
    RRClockPair s_loadedClock = { 0, 0, -1 };
    RRClockPair s_readyClock = { 0, 0, -1 };

    // When the app loads UnityFramework, inside main() and before UIApplicationMain: the wall clock has had the least time
    // to be adjusted since the process started, and iOS still says whether it started the process ahead of the tap (such a
    // launch has no meaningful process start).
    __attribute__((constructor)) void RRLaunchLoaded(void)
    {
        s_loadedClock = RRReadClocks();
        const char* prewarm = getenv("ActivePrewarm");
        s_prewarmed = prewarm != NULL && strcmp(prewarm, "1") == 0;
    }

    // Main thread, at submission. Returns the frame's slot, or -1 when the launch buffer is full.
    int RRLaunchSubmit(double drawable, double submittedMs)
    {
        os_unfair_lock_lock(&s_lock);
        int slot = -1;
        if (s_launchCount < kLaunchCapacity)
        {
            slot = s_launchCount++;
            s_launch[slot].drawable = drawable;
            s_launch[slot].submittedMs = submittedMs;
            s_launch[slot].presentedMs = -1;
            if (s_readyMarked && s_readyFrame < 0)
            {
                s_readyFrame = slot;
            }
        }
        os_unfair_lock_unlock(&s_lock);
        return slot;
    }

    void RRLaunchPresented(int slot, double presentedMs)
    {
        if (slot < 0)
        {
            return;
        }
        os_unfair_lock_lock(&s_lock);
        s_launch[slot].presentedMs = presentedMs;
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
    const int slot = RRLaunchSubmit((double)drawable.drawableID, submittedMs);
    // presentedTime is on the CACurrentMediaTime clock, and 0 when the frame was never shown.
    [drawable addPresentedHandler:^(id<MTLDrawable> shown) {
        const double presentedMs = shown.presentedTime * 1000.0;
        RRPush(submittedMs, presentedMs);
        RRLaunchPresented(slot, presentedMs);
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

    // The first scene frame without the splash has been rendered; the next drawable submitted is that frame.
    void RRDiag_LaunchReady(void)
    {
        if (s_readyMarked)
        {
            return;
        }
        s_readyClock = RRReadClocks();
        os_unfair_lock_lock(&s_lock);
        s_readyMarked = true;
        os_unfair_lock_unlock(&s_lock);
    }

    // process start (wall clock, ms, -1 on failure), prewarmed, the two clock pairs (host, epoch, spread; spread -1 when
    // not taken), and the ready frame's index or -1. Returns the capacity of the launch buffer.
    int RRDiag_LaunchInfo(double* values, int count)
    {
        if (values == NULL || count < 9)
        {
            return 0;
        }
        struct kinfo_proc proc;
        size_t size = sizeof(proc);
        int mib[4] = { CTL_KERN, KERN_PROC, KERN_PROC_PID, (int)getpid() };
        memset(&proc, 0, sizeof(proc));
        values[0] = -1;
        if (sysctl(mib, 4, &proc, &size, NULL, 0) == 0 && size > 0)
        {
            const struct timeval start = proc.kp_proc.p_un.__p_starttime;
            values[0] = (double)start.tv_sec * 1000.0 + (double)start.tv_usec / 1000.0;
        }
        values[1] = s_prewarmed ? 1 : 0;
        values[2] = s_loadedClock.hostMs;
        values[3] = s_loadedClock.epochMs;
        values[4] = s_loadedClock.spreadMs;
        values[5] = s_readyClock.hostMs;
        values[6] = s_readyClock.epochMs;
        values[7] = s_readyClock.spreadMs;
        os_unfair_lock_lock(&s_lock);
        values[8] = s_readyFrame;
        os_unfair_lock_unlock(&s_lock);
        return kLaunchCapacity;
    }

    // Copies up to capacity launch frames in submission order as drawable ID, submitted, presented (-1: not reported yet).
    int RRDiag_LaunchFrames(double* triples, int capacity)
    {
        if (triples == NULL)
        {
            return 0;
        }
        os_unfair_lock_lock(&s_lock);
        const int count = s_launchCount < capacity ? s_launchCount : capacity;
        for (int i = 0; i < count; i++)
        {
            triples[3 * i] = s_launch[i].drawable;
            triples[3 * i + 1] = s_launch[i].submittedMs;
            triples[3 * i + 2] = s_launch[i].presentedMs;
        }
        os_unfair_lock_unlock(&s_lock);
        return count;
    }
}
