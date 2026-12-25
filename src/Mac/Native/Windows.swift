// Windows and controls of other programs, through the accessibility interface of macOS.
import AppKit
import ApplicationServices

@_silgen_name("_AXUIElementGetWindow") func _AXUIElementGetWindow(_ e: AXUIElement, _ id: UnsafeMutablePointer<CGWindowID>) -> AXError      // the number that the window server uses for the same window

// ---- reading attributes

func get(_ e: AXUIElement, _ name: String) -> CFTypeRef? { var v: CFTypeRef?; return AXUIElementCopyAttributeValue(e, name as CFString, &v) == .success ? v : nil }
func word(_ v: CFTypeRef?) -> String { guard let v = v else { return "" }; if let s = v as? String { return s }; if let a = v as? NSAttributedString { return a.string }; if let n = v as? NSNumber { return n.stringValue }; return "" }
func flag(_ v: CFTypeRef?) -> Bool? { v is NSNumber ? (v as! NSNumber).boolValue : nil }
func element(_ v: CFTypeRef?) -> AXUIElement? { v != nil && CFGetTypeID(v!) == AXUIElementGetTypeID() ? (v as! AXUIElement) : nil }
func elements(_ v: CFTypeRef?) -> [AXUIElement] { (v as? [AXUIElement]) ?? [] }
func spot(_ v: CFTypeRef?) -> CGPoint? { guard let v = v, CFGetTypeID(v) == AXValueGetTypeID() else { return nil }; var p = CGPoint.zero; return AXValueGetValue(v as! AXValue, .cgPoint, &p) ? p : nil }
func extent(_ v: CFTypeRef?) -> CGSize? { guard let v = v, CFGetTypeID(v) == AXValueGetTypeID() else { return nil }; var s = CGSize.zero; return AXValueGetValue(v as! AXValue, .cgSize, &s) ? s : nil }
func frame(_ e: AXUIElement) -> CGRect? { let v = many(e, [kAXPositionAttribute, kAXSizeAttribute]); guard let p = spot(v[0]), let s = extent(v[1]) else { return nil }; return CGRect(origin: p, size: s) }
/// Several attributes in one question to the program; what it does not have is nil.
func many(_ e: AXUIElement, _ names: [String]) -> [CFTypeRef?] {
    var r: CFArray?; guard AXUIElementCopyMultipleAttributeValues(e, names as CFArray, AXCopyMultipleAttributeOptions(), &r) == .success, let l = r as? [CFTypeRef], l.count == names.count else { return Array(repeating: nil, count: names.count) }
    return l.map { v in if CFGetTypeID(v) == AXValueGetTypeID(), AXValueGetType(v as! AXValue) == .axError { return nil }; return CFGetTypeID(v) == CFNullGetTypeID() ? nil : v }
}
func can(_ e: AXUIElement, _ name: String) -> Bool { var b: DarwinBoolean = false; return AXUIElementIsAttributeSettable(e, name as CFString, &b) == .success && b.boolValue }
func put(_ e: AXUIElement, _ name: String, _ v: CFTypeRef) -> Bool { AXUIElementSetAttributeValue(e, name as CFString, v) == .success }
func actions(_ e: AXUIElement) -> [String] { var l: CFArray?; return AXUIElementCopyActionNames(e, &l) == .success ? (l as? [String]) ?? [] : [] }

private var apps: [pid_t: AXUIElement] = [:], told: [pid_t: Date] = [:]; private let appsLock = NSLock()
private let chromes = ["com.google.Chrome", "com.microsoft.edgemac", "com.brave.", "com.vivaldi.", "com.operasoftware.", "company.thebrowser."]
/// Programs built on Chromium describe their pages only when somebody says that he needs it. One that is just starting does not hear it yet, so in its first half minute it is told again every second.
func program(_ pid: pid_t) -> AXUIElement {
    appsLock.lock(); let known = apps[pid], a = known ?? AXUIElementCreateApplication(pid), last = told[pid]
    if known == nil { AXUIElementSetMessagingTimeout(a, 1.5); if apps.count > 300 { apps.removeAll(); told.removeAll() }; apps[pid] = a }
    let now = Date(), again = last == nil || last! != .distantFuture && now.timeIntervalSince(last!) > 1; if again { told[pid] = now }; appsLock.unlock(); if !again { return a }
    let r = NSRunningApplication(processIdentifier: pid); AXUIElementSetAttributeValue(a, "AXManualAccessibility" as CFString, kCFBooleanTrue)
    if let b = r?.bundleIdentifier, chromes.contains(where: { b.hasPrefix($0) }) { AXUIElementSetAttributeValue(a, "AXEnhancedUserInterface" as CFString, kCFBooleanTrue) }
    if r?.launchDate == nil || now.timeIntervalSince(r!.launchDate!) > 30 { appsLock.lock(); told[pid] = .distantFuture; appsLock.unlock() }; return a
}

// ---- windows

