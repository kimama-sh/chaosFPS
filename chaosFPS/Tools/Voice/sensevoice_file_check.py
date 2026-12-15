"""Local SenseVoiceSmall ONNX recognition of an existing audio file (no microphone)."""

import argparse
from pathlib import Path
import sys
import time


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--model", type=Path, required=True,
                        help="Folder containing model.int8.onnx and tokens.txt")
    parser.add_argument("--audio", type=Path, required=True,
                        help="Existing M4A, WAV, or another supported audio file")
    args = parser.parse_args()

    model_file = args.model / "model.int8.onnx"
    tokens_file = args.model / "tokens.txt"
    for file in (model_file, tokens_file, args.audio):
        if not file.is_file():
            parser.error(f"File not found: {file}")

    try:
        import av
        import numpy as np
        import sherpa_onnx
    except ImportError as error:
        parser.error(f"Missing dependency: {error}. Install sherpa-onnx numpy av in this Python environment.")

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    sample_rate = 16000
    chunks = []
    print(f"녹음 파일 읽는 중: {args.audio.name}", flush=True)
    with av.open(str(args.audio)) as container:
        if not container.streams.audio:
            parser.error("The selected file has no audio track.")
        resampler = av.AudioResampler(format="fltp", layout="mono", rate=sample_rate)
        for frame in container.decode(audio=0):
            for converted in resampler.resample(frame):
                chunks.append(converted.to_ndarray().reshape(-1).copy())
        for converted in resampler.resample(None):
            chunks.append(converted.to_ndarray().reshape(-1).copy())

    if not chunks:
        parser.error("No audio samples could be decoded.")
    samples = np.ascontiguousarray(np.concatenate(chunks), dtype=np.float32)
    if not samples.size:
        parser.error("The decoded audio is empty.")
    duration = len(samples) / sample_rate
    print(f"녹음 길이: {duration:.1f}초", flush=True)
    print("SenseVoiceSmall 모델 불러오는 중 (CPU / 한국어)...", flush=True)
    load_start = time.perf_counter()
    recognizer = sherpa_onnx.OfflineRecognizer.from_sense_voice(
        model=str(model_file),
        tokens=str(tokens_file),
        num_threads=2,
        provider="cpu",
        language="ko",
        use_itn=True,
        debug=False,
    )
    print(f"모델 로딩: {time.perf_counter() - load_start:.2f}초", flush=True)
    start = time.perf_counter()
    stream = recognizer.create_stream()
    stream.accept_waveform(sample_rate, samples)
    recognizer.decode_stream(stream)
    elapsed = time.perf_counter() - start
    text = stream.result.text.strip()
    print("\n인식 결과:", flush=True)
    print(text or "(인식된 문장 없음)", flush=True)
    print(f"\n인식 처리 시간: {elapsed:.2f}초", flush=True)
    print("파일 인식 테스트입니다. 실시간 발사 지연은 별도 측정해야 합니다.", flush=True)


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        print("\n테스트를 종료했어요.")
