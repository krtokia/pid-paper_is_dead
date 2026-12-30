# PID-2350 · Paper Is Dead

> 보안상의 이유로 정상 출력되었습니다.

PID-2350은 Waveshare RP2350-USB-A 보드를 USB 프린터로 사용해 Windows 인쇄 작업을 같은 PC의 PDF로 저장하는 프로젝트입니다. 보드는 PostScript 데이터를 받아 USB 직렬 포트로 돌려보냅니다. PC에서 수신기가 데이터를 변환하고 페이지 수와 파일 구조를 검사합니다.

```text
Windows 앱 → PID-2350 인쇄 대기열 → USB Printer
                                      │ RP2350
로컬 PDF ← qpdf 검사 ← Ghostscript ← 수신기 ← USB CDC
```

**현재 상태** · Windows 11 x64 시제품입니다. 실물 보드에서 12건의 RAW 전송과 세로·가로 문서의 PDF 변환을 확인했습니다. 설치 파일은 [GitHub Releases](https://github.com/krtokia/pid-paper_is_dead/releases/latest)에서 제공합니다. 다른 PC에서의 설치 및 macOS는 아직 검증하지 않았습니다.

## Windows 설치

보드에 GitHub용 설치 드라이브가 있으면 Windows.exe를 열어 다운로드에 동의하세요. 런처가 배포 서명과 설치 파일을 검증한 뒤 다시 실행 여부를 묻습니다. Windows 게시자 인증은 별도입니다. 설치 중 qpdf 공식 GitHub 릴리스에서 검증 도구를 받으므로 인터넷이 필요합니다. 수신기가 준비되면 문서를 하나씩 인쇄하세요.

이전 안내용 펌웨어에서는 [펌웨어 빌드 절차](docs/build.md)를 확인하거나 [설치 파일](https://github.com/krtokia/pid-paper_is_dead/releases/latest/download/PID-2350-Setup.exe)을 직접 받으세요. 직접 받을 때는 릴리스에 표시된 SHA-256과 비교하세요.

## 개발용 CLI로 시작하기

1. [Windows 개발 환경](docs/build.md)에 따라 도구를 준비하고 저장소 루트에서 `mise run check`를 실행합니다. 이 명령은 보드에 쓰지 않습니다.
2. 대상 보드를 BOOTSEL 모드로 연결한 뒤 `build/usb-printer/usb_printer.uf2`를 해당 보드의 부트 드라이브에 복사합니다. 기존 펌웨어를 덮어씁니다.
3. 보드 USB-C 단자와 PC를 데이터 케이블로 연결합니다. Windows에서 보드에 대응하는 USB 프린터 포트에 **MS Publisher Color Printer** 드라이버로 **PID-2350**이라는 로컬 비공유 대기열을 등록합니다. 드라이버 사용 가능 여부와 등록 권한은 PC마다 다릅니다.
4. PowerShell 7에서 `mise run capture`를 실행합니다. **수신 준비 완료**가 표시되면 90초 안에 PID-2350으로 한 문서를 인쇄합니다. 다음 문서는 명령을 다시 실행한 뒤 보냅니다.

저장 위치는 `%LOCALAPPDATA%\PID-2350`입니다. [트레이 앱](windows/app/README.md)을 사용하는 경우 CLI 수신기를 동시에 실행하지 마세요. 프린터 포트와 COM 번호는 PC마다 달라집니다.

## 구성

| 경로 | 역할 |
| --- | --- |
| [firmware](firmware/) | TinyUSB 프린터와 CDC 중계, 선택형 읽기 전용 설치 드라이브 |
| [receiver](receiver/) | Rust 수신기, PowerShell 및 Python 개발용 변환 경로 |
| [windows/app](windows/app/) | 연결 상태를 감시하고 문서를 수신하는 Windows 트레이 앱 |
| [windows/setup](windows/setup/) | 프린터 등록, 설치 패키지, 서명된 배포 정보를 검증하는 런처 |
| [tests](tests/) | 합성 문서, USB 이미지, 다운로드, 실물 인쇄 시험 |

## 사용 범위와 개인정보

- 인쇄 및 저장 권한이 있는 문서에 사용하세요. 인쇄 데이터는 로컬에서 처리됩니다. 선택형 온라인 설치기는 별도로 다운로드 서버에 접속합니다.
- 검증한 형식은 위 드라이버가 생성한 PostScript입니다. 수신 준비 전 인쇄하거나 작업을 겹치면 실패할 수 있습니다. 원본 PDF의 전자서명과 접근성 정보는 보존을 보장하지 않습니다.
- 변환 전 PostScript 머리말의 작성자·제목 등 일부 필드를 제거합니다. 문서 본문, Windows 인쇄 기록, USB 일련번호는 사용자를 식별할 수 있습니다.
- 펌웨어에서 사용하는 USB VID/PID는 예제 값입니다. 하드웨어 배포 전 사용 권한을 확인하세요.

## 라이선스

PID-2350 자체 코드는 [GNU AGPL 버전 3](LICENSE)으로 제공합니다 (`AGPL-3.0-only`). TinyUSB에서 가져온 부분에는 파일별 MIT 고지가 남아 있습니다. 외부 SDK, Ghostscript, qpdf와 기타 의존성은 각자의 라이선스를 따릅니다. [설치 파일 재배포 시 확인할 사항](docs/third-party.md)을 참고하세요.
