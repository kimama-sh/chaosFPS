"""Live command recognition; optionally send fire events to Unity on localhost."""
import argparse
from collections import deque
import json
from pathlib import Path
import queue
import re
import socket
import sys
import time
import uuid


# Exact approved variants only; do not turn arbitrary similar words into shots.
FIRE_COMMANDS = frozenset({
    "발사", "발싸", "팔사", "팔싸",
    "빨사", "빨싸", "8사", "8싸",
})


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--model", type=Path, required=True)
    parser.add_argument("--device", type=int, default=None)
    parser.add_argument("--unity-port", type=int, default=0,
                        help="Send fire events to Unity on localhost; 0 keeps test-only mode")
    parser.add_argument("--threshold", type=float, default=0.012,
                        help="Speech energy threshold; lower if quiet speech is missed")
    args = parser.parse_args()
    if not 0 <= args.unity_port <= 65535:
        parser.error("--unity-port must be 0 (test only) or a port from 1 to 65535")
    for name in ("model.int8.onnx", "tokens.txt"):
        if not (args.model / name).is_file():
            parser.error(f"File not found: {args.model / name}")

    import numpy as np
    import sherpa_onnx
    import sounddevice as sd

    sys.stdout.reconfigure(encoding="utf-8")
    print("모델 불러오는 중...", flush=True)
    recognizer = sherpa_onnx.OfflineRecognizer.from_sense_voice(
        model=str(args.model / "model.int8.onnx"),
        tokens=str(args.model / "tokens.txt"),
        language="ko", use_itn=True, provider="cpu", num_threads=2,
    )
    device = sd.query_devices(args.device, "input")
    rate = int(device["default_samplerate"])
    hop = 0.02
    utterances = queue.Queue(maxsize=2)
    pre_roll = deque(maxlen=15)
    chunks = []
    voiced_frames = 0
    silent_frames = 0
    active = False
    discard_until_quiet = False
    last_voice_at = 0.0
    calibration = []
    threshold = args.threshold
    dropped = 0
    overflows = 0

    # Lightweight segmentation only; recognition runs outside the audio callback.
    def receive(indata, frames, timing, status):
        nonlocal active, chunks, voiced_frames, silent_frames
        nonlocal discard_until_quiet, last_voice_at, threshold, dropped, overflows
        if status:
            overflows += 1
            active = False
            chunks = []
            pre_roll.clear()
            silent_frames = 0
            discard_until_quiet = True
            return
        samples = indata[:, 0].copy()
        energy = float(np.sqrt(np.mean(samples * samples)))
        if len(calibration) < 50:
            calibration.append(energy)
            if len(calibration) == 50:
                threshold = max(args.threshold, float(np.percentile(calibration, 90)) * 3)
            return
        speaking = energy >= threshold
        if discard_until_quiet:
            silent_frames = 0 if speaking else silent_frames + 1
            if silent_frames >= 15:
                discard_until_quiet = False
                silent_frames = 0
            return
        if not active:
            if not speaking:
                pre_roll.append(samples)
                return
            chunks = list(pre_roll)
            pre_roll.clear()
            active = True
            voiced_frames = 0
            silent_frames = 0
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
            discard_until_quiet = True
            return
        if silent_frames >= 20:
            if voiced_frames >= 3:
                try:
                    utterances.put_nowait((np.concatenate(chunks), last_voice_at))
                except queue.Full:
                    dropped += 1
            active = False
            chunks = []
            silent_frames = 0

    count = 0
    session = uuid.uuid4().hex
    sender = socket.socket(socket.AF_INET, socket.SOCK_DGRAM) if args.unity_port else None
    reported_drops = 0
    reported_overflows = 0
    with sd.InputStream(device=args.device, samplerate=rate, channels=1,
                        dtype="float32", blocksize=int(rate * hop), callback=receive):
        print(f"마이크: {device['name']}", flush=True)
        print("처음 1초는 조용히 기다리세요. 그 뒤 '발사'라고 말하고 1초 정도 쉬세요.", flush=True)
        if sender is None:
            print("종료: Ctrl+C / 테스트 모드: 게임에 발사 요청을 보내지 않습니다.", flush=True)
        else:
            print(f"종료: Ctrl+C / Unity 전송 모드: 127.0.0.1:{args.unity_port}", flush=True)
            print("발사할 BODY Unity 창의 제목 표시줄을 눌러 활성화하세요.", flush=True)
        while True:
            if overflows != reported_overflows:
                print("[입력 경고] 오디오 누락이 발생해 해당 발화를 버렸어요.", flush=True)
                reported_overflows = overflows
            if dropped != reported_drops:
                print("[지연 경고] 인식이 밀려 새 발화를 버렸어요. 잠깐 간격을 두세요.", flush=True)
                reported_drops = dropped
            try:
                audio, spoken_at = utterances.get(timeout=0.2)
            except queue.Empty:
                continue
            if time.monotonic() - spoken_at > 2.0:
                print("[지연 경고] 오래 대기한 발화는 실행하지 않았어요.", flush=True)
                continue
            stream = recognizer.create_stream()
            stream.accept_waveform(rate, np.ascontiguousarray(audio, dtype=np.float32))
            recognizer.decode_stream(stream)
            text = stream.result.text.strip()
            delay = time.monotonic() - spoken_at
            cleaned = re.sub(r"<\|.*?\|>", "", text)
            cleaned = re.sub(r"[\W_]+", "", cleaned)
            print(f"인식: {text or '(없음)'} | 발화 끝부터 {delay:.2f}초", flush=True)
            if cleaned in FIRE_COMMANDS and delay <= 2.0:
                count += 1
                if sender is None:
                    print(f"FIRE #{count} — 발사 명령 1회 (테스트)", flush=True)
                else:
                    packet = json.dumps({
                        "kind": "fire",
                        "session": session,
                        "sequence": count,
                        "sentUtcMs": time.time_ns() // 1_000_000,
                    }).encode("utf-8")
                    sender.sendto(packet, ("127.0.0.1", args.unity_port))
                    print(f"FIRE #{count} — Unity로 발사 신호 전송", flush=True)


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        print("\n테스트를 종료했어요.")