private var known: [CGWindowID: (AXUIElement, pid_t)] = [:]; private let knownLock = NSLock()
func number(_ w: AXUIElement) -> CGWindowID { var n: CGWindowID = 0; return _AXUIElementGetWindow(w, &n) == .success ? n : 0 }
func remember(_ w: AXUIElement, _ pid: pid_t) -> CGWindowID { let n = number(w); if n != 0 { knownLock.lock(); known[n] = (w, pid); knownLock.unlock() }; return n }
func window(_ n: Int64) -> (AXUIElement, pid_t)? {
    let id = CGWindowID(truncatingIfNeeded: n); knownLock.lock(); let k = known[id]; knownLock.unlock(); if let k = k, number(k.0) == id { return k }
    guard let info = (CGWindowListCopyWindowInfo([.optionIncludingWindow], id) as? [[String: Any]])?.first, let pid = info[kCGWindowOwnerPID as String] as? pid_t else { knownLock.lock(); known[id] = nil; knownLock.unlock(); return nil }
    for w in elements(get(program(pid), kAXWindowsAttribute)) where remember(w, pid) == id { return (w, pid) }; return nil
}

/// Every window of a program with a face, front to back; those that are put away come last.
@_cdecl("sz_windows") public func sz_windows() -> UnsafeMutablePointer<CChar>? {
    let all = CGWindowListCopyWindowInfo([.excludeDesktopElements], kCGNullWindowID) as? [[String: Any]] ?? []; var order: [CGWindowID: Int] = [:], pids: [pid_t] = [], seen = Set<pid_t>(); let me = getpid()
    for (i, w) in all.enumerated() { guard let id = w[kCGWindowNumber as String] as? CGWindowID, let pid = w[kCGWindowOwnerPID as String] as? pid_t, (w[kCGWindowLayer as String] as? Int ?? 0) == 0 || pid == me else { continue }; order[id] = i; if seen.insert(pid).inserted { pids.append(pid) } }
    var out: [(Int, [String: Any])] = []
    for pid in pids where pid != me {
        guard let a = NSRunningApplication(processIdentifier: pid), a.activationPolicy != .prohibited else { continue }
        for w in elements(get(program(pid), kAXWindowsAttribute)) {
            let id = remember(w, pid); if id == 0 { continue }; let v = many(w, [kAXTitleAttribute, kAXSubroleAttribute, kAXMinimizedAttribute, kAXPositionAttribute, kAXSizeAttribute, kAXModalAttribute, "AXFullScreen"]); let p = spot(v[3]) ?? .zero, s = extent(v[4]) ?? .zero, small = flag(v[2]) ?? false
            out.append((small || a.isHidden ? 1_000_000 + (order[id] ?? 0) : order[id] ?? 999_999, ["h": Int(id), "pid": Int(pid), "title": word(v[0]), "kind": word(v[1]), "min": small || a.isHidden, "full": flag(v[6]) ?? false, "modal": flag(v[5]) ?? false, "x": p.x, "y": p.y, "w": s.width, "k": s.height]))
        }
    }
    return json(out.sorted { $0.0 < $1.0 }.map { $0.1 })
}

@_silgen_name("GetFrontProcess") private func FrontProcess(_ n: UnsafeMutablePointer<ProcessSerialNumber>) -> OSStatus
@_silgen_name("GetProcessPID") private func PidOf(_ n: UnsafePointer<ProcessSerialNumber>, _ pid: UnsafeMutablePointer<pid_t>) -> OSStatus
/// Chrome does not say that it is in front before somebody has asked it for its controls, and NSWorkspace knows it only after the main thread was idle. The window server always does.
private func inFront() -> pid_t { var n = ProcessSerialNumber(), p: pid_t = 0; return FrontProcess(&n) == noErr && PidOf(&n, &p) == noErr && p > 0 ? p : NSWorkspace.shared.frontmostApplication?.processIdentifier ?? 0 }
@_cdecl("sz_front") public func sz_front(_ pid: UnsafeMutablePointer<Int32>) -> Int64 {
    var p: pid_t = 0; if let a = element(get(AXUIElementCreateSystemWide(), kAXFocusedApplicationAttribute)) { AXUIElementGetPid(a, &p) }; if p == 0 { p = inFront() }; pid.pointee = p; if p == 0 { return 0 }
    let a = program(p); if let w = element(get(a, kAXFocusedWindowAttribute)) ?? element(get(a, kAXMainWindowAttribute)) { return Int64(remember(w, p)) }; return 0
}

