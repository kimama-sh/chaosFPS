"""Refresh locally available notices. No network access and no model/runtime changes.

Upstream supplement texts are committed under Assets/Resources/ThirdPartyLicenses/Texts.
Run from any working directory with Python 3. Existing supplement files are preserved.
"""
from pathlib import Path
import hashlib
import json
import re
import sys
import uuid

ROOT = Path(__file__).resolve().parents[2]
DEST = ROOT / 'Assets/Resources/ThirdPartyLicenses'
TEXTS = DEST / 'Texts'
CACHE = ROOT / 'Library/PackageCache'
RUNTIME = ROOT / 'Tools/Voice/runtime/VoiceRuntime'
VENV = Path(sys.prefix) / 'Lib/site-packages'
entries = []
origins = []
TEXTS.mkdir(parents=True, exist_ok=True)


def local_text(name, path):
    path = Path(path)
    if not path.is_file():
        raise FileNotFoundError(path)
    data = path.read_bytes()
    (TEXTS / (name + '.txt')).write_bytes(data)
    origins.append({'text': name, 'origin': str(path.relative_to(ROOT)) if path.is_relative_to(ROOT) else path.name,
                    'sha256': hashlib.sha256(data).hexdigest()})
    return 'Texts/' + name


def packaged_text(name, package, filename):
    paths = sorted(CACHE.glob(package + '@*'))
    if len(paths) != 1:
        raise RuntimeError('Expected exactly one cached version: ' + package)
    source = paths[0] / filename
    if not source.exists() and filename == 'LICENSE':
        source = next(f for f in paths[0].iterdir() if f.is_file() and f.name.lower().startswith('license') and f.suffix != '.meta')
    return local_text(name, source)


def add(title, author, license, source, texts, category='소프트웨어', description=''):
    entries.append(dict(title=title, author=author, license=license, category=category,
                        source=source, description=description, texts=texts))


add('Mirror', 'Mirror Networking contributors; 원문 저작권자 참조', 'MIT',
    'https://github.com/MirrorNetworking/Mirror', [local_text('Mirror', ROOT / 'Assets/Mirror/LICENSE')])
add('KCP Transport / kcp2k', 'kcp2k contributors; 원문 저작권자 참조', 'MIT',
    'https://github.com/MirrorNetworking/kcp2k', [local_text('Kcp2k', ROOT / 'Assets/Mirror/Transports/KCP/kcp2k/LICENSE.txt')])
add('UniVoice 4.12.0 / UniMic 3.4.0', 'Vatsal Ambastha', 'MIT', 'https://github.com/adrenak/univoice',
    [packaged_text('UniVoice', 'com.adrenak.univoice', 'LICENSE'), packaged_text('UniMic', 'com.adrenak.unimic', 'LICENSE')])
add('BRW 1.2.0', 'Vatsal Ambastha', 'MIT', 'https://github.com/adrenak/brw', ['Texts/BRW'],
    description='UniVoice의 바이트 직렬화 의존성. 설치본에 빠진 라이선스는 공식 저장소 원문으로 보완했습니다.')
add('Concentus Unity / Opus', 'Vatsal Ambastha, Logan Stromberg, Xiph.Org 및 원문 저작권자',
    'BSD 계열 / 동봉 LICENSE 참조', 'https://github.com/adrenak/concentus-unity',
    [packaged_text('ConcentusOpus', 'com.adrenak.concentus-unity', 'LICENSE')])
add('MediaPipe Unity Plugin 0.16.3', 'homuler 및 내부 구성요소별 저작권자', 'MIT / 내부 구성요소별 라이선스',
    'https://github.com/homuler/MediaPipeUnityPlugin',
    [packaged_text('MediaPipeUnityPlugin', 'com.github.homuler.mediapipe', 'LICENSE.md'),
     packaged_text('MediaPipeUnityThirdPartyNotices', 'com.github.homuler.mediapipe', 'Third Party Notices.md')],
    description='Abseil, TensorFlow, OpenCV, Protobuf, XNNPACK 등 내부 구성요소의 고지 원문도 함께 제공합니다.')
model = ROOT / 'Assets/StreamingAssets/hand_landmarker.task'
model_hash = hashlib.sha256(model.read_bytes()).hexdigest()
add('MediaPipe / Hand Landmarker', 'Google / MediaPipe contributors', 'Apache-2.0',
    'https://ai.google.dev/edge/mediapipe/solutions/vision/hand_landmarker', ['Texts/MediaPipe'], '손·음성 인식 모델',
    '사용 모델: hand_landmarker.task. Google MediaPipe Hand Landmarker를 활용합니다.\n'
    '동봉 파일 SHA-256: ' + model_hash)
