import UIKit
import Capacitor
import Darwin
import os

class SceneDelegate: UIResponder, UIWindowSceneDelegate {
    var window: UIWindow?

    func scene(_ scene: UIScene, willConnectTo session: UISceneSession, options connectionOptions: UIScene.ConnectionOptions) {
        guard let windowScene = scene as? UIWindowScene else { return }

        window = UIWindow(windowScene: windowScene)
        window?.rootViewController = GameViewController()
        window?.makeKeyAndVisible()

        SceneDelegateProxy.shared.scene(scene, willConnectTo: session, options: connectionOptions)
    }

    // IOS-01: keep the screen awake only while RoadsterRace is the active foreground scene. The
    // device-wide Auto-Lock setting is never changed; the normal idle policy returns as soon as the
    // scene resigns active or enters the background (manual lock, app switch, calls, Control Centre).
    func sceneDidBecomeActive(_ scene: UIScene) {
        UIApplication.shared.isIdleTimerDisabled = true
    }

    func sceneWillResignActive(_ scene: UIScene) {
        UIApplication.shared.isIdleTimerDisabled = false
    }

    func sceneDidEnterBackground(_ scene: UIScene) {
        UIApplication.shared.isIdleTimerDisabled = false
    }

    func scene(_ scene: UIScene, openURLContexts URLContexts: Set<UIOpenURLContext>) {
        SceneDelegateProxy.shared.scene(scene, openURLContexts: URLContexts)
    }

    func scene(_ scene: UIScene, continue userActivity: NSUserActivity) {
        SceneDelegateProxy.shared.scene(scene, continue: userActivity)
    }
}

/// Full-screen racing view. Thrust pads sit near the screen corners, so system edge swipes
/// (Home, Control Centre) need a second swipe.
/// The status bar (UIStatusBarHidden in Info.plist) and the home indicator are hidden by
/// Capacitor's SystemBars plugin (`plugins.SystemBars.hidden` in capacitor.config.ts): Capacitor 8
/// declares prefersHomeIndicatorAutoHidden itself as public, not open, so it cannot be overridden here.
class GameViewController: CAPBridgeViewController {
    override var preferredScreenEdgesDeferringSystemGestures: UIRectEdge { .all }

    override func capacitorDidLoad() {
        bridge?.registerPluginInstance(PerfProbePlugin())
    }
}

/// U0.10 web performance baseline (temporary test tooling; remove after U1.7, see
/// docs/benchmarks/2026-12-13-u0-10-procedure.md). Read-only: memory, thermal state, process start and device
/// identity for src/app/benchmark-runtime.ts, plus a share sheet for the exported JSON. It changes nothing in the game.
/// Memory is this app process only (phys_footprint); WKWebView's WebContent and GPU processes are not readable here.
@objc(PerfProbePlugin)
public class PerfProbePlugin: CAPPlugin, CAPBridgedPlugin {
    public let identifier = "PerfProbePlugin"
    public let jsName = "PerfProbe"
    public let pluginMethods: [CAPPluginMethod] = [
        CAPPluginMethod(name: "snapshot", returnType: CAPPluginReturnPromise),
        CAPPluginMethod(name: "share", returnType: CAPPluginReturnPromise)
    ]
    // Touched only on the main queue.
    private var memoryWarnings = 0
    private var thermalChanges: [[String: Any]] = []
    private var observers: [NSObjectProtocol] = []

    override public func load() {
        DispatchQueue.main.async {
            self.thermalChanges.append(["state": Self.thermalName(ProcessInfo.processInfo.thermalState), "epochMs": Self.nowMs()])
            let center = NotificationCenter.default
            self.observers.append(center.addObserver(forName: ProcessInfo.thermalStateDidChangeNotification, object: nil, queue: .main) { [weak self] _ in
                self?.thermalChanges.append(["state": Self.thermalName(ProcessInfo.processInfo.thermalState), "epochMs": Self.nowMs()])
            })
            self.observers.append(center.addObserver(forName: UIApplication.didReceiveMemoryWarningNotification, object: nil, queue: .main) { [weak self] _ in
                self?.memoryWarnings += 1
            })
        }
    }

