# 음성 발사 실행 및 새 기기 설정

## Unity 프로젝트

- 저장소에서 `body-shotgun-network` 브랜치를 받습니다.
- Unity Hub에는 저장소 안쪽 `chaosFPS` 폴더를 추가합니다. Unity 버전은 `2022.3.60f1`입니다.
- `Assets/Scenes/MatchScene`을 열고 패키지·스크립트 임포트가 끝날 때까지 기다립니다.
- ParrelSync 복제본은 새 기기에서 다시 생성합니다. 기존 `Library`, `.venv`, 복제본 폴더를 Git에 추가하지 않습니다.
- 손 추적 모델 `Assets/StreamingAssets/hand_landmarker.task`는 저장소에 포함되어 있습니다.
- 우선 KEYBOARD + MOUSE 모드로 실행하면 웹캠·음성 모델 없이 전투를 확인할 수 있습니다.

## 음성 프로그램 설치

Windows 64비트 Python 3.13 환경에서 사용한 의존성을 `requirements.txt`에 기록했습니다.
아래 명령은 이 `Tools/Voice` 폴더에서 PowerShell로 실행합니다.

```powershell
py -3.13 -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements.txt
```

## 음성 모델

모델은 Git에 포함하지 않았습니다. 기존 기기에서 아래 모델 폴더를 복사하거나 같은 모델을 내려받아 압축을 풉니다.

`sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2024-07-17`

- [사용한 모델 다운로드](https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2024-07-17.tar.bz2)
- [모델 안내](https://k2-fsa.github.io/sherpa/onnx/sense-voice/pretrained.html)

실행 시 `--model`에는 `model.int8.onnx`와 `tokens.txt`가 바로 들어 있는 폴더를 지정합니다.
이 폴더를 `Tools/Voice/models` 안에 두면 Git에서 제외됩니다.

## Unity에 발사 신호 보내기

```powershell
.\.venv\Scripts\python.exe .\sensevoice_mic_check.py --model ".\models\sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2024-07-17" --unity-port 17841
```

1. Unity에서 HAND + VOICE 모드를 고르고 BODY 역할로 라운드에 들어갑니다.
2. Python 프로그램 실행 직후 1초 동안 조용히 기다립니다.
3. "발사"라고 말하고 잠깐 쉽니다. 인식된 입력이 같은 PC의 `127.0.0.1:17841`로 전달됩니다.
4. 게임에서는 현재 선택한 총·구현된 투척 아이템을 사용합니다.
5. 종료는 `Ctrl+C`입니다.

`--unity-port`를 생략하면 인식 테스트만 하고 Unity로 신호를 보내지 않습니다.
이 프로그램은 Unity에 의해 자동 실행되지 않습니다. 키보드 모드에서는 실행할 필요가 없습니다.
여러 Unity 창 중 같은 포트를 사용하는 BODY 창은 하나만 활성화해 음성 입력을 테스트합니다.
`Listening`만 나오고 수신이 안 되면 Game 뷰를 활성화하거나 `BodyVoiceInput`의 `Require Application Focus` 설정을 확인합니다.
기본 마이크 장치가 바뀌면 새 기기의 마이크 권한과 입력 장치도 확인합니다.

## 녹음 파일 테스트 (선택 사항)

```powershell
.\.venv\Scripts\python.exe .\sensevoice_file_check.py --model ".\models\sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2024-07-17" --audio "C:\Audio\test.wav"
```

개인 녹음 파일·가상환경·모델은 업로드 대상에 포함하지 않았습니다.