add('MinimapTools', 'Nicholas Maltbie', 'MIT', 'https://github.com/nicholas-maltbie/MinimapTools',
    [packaged_text('MinimapTools', 'com.nickmaltbie.minimaptools', 'LICENSE')])
foot_package = next(CACHE.glob('com.dropecho.footstep@*'))
foot_license = next(f for f in foot_package.iterdir() if f.is_file() and f.name.lower().startswith('license') and f.suffix != '.meta')
add('unity_footstep', 'Benjamin Van Treese', 'MIT', 'https://github.com/dropecho/unity_footstep',
    [local_text('UnityFootstep', foot_license)])
add('LeanTween / easing equations', 'Russell Savage / Dented Pixel; Robert Penner', 'MIT + BSD',
    'https://github.com/dentedpixel/LeanTween', [local_text('LeanTween', ROOT / 'Assets/ThirdParty/LeanTween/License.txt')],
    description='원문 후반 Robert Penner easing equations의 BSD 조건도 포함합니다.')
add('sherpa-onnx 2.0.4', 'sherpa-onnx contributors; 원문 저작권자 참조', 'Apache-2.0',
    'https://github.com/k2-fsa/sherpa-onnx',
    [local_text('SherpaOnnx', RUNTIME / '_internal/sherpa_onnx-2.0.4.dist-info/licenses/LICENSE')])
add('SenseVoiceSmall INT8', 'FunAudioLLM / Alibaba Group; 모델 라이선스 원문 참조', 'FunASR Model License',
    'https://huggingface.co/FunAudioLLM/SenseVoiceSmall', ['Texts/FunASRModel'], '손·음성 인식 모델',
    'SenseVoiceSmall의 sherpa-onnx 변환 모델을 사용합니다. 모델 이름과 원출처를 유지합니다.\n'
    '변환 배포: https://github.com/k2-fsa/sherpa-onnx/releases/tag/asr-models\n'
    '모델 가중치의 라이선스이며, SenseVoice 코드 저장소의 MIT 라이선스와 구분합니다.')
attribution = ('SenseVoiceSmall INT8\nOriginal: FunAudioLLM / SenseVoiceSmall\n'
    'Author / copyright: Alibaba Group; see MODEL LICENSE\n'
    'https://huggingface.co/FunAudioLLM/SenseVoiceSmall\n'
    'Converted distribution: sherpa-onnx asr-models\n'
    'https://github.com/k2-fsa/sherpa-onnx/releases/tag/asr-models\n')
(TEXTS / 'SenseVoiceAttribution.txt').write_text(attribution, encoding='utf-8')
entries[-1]['texts'].append('Texts/SenseVoiceAttribution')
add('python-sounddevice 0.5.6', 'Matthias Geier', 'MIT', 'https://github.com/spatialaudio/python-sounddevice',
    [local_text('Sounddevice', RUNTIME / '_internal/sounddevice-0.5.6.dist-info/licenses/LICENSE')])
add('NumPy 2.5.5 및 포함 라이브러리', 'NumPy Developers; OpenBLAS/LAPACK 및 원문 저작권자',
    'BSD-3-Clause 등 / 원문 참조', 'https://github.com/numpy/numpy',
    [local_text('NumpyAndBundledLibraries', RUNTIME / '_internal/numpy-2.5.5.dist-info/licenses/LICENSE.txt')],
    description='OpenBLAS, LAPACK, GCC runtime exception 등 배포 wheel에 포함된 원문을 함께 제공합니다.')
for i, file in enumerate(sorted((RUNTIME / '_internal/numpy-2.5.5.dist-info/licenses/numpy').rglob('*'))):
    if file.is_file():
        entries[-1]['texts'].append(local_text('NumpyInternal' + str(i), file))
add('ONNX Runtime 1.28.2', 'Microsoft Corporation 및 부속 구성요소 저작권자', 'MIT / Third Party Notices 참조',
    'https://github.com/microsoft/onnxruntime/tree/v1.28.2', ['Texts/ONNXRuntime', 'Texts/ONNXRuntimeNotices'],
    description='음성 실행 폴더의 onnxruntime.dll 파일 버전 1.28.2 기준. upstream의 전체 부속 고지는 일부 미사용 구성요소도 포함할 수 있습니다.')
add('Python 3.13', 'Python Software Foundation 및 원문 저작권자', 'PSF License 및 부속 라이선스',
    'https://www.python.org/', [local_text('Python', Path(sys.base_prefix) / 'LICENSE.txt')])
add('OpenSSL 3.0.16', 'The OpenSSL Project Authors', 'Apache-2.0',
    'https://github.com/openssl/openssl/tree/openssl-3.0.16', ['Texts/OpenSSL'])
