# WinCap

Windows용 가벼운 화면 캡처·녹화 도구입니다. 영역, 창, 전체 화면을 이미지로 캡처하거나 MP4 동영상으로 녹화합니다. 캡처한 이미지는 파일로 저장하고, 클립보드 복사와 편집기 열기까지 한 번에 처리합니다. 전역 단축키로 마지막 캡처 영역을 바로 다시 찍을 수 있어서, 같은 화면을 여러 번 캡처하는 작업(문서 작성, 버그 재현 기록 등)에 특히 편합니다.

![WinCap 메인 창](docs/main-window.png)

## 주요 기능

- **세 가지 캡처 방식:** 영역(Region), 창(Window), 전체 화면(Fullscreen)
- **동영상 녹화:** 고른 영역을 MP4(H.264, HEVC, AV1 / 30, 60fps)로 녹화. GPU에서 캡처와 인코딩을 처리해 CPU 부담이 적음. 마이크와 시스템 소리를 각각 켜고 끌 수 있고, 마우스 커서 포함 여부도 선택
- **정밀한 영역 선택:** 돋보기, 픽셀 좌표와 색상 표시, 화살표 키로 1px 조정, `Shift`로 느린 마우스
- **그림자 여백 자동 제거:** WPF, Electron 같은 창의 투명한 그림자 여백을 빼고 창 내용만 캡처
- **고해상도 모니터 보정:** 125%, 175% 같은 배율의 모니터에서 캡처해도 100% 크기로 저장 (선택)
- **캡처 후 자동 처리:** 파일 저장, 클립보드 복사, 외부 편집기로 열기
- **테두리 효과:** 캡처 이미지에 원하는 색과 두께의 테두리 추가
- **지연 캡처:** 1~60초 카운트다운 뒤 캡처. 메뉴나 툴팁처럼 마우스를 대고 있어야 보이는 화면을 찍을 때 유용
- **전역 단축키:** 다른 프로그램을 쓰는 중에도 단축키 한 번으로 마지막 캡처 영역을 다시 캡처
- **다크 테마 UI**, 모니터별 DPI 대응(PerMonitorV2)

## 사용법

### 1. 캡처 방식 고르기 (CAPTURE AREA)

| 방식 | 동작 |
|---|---|
| **Region** | 화면이 멈춘 상태로 어둡게 바뀌고, 마우스로 드래그해서 영역을 고릅니다. |
| **Window** | 마우스를 올린 창이 강조되고, 클릭하면 그 창을 캡처합니다. |
| **Fullscreen** | 모든 모니터를 합친 전체 화면을 바로 캡처합니다. |
| **Monitor** | 아래에 나타나는 모니터 번호(1, 2, 3, ...) 중 체크한 모니터만 바로 캡처합니다. |

**Monitor 방식:** Monitor를 누르거나 번호 위에 마우스를 올리면 각 모니터 왼쪽 아래에 번호가 4초 동안 크게 표시됩니다. 체크한 모니터의 번호는 연두색입니다. 여러 개를 체크하면 실제 배치대로 한 이미지에 담고, 그 사이에 있지만 체크하지 않은 모니터는 검게 칠합니다. 체크한 모니터는 기억됩니다.

**Trim transparent window margins** (Window 방식, 기본 켜짐): 사용자 정의 타이틀바를 쓰는 앱 중에는 창 둘레에 보이지 않는 그림자 여백이 있는 경우가 있습니다. 이 옵션을 켜 두면 그 여백을 빼고 실제 창 내용만 캡처합니다.

### 2. Capture 버튼 누르기

WinCap 창은 캡처하는 동안 잠시 숨겨지므로 결과물에 찍히지 않습니다.

### Region 선택 조작법