/// x, y, width, height, pid; bits: 1 minimized, 2 full screen, 4 modal, 8 can change its size. false: it is gone
@_cdecl("sz_window") public func sz_window(_ h: Int64, _ box: UnsafeMutablePointer<Double>, _ pid: UnsafeMutablePointer<Int32>, _ bits: UnsafeMutablePointer<Int32>) -> Bool {
    guard let (w, p) = window(h) else { return false }; let v = many(w, [kAXPositionAttribute, kAXSizeAttribute, kAXMinimizedAttribute, "AXFullScreen", kAXModalAttribute]); guard let at = spot(v[0]), let s = extent(v[1]) else { return false }
    box[0] = at.x; box[1] = at.y; box[2] = s.width; box[3] = s.height; pid.pointee = p; let hidden = NSRunningApplication(processIdentifier: p)?.isHidden ?? false; bits.pointee = ((flag(v[2]) ?? false) || hidden ? 1 : 0) | (flag(v[3]) ?? false ? 2 : 0) | (flag(v[4]) ?? false ? 4 : 0) | (can(w, kAXSizeAttribute) ? 8 : 0); return true
}
@_cdecl("sz_title") public func sz_title(_ h: Int64) -> UnsafeMutablePointer<CChar>? { guard let (w, _) = window(h) else { return nil }; return give(word(get(w, kAXTitleAttribute))) }
@_cdecl("sz_window_kind") public func sz_window_kind(_ h: Int64) -> UnsafeMutablePointer<CChar>? { guard let (w, _) = window(h) else { return nil }; return give(word(get(w, kAXSubroleAttribute))) }

@_cdecl("sz_activate") public func sz_activate(_ h: Int64) -> Bool {
    guard let (w, p) = window(h) else { return false }; let a = NSRunningApplication(processIdentifier: p); if a?.isHidden == true { a?.unhide() }; if flag(get(w, kAXMinimizedAttribute)) == true { _ = put(w, kAXMinimizedAttribute, kCFBooleanFalse) }
    _ = put(w, kAXMainAttribute, kCFBooleanTrue); AXUIElementPerformAction(w, kAXRaiseAction as CFString); let front = put(program(p), kAXFrontmostAttribute, kCFBooleanTrue); return a?.activate(options: []) ?? false || front
}
private var smaller: [CGWindowID: CGRect] = [:]; private let smallerLock = NSLock()                        // where a window was before it filled the screen; macOS does not tell
private func keep(_ id: CGWindowID, _ r: CGRect) { smallerLock.lock(); if smaller.count > 300 { smaller.removeAll() }; smaller[id] = r; smallerLock.unlock() }
private func kept(_ id: CGWindowID) -> CGRect? { smallerLock.lock(); defer { smallerLock.unlock() }; return smaller.removeValue(forKey: id) }
/// As large as the screen has room for. Programs that take only whole lines of text stay a little smaller. Native.IsZoomed asks the same.
private func fills(_ r: CGRect, _ s: CGRect) -> Bool { abs(r.minX - s.minX) <= 4 && abs(r.minY - s.minY) <= 4 && abs(r.width - s.width) <= 24 && abs(r.height - s.height) <= 24 }
/// 6 minimize, 9 and 4 bring back: one step at a time, from the Dock, from full screen or from filling the screen; 3 fill the screen
@_cdecl("sz_show") public func sz_show(_ h: Int64, _ how: Int32) -> Bool {
    guard let (w, p) = window(h) else { return false }; let a = NSRunningApplication(processIdentifier: p)
    switch how {
    case 6: return put(w, kAXMinimizedAttribute, kCFBooleanTrue)
    case 3: if flag(get(w, kAXMinimizedAttribute)) == true { _ = put(w, kAXMinimizedAttribute, kCFBooleanFalse) }; guard let f = frame(w), let s = workArea(f) else { return false }; if !fills(f, s) { keep(number(w), f) }; return place(w, s, true)
    default: if a?.isHidden == true { a?.unhide() }; if flag(get(w, "AXFullScreen")) == true { return put(w, "AXFullScreen", kCFBooleanFalse) }; if flag(get(w, kAXMinimizedAttribute)) == true { return put(w, kAXMinimizedAttribute, kCFBooleanFalse) }
        guard let f = frame(w), let s = workArea(f), fills(f, s) else { return true }; let old = kept(number(w)), middle = CGRect(x: s.minX + s.width / 6, y: s.minY + s.height / 8, width: s.width * 2 / 3, height: s.height * 3 / 4)
        return place(w, old != nil && s.intersects(old!) ? old! : middle, true)
    }
}
func workArea(_ f: CGRect) -> CGRect? {
    onMain { let l = NSScreen.screens.map { (flip($0.frame), flip($0.visibleFrame)) }.map { (CGRect(x: $0.0[0], y: $0.0[1], width: $0.0[2], height: $0.0[3]), CGRect(x: $0.1[0], y: $0.1[1], width: $0.1[2], height: $0.1[3])) }; return (l.max { a, b in let x = a.0.intersection(f), y = b.0.intersection(f); return x.width * x.height < y.width * y.height })?.1 }
}
func place(_ w: AXUIElement, _ r: CGRect, _ size: Bool) -> Bool {
    var p = r.origin, s = r.size; let at = AXValueCreate(.cgPoint, &p)!, big = AXValueCreate(.cgSize, &s)!; if size { _ = put(w, kAXSizeAttribute, big) }; let ok = put(w, kAXPositionAttribute, at); return size ? put(w, kAXSizeAttribute, big) && ok : ok        // twice: a window at the edge of a small screen cannot grow before it has moved
}
@_cdecl("sz_place") public func sz_place(_ h: Int64, _ x: Double, _ y: Double, _ w: Double, _ k: Double, _ size: Bool) -> Bool { guard let (e, _) = window(h) else { return false }; return place(e, CGRect(x: x, y: y, width: w, height: k), size) }
@_cdecl("sz_close") public func sz_close(_ h: Int64) -> Bool { guard let (w, _) = window(h), let b = element(get(w, kAXCloseButtonAttribute)) else { return false }; return AXUIElementPerformAction(b, kAXPressAction as CFString) == .success }
@_cdecl("sz_hide_all") public func sz_hide_all() { for a in NSWorkspace.shared.runningApplications where a.activationPolicy == .regular && a.processIdentifier != getpid() { a.hide() } }
@_cdecl("sz_unhide_all") public func sz_unhide_all() { for a in NSWorkspace.shared.runningApplications where a.isHidden { a.unhide() } }