add('PortAudio', 'Ross Bencina, Phil Burk 및 PortAudio contributors', 'PortAudio license (MIT 계열)',
    'https://www.portaudio.com/', ['Texts/PortAudio'],
    description='sounddevice의 기본 마이크 입력 백엔드. 배포 빌드에서는 사용하지 않는 ASIO 변형 DLL을 동봉하지 않습니다.')
for title, folder, filename, license, author, url, binary in [
    ('CFFI 2.1.1 / libffi', 'cffi-2.1.1.dist-info', 'licenses/LICENSE', 'MIT-0 / libffi 조건은 Python 원문 참조', 'Armin Rigo, Maciej Fijalkowski 및 CFFI contributors', 'https://github.com/python-cffi/cffi', '_cffi_backend.cp313-win_amd64.pyd'),
    ('charset-normalizer 3.5.3', 'charset_normalizer-3.5.3.dist-info', 'licenses/LICENSE', 'MIT', 'Ahmed TAHRI 및 기여자', 'https://github.com/jawah/charset_normalizer', None),
]:
    if binary:
        original = VENV / binary
        packaged = RUNTIME / '_internal' / binary
        if original.read_bytes() != packaged.read_bytes():
            raise RuntimeError('Source environment and runtime binary differ: ' + binary)
    add(title, author, license, url, [local_text(re.sub('[^A-Za-z0-9]', '', title), VENV / folder / filename)])
for package in sorted(CACHE.glob('com.unity.*')):
    if not any(package.name.startswith(name + '@') for name in [
        'com.unity.animation.rigging', 'com.unity.burst', 'com.unity.mathematics', 'com.unity.inputsystem',
        'com.unity.nuget.newtonsoft-json', 'com.unity.textmeshpro', 'com.unity.ugui', 'com.unity.timeline', 'com.unity.visualscripting']):
        continue
    texts = []
    for f in sorted(package.iterdir()):
        if f.is_file() and f.suffix != '.meta' and any(key in f.name.lower() for key in ['license', 'notice']):
            texts.append(local_text(re.sub('[^A-Za-z0-9]', '', package.name + '-' + f.stem), f))
    if texts:
        add(package.name, 'Unity Technologies 및 부속 구성요소별 저작권자', '동봉 패키지 LICENSE / Third Party Notices 참조',
            'https://docs.unity3d.com/Packages/' + package.name.split('@')[0] + '/manual/index.html', texts,
            description='설치된 Unity 구성요소의 고지입니다. MIT라고 일괄 표기하지 않으며, 부속 구성요소는 별도 원문을 따릅니다.')
extra_texts = []
for i, file in enumerate(sorted((RUNTIME / '_internal/setuptools').rglob('*'))):
    if file.is_file() and any(word in file.name.lower() for word in ['license', 'notice', 'copying']):
        extra_texts.append(local_text('PackagedPythonNotice' + str(i), file))
if extra_texts:
    add('음성 실행 파일의 추가 Python 구성요소', '각 원문 저작권자 참조', '동봉 원문 참조',
        'https://github.com/pypa/setuptools', extra_texts,
        description='패키징 과정에서 함께 포함된 importlib_metadata 등 구성요소의 고지를 보존합니다.')
for name, source in [('BouncyCastle', 'Assets/Mirror/Transports/Encryption/Plugins/BouncyCastle/LICENSE.md'),
                     ('Mono.Cecil', 'Assets/Mirror/Plugins/Mono.Cecil/License.txt')]:
    add(name + ' (Mirror 포함 구성요소)', '동봉 원문 저작권자 참조', '동봉 원문 참조',
        'https://github.com/MirrorNetworking/Mirror', [local_text(name.replace('.', ''), ROOT / source)],
        description='최종 빌드의 사용 여부와 별개로, 저장소에 함께 제공되는 구성요소 고지를 보존합니다.')

