// The picture of a window, also when others cover it, and the words in it. Both stay on this Mac.
import AppKit
import CoreGraphics
import ScreenCaptureKit
import Vision

/// Waits for something that macOS only does in the background.
func wait<T>(_ seconds: Double, _ work: @escaping () async throws -> T) -> T? { let done = DispatchSemaphore(value: 0); var r: T?; let t = Task.detached { r = try? await work(); done.signal() }; if done.wait(timeout: .now() + seconds) != .success { t.cancel(); return nil }; return r }

/// The window as it looks, in points of its frame times the scale of its screen.
func shoot(_ h: Int64) -> CGImage? {
    wait(5) {
        let c = try await SCShareableContent.excludingDesktopWindows(false, onScreenWindowsOnly: false); guard let w = c.windows.first(where: { $0.windowID == CGWindowID(truncatingIfNeeded: h) }) else { throw CancellationError() }
        let f = SCContentFilter(desktopIndependentWindow: w), s = SCStreamConfiguration(), k = CGFloat(f.pointPixelScale); s.width = max(1, Int(w.frame.width * k)); s.height = max(1, Int(w.frame.height * k)); s.showsCursor = false; s.ignoreShadowsSingleWindow = true; return try await SCScreenshotManager.captureImage(contentFilter: f, configuration: s)
    }
}
/// A part of the screen as the user sees it, without the windows of Süzül and without those in "hidden".
func shoot(_ r: CGRect, _ hidden: Set<CGWindowID>) -> CGImage? {
    wait(5) {
        let c = try await SCShareableContent.excludingDesktopWindows(false, onScreenWindowsOnly: true); guard let d = c.displays.max(by: { a, b in let x = a.frame.intersection(r), y = b.frame.intersection(r); return x.width * x.height < y.width * y.height }) else { throw CancellationError() }
        let f = SCContentFilter(display: d, excludingWindows: c.windows.filter { hidden.contains($0.windowID) || $0.owningApplication?.processID == getpid() }), s = SCStreamConfiguration(), k = CGFloat(f.pointPixelScale); s.sourceRect = CGRect(x: r.minX - d.frame.minX, y: r.minY - d.frame.minY, width: r.width, height: r.height); s.width = max(1, Int(r.width * k)); s.height = max(1, Int(r.height * k)); s.showsCursor = false; return try await SCScreenshotManager.captureImage(contentFilter: f, configuration: s)
    }
}
/// Blackens places, given as x, y, width and height in points of the picture's own frame, and makes the picture smaller when it is asked for.
func prepare(_ i: CGImage, _ points: CGSize, _ cover: [[Double]], _ longest: Int) -> CGImage? {
    let edge = max(i.width, i.height), z = longest > 0 && edge > longest ? Double(longest) / Double(edge) : 1; if cover.isEmpty && z == 1 { return i }; let w = max(1, Int((Double(i.width) * z).rounded())), h = max(1, Int((Double(i.height) * z).rounded()))
    guard let c = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.noneSkipFirst.rawValue) else { return nil }; c.interpolationQuality = .high; c.draw(i, in: CGRect(x: 0, y: 0, width: w, height: h)); c.setFillColor(CGColor(gray: 0, alpha: 1))
    let sx = Double(w) / Double(points.width), sy = Double(h) / Double(points.height); for r in cover where r.count == 4 { c.fill(CGRect(x: r[0] * sx, y: Double(h) - (r[1] + r[3]) * sy, width: r[2] * sx, height: r[3] * sy)) }; return c.makeImage()
}
func places(_ s: UnsafePointer<CChar>?) -> [[Double]] { guard let d = text(s).data(using: .utf8) else { return [] }; return (try? JSONSerialization.jsonObject(with: d)) as? [[Double]] ?? [] }

/// The window as JPEG. cover: places to blacken, counted from the corner of the window.
@_cdecl("sz_picture") public func sz_picture(_ h: Int64, _ longest: Int32, _ cover: UnsafePointer<CChar>?, _ size: UnsafeMutablePointer<Int32>, _ wide: UnsafeMutablePointer<Int32>, _ high: UnsafeMutablePointer<Int32>) -> UnsafeMutableRawPointer? {
    guard let (w, _) = window(h), let f = frame(w), let i = shoot(h), let p = prepare(i, f.size, places(cover), Int(longest)), let d = NSBitmapImageRep(cgImage: p).representation(using: .jpeg, properties: [.compressionFactor: 0.75]) else { return nil }
    size.pointee = Int32(d.count); wide.pointee = Int32(p.width); high.pointee = Int32(p.height); let m = malloc(d.count)!; d.copyBytes(to: m.assumingMemoryBound(to: UInt8.self), count: d.count); return m
}
@_cdecl("sz_save_picture") public func sz_save_picture(_ path: UnsafePointer<CChar>?) -> Bool {
    let all = onMain { NSScreen.screens.map { flip($0.frame) } }.map { CGRect(x: $0[0], y: $0[1], width: $0[2], height: $0[3]) }; guard let one = all.first, let i = shoot(one, []) else { return false }; guard let d = NSBitmapImageRep(cgImage: i).representation(using: .png, properties: [:]) else { return false }; return (try? d.write(to: URL(fileURLWithPath: text(path)))) != nil
}