private func coversScreen(_ r: CGRect) -> Bool { var ids = [CGDirectDisplayID](repeating: 0, count: 16), n: UInt32 = 0; CGGetActiveDisplayList(16, &ids, &n); return ids.prefix(Int(n)).contains { let b = CGDisplayBounds($0); return r.width >= b.width && r.height >= b.height } }
/// The program whose control lies at this point; 0: nobody says.
private func reached(_ p: CGPoint) -> pid_t { var e: AXUIElement?, id: pid_t = 0; let all = AXUIElementCreateSystemWide(); AXUIElementSetMessagingTimeout(all, 1.5); return AXUIElementCopyElementAtPosition(all, Float(p.x), Float(p.y), &e) == .success && e != nil && AXUIElementGetPid(e!, &id) == .success ? id : 0 }
/// The number and program of the window that a click at this point would reach. layer: 0 for ordinary windows, more for menus, 24 for the menu bar.
/// The Dock has a window over the whole screen that nobody sees and that lets clicks through, and other programs may too. Such a one counts only when the control at this point is not somebody else's.
@_cdecl("sz_window_at") public func sz_window_at(_ x: Double, _ y: Double, _ pid: UnsafeMutablePointer<Int32>, _ layer: UnsafeMutablePointer<Int32>) -> Int64 {
    let at = CGPoint(x: x, y: y); var under: pid_t = -1
    for w in CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? [] {
        guard let b = w[kCGWindowBounds as String] as? NSDictionary, let r = CGRect(dictionaryRepresentation: b), r.contains(at), let p = w[kCGWindowOwnerPID as String] as? pid_t, let id = w[kCGWindowNumber as String] as? Int64, (w[kCGWindowAlpha as String] as? Double ?? 1) > 0.05 else { continue }
        let l = w[kCGWindowLayer as String] as? Int ?? 0, owner = w[kCGWindowOwnerName as String] as? String ?? ""; if p == getpid() && (Overlays.has(id) || isAir(id, at)) || owner == "Window Server" && l != 24 { continue }
        if l > 0 && l != 24 && p != getpid() && coversScreen(r) { if under < 0 { under = reached(at) }; if under > 0 && under != p { continue } }
        pid.pointee = p; layer.pointee = Int32(truncatingIfNeeded: l); return id
    }
    return 0
}
/// Everything the window server has at this point, front to back. For the tests, and to understand a report of a user.
@_cdecl("sz_stack") public func sz_stack(_ x: Double, _ y: Double) -> UnsafeMutablePointer<CChar>? {
    give((CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []).filter { w in guard let b = w[kCGWindowBounds as String] as? NSDictionary, let r = CGRect(dictionaryRepresentation: b) else { return false }; return r.contains(CGPoint(x: x, y: y)) }.map { "\($0[kCGWindowOwnerName as String] ?? "?") \($0[kCGWindowNumber as String] ?? 0) layer \($0[kCGWindowLayer as String] ?? 0)" }.joined(separator: " > "))
}

// ---- controls

private let head = [kAXRoleAttribute, kAXSubroleAttribute, kAXTitleAttribute, kAXDescriptionAttribute, kAXPositionAttribute, kAXSizeAttribute, kAXEnabledAttribute, kAXFocusedAttribute]
private let kinds: [String: String] = ["AXButton": "button", "AXMenuButton": "button", "AXDisclosureTriangle": "button", "AXColorWell": "button", "AXLink": "link", "AXRow": "item", "AXOutlineRow": "item", "AXCheckBox": "check", "AXRadioButton": "check", "AXPopUpButton": "combo", "AXComboBox": "combo", "AXTextField": "edit", "AXTextArea": "edit", "AXSearchField": "edit", "AXMenuItem": "menu", "AXMenuBarItem": "menu"]
func kind(_ role: String, _ sub: String) -> String { sub == "AXTabButton" ? "tab" : sub == "AXSearchField" || sub == "AXSecureTextField" ? "edit" : kinds[role] ?? "" }