| 조작 | 동작 |
|---|---|
| 마우스 드래그 | 영역 선택 후 캡처 |
| `Space` → 마우스 이동 → `Space` / 클릭 / `Enter` | 버튼을 누르고 있지 않아도 되는 선택 방식 |
| `Shift` 누른 채 마우스 이동 | 커서가 1/4 속도로 움직여 정밀하게 위치 지정 |
| 화살표 키 | 커서를 1px씩 이동 (`Space` 전에는 시작점, 이후에는 끝 모서리 조정) |
| `Esc` 또는 마우스 오른쪽 클릭 | 취소 (Window 방식에서도 같음) |

영역을 고르는 동안 주 모니터 왼쪽 위에 **돋보기**가 나타납니다. 커서 주변 40×40px을 5배로 확대해 보여 주고, 좌표와 픽셀 색상(선택 중에는 영역 크기)을 함께 표시합니다. 커서가 돋보기에 가까워지면 돋보기는 오른쪽 위로 비켜납니다.

### 캡처 옵션 (OPTIONS)

| 옵션 | 설명 | 기본값 |
|---|---|---|
| **Preview in editor** | 저장한 파일을 외부 편집기로 엽니다. | 켜짐 (그림판) |
| **Copy [image / file path] to clipboard** | 캡처 후 클립보드에 복사합니다. 콤보박스에서 **image**(캡처 이미지)나 **file path**(저장된 파일의 전체 경로)를 고르며, 선택은 기억됩니다. | 켜짐, image |
| **Capture cursor** | 마우스 커서를 이미지에 포함합니다. | 꺼짐 |
| **Time delay** | 지정한 초만큼 기다린 뒤 캡처합니다. 연필 버튼으로 시간을 바꿉니다. 기다리는 동안 화면 왼쪽 위에 카운트다운이 표시되고, `Esc`를 누르면 취소됩니다. | 꺼짐 (3초) |
| **Effect** | `Border`를 고르면 테두리를 넣습니다. 옆의 톱니바퀴로 색과 두께(1~50px)를 정합니다. | Border, #404040, 2px |

↺ 버튼을 누르면 위 옵션이 모두 기본값으로 돌아갑니다.

### 동영상 녹화 (Video 탭)

타이틀바에서 **Video**를 고르면 Capture 버튼이 **Record**로 바뀌고, 옵션이 녹화용으로 바뀝니다.

| 옵션 | 설명 | 기본값 |
|---|---|---|
| **Capture cursor** | 마우스 커서를 영상에 포함합니다. | 켜짐 |
| **Record microphone** | 기본 마이크 소리를 녹음합니다. | 꺼짐 |
| **Record system audio** | 컴퓨터에서 재생되는 소리(기본 출력 장치)를 녹음합니다. | 켜짐 |
| **30 fps / 60 fps** | 초당 프레임 수를 고릅니다. | 60 fps |
| **High quality / Standard / Small file** | 화질과 파일 크기를 고릅니다. High quality에 비해 Standard는 약 40%, Small file은 약 25% 크기입니다. | Standard |
| **H.264 / HEVC / AV1** | 영상 코덱을 고릅니다. 같은 설정에서 HEVC는 약 25%, AV1은 약 35% 더 작습니다. H.264는 거의 모든 기기에서 재생되고, HEVC와 AV1은 비교적 새 PC나 플레이어가 필요합니다. | H.264 |
| **Auto stop** | 녹화 영역의 화면이 지정한 시간 동안 바뀌지 않으면 녹화를 자동으로 끝냅니다. 연필 버튼으로 시간(1~600초)을 바꿉니다. | 켜짐 (1초) |
| **Time delay** | 영역을 고른 뒤, 지정한 초만큼 카운트다운하고 녹화를 시작합니다. | 꺼짐 (3초) |

