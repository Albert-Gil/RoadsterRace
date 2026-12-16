// U1.3 native diagnostics probe: the iOS readings Unity does not expose (thermal state, process footprint,
// available memory, Low Power Mode, process start time, device identity, native screen) and the share sheet.
// C entry points for P/Invoke from RoadsterRace.Runtime.IosDiagnosticsPlatform. Main thread only, as Unity calls them.
// Independent Unity probe; historical Capacitor reference: ref-u0:ios/App/App/SceneDelegate.swift (PerfProbe, removed in U1.7.1).

#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#include <mach/mach.h>
#include <os/proc.h>
#include <sys/sysctl.h>
#include <sys/types.h>
#include <sys/time.h>
#include <unistd.h>
#include <stdint.h>
#include <string.h>

// Implemented in Unity's trampoline (UnityAppController.mm); C linkage.
extern "C" UIViewController* UnityGetGLViewController(void);

// Returns a pointer that stays valid for the next few calls; C# copies it at once.
static const char* RRStash(NSString* value)
{
    static char ring[8][128];
    static unsigned next = 0;
    char* slot = ring[next++ & 7u];
    const char* utf8 = (value != nil) ? [value UTF8String] : NULL;
    if (utf8 == NULL)
    {
        slot[0] = '\0';
    }
    else
    {
        strlcpy(slot, utf8, sizeof(ring[0]));
    }
    return slot;
}

extern "C"
{
    // task_vm_info.phys_footprint: what Xcode and jetsam count. -1 on failure.
    int64_t RRDiag_PhysFootprintBytes(void)
    {
        task_vm_info_data_t info;
        mach_msg_type_number_t count = TASK_VM_INFO_COUNT;
        kern_return_t result = task_info(mach_task_self(), TASK_VM_INFO, (task_info_t)&info, &count);
        if (result != KERN_SUCCESS)
        {
            return -1;
        }
        return (int64_t)info.phys_footprint;
    }

    // os_proc_available_memory(): how much more this process may use. -1 when it reports 0 (unsupported).
    int64_t RRDiag_AvailableBytes(void)
    {
        size_t available = os_proc_available_memory();
        return available > 0 ? (int64_t)available : -1;
    }

    // 0 nominal, 1 fair, 2 serious, 3 critical, -1 unknown.
    int RRDiag_ThermalState(void)
    {
        switch ([NSProcessInfo processInfo].thermalState)
        {
            case NSProcessInfoThermalStateNominal: return 0;
            case NSProcessInfoThermalStateFair: return 1;
            case NSProcessInfoThermalStateSerious: return 2;
            case NSProcessInfoThermalStateCritical: return 3;
            default: return -1;
        }
    }

    int RRDiag_LowPowerMode(void)
    {
        return [NSProcessInfo processInfo].lowPowerModeEnabled ? 1 : 0;
    }

    // Process start (sysctl kinfo_proc), ms since the Unix epoch. -1 on failure.
    int64_t RRDiag_ProcessStartEpochMs(void)
    {
        struct kinfo_proc proc;
        size_t size = sizeof(proc);
        int mib[4] = { CTL_KERN, KERN_PROC, KERN_PROC_PID, (int)getpid() };
        memset(&proc, 0, sizeof(proc));
        if (sysctl(mib, 4, &proc, &size, NULL, 0) != 0 || size == 0)
        {
            return -1;
        }
        struct timeval start = proc.kp_proc.p_un.__p_starttime;
        return (int64_t)start.tv_sec * 1000 + (int64_t)start.tv_usec / 1000;
    }

    // Hardware identifier, e.g. iPhone17,2.
    const char* RRDiag_Machine(void)
    {
        char machine[64] = { 0 };
        size_t length = sizeof(machine);
        if (sysctlbyname("hw.machine", machine, &length, NULL, 0) != 0)
        {
            return RRStash(nil);
        }
        return RRStash([NSString stringWithUTF8String:machine]);
    }

    const char* RRDiag_SystemName(void)
    {
        return RRStash([UIDevice currentDevice].systemName);
    }

    const char* RRDiag_SystemVersion(void)
    {
        return RRStash([UIDevice currentDevice].systemVersion);
    }

    const char* RRDiag_AppBuild(void)
    {
        id build = [[NSBundle mainBundle] objectForInfoDictionaryKey:@"CFBundleVersion"];
        return RRStash([build isKindOfClass:[NSString class]] ? (NSString*)build : nil);
    }

    // Native screen pixels (portrait-oriented, as UIScreen.nativeBounds reports them).
    int RRDiag_NativeWidth(void)
    {
        return (int)[UIScreen mainScreen].nativeBounds.size.width;
    }

    int RRDiag_NativeHeight(void)
    {
        return (int)[UIScreen mainScreen].nativeBounds.size.height;
    }

    int RRDiag_MaxFramesPerSecond(void)
    {
        return (int)[UIScreen mainScreen].maximumFramesPerSecond;
    }

    // Points to pixels (UIScreen.scale) and the current screen size in points.
    double RRDiag_ScreenScale(void)
    {
        return (double)[UIScreen mainScreen].scale;
    }

    int RRDiag_PointsWidth(void)
    {
        return (int)[UIScreen mainScreen].bounds.size.width;
    }

    int RRDiag_PointsHeight(void)
    {
        return (int)[UIScreen mainScreen].bounds.size.height;
    }

    // Opens the iOS share sheet for one file (Save to Files, Mail, AirDrop). Returns 1 when it was scheduled.
    int RRDiag_Share(const char* path)
    {
        if (path == NULL)
        {
            return 0;
        }
        NSString* filePath = [NSString stringWithUTF8String:path];
        if (filePath == nil || filePath.length == 0)
        {
            return 0;
        }
        NSURL* url = [NSURL fileURLWithPath:filePath];
        dispatch_async(dispatch_get_main_queue(), ^{
            UIViewController* root = UnityGetGLViewController();
            if (root == nil)
            {
                return;
            }
            UIActivityViewController* sheet = [[UIActivityViewController alloc] initWithActivityItems:@[ url ] applicationActivities:nil];
            UIPopoverPresentationController* popover = sheet.popoverPresentationController;
            if (popover != nil)
            {
                popover.sourceView = root.view;
                popover.sourceRect = CGRectMake(CGRectGetMidX(root.view.bounds), CGRectGetMidY(root.view.bounds), 1, 1);
                popover.permittedArrowDirections = (UIPopoverArrowDirection)0;
            }
            [root presentViewController:sheet animated:YES completion:nil];
        });
        return 1;
    }
}