/// What people would call it: its title, what it says about itself, or the words in it.
func nameOf(_ e: AXUIElement, _ role: String, _ title: String, _ about: String) -> String {
    if !title.isEmpty { return title }; if !about.isEmpty { return about }; if role == "AXStaticText" { return word(get(e, kAXValueAttribute)) }
    if let t = element(get(e, kAXTitleUIElementAttribute)) { let v = many(t, [kAXValueAttribute, kAXTitleAttribute]); let s = word(v[0]).isEmpty ? word(v[1]) : word(v[0]); if !s.isEmpty { return s } }
    if role == "AXTextField" || role == "AXTextArea" || role == "AXComboBox" || role == "AXSearchField" { let p = word(get(e, kAXPlaceholderValueAttribute)); return p.isEmpty ? word(get(e, kAXHelpAttribute)) : p }
    if role == "AXPopUpButton" { let v = word(get(e, kAXValueAttribute)); if !v.isEmpty { return v } }
    if role == "AXRow" || role == "AXOutlineRow" || role == "AXLink" || role == "AXButton" || role == "AXRadioButton" || role == "AXMenuButton" { let s = inside(e, 3); if !s.isEmpty { return s } }; return word(get(e, kAXHelpAttribute))
}
func inside(_ e: AXUIElement, _ deep: Int) -> String {
    if deep == 0 { return "" }; for c in elements(get(e, kAXChildrenAttribute)).prefix(12) { let v = many(c, [kAXRoleAttribute, kAXValueAttribute, kAXTitleAttribute, kAXDescriptionAttribute]), r = word(v[0]); if r == "AXStaticText" || r == "AXTextField" { let s = word(v[1]).trimmingCharacters(in: .whitespacesAndNewlines); if !s.isEmpty { return s } }; if r == "AXImage" { let s = word(v[3]); if !s.isEmpty && deep < 3 { return s } }; let s = inside(c, deep - 1); if !s.isEmpty { return s } }; return ""
}

/// what: 0 controls, 1 switches, 2 texts, 3 password boxes, 4 pictures. The menu bar comes along with the controls, because it does not belong to the window here.
@_cdecl("sz_controls") public func sz_controls(_ h: Int64, _ what: Int32, _ states: Bool, _ ms: Int32) -> UnsafeMutablePointer<CChar>? {
    guard let (w, pid) = window(h) else { return json([Any]()) }; let area = frame(w) ?? .infinite, until = Date().addingTimeInterval(Double(ms) / 1000); var out: [[String: Any]] = [], looked = 0
    func add(_ e: AXUIElement, _ v: [CFTypeRef?], _ k: String, _ r: CGRect, _ free: Bool) {
        let role = word(v[0]), sub = word(v[1]); var d: [String: Any] = ["id": Table.shared.add(e), "k": k, "x": r.minX, "y": r.minY, "w": r.width, "h": r.height, "n": nameOf(e, role, word(v[2]), word(v[3]))]
        if free { d["free"] = true }; if sub == "AXSecureTextField" { d["pw"] = true }; if flag(v[7]) == true { d["f"] = true }; if k == "edit" && !can(e, kAXValueAttribute) { d["ro"] = true }; if states && (k == "check" || sub == "AXToggle" || sub == "AXSwitch") { let n = get(e, kAXValueAttribute) as? NSNumber; if let n = n, n.intValue == 0 || n.intValue == 1 { d["on"] = n.intValue == 1 } }; out.append(d)
    }
    func walk(_ e: AXUIElement, _ depth: Int, _ free: Bool) {
        if depth > 60 || looked > 6000 || out.count > 2500 || Date() > until { return }; looked += 1; let v = many(e, head); let role = word(v[0]), sub = word(v[1]); var r = CGRect.null; if let p = spot(v[4]), let s = extent(v[5]) { r = CGRect(origin: p, size: s) }
        let seen = !r.isNull && r.width >= 2 && r.height >= 2 && (free || r.intersects(area)); if !r.isNull && r.width > 0 && r.height > 0 && !free && !r.intersects(area) && role != "AXWindow" { return }      // scrolled away
        let k = kind(role, sub), on = flag(v[6]) ?? true
        if seen { switch what {
        case 0: if !k.isEmpty && on { add(e, v, k, r, free) }
        case 1: if on && (k == "check" || sub == "AXToggle" || sub == "AXSwitch") { add(e, v, k.isEmpty ? "check" : k, r, free) }
        case 2: if role == "AXStaticText" || role == "AXHeading" { add(e, v, "text", r, free) }
        case 3: if sub == "AXSecureTextField" { add(e, v, "edit", r, free) }
        default: if role == "AXImage" { add(e, v, "image", r, free) } } }
        if role == "AXStaticText" || role == "AXImage" || role == "AXMenuItem" && !(what == 0) || k == "edit" && role != "AXComboBox" { return }
        // Long lists tell which of their rows can be seen.
        var next = role == "AXTable" || role == "AXOutline" ? elements(get(e, kAXVisibleRowsAttribute)) : role == "AXList" || role == "AXGrid" ? elements(get(e, kAXVisibleChildrenAttribute)) : []; if next.isEmpty { next = elements(get(e, kAXChildrenAttribute)) }; for c in next { walk(c, depth + 1, free) }
    }
    if what == 0, let bar = element(get(program(pid), kAXMenuBarAttribute)) { for m in elements(get(bar, kAXChildrenAttribute)) { let v = many(m, head); guard let p = spot(v[4]), let s = extent(v[5]) else { continue }; add(m, v, "menu", CGRect(origin: p, size: s), true); if flag(get(m, kAXSelectedAttribute)) == true { for c in elements(get(m, kAXChildrenAttribute)) { walk(c, 1, true) } } } }
    walk(w, 0, false); return json(out)
}

