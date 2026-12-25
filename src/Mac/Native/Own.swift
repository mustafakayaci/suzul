// How the windows of Süzül itself behave on a Mac: in front of everything, clicked only where something of them is seen, and never in the way of the keyboard.
import AppKit
import Carbon.HIToolbox

enum Overlays { private static var l = Set<Int64>(); private static let k = NSLock(); static func add(_ n: Int64) { k.lock(); l.insert(n); k.unlock() }; static func has(_ n: Int64) -> Bool { k.lock(); defer { k.unlock() }; return l.contains(n) } }
/// w: the NSWindow. through: clicks go to what lies behind. Returns its number.
@_cdecl("sz_window_of_ours") public func sz_window_of_ours(_ w: UnsafeMutableRawPointer?, _ through: Bool, _ level: Int32) -> Int64 {
    guard let p = w else { return 0 }; return onMain { let n = Unmanaged<NSWindow>.fromOpaque(p).takeUnretainedValue(); n.level = NSWindow.Level(rawValue: Int(level)); n.collectionBehavior = [.canJoinAllSpaces, .stationary, .fullScreenAuxiliary, .ignoresCycle]; n.ignoresMouseEvents = through; n.hidesOnDeactivate = false; n.isMovable = false; if through { Overlays.add(Int64(n.windowNumber)) }; return Int64(n.windowNumber) }
}
@_cdecl("sz_through") public func sz_through(_ w: UnsafeMutableRawPointer?, _ on: Bool) { guard let p = w else { return }; onMain { Unmanaged<NSWindow>.fromOpaque(p).takeUnretainedValue().ignoresMouseEvents = on } }
@_cdecl("sz_no_dock") public func sz_no_dock() { onMain { _ = NSApplication.shared.setActivationPolicy(.accessory) } }
@_cdecl("sz_come_forward") public func sz_come_forward() { onMain { NSApplication.shared.activate(ignoringOtherApps: true) } }
@_cdecl("sz_calm") public func sz_calm() -> Bool { onMain { NSWorkspace.shared.accessibilityDisplayShouldReduceMotion } }
@_cdecl("sz_dark") public func sz_dark() -> Bool { onMain { NSApplication.shared.effectiveAppearance.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua } }

// ---- a window takes the mouse only where its card is; the rest of it is air
private struct Solid { let window: NSWindow; var area: CGRect; var through: Bool }
private var solids: [Int: Solid] = [:], watching = false; private let solidLock = NSLock()
/// A click at this point goes through that window of Süzül: there is nothing of it to see there.
func isAir(_ n: Int64, _ p: CGPoint) -> Bool { solidLock.lock(); defer { solidLock.unlock() }; guard let s = solids[Int(n)] else { return false }; return s.through || !s.area.contains(p) }
private func aim() { let p = CGEvent(source: nil)?.location ?? .zero; solidLock.lock(); let all = Array(solids.values); solidLock.unlock(); for s in all { let air = s.through || !s.area.contains(p); if s.window.ignoresMouseEvents != air { s.window.ignoresMouseEvents = air } } }
/// The place that can be clicked, in points from the upper left of the main screen; an empty one: nothing.
@_cdecl("sz_solid") public func sz_solid(_ w: UnsafeMutableRawPointer?, _ x: Double, _ y: Double, _ width: Double, _ height: Double, _ through: Bool) {
    guard let p = w else { return }
    onMain {
        let n = Unmanaged<NSWindow>.fromOpaque(p).takeUnretainedValue(); solidLock.lock(); solids[n.windowNumber] = Solid(window: n, area: CGRect(x: x, y: y, width: width, height: height), through: through); solidLock.unlock()
        if !watching {
            watching = true; let kinds: NSEvent.EventTypeMask = [.mouseMoved, .leftMouseDragged, .leftMouseUp, .rightMouseUp]; NSEvent.addGlobalMonitorForEvents(matching: kinds) { _ in aim() }
            NSEvent.addLocalMonitorForEvents(matching: kinds) { e in if NSEvent.pressedMouseButtons == 0 { aim() }; return e }
        }
        n.acceptsMouseMovedEvents = true; aim()
    }
}

// ---- the program the user was in
private var other: pid_t = 0, following = false
private func follow() {
    if following { return }; following = true; if let f = NSWorkspace.shared.frontmostApplication, f.processIdentifier != getpid() { other = f.processIdentifier }
    NSWorkspace.shared.notificationCenter.addObserver(forName: NSWorkspace.didActivateApplicationNotification, object: nil, queue: .main) { n in if let a = n.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication, a.processIdentifier != getpid() { other = a.processIdentifier } }
}
@_cdecl("sz_other") public func sz_other() -> Int32 { onMain { follow(); return Int32(other) } }
/// The keyboard goes back to that program.
@_cdecl("sz_give_back") public func sz_give_back() { onMain { follow(); if other != 0, let a = NSRunningApplication(processIdentifier: other), !a.isTerminated { _ = put(program(other), kAXFrontmostAttribute, kCFBooleanTrue); a.activate(options: []) } else { NSApplication.shared.hide(nil); NSApplication.shared.unhideWithoutActivation() } } }