1. **Record**를 누르고 영역이나 창을 고릅니다. Fullscreen은 마우스가 있는 모니터 전체를, Monitor는 체크한 모니터를 녹화합니다.
2. 녹화 중에는 녹화 영역 바깥에 빨간 테두리가, 그 위쪽에 경과 시간, 마이크(**Mic**)와 시스템 소리(**System**)의 녹음 상태, 사용 중인 영상 설정(예: `60 fps, Small file, AV1`), **Auto stop** 체크 박스, **Stop** 버튼이 있는 작은 막대가 나타납니다. 둘 다 영상에는 찍히지 않습니다. 막대는 드래그해서 옮길 수 있습니다.
3. **Stop**을 누르거나 버튼에 함께 표시되는 전역 단축키(예: `Ctrl+Shift+Alt+R`)를 누르면 녹화가 끝나고 `Capture_yyyyMMdd_HHmmss_fff.mp4`로 저장됩니다.

- 막대의 경과 시간 옆에는 Settings에서 정한 최대 녹화 시간이 나옵니다(예: `00:12 / 10:00`). 그 시간이 되면 녹화가 끝나고 상태바에 표시됩니다.
- 막대의 영상 설정은 실제로 쓰고 있는 값입니다. GDI 방식이나 H.264로 자동 전환되면 바뀐 값이 나옵니다.
- 막대의 **Mic**와 **System**은 녹음 상태를 색으로 보여 줍니다.
  - 연두색: 녹음 중. 옆의 막대그래프가 실제로 녹음되는 소리 크기에 따라 움직입니다.
  - 회색: 옵션에서 꺼서 녹음하지 않음
  - 주황색: 켰지만 녹음하지 못함(장치 없음, 접근 차단, 녹화 중 연결 끊김)
- 마이크와 시스템 소리를 모두 켜면 하나의 오디오 트랙(AAC 48kHz 스테레오)으로 섞어서 저장합니다.
- 마이크가 없거나 Windows 개인정보 설정에서 마이크 접근이 막혀 있으면, 소리 없이(또는 시스템 소리만) 녹화하고 상태바에 이유를 표시합니다.
- 화면은 Windows.Graphics.Capture로 캡처하고, GPU 메모리에 둔 채 하드웨어 인코더로 넘깁니다. 다음 경우에는 GDI 방식(최대 30fps)으로 자동 전환하고 상태바에 이유를 표시합니다.
  - 영역이 여러 모니터에 걸쳐 있을 때
  - GPU 캡처나 인코더를 쓸 수 없을 때
  - 앞선 GPU 녹화가 도중에 실패했을 때(WinCap을 다시 시작할 때까지)
- 이 PC에 고른 코덱의 인코더가 없거나 녹화 도중 실패한 적이 있으면 H.264로 녹화하고 상태바에 표시합니다. HEVC와 AV1 인코더는 보통 그래픽 드라이버에 들어 있습니다.
- 4096×2304보다 큰 영역은 H.264 인코더 한계 때문에 비율을 유지한 채 줄여서 녹화합니다.
- **Auto stop**은 영역 안에서 화면이 처음 바뀐 뒤부터 시간을 셉니다. 그래서 녹화를 시작하고 나서 재생 버튼을 누를 여유가 있습니다.
  - 녹화 중에도 막대의 체크 박스로 켜고 끌 수 있고, 선택은 기억됩니다. 녹화 중에 켜면 그때부터 바로 셉니다.
  - 영상에 커서를 포함하면 영역 안의 커서 움직임도 화면 변화로 봅니다. 소리는 판단에 쓰지 않습니다.
  - 정지 화면이 이어지는 발표 같은 내용을 녹화할 때는 시간을 늘리거나 끄세요.
- Video 탭에서 단축키를 누르면 마지막 영역을 바로 녹화하고, 녹화 중에 다시 누르면 멈춥니다.

### 전역 단축키

Capture 버튼 아래의 **Add Hotkey**를 눌러 단축키를 정합니다(처음에는 `Ctrl+Shift+Alt+R`을 제안합니다).