/// The control as it is now; nil: it is gone or cannot be seen.
@_cdecl("sz_now") public func sz_now(_ id: Int64) -> UnsafeMutablePointer<CChar>? {
    guard let e = Table.shared.get(id) else { return nil }; let v = many(e, head); let role = word(v[0]); guard !role.isEmpty, let p = spot(v[4]), let s = extent(v[5]), s.width > 0, s.height > 0 else { return nil }
    return json(["n": nameOf(e, role, word(v[2]), word(v[3])), "x": p.x, "y": p.y, "w": s.width, "h": s.height, "on": flag(v[6]) ?? true])
}

@_cdecl("sz_focus") public func sz_focus() -> UnsafeMutablePointer<CChar>? {
    guard let e = focused(0) else { return nil }; let v = many(e, head); let role = word(v[0]), sub = word(v[1]); var pid: pid_t = 0; AXUIElementGetPid(e, &pid)
    var d: [String: Any] = ["id": Table.shared.add(e), "role": role, "k": kind(role, sub), "n": nameOf(e, role, word(v[2]), word(v[3])), "pid": Int(pid), "pw": sub == "AXSecureTextField", "one": role == "AXTextField" || role == "AXComboBox" || sub == "AXSearchField", "page": role == "AXWebArea", "write": can(e, kAXValueAttribute) || can(e, kAXSelectedTextAttribute), "dom": word(get(e, "AXDOMIdentifier"))]
    if let l = get(e, "AXDOMClassList") as? [String] { d["class"] = l.joined(separator: " ") }; if let f = frame(e) { d["x"] = f.minX; d["y"] = f.minY; d["w"] = f.width; d["h"] = f.height }; return json(d)
}
func focused(_ pid: pid_t) -> AXUIElement? {
    if pid != 0 { return element(get(program(pid), kAXFocusedUIElementAttribute)) }; if let e = element(get(AXUIElementCreateSystemWide(), kAXFocusedUIElementAttribute)) { return e }; var p: Int32 = 0; _ = sz_front(&p); return p == 0 ? nil : element(get(program(p), kAXFocusedUIElementAttribute))
}