    @objc func snapshot(_ call: CAPPluginCall) {
        DispatchQueue.main.async {
            let info = Bundle.main.infoDictionary ?? [:]
            let screen = self.bridge?.viewController?.view.window?.windowScene?.screen
            call.resolve([
                "physFootprintBytes": Double(Self.footprint()),
                "availableBytes": Double(os_proc_available_memory()),
                "thermalState": Self.thermalName(ProcessInfo.processInfo.thermalState),
                "lowPowerMode": ProcessInfo.processInfo.isLowPowerModeEnabled,
                "memoryWarnings": self.memoryWarnings,
                "processStartEpochMs": Self.processStartMs(),
                "machine": Self.machine(),
                "systemName": UIDevice.current.systemName,
                "systemVersion": UIDevice.current.systemVersion,
                "appVersion": info["CFBundleShortVersionString"] as? String ?? "",
                "appBuild": info["CFBundleVersion"] as? String ?? "",
                "nativeWidth": Double(screen?.nativeBounds.width ?? 0),
                "nativeHeight": Double(screen?.nativeBounds.height ?? 0),
                "maxFramesPerSecond": screen?.maximumFramesPerSecond ?? 0,
                "thermalChanges": self.thermalChanges
            ])
        }
    }

    @objc func share(_ call: CAPPluginCall) {
        guard let json = call.getString("json"), let name = call.getString("filename") else {
            call.reject("json and filename are required")
            return
        }
        let url = FileManager.default.temporaryDirectory.appendingPathComponent((name as NSString).lastPathComponent)
        do { try json.write(to: url, atomically: true, encoding: .utf8) } catch {
            call.reject("Could not write the benchmark file")
            return
        }
        DispatchQueue.main.async {
            guard let controller = self.bridge?.viewController else {
                call.reject("No view to present the share sheet")
                return
            }
            let sheet = UIActivityViewController(activityItems: [url], applicationActivities: nil)
            if let popover = sheet.popoverPresentationController {
                popover.sourceView = controller.view
                popover.sourceRect = CGRect(x: controller.view.bounds.midX, y: controller.view.bounds.midY, width: 1, height: 1)
                popover.permittedArrowDirections = []
            }
            sheet.completionWithItemsHandler = { _, completed, _, _ in call.resolve(["completed": completed]) }
            controller.present(sheet, animated: true)
        }
    }

    private static func nowMs() -> Double { Date().timeIntervalSince1970 * 1000 }

    private static func thermalName(_ state: ProcessInfo.ThermalState) -> String {
        switch state {
        case .nominal: return "nominal"
        case .fair: return "fair"
        case .serious: return "serious"
        case .critical: return "critical"
        @unknown default: return "unknown"
        }
    }

    /// The footprint Xcode's memory gauge and jetsam use for this process.
    private static func footprint() -> UInt64 {
        var info = task_vm_info_data_t()
        var count = mach_msg_type_number_t(MemoryLayout<task_vm_info_data_t>.size / MemoryLayout<integer_t>.size)
        let result = withUnsafeMutablePointer(to: &info) {
            $0.withMemoryRebound(to: integer_t.self, capacity: Int(count)) {
                task_info(mach_task_self_, task_flavor_t(TASK_VM_INFO), $0, &count)
            }
        }
        return result == KERN_SUCCESS ? info.phys_footprint : 0
    }

    /// Process start time in ms since the Unix epoch (0 if unavailable).
    private static func processStartMs() -> Double {
        var process = kinfo_proc()
        var size = MemoryLayout<kinfo_proc>.stride
        var mib: [Int32] = [CTL_KERN, KERN_PROC, KERN_PROC_PID, getpid()]
        guard sysctl(&mib, u_int(mib.count), &process, &size, nil, 0) == 0 else { return 0 }
        let start = process.kp_proc.p_starttime
        return Double(start.tv_sec) * 1000 + Double(start.tv_usec) / 1000
    }

    /// Hardware identifier such as iPhone17,2.
    private static func machine() -> String {
        var system = utsname()
        uname(&system)
        return withUnsafeBytes(of: &system.machine) { raw in
            String(decoding: raw.prefix { $0 != 0 }, as: UTF8.self)
        }
    }
}