- 단축키를 누르면 **마지막으로 캡처한 영역을 같은 위치에서 다시 캡처**합니다. 영역을 다시 고를 필요가 없습니다.
- 아직 캡처한 적이 없으면 현재 설정대로 일반 캡처를 시작합니다.
- 다른 프로그램이 이미 쓰고 있는 조합이면 등록되지 않고, 버튼에 `(in use)`로 표시됩니다.

### 저장되는 파일

- 파일 이름: `Capture_yyyyMMdd_HHmmss_fff.png` (예: `Capture_20261128_143015_120.png`)
- 기본 저장 폴더: `사진\WinCap`
- 형식: PNG, JPG(품질 95), BMP 중 선택
- 하단 상태바에 저장 결과(크기, 경로)가 표시됩니다. 오른쪽 **Open Folder** 버튼으로 저장 폴더를 열 수 있고, 마지막 캡처 파일이 선택된 상태로 열립니다. 시작 메뉴에 **TinyExplorer**가 등록돼 있으면 탐색기 대신 `texp <폴더>`로 엽니다(`texp`가 PATH에 없으면 TinyExplorer 바로 가기의 실행 파일을 `--add <폴더>`로 실행).
- 캡처한 뒤 상태바를 더블클릭하면 마지막 캡처를 클립보드에 복사합니다. 옵션의 **Copy [image / file path] to clipboard**에서 고른 대로 이미지나 파일 경로를 복사하고, 동영상은 항상 파일 경로를 복사합니다. 아직 캡처하지 않았을 때는 저장 폴더를 엽니다.
- Capture 버튼 아래의 **Open in viewer** 버튼은 캡처(또는 녹화)가 끝나면 활성화되고, 마지막 파일을 뷰어로 엽니다. 시작 메뉴에 **MyPlayer**가 등록돼 있으면 MyPlayer로 열고, 없으면 이미지는 그림판(MS Paint)으로, 동영상은 Windows 기본 앱으로 엽니다.

**100% 크기로 저장 (기본 켜짐):** 배율이 175%인 모니터에서 175px로 보이는 영역은 100% 크기인 100px로 줄여 저장합니다. 어느 모니터에서 캡처하든 문서에 넣었을 때 크기가 일정합니다. 클립보드에는 화면에 보이는 원래 해상도 그대로 복사됩니다.

## 설정과 메뉴

타이틀바 오른쪽의 **톱니바퀴**는 Settings 창을 엽니다.

| 설정 | 설명 |
|---|---|
| Save folder | 캡처 파일을 저장할 폴더 |
| Image format | PNG / JPG / BMP |
| Save at 100% scale | 위의 "100% 크기로 저장" |
| Editor program | Preview in editor에서 쓸 프로그램 (기본 `mspaint.exe`) |
| Start WinCap when Windows starts | Windows 로그인 시 자동 실행 |
| Stop video recording after N minutes | 동영상 녹화를 지정한 시간(1~1440분)이 되면 자동으로 끝냄. 녹화 막대에 `00:12 / 10:00`처럼 함께 표시 (기본 켜짐, 10분) |

**⋯ 메뉴**에는 다음 항목이 있습니다.

- Capture, Open Capture Folder
- Copy Last Capture: 마지막 캡처를 클립보드에 다시 복사(상태바 더블클릭과 같음)
- Open Last Capture in Editor
- Hotkey..., Settings...
- 보기 > 테마 > Light / Dark / 기본: WinCap 창의 색 테마. "기본"(기본값)은 DeskInfo의 "다크 테마" 설정을 따릅니다. 실행할 때 DeskInfo에 현재 테마를 묻고(`sysnet.DeskInfo.GetCurrentTheme` 브로드캐스트), DeskInfo에서 설정을 바꾸면 바로 따라 바뀝니다. DeskInfo가 없으면 마지막으로 받은 테마(처음에는 Dark)를 씁니다. 영역 선택, 카운트다운, 모니터 번호처럼 화면 위에 그리는 창은 테마와 상관없이 어둡게 표시됩니다.
- Always on Top: WinCap 창을 항상 위에 표시
- About WinCap
- Check for Updates...: GitHub의 최신 릴리스를 확인하고 내려받아 설치 (아래 "업데이트" 참고)
- Exit

