// Mouse and keyboard: what Süzül sends, what the user holds down, and the shortcuts that work everywhere.
import AppKit
import Carbon.HIToolbox
import CoreGraphics

private let source = CGEventSource(stateID: .hidSystemState)
private var held = false, lastDown = CGPoint.zero                // Süzül holds the left button: then every movement is a drag

func send(_ e: CGEvent?) { guard let e = e else { return }; e.setIntegerValueField(.eventSourceUserData, value: mark); e.post(tap: .cghidEventTap) }
@_cdecl("sz_cursor") public func sz_cursor(_ x: UnsafeMutablePointer<Double>, _ y: UnsafeMutablePointer<Double>) { let p = CGEvent(source: nil)?.location ?? .zero; x.pointee = p.x; y.pointee = p.y }
@_cdecl("sz_move") public func sz_move(_ x: Double, _ y: Double) { send(CGEvent(mouseEventSource: source, mouseType: held ? .leftMouseDragged : .mouseMoved, mouseCursorPosition: CGPoint(x: x, y: y), mouseButton: .left)) }
@_cdecl("sz_click") public func sz_click(_ x: Double, _ y: Double, _ right: Bool, _ times: Int32) {
    let p = CGPoint(x: x, y: y), b: CGMouseButton = right ? .right : .left; sz_move(x, y); usleep(8000)
    for i in 1...max(1, Int64(times)) { for t in right ? [CGEventType.rightMouseDown, .rightMouseUp] : [.leftMouseDown, .leftMouseUp] { let e = CGEvent(mouseEventSource: source, mouseType: t, mouseCursorPosition: p, mouseButton: b); e?.setIntegerValueField(.mouseEventClickState, value: i); send(e); usleep(12000) } }
}
@_cdecl("sz_hold") public func sz_hold(_ down: Bool, _ x: Double, _ y: Double) { held = down; let e = CGEvent(mouseEventSource: source, mouseType: down ? .leftMouseDown : .leftMouseUp, mouseCursorPosition: CGPoint(x: x, y: y), mouseButton: .left); e?.setIntegerValueField(.mouseEventClickState, value: 1); send(e) }
/// In lines; positive is up and right.
@_cdecl("sz_wheel") public func sz_wheel(_ up: Int32, _ right: Int32, _ command: Bool) { let e = CGEvent(scrollWheelEvent2Source: source, units: .line, wheelCount: 2, wheel1: up, wheel2: -right, wheel3: 0); if command { e?.flags = .maskCommand }; send(e) }
@_cdecl("sz_buttons") public func sz_buttons() -> Bool { !held && (CGEventSource.buttonState(.combinedSessionState, button: .left) || CGEventSource.buttonState(.combinedSessionState, button: .right)) }
/// 1 shift, 2 control, 4 option, 8 command
@_cdecl("sz_modifiers") public func sz_modifiers() -> Int32 { let f = CGEventSource.flagsState(.hidSystemState); return (f.contains(.maskShift) ? 1 : 0) | (f.contains(.maskControl) ? 2 : 0) | (f.contains(.maskAlternate) ? 4 : 0) | (f.contains(.maskCommand) ? 8 : 0) }
private func flags(_ m: Int32) -> CGEventFlags { var f = CGEventFlags(); if m & 1 != 0 { f.insert(.maskShift) }; if m & 2 != 0 { f.insert(.maskControl) }; if m & 4 != 0 { f.insert(.maskAlternate) }; if m & 8 != 0 { f.insert(.maskCommand) }; return f }
private let modifierKeys: [(Int32, CGKeyCode)] = [(8, 55), (2, 59), (4, 58), (1, 56)]
/// One key with its modifiers, down and up again.
@_cdecl("sz_key") public func sz_key(_ code: Int32, _ modifiers: Int32) {
    var now: Int32 = 0; for (m, k) in modifierKeys where modifiers & m != 0 { now |= m; let e = CGEvent(keyboardEventSource: source, virtualKey: k, keyDown: true); e?.flags = flags(now); send(e); usleep(2000) }
    if code >= 0 { for d in [true, false] { let e = CGEvent(keyboardEventSource: source, virtualKey: CGKeyCode(code), keyDown: d); var f = flags(modifiers); if [123, 124, 125, 126].contains(code) { f.insert(.maskNumericPad); f.insert(.maskSecondaryFn) } else if [115, 116, 117, 119, 121].contains(code) || code >= 96 && code <= 122 { f.insert(.maskSecondaryFn) }; e?.flags = f; send(e); usleep(4000) } }
    for (m, k) in modifierKeys.reversed() where modifiers & m != 0 { now &= ~m; let e = CGEvent(keyboardEventSource: source, virtualKey: k, keyDown: false); e?.flags = flags(now); send(e) }
}
/// One letter as text, whatever the layout of the keyboard is.
@_cdecl("sz_letter") public func sz_letter(_ s: UnsafePointer<UInt16>, _ n: Int32) { for d in [true, false] { let e = CGEvent(keyboardEventSource: source, virtualKey: 0, keyDown: d); e?.flags = []; e?.keyboardSetUnicodeString(stringLength: Int(n), unicodeString: s); send(e) } }