// ---- Esc, which belongs to every other program: it is taken only while there is something to stop
private var tap: CFMachPort?, stop: (@convention(c) () -> Void)?, wanted = false, down = false
@_cdecl("sz_esc") public func sz_esc(_ on: Bool, _ f: (@convention(c) () -> Void)?) -> Bool {
    onMain {
        if let f = f { stop = f }; wanted = on; if let t = tap { CGEvent.tapEnable(tap: t, enable: on); return true }; if !on { return true }
        let kinds = CGEventMask(1 << CGEventType.keyDown.rawValue | 1 << CGEventType.keyUp.rawValue)
        guard let t = CGEvent.tapCreate(tap: .cgSessionEventTap, place: .headInsertEventTap, options: .defaultTap, eventsOfInterest: kinds, callback: { _, kind, e, _ in
            if kind == .tapDisabledByTimeout || kind == .tapDisabledByUserInput { if wanted, let t = tap { CGEvent.tapEnable(tap: t, enable: true) }; return Unmanaged.passUnretained(e) }
            if e.getIntegerValueField(.keyboardEventKeycode) != 53 || e.getIntegerValueField(.eventSourceUserData) == mark || !e.flags.intersection([.maskCommand, .maskControl, .maskAlternate, .maskShift]).isEmpty { return Unmanaged.passUnretained(e) }
            if kind == .keyUp { if down { down = false; return nil }; return Unmanaged.passUnretained(e) }; if !wanted { return Unmanaged.passUnretained(e) }; if !down { down = true; stop?() }; return nil
        }, userInfo: nil) else { return false }
        tap = t; CFRunLoopAddSource(CFRunLoopGetMain(), CFMachPortCreateRunLoopSource(nil, t, 0), .commonModes); CGEvent.tapEnable(tap: t, enable: true); return true
    }
}

// ---- shortcuts that macOS keeps for itself, such as the one that changes the keyboard
@_cdecl("sz_key_taken") public func sz_key_taken(_ code: Int32, _ modifiers: Int32) -> Bool {
    var all: Unmanaged<CFArray>?; guard CopySymbolicHotKeys(&all) == noErr, let list = all?.takeRetainedValue() as? [[String: Any]] else { return false }
    let m = (modifiers & 1 != 0 ? shiftKey : 0) | (modifiers & 2 != 0 ? controlKey : 0) | (modifiers & 4 != 0 ? optionKey : 0) | (modifiers & 8 != 0 ? cmdKey : 0)
    return list.contains { ($0[kHISymbolicHotKeyEnabled] as? Bool ?? false) && ($0[kHISymbolicHotKeyCode] as? Int ?? -1) == Int(code) && ($0[kHISymbolicHotKeyModifiers] as? Int ?? -1) == m }
}

// ---- what the user sees of the system
private var looks: (@convention(c) (Int32) -> Void)?
/// Tells when something changed: 1 light or dark, 2 the screens.
@_cdecl("sz_on_change") public func sz_on_change(_ f: @escaping @convention(c) (Int32) -> Void) {
    onMain {
        looks = f; DistributedNotificationCenter.default().addObserver(forName: Notification.Name("AppleInterfaceThemeChangedNotification"), object: nil, queue: .main) { _ in DispatchQueue.main.asyncAfter(deadline: .now() + 0.15) { looks?(1) } }
        NSWorkspace.shared.notificationCenter.addObserver(forName: NSWorkspace.accessibilityDisplayOptionsDidChangeNotification, object: nil, queue: .main) { _ in looks?(1) }
        NotificationCenter.default.addObserver(forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main) { _ in looks?(2) }
    }
}
/// Pages of the settings where the user allows something: 1 other programs, 2 the screen, 3 the microphone, 4 the files Finder may be asked about.
@_cdecl("sz_allow") public func sz_allow(_ what: Int32) {
    let page = what == 1 ? "Privacy_Accessibility" : what == 2 ? "Privacy_ScreenCapture" : what == 3 ? "Privacy_Microphone" : "Privacy_Automation"; onMain { if let u = URL(string: "x-apple.systempreferences:com.apple.preference.security?" + page) { NSWorkspace.shared.open(u) } }
}
@_cdecl("sz_opens") public func sz_opens(_ address: UnsafePointer<CChar>?) -> Bool { guard let u = URL(string: text(address)) else { return false }; return NSWorkspace.shared.urlForApplication(toOpen: u) != nil }
