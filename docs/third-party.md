# Windows 배포본의 소스와 제3자 고지

설치 폴더의 `licenses/Sources.txt`에서 해당 버전의 소스 주소와 해시를 확인할 수 있습니다.

| 구성 요소 | 소스와 고지 |
| --- | --- |
| PID-2350 | [프로젝트 태그 목록](https://github.com/krtokia/pid-paper_is_dead/tags)에서 설치 버전과 같은 `v버전`을 선택합니다. 프로젝트 라이선스는 AGPL-3.0-only입니다. |
| Ghostscript 10.08.1 | Artifex Software, Inc.의 [Windows x64 배포본](https://github.com/ArtifexSoftware/ghostpdl-downloads/releases/tag/gs10081)과 [대응 소스](https://github.com/ArtifexSoftware/ghostpdl-downloads/releases/download/gs10081/ghostscript-10.08.1.tar.xz)입니다. AGPL-3.0-or-later와 리소스별 조건은 `Ghostscript-AGPL.txt`, `Ghostscript-LICENSE.txt`에서 확인합니다. |
| serialport 4.10.1 | serialport-rs 기여자들의 [원본 소스 패키지](https://static.crates.io/crates/serialport/serialport-4.10.1.crate)와 [MPL 2.0 전문](https://www.mozilla.org/MPL/2.0/)입니다. Rust 의존성 버전과 체크섬은 `receiver/Cargo.lock`에 있습니다. |
| qpdf 12.4.4 | 설치 중 [공식 릴리스](https://github.com/qpdf/qpdf/releases/tag/v12.4.4)에서 MSVC x64 ZIP을 직접 내려받아 고정된 SHA-256과 대조합니다. 인터넷 연결이 필요합니다. 설치 패키지에는 qpdf ZIP과 Microsoft 런타임 DLL을 넣지 않습니다. |

Ghostscript에서 사용하는 파일은 `gswin64c.exe`, `gsdll64.dll`, `lib`, `Resource`, `iccprofiles`입니다. 글꼴 삽입 예외와 Adobe CMap 조건은 별도로 확인하세요. Identity-UTF16-H에는 Ghostscript 조건이 적용됩니다. Droid Sans Fallback의 고지는 `Ghostscript-DroidSansFallback.NOTICE.txt`에 있습니다. 선택적 라이브러리의 고지도 포함하므로 고지 목록만으로 실행 파일에 연결된 기능을 판단할 수 없습니다.

## 고지 파일 재생성

Windows의 PowerShell 7에서 저장소 루트를 기준으로 실행합니다. 공식 `gs10081w64.exe`의 설치 파일 트리를 `tools/gs`에, qpdf 공식 ZIP을 `tools/qpdf/qpdf-12.4.4-msvc64`에 준비합니다. Windows용 tar.exe와 Cargo가 필요합니다. 예시 버전은 실제 태그에서 v를 뺀 값으로 바꿉니다.

```powershell
cargo fetch --locked --manifest-path receiver/Cargo.toml --target x86_64-pc-windows-msvc
$dir = New-Item -ItemType Directory -Path build/notice-check/licenses -Force
./windows/setup/github-notices.ps1 -Destination $dir.FullName -Version 0.2.1
./windows/setup/notices.ps1 -Destination $dir.FullName
Copy-Item tools/gs/doc/COPYING "$dir/Ghostscript-AGPL.txt"
Copy-Item LICENSE "$dir/PID-2350-AGPL.txt"
Copy-Item tools/qpdf/qpdf-12.4.4-msvc64/share/doc/qpdf/manual-html/_sources/license.rst.txt "$dir/qpdf.txt"
```

첫 스크립트는 `cache/ghostscript-10.08.1.tar.xz`가 없으면 공식 소스를 내려받습니다. 매번 SHA-256이 `d0fd005b1c4bdefdc7f4810c944854475579cd0d64dfdb4aca45203d8744eca8`과 일치해야 고지를 추출합니다. 불일치하면 캐시 파일의 출처와 손상 여부를 확인하세요. 소스 압축 파일은 설치 폴더에 복사하지 않습니다.

이 절차는 고지 파일을 재생성합니다. 공식 실행 파일의 빌드 재현성이나 외부 소스 링크의 장기 가용성은 보장하지 않습니다. 의존성을 갱신할 때는 소스 주소, 체크섬, 리소스별 고지를 함께 검토하세요.