모든 설정은 `%APPDATA%\WinCap\settings.json`에 자동 저장되고, 다음 실행 때 그대로 복원됩니다.

### DeskInfo 연동

WinCap은 실행할 때 DeskInfo에 현재 테마를 묻습니다(`sysnet.DeskInfo.GetCurrentTheme` 브로드캐스트). DeskInfo의 답(`sysnet.DeskInfo.SetCurrentTheme`)의 lParam에 담긴 DeskInfo 창 핸들로 `WM_COPYDATA`(`CMD_ADD_PROGRAM`, `{"name":"WinCap","pid":PID}`)를 보내 DeskInfo의 Programs에 WinCap을 등록하고, 끝날 때 `CMD_DEL_PROGRAM`(`{"pid":PID}`)으로 지웁니다. DeskInfo가 실행 중이 아니면 아무것도 하지 않습니다. WinCap보다 나중에 실행된 DeskInfo에는 DeskInfo가 테마 변경을 알릴 때 등록됩니다.

## 업데이트

⋯ 메뉴 › **Check for Updates...** 를 누르면 [GitHub Releases](https://github.com/stjeong/WinCap/releases)의 최신 버전을 확인합니다. 새 버전이 있으면 릴리스 노트를 보여 주고, **Download and Install**을 누르면 설치 방식에 맞게 업데이트합니다.

| 설치 방식 | 업데이트 동작 |
|---|---|
| zip (포터블) | 새 zip을 내려받아 실행 중인 `WinCap.exe`를 교체한 뒤 WinCap을 다시 시작합니다. 이전 exe는 `WinCap.exe.old`로 잠시 남았다가 다음 실행 때 지워집니다. exe가 쓰기 권한이 없는 폴더(예: Program Files)에 있으면 교체할 수 없으므로, 내려받은 파일 위치를 알려 줍니다. |
| MSIX | 새 `.msix`를 내려받아 Windows 앱 설치 관리자로 열고 WinCap을 종료합니다. 릴리스가 자체 서명 인증서로 서명되어 있고 그 인증서를 아직 신뢰하지 않았다면, 인증서를 이 PC의 Trusted People 저장소에 추가할지 묻습니다 (관리자 권한 필요). |
| 개발 빌드 (Visual Studio 등에서 실행) | 스스로 업데이트하지 않고 릴리스 페이지만 엽니다. |

내려받은 파일은 `%TEMP%\WinCap-update\<태그>\`에 저장됩니다.

## 요구 사항

- Windows 11 이상, x64
- 실행: .NET 9 Desktop Runtime
- 빌드: .NET 9 SDK (Visual Studio 2022 17.12 이상)

## 빌드와 실행

**Visual Studio:** `WinCap.sln`을 열고 `Debug | x64`로 F5

**명령줄:**

```
dotnet build WinCap.sln -c Release -p:Platform=x64
```

결과물은 `src\WinCap\bin\x64\Release\net9.0-windows10.0.26100.0\WinCap.exe`입니다. 전역 단축키는 한 프로그램만 등록할 수 있으므로 WinCap은 한 번에 하나만 실행됩니다.

## 배포 파일 만들기 (zip, MSIX)

`packaging/package.ps1`이 배포 파일을 만듭니다. .NET을 설치하지 않은 PC에서도 실행되도록 self-contained 단일 exe로 빌드합니다.

| 파일 | 설명 |
|---|---|
| `WinCap-<버전>-win-x64.zip` | 압축을 풀고 `WinCap.exe`를 바로 실행하는 포터블 버전 |
| `WinCap-<버전>-x64.msix` | 설치 패키지 (Windows 11, x64) |
| `WinCap-<버전>-selfsigned.cer` | 서명 인증서를 주지 않았을 때만 생성. MSIX를 설치하기 전에 신뢰해야 하는 자체 서명 인증서 |

**로컬에서:** .NET 9 SDK와 Windows SDK(`makeappx`, `makepri`, `signtool`)가 필요합니다. 결과는 `artifacts\`에 생깁니다.

```
pwsh packaging/package.ps1 -Version 1.0.0
pwsh packaging/package.ps1 -Version 1.0.0 -CertificatePath my.pfx -CertificatePassword ****
```

**GitHub Actions (`.github/workflows/release.yml`):**

- `v1.2.3` 형식의 태그를 push하면 빌드한 뒤 GitHub Release를 만들고 파일을 첨부합니다.

  ```
  git tag v1.0.0
  git push origin v1.0.0
  ```

- Actions 탭에서 **Release › Run workflow**로 수동 실행하면 Release는 만들지 않고, 빌드 결과를 워크플로 아티팩트로만 올립니다. 버전을 비우면 `WinCap.csproj`의 `<Version>`을 씁니다.
- 저장소 Secrets에 `MSIX_CERTIFICATE`(PFX 파일을 base64로 인코딩한 값)와 `MSIX_CERTIFICATE_PASSWORD`를 넣으면 그 인증서로 서명합니다. 이때 MSIX의 Publisher는 인증서 subject를 따릅니다. Secrets가 없으면 빌드할 때마다 자체 서명 인증서를 새로 만들고, 릴리스 노트에 인증서 설치 방법을 넣습니다.

  ```
  [Convert]::ToBase64String([IO.File]::ReadAllBytes('my.pfx')) | Set-Clipboard
  ```

## 알려진 제한

- 여러 모니터에 걸친 영역은 30fps까지만 녹화합니다.
- 마이크와 소리 출력은 Windows 기본 장치를 사용합니다(장치 선택 없음).
- 녹화 중 일시정지는 지원하지 않습니다.
- 캡처 후 편집 기능은 없으며, 외부 편집기(기본: 그림판)를 사용합니다.
- MSIX로 설치한 경우 Settings의 **Start WinCap when Windows starts**가 동작하지 않습니다. MSIX 앱은 레지스트리 쓰기가 앱 전용 공간으로 격리되기 때문입니다. 자동 실행이 필요하면 zip 버전을 쓰세요.

## 프로젝트 구조

```
WinCap.sln
global.json                  .NET SDK 버전 고정 (9.0)
docs/                        README용 스크린샷
packaging/                   배포 파일 생성 스크립트(package.ps1), MSIX 매니페스트 템플릿
.github/workflows/           release.yml: 태그 push 시 zip·MSIX 빌드와 GitHub Release
src/WinCap/
  Program.cs                 진입점 (단일 인스턴스, PerMonitorV2, 다크 모드)
  MainForm(.Designer).cs     메인 UI와 캡처 흐름
  Capture/                   화면 캡처, 영역·창 선택 오버레이, 돋보기, 카운트다운,
                             테두리 효과, 창 열거, 투명 여백 제거
  Controls/                  Theme(색상), SegmentedControl, AccentButton, ToggleSwitch,
                             다크 메뉴 렌더러
  Dialogs/                   Settings, Border, Time Delay, Hotkey, Update 대화상자
  Hotkeys/                   단축키 입력과 표시
  Recording/                 동영상 녹화: 프레임 캡처(GPU: Windows.Graphics.Capture + Direct3D 11,
                             대체: GDI), Media Foundation(MP4) 인코딩, 오디오 믹싱(NAudio),
                             녹화 툴바와 영역 테두리
  Native/                    Win32 P/Invoke, 시작 메뉴 프로그램(TinyExplorer, MyPlayer) 연동
  Settings/                  AppSettings(JSON 저장), 시작 프로그램 등록
  Updates/                   GitHub Releases 확인·다운로드, 포터블/MSIX 업데이트 설치
```