// ---- words

/// Lines with their words. Places are in points, counted from "corner".
func read(_ i: CGImage, _ points: CGSize, _ corner: CGPoint, _ language: String) -> [[String: Any]] {
    let r = VNRecognizeTextRequest(); r.recognitionLevel = .accurate; r.usesLanguageCorrection = false; let have = (try? r.supportedRecognitionLanguages()) ?? []; let want = have.first { $0 == language } ?? have.first { $0.prefix(2) == language.prefix(2) }; r.recognitionLanguages = ([want].compactMap { $0 } + (want?.hasPrefix("en") == true || want?.hasPrefix("zh") == true ? [] : ["en-US"])); if want == nil { r.recognitionLanguages = ["en-US"] }
    guard (try? VNImageRequestHandler(cgImage: i, options: [:]).perform([r])) != nil else { return [] }
    func box(_ b: CGRect) -> [Double] { [corner.x + b.minX * points.width, corner.y + (1 - b.maxY) * points.height, b.width * points.width, b.height * points.height] }
    return (r.results ?? []).compactMap { o in guard let c = o.topCandidates(1).first else { return nil }; let s = c.string; var words: [[String: Any]] = []
        s.enumerateSubstrings(in: s.startIndex..., options: [.byWords, .substringNotRequired]) { _, _, _, _ in }
        var at = s.startIndex; for part in s.split(separator: " ", omittingEmptySubsequences: true) { guard let g = s.range(of: part, range: at..<s.endIndex) else { continue }; at = g.upperBound; let b = (try? c.boundingBox(for: g))??.boundingBox ?? o.boundingBox; words.append(["t": String(part), "b": box(b)]) }
        return ["t": s, "w": words] }
}
@_cdecl("sz_words") public func sz_words(_ h: Int64, _ cover: UnsafePointer<CChar>?, _ language: UnsafePointer<CChar>?) -> UnsafeMutablePointer<CChar>? { guard let (w, _) = window(h), let f = frame(w), let i = shoot(h), let p = prepare(i, f.size, places(cover), 0) else { return nil }; return json(read(p, f.size, f.origin, text(language))) }
/// The words in a part of the screen. hidden: numbers of windows that nobody may read, as JSON.
@_cdecl("sz_words_in") public func sz_words_in(_ x: Double, _ y: Double, _ w: Double, _ k: Double, _ hidden: UnsafePointer<CChar>?, _ language: UnsafePointer<CChar>?) -> UnsafeMutablePointer<CChar>? {
    let r = CGRect(x: x, y: y, width: w, height: k); let no = (text(hidden).data(using: .utf8).flatMap { try? JSONSerialization.jsonObject(with: $0) } as? [Int] ?? []).map { CGWindowID(truncatingIfNeeded: $0) }; guard let i = shoot(r, Set(no)) else { return nil }; return json(read(i, r.size, r.origin, text(language)))
}
/// The screen in so few dots that nobody can read in it: where something moves, where a picture lies.
@_cdecl("sz_tiny") public func sz_tiny(_ x: Double, _ y: Double, _ w: Double, _ k: Double, _ columns: Int32, _ rows: Int32, _ pixels: UnsafeMutablePointer<Int32>) -> Bool {
    let r = CGRect(x: x, y: y, width: w, height: k), n = Int(columns), m = Int(rows)
    let shot: CGImage? = wait(2) {
        let c = try await SCShareableContent.excludingDesktopWindows(false, onScreenWindowsOnly: true); guard let d = c.displays.first(where: { $0.frame.contains(CGPoint(x: r.midX, y: r.midY)) }) else { throw CancellationError() }
        let f = SCContentFilter(display: d, excludingWindows: c.windows.filter { $0.owningApplication?.processID == getpid() }), s = SCStreamConfiguration(); s.width = n; s.height = m; s.showsCursor = false; s.scalesToFit = true; s.preservesAspectRatio = false; return try await SCScreenshotManager.captureImage(contentFilter: f, configuration: s)
    }
    guard let i = shot, let c = CGContext(data: pixels, width: n, height: m, bitsPerComponent: 8, bytesPerRow: n * 4, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.noneSkipFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue) else { return false }
    c.draw(i, in: CGRect(x: 0, y: 0, width: n, height: m)); return true
}
