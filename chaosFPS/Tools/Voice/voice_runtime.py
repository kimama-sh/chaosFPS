"""Packaged local speech helper. Unity owns its process and UDP session."""
import argparse
from collections import deque
import ctypes
from ctypes import wintypes
import json
import logging
import os
from pathlib import Path
import queue
import re
import socket
import sys
import threading
import time
import uuid
import wave

FIRE_COMMANDS = frozenset({"발사", "발싸", "팔사", "팔싸", "빨사", "빨싸", "8사", "8싸"})

def normalized_command(text):
    return re.sub(r"[\W_]+", "", re.sub(r"<\|.*?\|>", "", text))

def runtime_root():
    return Path(sys.executable).resolve().parent if getattr(sys, "frozen", False) else Path(__file__).resolve().parent

def watch_parent(pid, stop):
    if not pid:
        return
    if os.name == "nt":
        kernel = ctypes.WinDLL("kernel32", use_last_error=True)
        kernel.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
        kernel.OpenProcess.restype = wintypes.HANDLE
        kernel.WaitForSingleObject.argtypes = [wintypes.HANDLE, wintypes.DWORD]
        kernel.WaitForSingleObject.restype = wintypes.DWORD
        kernel.CloseHandle.argtypes = [wintypes.HANDLE]
        kernel.CloseHandle.restype = wintypes.BOOL
        handle = kernel.OpenProcess(0x00100000, False, pid)
        if not handle:
            stop.set()
            return
        try:
            while not stop.wait(0.5):
                result = kernel.WaitForSingleObject(handle, 0)
                if result in (0, 0xFFFFFFFF):
                    stop.set()
        finally:
            kernel.CloseHandle(handle)
    else:
        while not stop.wait(0.5):
            try:
                os.kill(pid, 0)
            except OSError:
                stop.set()

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--model", type=Path, default=runtime_root() / "model")
    parser.add_argument("--unity-port", type=int, default=0)
    parser.add_argument("--parent-pid", type=int, default=0)
    parser.add_argument("--token", default="")
    parser.add_argument("--managed", action="store_true")
    parser.add_argument("--log-file", type=Path)
    parser.add_argument("--device", type=int)
    parser.add_argument("--threshold", type=float, default=0.012)
    parser.add_argument("--check", action="store_true", help="Load imports/model, then exit without opening the microphone")
    parser.add_argument("--test-audio", type=Path, help="Decode a mono 16-bit PCM WAV without opening the microphone")
    args = parser.parse_args()
    if not 0 <= args.unity_port <= 65535:
        parser.error("Invalid UDP port")
    if args.managed and (not args.unity_port or not args.parent_pid or not args.token):
        parser.error("Managed mode needs port, parent PID, and session token")
    handlers = []
    if sys.stdout is not None:
        handlers.append(logging.StreamHandler(sys.stdout))
    if args.log_file:
        args.log_file.parent.mkdir(parents=True, exist_ok=True)
        handlers.append(logging.FileHandler(args.log_file, encoding="utf-8"))
    logging.basicConfig(level=logging.INFO, handlers=handlers or [logging.NullHandler()],
                        format="%(asctime)s %(levelname)s %(message)s", force=True)
    stop = threading.Event()
    ready = threading.Event()
    session = uuid.uuid4().hex
    sender = socket.socket(socket.AF_INET, socket.SOCK_DGRAM) if args.unity_port else None
    phase = "loading"
    def send(kind, message="", sequence=0):
        if sender is None:
            return
        packet = json.dumps({"kind": kind, "message": message[:300], "token": args.token,
                             "session": session, "sequence": sequence,
                             "sentUtcMs": time.time_ns() // 1_000_000}).encode("utf-8")
        try:
            sender.sendto(packet, ("127.0.0.1", args.unity_port))
        except OSError:
            pass
    def heartbeat():
        while not stop.is_set():
            send("heartbeat", phase)
            stop.wait(1.0)
    def read_control():
        # Do not leave a daemon thread blocked inside buffered stdin.readline at shutdown.
        try:
            fd = sys.stdin.fileno()
            pending = b""
            if os.name == "nt":
                import msvcrt
                kernel = ctypes.WinDLL("kernel32", use_last_error=True)
                peek = kernel.PeekNamedPipe
                peek.argtypes = [wintypes.HANDLE, wintypes.LPVOID, wintypes.DWORD,
                                 ctypes.POINTER(wintypes.DWORD), ctypes.POINTER(wintypes.DWORD),
                                 ctypes.POINTER(wintypes.DWORD)]
                peek.restype = wintypes.BOOL
                handle = msvcrt.get_osfhandle(fd)
            while not stop.wait(0.1):
                if os.name == "nt":
                    available = wintypes.DWORD()
                    if not peek(handle, None, 0, None, ctypes.byref(available), None):
                        stop.set()
                        return
                    if not available.value:
                        continue
                    data = os.read(fd, min(available.value, 1024))
                else:
                    import select
                    if not select.select([fd], [], [], 0.1)[0]:
                        continue
                    data = os.read(fd, 1024)
                if not data:
                    stop.set()
                    return
                pending += data
                while b"\n" in pending:
                    line, pending = pending.split(b"\n", 1)
                    if line.strip() == b"stop":
                        stop.set()
                        return
                if len(pending) > 4096:
                    pending = b""
        except (OSError, AttributeError, ValueError):
            stop.set()
    threading.Thread(target=watch_parent, args=(args.parent_pid, stop), daemon=True).start()
    if args.managed:
        threading.Thread(target=read_control, daemon=True).start()
    if sender:
        threading.Thread(target=heartbeat, daemon=True).start()
    try:
        for name in ("model.int8.onnx", "tokens.txt"):
            if not (args.model / name).is_file():
                raise FileNotFoundError("Missing speech model file: " + str(args.model / name))
        import numpy as np
        import sherpa_onnx
        import sounddevice as sd
        logging.info("Loading SenseVoiceSmall CPU / Korean")
        recognizer = sherpa_onnx.OfflineRecognizer.from_sense_voice(
            model=str(args.model / "model.int8.onnx"), tokens=str(args.model / "tokens.txt"),
            language="ko", use_itn=True, provider="cpu", num_threads=2)
        if stop.is_set():
            return 0
        if args.test_audio:
            with wave.open(str(args.test_audio), "rb") as recording:
                if recording.getnchannels() != 1 or recording.getsampwidth() != 2:
                    raise ValueError("Test WAV must be mono signed 16-bit PCM")
                rate = recording.getframerate()
                samples = np.frombuffer(recording.readframes(recording.getnframes()), dtype="<i2").astype(np.float32) / 32768.0
            stream = recognizer.create_stream()
            stream.accept_waveform(rate, samples)
            recognizer.decode_stream(stream)
            logging.info("TEST_AUDIO: %s", stream.result.text)
            return 0
        if args.check:
            logging.info("CHECK_OK: native libraries and model loaded; microphone was not opened")
            return 0
        device = sd.query_devices(args.device, "input")
        rate = int(device["default_samplerate"])
        hop = 0.02
        utterances = queue.Queue(maxsize=2)
        pre_roll = deque(maxlen=15)
        chunks = []
        calibration = []
        active = False
        voiced_frames = 0
        silent_frames = 0
        discard = False
        threshold = args.threshold
        last_voice_at = 0.0
        def capture(indata, frames, timing, status):
            nonlocal active, chunks, voiced_frames, silent_frames, discard, threshold, last_voice_at
            if stop.is_set():
                return
            if status:
                active = False
                chunks = []
                pre_roll.clear()
                silent_frames = 0
                discard = True
                return
            samples = indata[:, 0].copy()
            energy = float(np.sqrt(np.mean(samples * samples)))
            if len(calibration) < 50:
                calibration.append(energy)
                if len(calibration) == 50:
                    threshold = max(args.threshold, float(np.percentile(calibration, 90)) * 3)
                    ready.set()
                return
            speaking = energy >= threshold
            if discard:
                silent_frames = 0 if speaking else silent_frames + 1
                if silent_frames >= 15:
                    discard = False
                    silent_frames = 0
                return
            if not active:
                if not speaking:
                    pre_roll.append(samples)
                    return
                chunks = list(pre_roll)
                pre_roll.clear()
                active = True
                voiced_frames = silent_frames = 0
            chunks.append(samples)
            if speaking:
                voiced_frames += 1
                silent_frames = 0
                last_voice_at = time.monotonic()
            else:
                silent_frames += 1
            if len(chunks) * hop >= 3.0:
                active = False
                chunks = []
                silent_frames = 0
                discard = True
                return
            if silent_frames >= 20:
                if voiced_frames >= 3:
                    try:
                        utterances.put_nowait((np.concatenate(chunks), last_voice_at))
                    except queue.Full:
                        pass
                active = False
                chunks = []
                silent_frames = 0
        count = 0
        phase = "calibrating"
        announced_ready = False
        logging.info("Microphone: %s / calibrating for one second", device["name"])
        with sd.InputStream(device=args.device, samplerate=rate, channels=1, dtype="float32",
                            blocksize=int(rate * hop), callback=capture) as microphone:
            while not stop.is_set():
                if ready.is_set() and not announced_ready:
                    phase = "ready"
                    send("ready", "ready")
                    announced_ready = True
                    logging.info("READY: say the fire command")
                if not microphone.active:
                    raise RuntimeError("Microphone stream stopped")
                try:
                    audio, spoken_at = utterances.get(timeout=0.2)
                except queue.Empty:
                    continue
                if time.monotonic() - spoken_at > 2.0:
                    continue
                stream = recognizer.create_stream()
                stream.accept_waveform(rate, np.ascontiguousarray(audio, dtype=np.float32))
                recognizer.decode_stream(stream)
                text = stream.result.text.strip()
                delay = time.monotonic() - spoken_at
                logging.info("Recognized: %s / %.2fs", text, delay)
                if not stop.is_set() and normalized_command(text) in FIRE_COMMANDS and delay <= 2.0:
                    count += 1
                    send("fire", sequence=count)
                    logging.info("FIRE #%d", count)
        return 0
    except KeyboardInterrupt:
        return 0
    except Exception as error:
        logging.exception("Voice runtime failed")
        send("error", str(error))
        return 1
    finally:
        stop.set()
        if sender:
            sender.close()
        logging.info("Voice runtime stopped")

if __name__ == "__main__":
    raise SystemExit(main())