@_cdecl("sz_same") public func sz_same(_ a: Int64, _ b: Int64) -> Bool { guard let x = Table.shared.get(a), let y = Table.shared.get(b) else { return false }; return CFEqual(x, y) }
/// 0 it offers no such thing, 1 done, 2 accepted, and the program is still busy with it (it opened a question)
@_cdecl("sz_press") public func sz_press(_ id: Int64, _ twice: Bool) -> Int32 {
    guard let e = Table.shared.get(id) else { return 0 }; let role = word(get(e, kAXRoleAttribute)), all = actions(e); if (role == "AXRow" || role == "AXOutlineRow") && !twice && can(e, kAXSelectedAttribute) { return put(e, kAXSelectedAttribute, kCFBooleanTrue) ? 1 : 0 }
    for a in twice ? ["AXOpen", "AXConfirm"] : [kAXPressAction, kAXPickAction, "AXOpen", kAXShowMenuAction] where all.contains(a) { let r = AXUIElementPerformAction(e, a as CFString); return r == .success ? 1 : r == .cannotComplete ? 2 : 0 }; return 0
}
@_cdecl("sz_take_focus") public func sz_take_focus(_ id: Int64) -> Bool { guard let e = Table.shared.get(id) else { return false }; return put(e, kAXFocusedAttribute, kCFBooleanTrue) }
@_cdecl("sz_state") public func sz_state(_ id: Int64) -> UnsafeMutablePointer<CChar>? {
    guard let e = Table.shared.get(id) else { return nil }; let v = many(e, [kAXRoleAttribute, kAXSubroleAttribute, kAXValueAttribute, kAXSelectedAttribute, kAXExpandedAttribute]); let k = kind(word(v[0]), word(v[1]))
    if k == "check" || word(v[1]) == "AXToggle" || word(v[1]) == "AXSwitch" { if let n = v[2] as? NSNumber { return give(n.intValue == 1 ? "On" : n.intValue == 0 ? "Off" : "Indeterminate") } }; if k == "tab" { if let n = v[2] as? NSNumber { return give(n.boolValue ? "Selected" : "NotSelected") } }; if let s = flag(v[3]) { return give(s ? "Selected" : "NotSelected") }; if let x = flag(v[4]) { return give(x ? "Expanded" : "Collapsed") }; return nil
}
@_cdecl("sz_read") public func sz_read(_ id: Int64, _ most: Int32) -> UnsafeMutablePointer<CChar>? { guard let e = Table.shared.get(id), word(get(e, kAXSubroleAttribute)) != "AXSecureTextField", let v = get(e, kAXValueAttribute) else { return nil }; return give(String(word(v).prefix(Int(most)))) }
@_cdecl("sz_write") public func sz_write(_ id: Int64, _ s: UnsafePointer<CChar>?) -> Bool { guard let e = Table.shared.get(id), can(e, kAXValueAttribute) else { return false }; return put(e, kAXValueAttribute, text(s) as CFString) }
/// Puts the text where the cursor is or in place of what is selected, without the keyboard.
@_cdecl("sz_insert") public func sz_insert(_ id: Int64, _ s: UnsafePointer<CChar>?) -> Bool { guard let e = Table.shared.get(id), can(e, kAXSelectedTextAttribute) else { return false }; return put(e, kAXSelectedTextAttribute, text(s) as CFString) }
@_cdecl("sz_before_cursor") public func sz_before_cursor(_ id: Int64, _ n: Int32) -> UnsafeMutablePointer<CChar>? {
    guard let e = Table.shared.get(id), let v = get(e, kAXSelectedTextRangeAttribute), CFGetTypeID(v) == AXValueGetTypeID() else { return nil }; var r = CFRange(); guard AXValueGetValue(v as! AXValue, .cfRange, &r) else { return nil }; let from = max(0, r.location - Int(n)); var want = CFRange(location: from, length: r.location - from); if want.length == 0 { return give("") }
    var out: CFTypeRef?; if AXUIElementCopyParameterizedAttributeValue(e, kAXStringForRangeParameterizedAttribute as CFString, AXValueCreate(.cfRange, &want)!, &out) == .success { return give(word(out)) }; let all = word(get(e, kAXValueAttribute)) as NSString; return from + want.length <= all.length ? give(all.substring(with: NSRange(location: from, length: want.length))) : nil
}
/// 0 not known, 1 nothing selected, 2 a text, 3 a password box; fixed: it cannot be changed there
@_cdecl("sz_selected") public func sz_selected(_ pid: Int32, _ out: UnsafeMutablePointer<UnsafeMutablePointer<CChar>?>, _ fixed: UnsafeMutablePointer<Bool>) -> Int32 {
    var e = focused(pid); for _ in 0..<5 { guard let x = e else { return 0 }; if word(get(x, kAXSubroleAttribute)) == "AXSecureTextField" { return 3 }; if let v = get(x, kAXSelectedTextAttribute) { let s = word(v); fixed.pointee = !can(x, kAXSelectedTextAttribute) && !can(x, kAXValueAttribute); if s.isEmpty { return 1 }; out.pointee = give(s); return 2 }; e = element(get(x, kAXParentAttribute)) }; return 0
}
/// The names of what it lies in, nearest first.
@_cdecl("sz_around") public func sz_around(_ id: Int64) -> UnsafeMutablePointer<CChar>? { var l: [String] = [], e = Table.shared.get(id); for _ in 0..<6 { guard let x = e, let p = element(get(x, kAXParentAttribute)) else { break }; let v = many(p, head); let n = nameOf(p, word(v[0]), word(v[2]), word(v[3])); if !n.isEmpty { l.append(n) }; e = p }; return json(l) }
/// The texts around a button, nearest first, until a whole sentence was among them.
@_cdecl("sz_texts_near") public func sz_texts_near(_ id: Int64) -> UnsafeMutablePointer<CChar>? {
    var l: [String] = [], e = Table.shared.get(id); let until = Date().addingTimeInterval(0.7)
    func gather(_ x: AXUIElement, _ d: Int) { if d > 8 || l.count > 200 || Date() > until { return }; for c in elements(get(x, kAXChildrenAttribute)) { let v = many(c, [kAXRoleAttribute, kAXValueAttribute]); if word(v[0]) == "AXStaticText" { let s = word(v[1]); if !s.isEmpty { l.append(s) } } else { gather(c, d + 1) } } }
    for _ in 0..<6 { guard let x = e, let p = element(get(x, kAXParentAttribute)) else { break }; let t = word(get(p, kAXTitleAttribute)); if !t.isEmpty { l.append(t) }; let was = l.count; gather(p, 0); if l[was...].contains(where: { $0.contains(" ") && $0.count > 12 }) { break }; e = p }; return json(l)
}
/// Name of another control that lies over this one at the point; nil: none.
@_cdecl("sz_covering") public func sz_covering(_ id: Int64, _ x: Double, _ y: Double) -> UnsafeMutablePointer<CChar>? {
    guard let mine = Table.shared.get(id) else { return nil }; var pid: pid_t = 0; AXUIElementGetPid(mine, &pid); var hit: AXUIElement?; guard AXUIElementCopyElementAtPosition(program(pid), Float(x), Float(y), &hit) == .success, let first = hit else { return nil }
    func line(_ e: AXUIElement) -> [AXUIElement] { var l = [e], c = e; for _ in 0..<14 { guard let p = element(get(c, kAXParentAttribute)) else { break }; l.append(p); c = p }; return l }; let up = line(first), own = line(mine); if up.contains(where: { CFEqual($0, mine) }) || own.contains(where: { CFEqual($0, first) }) { return nil }
    for e in up { let v = many(e, head); if kind(word(v[0]), word(v[1])).isEmpty { continue }; if own.contains(where: { CFEqual($0, e) }) { return nil }; let n = nameOf(e, word(v[0]), word(v[2]), word(v[3])); if !n.isEmpty { return give(n) } }; return nil
}
/// 0 to 100, -1 when it only moves, -2 when there is none
@_cdecl("sz_progress") public func sz_progress(_ h: Int64) -> Double {
    guard let (w, _) = window(h) else { return -2 }; var found: AXUIElement?, n = 0; func seek(_ e: AXUIElement, _ d: Int) { if found != nil || d > 14 || n > 900 { return }; n += 1; if word(get(e, kAXRoleAttribute)) == "AXProgressIndicator" { found = e; return }; for c in elements(get(e, kAXChildrenAttribute)) { seek(c, d + 1) } }; seek(w, 0)
    guard let p = found else { return -2 }; let v = many(p, [kAXValueAttribute, kAXMinValueAttribute, kAXMaxValueAttribute]); guard let now = (v[0] as? NSNumber)?.doubleValue else { return -1 }; let low = (v[1] as? NSNumber)?.doubleValue ?? 0, high = (v[2] as? NSNumber)?.doubleValue ?? 1; return high > low ? (now - low) * 100 / (high - low) : -1
}
@_cdecl("sz_default_button") public func sz_default_button(_ h: Int64) -> UnsafeMutablePointer<CChar>? { guard let (w, _) = window(h) else { return nil }; for s in elements(get(w, kAXChildrenAttribute)) where word(get(s, kAXRoleAttribute)) == "AXSheet" { if let b = element(get(s, kAXDefaultButtonAttribute)) { return give(word(get(b, kAXTitleAttribute))) } }; guard let b = element(get(w, kAXDefaultButtonAttribute)) else { return nil }; return give(word(get(b, kAXTitleAttribute))) }
/// A question of the window hangs on it: a sheet.
@_cdecl("sz_has_sheet") public func sz_has_sheet(_ h: Int64) -> Bool { guard let (w, _) = window(h) else { return false }; return elements(get(w, kAXChildrenAttribute)).contains { word(get($0, kAXRoleAttribute)) == "AXSheet" } }
@_cdecl("sz_menu_open") public func sz_menu_open(_ pid: Int32) -> Bool {
    if let bar = element(get(program(pid), kAXMenuBarAttribute)), elements(get(bar, kAXChildrenAttribute)).contains(where: { flag(get($0, kAXSelectedAttribute)) == true }) { return true }
    return (CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []).contains { ($0[kCGWindowOwnerPID as String] as? Int32) == pid && ($0[kCGWindowLayer as String] as? Int) == Int(CGWindowLevelForKey(.popUpMenuWindow)) }
}

