// The part of Süzül that speaks to macOS. C# calls the functions with "sz_" in front; lists and descriptions travel as JSON.
// This file: strings that cross the border, the table of controls, permissions, programs, screens and small things of the system.
import AppKit
import ApplicationServices
import AVFoundation
import CryptoKit
import IOKit.ps
import Security
import ServiceManagement

let mark: Int64 = 0x53555A4C                     // "SUZL": on every event Süzül sends, so that it can tell its own from the user's

func text(_ p: UnsafePointer<CChar>?) -> String { p == nil ? "" : String(cString: p!) }
func give(_ s: String?) -> UnsafeMutablePointer<CChar>? { s == nil ? nil : strdup(s!) }
func json(_ o: Any) -> UnsafeMutablePointer<CChar>? {
    guard JSONSerialization.isValidJSONObject(o), let d = try? JSONSerialization.data(withJSONObject: o), let s = String(data: d, encoding: .utf8) else { return nil }
    return strdup(s)
}
@_cdecl("sz_free") public func sz_free(_ p: UnsafeMutableRawPointer?) { free(p) }

/// Controls that C# holds by number.
final class Table {
    static let shared = Table()
    private var items: [Int64: AXUIElement] = [:], next: Int64 = 1; private let lock = NSLock()
    func add(_ e: AXUIElement) -> Int64 { lock.lock(); defer { lock.unlock() }; let n = next; next += 1; items[n] = e; return n }
    func get(_ n: Int64) -> AXUIElement? { lock.lock(); defer { lock.unlock() }; return items[n] }
    func drop(_ n: Int64) { lock.lock(); items[n] = nil; lock.unlock() }
    var count: Int { lock.lock(); defer { lock.unlock() }; return items.count }
}
@_cdecl("sz_drop") public func sz_drop(_ n: Int64) { Table.shared.drop(n) }
@_cdecl("sz_held") public func sz_held() -> Int32 { Int32(Table.shared.count) }

// ---- permissions

/// Without this Süzül can neither see the names of buttons nor press them.
@_cdecl("sz_trusted") public func sz_trusted(_ ask: Bool) -> Bool { AXIsProcessTrustedWithOptions([kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String: ask] as CFDictionary) }
@_cdecl("sz_may_see") public func sz_may_see(_ ask: Bool) -> Bool { CGPreflightScreenCaptureAccess() || (ask && CGRequestScreenCaptureAccess()) }
/// 1 yes, 0 no, -1 not asked yet
@_cdecl("sz_may_hear") public func sz_may_hear() -> Int32 { switch AVCaptureDevice.authorizationStatus(for: .audio) { case .authorized: return 1; case .notDetermined: return -1; default: return 0 } }
@_cdecl("sz_ask_hear") public func sz_ask_hear() -> Bool {
    let done = DispatchSemaphore(value: 0); var yes = false; AVCaptureDevice.requestAccess(for: .audio) { yes = $0; done.signal() }; done.wait(); return yes
}

// ---- programs

func describe(_ pid: pid_t) -> [String: Any] {
    guard let a = NSRunningApplication(processIdentifier: pid) else { return [:] }
    return ["pid": Int(pid), "name": a.localizedName ?? "", "bundle": a.bundleIdentifier ?? "", "path": a.bundleURL?.path ?? "", "exe": a.executableURL?.lastPathComponent ?? "", "regular": a.activationPolicy == .regular]
}
@_cdecl("sz_program") public func sz_program(_ pid: Int32) -> UnsafeMutablePointer<CChar>? { json(describe(pid)) }

