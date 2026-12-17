# 라이선스와 크레딧

로비 상단 **라이선스** 버튼에서 소프트웨어·모델·에셋·폰트·개발 도구와 원문을 확인합니다.
버튼을 누르면 서버 접속 패널과 로비 입력을 가리고, Esc 또는 닫기로 돌아옵니다.
원문은 긴 파일의 UI 과부하를 피하도록 페이지 단위로 표시하며 전체 내용 복사와 출처 열기를 지원합니다.

## 단일 자료 원본

- `Assets/Resources/ThirdPartyLicenses/catalog.json`: 인게임 표시 목록.
- `Assets/Resources/ThirdPartyLicenses/Texts/*.txt`: 라이선스·고지 원문.
- `PROVENANCE.json`: 로컬에서 복사한 파일의 경로와 해시.
- `UPSTREAM_SOURCES.json`: 설치본에서 빠진 원문을 확보한 upstream URL 기록.
- AI 생성 UI는 프로젝트 제작 이미지로 기록하며 CC0 다운로드 에셋으로 취급하지 않습니다.

## 빌드

별도 설정이나 씬 컴포넌트 추가 없이 Editor 빌드 훅이 자료 유무를 검사합니다.
Windows/Mac/Linux 플레이어 빌드가 끝나면 실행 파일 옆에 다음을 복사합니다.

```
THIRD_PARTY_NOTICES.txt
Licenses/
  catalog.json
  Texts/
  PROVENANCE.json
  UPSTREAM_SOURCES.json
  SHA256SUMS.txt
```

모델 가중치 폴더에도 SenseVoiceSmall `LICENSE` 전문과 `ATTRIBUTION.txt`를 제공합니다.
음성 프로그램의 일반 마이크 백엔드는 유지하고, 사용하지 않는 `*-asio.dll`은 새 빌드 복사에서 제외합니다.
이미 같은 폴더에 만들어둔 옛 빌드 파일은 자동 삭제하지 않으므로 **배포할 때는 빈 새 폴더로 빌드**하세요.

원문이 없는 목록은 빌드 전 오류로 알려줍니다. 파일이 있다고 모든 라이선스 조건 검토가 자동 완료되는 것은 아닙니다.
에셋이나 의존성을 추가하면 대응 원문과 목록도 함께 갱신해야 합니다.

## 빌드 없이 확인

- `FPS Tools → Licenses → Validate bundled notices`: 목록과 원문 연결 확인.
- `FPS Tools → Licenses → Export notices to folder`: 이미 만든 빌드 폴더 등으로 수동 동봉.
- 게임의 `TeamLobbyScene`에서 라이선스 열기 → 항목 선택 → 페이지/복사/출처/닫기 확인.

## 자료 갱신

기존 자료는 저장소에 있으므로 플레이·빌드 시 Python이나 인터넷이 필요하지 않습니다.
최초 자료 수집을 다시 할 때만, VoiceRuntime을 패키징한 Python 환경에서 다음을 실행합니다.

```
python Tools/Licenses/update_license_catalog.py
```

이 스크립트는 PackageCache와 음성 패키지의 원문을 복사하며, CFFI 바이너리가 수집 환경과 같은지 검사합니다.
수집용 Python 환경과 기본 Python 설치 라이선스는 실행 중인 Python의 경로에서 찾습니다.
버전을 바꾸면 ONNX Runtime·OpenSSL 등의 upstream 원문도 해당 버전으로 갱신하세요.

## 근거의 범위

- BRW: 설치본에 없는 LICENSE를 공식 저장소 MIT 원문으로 보완했습니다.
- Grab3D 마네킹: 프로젝트 폴더와 사이트의 전체 모델 CC0 안내 기준. 개별 원본 다운로드 URL은 팀 기록에 추가 보관하는 것이 좋습니다.
- MediaPipe 손 모델: 동봉 파일 SHA-256을 목록에 기록했습니다. 일반 API 문서와 모델 출처를 구분하여 보관하세요.
- ONNX Runtime: DLL의 파일 버전 1.28.2를 확인하고 해당 태그의 전체 ThirdPartyNotices를 보존했습니다. upstream 전체 고지는 실제 빌드보다 넓은 구성요소를 포함할 수 있습니다.
- 이 목록은 설치된 Unity 패키지와 Mirror 부속 구성요소 고지도 보수적으로 포함합니다. 모든 항목을 직접 구현했다고 발표하지 않습니다.
- FunASR 상업적 이용에 대한 별도 공식 회신은 사용자 보유 자료이며, 이 파일만으로 회신의 진위까지 확인한 것은 아닙니다. 회신/링크를 프로젝트 기록에 보관하세요.