assets = [
    ('Animated Guns / Shotgun', 'Quaternius', 'https://quaternius.com/packs/animatedguns.html'),
    ('Grenade', 'Quaternius', 'https://poly.pizza/m/xnuUzBTsUg'),
    ('Rock / 진흙공 모델', 'Quaternius', 'https://poly.pizza/m/6cytS1cPiL'),
    ('Smoke Grenade West / 최루탄 모델', 'Pichuliru', 'https://poly.pizza/m/GbhfKcTiF9'),
    ('Scope', 'Quaternius', 'https://poly.pizza/m/Y9DSevnvGq'),
    ('Smoke Particles', 'Kenney', 'https://kenney.nl/assets/smoke-particles'),
    ('Modular Sci-Fi Megakit / Standard', 'Quaternius', 'https://quaternius.com/packs/modularscifimegakit.html'),
    ('Universal Animation Library / Standard', 'Quaternius', 'https://quaternius.com/packs/universalanimationlibrary.html'),
    ('Stylized Mannequin Rigged', 'Grab3D', 'https://grab3d.com/license/'),
]
for title, author, url in assets:
    desc = '원본 모델·텍스처·애니메이션을 게임에 맞게 배치·연결하거나 조정하여 사용했습니다. CC0 출처를 자발적으로 표시합니다.'
    if title == 'Stylized Mannequin Rigged':
        desc += ' 제공처는 프로젝트의 Grab3D 폴더를 기준으로 기록했으며 사이트의 모든 모델 CC0 안내를 보존합니다.'
    add(title, author, 'CC0-1.0', url, ['Texts/CC0'], '모델·애니메이션·파티클', desc)
add('Barlow Condensed Bold', 'Copyright 2017 The Barlow Project Authors', 'SIL Open Font License 1.1',
    'https://github.com/jpt/barlow', [local_text('BarlowCondensedOFL', ROOT / 'Assets/Resources/BodyHud/BarlowCondensed-OFL.txt')], '폰트')
add('IBM Plex Sans KR Medium', 'Copyright 2017 IBM Corp.; Reserved Font Name: Plex', 'SIL Open Font License 1.1',
    'https://github.com/IBM/plex', [local_text('IBMPlexSansKROFL', ROOT / 'Assets/Resources/BodyHud/IBMPlexSansKR-OFL.txt')], '폰트')
add('ParrelSync 1.5.3', 'VeriorPies 및 ParrelSync contributors', 'MIT', 'https://github.com/VeriorPies/ParrelSync',
    ['Texts/ParrelSync'], '개발·배포 도구', '개발 중 여러 에디터를 동시에 실행하기 위해 사용한 도구입니다.')
pyi = VENV / 'PyInstaller/COPYING.txt'
if not pyi.exists():
    pyi = VENV / 'pyinstaller-6.22.3.dist-info/licenses/COPYING.txt'
add('PyInstaller 6.22.3', 'PyInstaller Development Team', 'GPL-2.0-or-later WITH Bootloader-exception / 일부 Apache-2.0',
    'https://pyinstaller.org/en/stable/license.html', [local_text('PyInstaller', pyi)], '개발·배포 도구',
    '음성 프로그램 패키징에 사용했습니다. 배포 예외는 동봉 원문을 따르며, 다른 의존성의 조건은 별도로 적용됩니다.')
art_text = ('UI 아트워크: 프로젝트 팀 제작 (생성형 AI 활용)\n'
            '로비 배경, HUD 및 아이콘 이미지는 사용자 확인에 따라 AI 생성 이미지로 기록합니다.\n'
            '외부 CC0 에셋이나 타인의 라이선스로 표기하지 않습니다.\n')
(TEXTS / 'UIArtwork.txt').write_text(art_text, encoding='utf-8')
add('로비 · HUD · 아이콘 이미지', '프로젝트 팀 제작 (생성형 AI 활용)', '프로젝트 제작 이미지 / 외부 에셋 라이선스 아님', '',
    ['Texts/UIArtwork'], 'UI 아트워크')

for entry in entries:
    for text in entry['texts']:
        if not (DEST / (text + '.txt')).is_file():
            raise FileNotFoundError(text)
(DEST / 'catalog.json').write_text(json.dumps({'version': '2026-12-17', 'entries': entries}, ensure_ascii=False, indent=2), encoding='utf-8')
(DEST / 'PROVENANCE.json').write_text(json.dumps(origins, ensure_ascii=False, indent=2), encoding='utf-8')

# Preserve the actual model license in the voice folder as well as in the in-game catalog.
(RUNTIME / 'model/LICENSE').write_bytes((TEXTS / 'FunASRModel.txt').read_bytes())
(RUNTIME / 'model/ATTRIBUTION.txt').write_text(attribution, encoding='utf-8')

# Stable once created; do not change GUIDs when refreshing the catalog.
for path in [DEST, TEXTS, *DEST.rglob('*')]:
    if path.name.endswith('.meta'):
        continue
    meta = Path(str(path) + '.meta')
    if meta.exists():
        continue
    guid = uuid.uuid4().hex
    if path.is_dir():
        content = f'fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n'
    else:
        content = f'fileFormatVersion: 2\nguid: {guid}\nTextScriptImporter:\n  externalObjects: {{}}\n'
    meta.write_text(content, encoding='utf-8')
print(json.dumps({'entries': len(entries), 'texts': len(list(TEXTS.glob('*.txt')))}, ensure_ascii=False))