/// Every program in the usual folders, with its name in the language of the user and the one of its file.
@_cdecl("sz_programs") public func sz_programs() -> UnsafeMutablePointer<CChar>? {
    let fm = FileManager.default; var out: [[String: String]] = [], seen = Set<String>()
    var folders = ["/Applications", "/Applications/Utilities", "/System/Applications", "/System/Applications/Utilities", fm.homeDirectoryForCurrentUser.path + "/Applications", "/System/Library/CoreServices/Applications"]
    if let sub = try? fm.contentsOfDirectory(atPath: "/Applications") { for s in sub where !s.hasSuffix(".app") { var dir: ObjCBool = false; let p = "/Applications/" + s; if fm.fileExists(atPath: p, isDirectory: &dir), dir.boolValue, !folders.contains(p) { folders.append(p) } } }      // "Adobe Photoshop 2026/Adobe Photoshop 2026.app"
    var paths = folders.flatMap { f in ((try? fm.contentsOfDirectory(atPath: f)) ?? []).filter { $0.hasSuffix(".app") }.map { f + "/" + $0 } }; paths.append("/System/Library/CoreServices/Finder.app")
    for p in paths where seen.insert(p).inserted {
        let file = String((p as NSString).lastPathComponent.dropLast(4)); var shown = fm.displayName(atPath: p); if shown.hasSuffix(".app") { shown = String(shown.dropLast(4)) }
        out.append(["path": p, "name": shown, "file": file])
    }
    return json(out)
}
@_cdecl("sz_open_program") public func sz_open_program(_ path: UnsafePointer<CChar>?) -> Bool { start(URL(fileURLWithPath: text(path)), true) }
@_cdecl("sz_open") public func sz_open(_ address: UnsafePointer<CChar>?) -> Bool {
    let s = text(address); guard let u = s.hasPrefix("/") ? URL(fileURLWithPath: s) : URL(string: s) else { return false }; return start(u, false)
}
func start(_ u: URL, _ program: Bool) -> Bool {
    let done = DispatchSemaphore(value: 0); var ok = false; let c = NSWorkspace.OpenConfiguration(); c.activates = true
    let end: (NSRunningApplication?, Error?) -> Void = { _, e in ok = e == nil; done.signal() }
    if program { NSWorkspace.shared.openApplication(at: u, configuration: c, completionHandler: end) } else { NSWorkspace.shared.open(u, configuration: c, completionHandler: end) }
    return done.wait(timeout: .now() + 10) == .success && ok
}

// ---- screens. Everything is counted in points from the upper left corner of the main screen, as the mouse and the controls are.

func flip(_ r: NSRect) -> [Double] { let h = NSScreen.screens.first?.frame.height ?? 0; return [r.origin.x, h - r.origin.y - r.height, r.width, r.height].map(Double.init) }
@_cdecl("sz_screens") public func sz_screens() -> UnsafeMutablePointer<CChar>? {
    onMain { json(NSScreen.screens.map { ["all": flip($0.frame), "work": flip($0.visibleFrame), "scale": Double($0.backingScaleFactor)] as [String: Any] }) }
}
func onMain<T>(_ f: () -> T) -> T { Thread.isMainThread ? f() : DispatchQueue.main.sync(execute: f) }

// ---- small things

@_cdecl("sz_idle") public func sz_idle() -> Double { CGEventSource.secondsSinceLastEventType(.combinedSessionState, eventType: CGEventType(rawValue: ~0)!) * 1000 }
/// percent, plugged in, minutes left; false: this Mac has no battery
@_cdecl("sz_battery") public func sz_battery(_ percent: UnsafeMutablePointer<Int32>, _ plugged: UnsafeMutablePointer<Bool>, _ minutes: UnsafeMutablePointer<Int32>) -> Bool {
    guard let info = IOPSCopyPowerSourcesInfo()?.takeRetainedValue(), let list = IOPSCopyPowerSourcesList(info)?.takeRetainedValue() as? [CFTypeRef] else { return false }
    for s in list { guard let d = IOPSGetPowerSourceDescription(info, s)?.takeUnretainedValue() as? [String: Any], d[kIOPSTypeKey] as? String == kIOPSInternalBatteryType, let now = d[kIOPSCurrentCapacityKey] as? Int, let most = d[kIOPSMaxCapacityKey] as? Int, most > 0 else { continue }
        percent.pointee = Int32(now * 100 / most); plugged.pointee = d[kIOPSPowerSourceStateKey] as? String == kIOPSACPowerValue; minutes.pointee = Int32(max(0, d[kIOPSTimeToEmptyKey] as? Int ?? 0)); return true }
    return false
}