// ---- the menu bar: its commands can be read and given without opening anything

private func plain(_ s: String) -> String { s.folding(options: [.diacriticInsensitive, .caseInsensitive], locale: nil).replacingOccurrences(of: "ı", with: "i").replacingOccurrences(of: "…", with: "").replacingOccurrences(of: "...", with: "").trimmingCharacters(in: .whitespaces) }
/// path as JSON list; "*" at the end of a name: it only has to begin so. Answers {"id", "path", "grey"}.
@_cdecl("sz_menu") public func sz_menu(_ pid: Int32, _ path: UnsafePointer<CChar>?) -> UnsafeMutablePointer<CChar>? {
    guard let d = text(path).data(using: .utf8), let names = (try? JSONSerialization.jsonObject(with: d)) as? [String], var at = element(get(program(pid), kAXMenuBarAttribute)) else { return nil }; var said: [String] = []
    for (i, n) in names.enumerated() {
        let want = plain(n.replacingOccurrences(of: "*", with: "")), begins = n.hasSuffix("*"); var list = elements(get(at, kAXChildrenAttribute)); if i > 0 { list = list.first.map { elements(get($0, kAXChildrenAttribute)) } ?? [] }
        guard let hit = list.first(where: { let t = plain(word(get($0, kAXTitleAttribute))); return begins ? t.hasPrefix(want) : t == want }) else { return nil }; at = hit; said.append(word(get(hit, kAXTitleAttribute)))
    }
    return json(["id": Table.shared.add(at), "path": said.joined(separator: " > "), "grey": !(flag(get(at, kAXEnabledAttribute)) ?? true)])
}
@_cdecl("sz_menu_names") public func sz_menu_names(_ pid: Int32) -> UnsafeMutablePointer<CChar>? { guard let bar = element(get(program(pid), kAXMenuBarAttribute)) else { return nil }; return json(elements(get(bar, kAXChildrenAttribute)).map { word(get($0, kAXTitleAttribute)) }) }