/// The key for a character in the layout of the user: the key, 256 for shift, 512 for option; -1: there is none.
@_cdecl("sz_key_for") public func sz_key_for(_ c: UInt16) -> Int32 {
    onMain {
        guard let i = TISCopyCurrentKeyboardLayoutInputSource()?.takeRetainedValue(), let p = TISGetInputSourceProperty(i, kTISPropertyUnicodeKeyLayoutData) else { return -1 }; let d = Unmanaged<CFData>.fromOpaque(p).takeUnretainedValue() as Data
        return d.withUnsafeBytes { raw in let l = raw.bindMemory(to: UCKeyboardLayout.self).baseAddress!
            for (m, add) in [(UInt32(0), Int32(0)), (UInt32(shiftKey >> 8), 256), (UInt32(optionKey >> 8), 512), (UInt32((shiftKey | optionKey) >> 8), 768)] { for k in 0..<UInt16(127) where k < 65 || k == 93 || k == 94 { var dead: UInt32 = 0, n = 0, out = [UniChar](repeating: 0, count: 4); if UCKeyTranslate(l, k, UInt16(kUCKeyActionDown), m, UInt32(LMGetKbdType()), OptionBits(kUCKeyTranslateNoDeadKeysBit), &dead, 4, &n, &out) == noErr, n == 1, out[0] == c { return Int32(k) | add } } }
            return -1 }
    }
}

// ---- keys that play and make louder

@_cdecl("sz_media") public func sz_media(_ key: Int32) { onMain { for d in [0xA, 0xB] { let e = NSEvent.otherEvent(with: .systemDefined, location: .zero, modifierFlags: NSEvent.ModifierFlags(rawValue: UInt(d << 8)), timestamp: 0, windowNumber: 0, context: nil, subtype: 8, data1: (Int(key) << 16) | (d << 8), data2: -1); send(e?.cgEvent) } } }

// ---- shortcuts that work in every program

private var pressed: (@convention(c) (Int32) -> Void)?, hot: [Int32: EventHotKeyRef] = [:], listening = false
@_cdecl("sz_on_hotkey") public func sz_on_hotkey(_ f: @escaping @convention(c) (Int32) -> Void) { pressed = f }
@_cdecl("sz_hotkey") public func sz_hotkey(_ id: Int32, _ code: Int32, _ modifiers: Int32, _ on: Bool) -> Bool {
    onMain {
        if !listening { listening = true; var t = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed)); InstallEventHandler(GetEventDispatcherTarget(), { _, e, _ in var k = EventHotKeyID(); if GetEventParameter(e, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID), nil, MemoryLayout<EventHotKeyID>.size, nil, &k) == noErr { pressed?(Int32(k.id)) }; return noErr }, 1, &t, nil, nil) }
        if let old = hot[id] { UnregisterEventHotKey(old); hot[id] = nil }; if !on { return true }
        let m = (modifiers & 1 != 0 ? shiftKey : 0) | (modifiers & 2 != 0 ? controlKey : 0) | (modifiers & 4 != 0 ? optionKey : 0) | (modifiers & 8 != 0 ? cmdKey : 0); var r: EventHotKeyRef?
        guard RegisterEventHotKey(UInt32(code), UInt32(m), EventHotKeyID(signature: OSType(0x53555A4C), id: UInt32(id)), GetEventDispatcherTarget(), 0, &r) == noErr else { return false }; hot[id] = r; return true
    }
}