/// The brightness of the built-in screen, 0 to 1; -1: it does not let itself be read. macOS has no public way to it.
private let display = dlopen("/System/Library/PrivateFrameworks/DisplayServices.framework/DisplayServices", RTLD_LAZY)
@_cdecl("sz_brightness") public func sz_brightness() -> Float {
    guard let f = dlsym(display, "DisplayServicesGetBrightness") else { return -1 }; var v: Float = 0
    return unsafeBitCast(f, to: (@convention(c) (CGDirectDisplayID, UnsafeMutablePointer<Float>) -> Int32).self)(CGMainDisplayID(), &v) == 0 ? v : -1
}
@_cdecl("sz_set_brightness") public func sz_set_brightness(_ v: Float) -> Bool {
    guard let f = dlsym(display, "DisplayServicesSetBrightness") else { return false }; return unsafeBitCast(f, to: (@convention(c) (CGDirectDisplayID, Float) -> Int32).self)(CGMainDisplayID(), v) == 0
}
@_cdecl("sz_lock") public func sz_lock() -> Bool {
    guard let l = dlopen("/System/Library/PrivateFrameworks/login.framework/Versions/Current/login", RTLD_LAZY), let f = dlsym(l, "SACLockScreenImmediate") else { return false }
    return unsafeBitCast(f, to: (@convention(c) () -> Int32).self)() == 0
}

/// Start with the Mac. 1 on, 0 off, 2 the user has to allow it in the settings, -1 not possible
@_cdecl("sz_at_login") public func sz_at_login() -> Int32 { switch SMAppService.mainApp.status { case .enabled: return 1; case .requiresApproval: return 2; case .notRegistered: return 0; default: return -1 } }
@_cdecl("sz_set_at_login") public func sz_set_at_login(_ on: Bool) -> UnsafeMutablePointer<CChar>? { do { if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }; return nil } catch { return give(error.localizedDescription) } }

/// Is it a word of this language? -1: macOS does not know the language.
@_cdecl("sz_is_word") public func sz_is_word(_ words: UnsafePointer<CChar>?, _ language: UnsafePointer<CChar>?) -> Int32 {
    let s = text(words), l = text(language)
    return onMain { let c = NSSpellChecker.shared; guard let have = c.availableLanguages.first(where: { $0 == l || $0.hasPrefix(l.prefix(2)) }) else { return -1 }; return c.checkSpelling(of: s, startingAt: 0, language: have, wrap: false, inSpellDocumentWithTag: 0, wordCount: nil).location == NSNotFound ? 1 : 0 }
}

// ---- keys and sign-ins: encrypted with a key that lies in the keychain of the user

private func secretKey(_ again: Bool = true) -> SymmetricKey? {
    let q: [String: Any] = [kSecClass as String: kSecClassGenericPassword, kSecAttrService as String: "Suzul", kSecAttrAccount as String: "secrets"]; var found: CFTypeRef?
    let s = SecItemCopyMatching(q.merging([kSecReturnData as String: true, kSecMatchLimit as String: kSecMatchLimitOne]) { $1 } as CFDictionary, &found); if s == errSecSuccess, let d = found as? Data, d.count == 32 { return SymmetricKey(data: d) }; if s != errSecItemNotFound { return nil }
    let k = SymmetricKey(size: .bits256), d = k.withUnsafeBytes { Data($0) }; return SecItemAdd(q.merging([kSecValueData as String: d, kSecAttrAccessible as String: kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly]) { $1 } as CFDictionary, nil) == errSecSuccess ? k : again ? secretKey(false) : nil       // somebody else was faster: take that one
}
@_cdecl("sz_crypt") public func sz_crypt(_ data: UnsafePointer<UInt8>, _ n: Int32, _ name: UnsafePointer<CChar>?, _ close: Bool, _ size: UnsafeMutablePointer<Int32>) -> UnsafeMutableRawPointer? {
    guard let k = secretKey() else { return nil }; let d = Data(bytes: data, count: Int(n)), about = Data(text(name).utf8); var r: Data?
    if close { r = try? AES.GCM.seal(d, using: k, authenticating: about).combined } else if let box = try? AES.GCM.SealedBox(combined: d) { r = try? AES.GCM.open(box, using: k, authenticating: about) }
    guard let out = r else { return nil }; size.pointee = Int32(out.count); let p = malloc(max(1, out.count))!; out.copyBytes(to: p.assumingMemoryBound(to: UInt8.self), count: out.count); return p
}
