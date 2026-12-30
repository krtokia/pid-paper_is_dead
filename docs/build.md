# Windows 11 x64 빌드

저장소 루트에서 PowerShell 7.4 이상을 사용합니다. 기본 빌드는 보드에 데이터를 기록하거나 프린터를 설치하지 않습니다.

## 1. 도구 준비

Git, mise, Visual Studio 2022 Build Tools의 MSVC x64 도구와 Windows SDK를 준비합니다. [도구 다운로드 링크와 SHA-256](downloads.md)을 확인하세요. Windows 앱은 .NET Framework 4.8의 64비트 C# 컴파일러를 사용합니다. 설치 패키지까지 만들 경우 Inno Setup 7의 `ISCC.exe`가 PATH에 있어야 합니다.

[프로젝트 설정](../mise.toml)을 읽은 뒤 신뢰할 수 있으면 다음을 실행합니다.

```powershell
mise trust
mise install
git clone --branch 2.3.1 --depth 1 https://github.com/raspberrypi/pico-sdk.git sdk/pico-sdk
git clone --branch 0.22.0 --depth 1 https://github.com/hathach/tinyusb.git sdk/tinyusb
mise exec -- cargo fetch --locked --manifest-path receiver/Cargo.toml
```

시험에 사용한 Pico SDK 커밋은 `079c6f39023649b154152db30f1d781e884879bc`, TinyUSB 커밋은 `f13b33e5fa944b170e356d1d599fbd494aaba7be`입니다. 프린터 클래스 때문에 TinyUSB를 별도 체크아웃합니다. Cargo 검사는 오프라인으로 실행되므로 먼저 의존성을 받습니다.

mise가 설치하지 않는 도구는 [원본 목록](downloads.md)의 파일을 검증하고 압축을 풀어 다음 경로에 맞춥니다. 패키지 빌드에 필요한 라이브러리, 리소스, 문서도 유지합니다.

```text
tools/
  arm/bin/arm-none-eabi-gcc.exe
  pico/pioasm/pioasm.exe
  picotool/picotool/picotool.exe
  gs/bin/gswin64c.exe
  gs/bin/gsdll64.dll
  gs/{Resource,iccprofiles,lib,doc}/
  qpdf/qpdf-12.4.4-msvc64/bin/qpdf.exe
  qpdf/qpdf-12.4.4-msvc64/share/doc/
```

## 2. 기본 검사

```powershell
mise run check
```

[검사 스크립트](../tests/verify.ps1)는 Rust 포맷·Clippy·단위 테스트, 합성 PostScript 변환, PDF 검사, 펌웨어 빌드와 USB 식별자 검사를 수행합니다. 기본 펌웨어는 `build/usb-printer/usb_printer.uf2`입니다. 실제 연결과 인쇄 방법은 [README](../README.md)를 참고하세요.

## 3. 선택형 설치 드라이브

```powershell
./windows/setup/build.ps1
./windows/setup/drive.ps1
```

`build/msc/usb_printer.uf2`는 읽기 전용 FAT12 드라이브를 추가합니다. 기본 시험판의 Windows.exe는 안내만 표시합니다. 기존 Authenticode 검증 시험인 `./tests/bootstrap.ps1`은 원본 배포 파일 `cache/gs10081w64.exe`가 필요합니다. 해당 시험은 서명만 검사하며 공급사 설치 파일을 실행하지 않습니다.

트레이 앱, 수신기와 변환 도구가 포함된 로컬 설치 시험판은 `mise exec -- pwsh -NoProfile -File windows/setup/package.ps1`로 만듭니다. 설치 파일을 재배포하기 전 [제3자 고지와 소스 제공 조건](third-party.md)을 확인하세요.

## 4. GitHub Releases 설치기

`./windows/setup/github-build.ps1`과 `./windows/setup/drive.ps1 -Mode github`를 순서대로 실행하면 `build/msc-github/usb_printer.uf2`가 생성됩니다. [런처](../windows/setup/Bootstrap.cs)의 고정 HTTPS 주소와 [공개키](../windows/setup/manifest.pub)를 확인하세요. 안내용 또는 이전 서버용 보드는 이 이미지를 한 번 기록해야 합니다. 보드의 USB-C 단자로 연결하고 BOOT을 누른 채 RESET을 눌렀다 떼고 BOOT을 놓습니다. 대상 RP2350 부트 드라이브를 확인한 뒤 해당 UF2 하나만 복사하세요.

런처는 다운로드 동의를 받은 뒤 [배포 정보](../windows/setup/GitHubRelease.cs)의 RSA 서명과 유효 기간, 버전 경로, 설치 파일의 길이와 SHA-256을 확인합니다. 검증이 끝나면 실행 여부를 다시 묻습니다. 이 검증은 Windows의 게시자 인증과 별개입니다. [릴리스 빌드와 검증](packaging.md)을 참고하세요.

## 5. 실물 검사

다음 명령은 실제 대기열에 작업을 보냅니다. 트레이 수신기를 먼저 종료하고 PID-2350 대기열과 보드가 맞는지 확인하세요. Windows의 마지막 사용 프린터 설정에 따라 기본 프린터가 바뀔 수 있습니다.

```powershell
mise exec -- pwsh -NoProfile -File tests/roundtrip.ps1
mise exec -- pwsh -NoProfile -File receiver/print.ps1 A
mise exec -- pwsh -NoProfile -File receiver/print.ps1 B
```

첫 명령은 RAW 전송 12건의 길이와 해시를 대조합니다. A와 B는 각각 세로 3쪽과 가로 1쪽 시험 문서입니다.
