음성 인식 자동 실행 적용 (Windows x64)

이 폴더는 소스 코드와 패키징된 VoiceRuntime.exe, 모델, 네이티브 DLL을 포함합니다.
프로젝트 원본에는 아직 적용하지 않았습니다. 패키징을 처음부터 다시 할 필요는 없습니다.

1. Unity Play를 끄고 기존 수동 Python 음성 프로그램을 Ctrl+C로 종료합니다.
2. 이 압축 안의 Assets와 Tools를 Unity 프로젝트 루트(Assets/Packages/ProjectSettings가 있는 안쪽 chaosFPS)에 복사합니다.
   기존 Assets/Scripts/BODY/BodyVoiceInput.cs 내용만 새 버전으로 교체합니다.
   그 파일의 기존 .meta는 삭제하지 않습니다. 나머지는 새 파일입니다.
   Tools/Voice/.gitignore에는 runtime/와 .build/를 추가했습니다. 기존 사용자 규칙이 있다면 함께 유지합니다.
3. Unity 컴파일이 끝나면 MatchScene의 PlayerRoot -> Body Voice Input을 확인합니다.
   Auto Start Recognizer = 켜기
   Require Application Focus = 끄기
   Show Voice Status = 켜기
   Microphone Device Index = -1 (기본 입력 장치)
4. 기존 Solo Match Debug 또는 일반 로비 흐름으로 HAND + VOICE 모드의 BODY를 맡습니다.
   Voice: loading model -> keep quiet for one second -> READY를 기다린 뒤 '발사'라고 말합니다.
   이제 Python/PowerShell 창을 직접 실행할 필요가 없습니다.
   첫 1초에는 말하지 않아야 잡음 측정이 정상적으로 됩니다.
   Voice 입력이 들어오면 Console에 [Voice] Use requested가 나옵니다.
5. 역할 해제/키보드 모드/게임 종료 시 인식기를 정리합니다.
   짧은 라운드 대기 동안은 모델을 매번 다시 로딩하지 않으며, 발사 요청은 라운드 상태로 차단합니다.
   게임 프로세스가 사라지는 경우도 인식기가 부모 프로세스를 감시해 종료합니다.

Unity 빌드 및 배포
- Windows x86_64 빌드를 사용합니다. 현재 프로젝트는 Windows/Mono 기준으로 검사했습니다.
- Assets/Editor/VoiceRuntimeBuildProcessor.cs가 Tools/Voice/runtime/VoiceRuntime 전체를
  빌드 폴더의 VoiceRuntime으로 자동 복사합니다.
- 빌드 후 예시:
  Game.exe
  Game_Data/
  UnityPlayer.dll
  VoiceRuntime/
    VoiceRuntime.exe
    _internal/
    model/model.int8.onnx
    model/tokens.txt
- 받는 사람에게는 빌드 폴더 전체를 압축해서 전달합니다. Game.exe 또는 VoiceRuntime.exe 하나만 전달하면 안 됩니다.
- 받는 사람은 별도 Python이나 모델 다운로드 없이 실행합니다.
- 마이크 사용이 막힌 PC는 Windows의 해당 기기 마이크 설정/기본 입력 장치를 확인해야 합니다.
- 게임 내 실제 BODY/손 조준/음성 발사, 팀 무전과 동시 마이크 사용은 직접 실행 검증이 필요합니다.

준비/오류 표시
- 오류가 나면 화면의 Retry voice로 다시 시도합니다.
- Console에 인식기 로그 경로가 출력됩니다: Application.persistentDataPath/VoiceRecognizer.log
- 숨겨진 프로세스의 로그가 이 파일에 남습니다. 마이크 녹음 파일은 저장하지 않습니다.
- 자동 모드는 창별 임시 로컬 UDP 포트를 사용하고, 세션 토큰으로 해당 인식기의 신호만 받습니다.
- Inspector의 Listen Port=17841은 아래 수동 호환 모드에서만 사용합니다.

기존 수동 방식이 필요한 경우
- Auto Start Recognizer를 끄면 기존 17841 UDP 수신 방식으로 쓸 수 있습니다.
- 그때만 기존 sensevoice_mic_check.py를 --unity-port 17841로 수동 실행합니다.
- 자동 실행과 수동 마이크 프로그램을 동시에 켜지 않습니다.

나중에 인식기 코드를 바꿨을 때 다시 패키징
Tools/Voice 폴더에서:
  .\build_voice_runtime.ps1 -ModelDirectory "실제 모델 폴더 경로"
개발 컴퓨터에는 Python 3.13 x64와 인터넷 연결이 필요합니다.
이 도구는 전용 .venv를 만들고 requirements-build.txt의 의존성을 설치합니다.
모델 폴더 안에는 model.int8.onnx와 tokens.txt가 바로 있어야 합니다.
이미 있는 Python 가상환경을 쓰려면:
  .\build_voice_runtime.ps1 -ModelDirectory "모델 폴더" -PythonExe "가상환경\Scripts\python.exe" -UseExistingEnvironment
runtime/ 및 .build/는 Git에서 제외합니다. 실행 파일/모델은 게임 빌드와 함께 배포합니다.
코드 변경 후에는 음성 인식기 패키징과 Unity 빌드를 모두 갱신해야 합니다.

배포 범위/검사 결과
- PyInstaller onedir 방식. Python 3.13.7 x64 / sherpa-onnx 2.0.4 / sounddevice 0.5.6 / numpy 2.5.5.
- Windows 전용 자동 실행입니다. 다른 OS/Unity IL2CPP는 별도 검증 대상입니다.
- 모델·DLL 로딩, 기존 녹음 파일의 한국어 인식, 로컬 UDP 오류 통지와 프로세스 종료를 검사했습니다.
- 실제 Unity Play/새 PC 마이크에서의 게임 발사는 아직 검사하지 않았습니다.
- 모델과 패키지의 동봉 LICENSE/NOTICE도 함께 유지합니다.

공식 패키징 문서
https://pyinstaller.org/en/stable/usage.html
https://pyinstaller.org/en/stable/operating-mode.html
