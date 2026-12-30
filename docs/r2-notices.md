# R2 로컬 후보의 제3자 고지

[패키지 빌드 스크립트](../windows/setup/package.ps1)는 Ghostscript AGPL과 qpdf 안내를 유지하고 수신기 의존성 고지를 보충한다. 두 파일은 각각 로컬 원본과 SHA-256이 일치했다. qpdf 안내에는 Apache 2.0 링크만 있다.

PowerShell 7의 windows/setup/notices.ps1은 기존 licenses 폴더를 -Destination으로 받아 Windows x64 MSVC용 Cargo 잠금 파일과 오프라인 캐시에서 버전별 고지를 복사한다. Ghostscript 라이브러리 표와 qpdf 관련 문서도 포함한다. 외부 조회, 설치, 서명과 배포는 제외한다.

build/notices-test에서 기존 두 파일 보존, 각 패키지 고지 유무, 로컬 경로와 계정명 노출 여부를 검사한다. 빌드 전용 의존성도 포함될 수 있으므로 이 목록만으로 바이너리 구성이나 배포 적합성을 확정하지 않는다.

## 시험 결과

기존 두 파일을 복사한 뒤 저장소 루트에서 아래 명령을 실행했다. 실제 패키징에는 매번 새 licenses 폴더를 사용한다. 스크립트는 이전 버전 파일을 삭제하지 않는다.

```powershell
pwsh -NoProfile -File windows/setup/notices.ps1 -Destination build/notices-test
```

총 45개 파일을 확인했다. 기존 2개의 해시는 그대로였고 Rust 20개 패키지 버전의 원문 39개와 목록 1개, sha2의 LICENSE-APACHE에서 복사한 Apache 2.0 전문, qpdf 감사의 글, Ghostscript 제3자 라이브러리 표가 포함됐다. 전체 파일에서 현재 Windows 계정명과 C 드라이브 경로는 검출되지 않았다.

## 공개 전 확인할 사항

- Ghostscript와 serialport 4.10.1(MPL-2.0)의 해당 버전 소스 제공 방식과 사용자 안내는 이번 수집에 포함되지 않았다.
- Ghostscript 표는 GhostPDL도 다룬다. 실제 포함된 라이브러리와 글꼴, ICC 프로필별 고지 및 원문을 대조해야 한다.
- qpdf 12.4.4의 내장 의존성 고지와 함께 복사되는 Microsoft C++ 런타임 DLL 8개의 재배포 조건은 확인하지 않았다. 감사의 글은 upstream NOTICE 유무를 증명하지 않는다.
- 시험 범위는 로컬 고지 폴더까지다. 최종 설치 파일에 들어간 내용과 설치 후 표시 여부는 별도 확인 대상이다.
