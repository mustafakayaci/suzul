// How loud the Mac is, reading aloud, and the microphone.
import AVFoundation
import AppKit
import CoreAudio
import AudioToolbox

private func output() -> AudioDeviceID { var id = AudioDeviceID(0), n = UInt32(MemoryLayout<AudioDeviceID>.size), a = AudioObjectPropertyAddress(mSelector: kAudioHardwarePropertyDefaultOutputDevice, mScope: kAudioObjectPropertyScopeGlobal, mElement: kAudioObjectPropertyElementMain); AudioObjectGetPropertyData(AudioObjectID(kAudioObjectSystemObject), &a, 0, nil, &n, &id); return id }
private func place(_ s: AudioObjectPropertySelector) -> AudioObjectPropertyAddress { AudioObjectPropertyAddress(mSelector: s, mScope: kAudioDevicePropertyScopeOutput, mElement: kAudioObjectPropertyElementMain) }
/// 0 to 1; -1: this output does not let itself be set, such as a screen on HDMI
@_cdecl("sz_volume") public func sz_volume(_ muted: UnsafeMutablePointer<Bool>) -> Float { let d = output(); var a = place(kAudioHardwareServiceDeviceProperty_VirtualMainVolume), v = Float32(0), n = UInt32(4), m = UInt32(0); guard AudioObjectGetPropertyData(d, &a, 0, nil, &n, &v) == noErr else { return -1 }; a = place(kAudioDevicePropertyMute); n = 4; if AudioObjectGetPropertyData(d, &a, 0, nil, &n, &m) == noErr { muted.pointee = m != 0 }; return v }
@_cdecl("sz_set_volume") public func sz_set_volume(_ v: Float) -> Bool { let d = output(); var a = place(kAudioHardwareServiceDeviceProperty_VirtualMainVolume), x = Float32(max(0, min(1, v))); return AudioObjectSetPropertyData(d, &a, 0, nil, 4, &x) == noErr }
@_cdecl("sz_mute") public func sz_mute(_ on: Bool) -> Bool { let d = output(); var a = place(kAudioDevicePropertyMute), x = UInt32(on ? 1 : 0); return AudioObjectSetPropertyData(d, &a, 0, nil, 4, &x) == noErr }
@_cdecl("sz_chime") public func sz_chime() { onMain { _ = NSSound(named: "Glass")?.play() } }

// ---- reading aloud

private final class Voice: NSObject, AVSpeechSynthesizerDelegate { let s = AVSpeechSynthesizer(); static let shared = Voice() }
/// The best voice of this language; nil: the Mac has none.
private func voice(_ l: String) -> AVSpeechSynthesisVoice? { let all = AVSpeechSynthesisVoice.speechVoices(); return (all.filter { $0.language == l } + all.filter { $0.language != l && $0.language.prefix(2) == l.prefix(2) }).max { $0.quality.rawValue < $1.quality.rawValue && $0.language == l } ?? AVSpeechSynthesisVoice(language: l) }
@_cdecl("sz_has_voice") public func sz_has_voice(_ l: UnsafePointer<CChar>?) -> Bool { voice(text(l)) != nil }
@_cdecl("sz_say") public func sz_say(_ s: UnsafePointer<CChar>?, _ l: UnsafePointer<CChar>?) -> Bool { guard let v = voice(text(l)) else { return false }; let u = AVSpeechUtterance(string: text(s)); u.voice = v; onMain { Voice.shared.s.stopSpeaking(at: .immediate); Voice.shared.s.speak(u) }; return true }
@_cdecl("sz_quiet") public func sz_quiet() { onMain { _ = Voice.shared.s.stopSpeaking(at: .immediate) } }
@_cdecl("sz_speaking") public func sz_speaking() -> Bool { Voice.shared.s.isSpeaking }

// ---- the microphone: 16 kHz, one channel, 16 bits, in blocks of 20 ms

private final class Ear {
    static var now: Ear?; let engine = AVAudioEngine(); let take: @convention(c) (UnsafePointer<UInt8>?, Int32) -> Void; var rest = Data(); var watch: NSObjectProtocol?
    init(_ f: @escaping @convention(c) (UnsafePointer<UInt8>?, Int32) -> Void) { take = f }
    func start() -> String? {
        let input = engine.inputNode, from = input.outputFormat(forBus: 0); guard from.sampleRate > 0, from.channelCount > 0 else { return "no microphone" }; guard let to = AVAudioFormat(commonFormat: .pcmFormatInt16, sampleRate: 16000, channels: 1, interleaved: true), let c = AVAudioConverter(from: from, to: to) else { return "the format of the microphone is not known" }
        input.installTap(onBus: 0, bufferSize: AVAudioFrameCount(from.sampleRate / 50), format: from) { [weak self] b, _ in
            guard let me = self, let out = AVAudioPCMBuffer(pcmFormat: to, frameCapacity: AVAudioFrameCount(Double(b.frameLength) * 16000 / from.sampleRate) + 64) else { return }; var given = false, e: NSError?
            c.convert(to: out, error: &e) { _, s in if given { s.pointee = .noDataNow; return nil }; given = true; s.pointee = .haveData; return b }; guard e == nil, out.frameLength > 0, let p = out.int16ChannelData else { return }
            me.rest.append(UnsafeBufferPointer(start: UnsafeRawPointer(p[0]).assumingMemoryBound(to: UInt8.self), count: Int(out.frameLength) * 2)); while me.rest.count >= 640 { let one = me.rest.prefix(640); one.withUnsafeBytes { me.take($0.bindMemory(to: UInt8.self).baseAddress, 640) }; me.rest.removeFirst(640) }
        }
        // Another microphone was plugged in, or this one is gone: the engine has stopped by itself then.
        watch = NotificationCenter.default.addObserver(forName: .AVAudioEngineConfigurationChange, object: engine, queue: nil) { [weak self] _ in self?.take(nil, -1) }
        do { engine.prepare(); try engine.start(); return nil } catch { return error.localizedDescription }
    }
    func stop() { if let w = watch { NotificationCenter.default.removeObserver(w) }; engine.inputNode.removeTap(onBus: 0); engine.stop() }
}
/// nil: it listens. Else why not. A block of length -1 says that the microphone has changed.
@_cdecl("sz_listen") public func sz_listen(_ f: @escaping @convention(c) (UnsafePointer<UInt8>?, Int32) -> Void) -> UnsafeMutablePointer<CChar>? { Ear.now?.stop(); let e = Ear(f); if let why = e.start() { e.stop(); return give(why) }; Ear.now = e; return nil }
@_cdecl("sz_deaf") public func sz_deaf() { Ear.now?.stop(); Ear.now = nil }
