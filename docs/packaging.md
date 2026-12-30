# GitHub Releases 운영

배포 대상은 `krtokia/pid-paper_is_dead`입니다. 파일은 GitHub Releases에서 직접 받습니다. 설치가 끝난 뒤 수신기는 서버에 연결하지 않습니다. 인쇄용 PC에는 GitHub 계정이나 토큰이 필요 없습니다.

## 배포자 도구

[Windows 환경](build.md)을 준비하고 Windows 사용자 계정에 원래 CNG 서명 키가 있는지 확인합니다. [공개키](../windows/setup/manifest.pub)만 Git에 있습니다. 개인키는 내보내지 않습니다. 배포하려면 GitHub CLI 인증과 해당 저장소 쓰기 권한이 필요합니다.

```powershell
# 로컬 후보 생성과 검사만 수행합니다.
mise exec -- pwsh -NoProfile -File windows/setup/release.ps1 0.2.2

# 실제 공개 명령입니다. 새 버전 번호를 지정하세요.
mise run release 0.2.2
```

1. 공개 시 로컬 main과 원격 커밋이 같고 작업 트리가 깨끗하며 버전이 새것인지 확인합니다.
2. 설치기를 빌드하고 별도 시험 폴더에서 qpdf 공식 ZIP 다운로드·해시 검증·압축 해제와 합성 PDF 처리를 시험합니다. 이 시험은 프린터나 시작 프로그램을 등록하지 않습니다. [제3자 고지](third-party.md)와 대응 소스를 확인하세요.
3. USB용 Windows.exe와 UF2를 빌드하고, 설치 파일 크기와 SHA-256을 넣은 JSON 원문에 RSA-3072 SHA-256 서명을 생성합니다. 로컬 변조 및 HTTP 시험을 통과한 후보는 `build/releases/v버전/`에 남습니다.
4. 공개 명령은 해당 커밋으로 초안을 만들고 `PID-2350-Setup.exe`, `manifest.json`, `manifest.sig`만 올립니다. GitHub의 파일별 SHA-256과 로컬 해시를 비교한 후 최신 릴리스로 게시합니다. 실패한 초안은 자동 삭제하거나 덮어쓰지 않습니다.
5. 공개 후 런처가 최신 태그와 동일한 버전의 서명과 설치 파일을 받는지 확인합니다. GitHub 최신 주소의 리다이렉트와 이 저장소의 release-assets.githubusercontent.com 경로만 허용합니다. GitHub의 경로나 저장소 ID, 배포 키가 바뀌면 펌웨어 변경이 필요할 수 있습니다.

## 설치 없이 다시 확인하기

```powershell
$p = Start-Process ./build/setup-github/drive/Windows.exe -ArgumentList '--verify-online' -WindowStyle Hidden -Wait -PassThru
$p.ExitCode
```

0은 성공, 20은 HTTP 또는 네트워크 문제, 21은 서명·해시 오류, 22는 형식·시각·그 밖의 오류입니다. 설치기는 실행하지 않습니다. 런처의 서명 유효 기간은 발급 후 180일입니다. 만료 전 새 패치 버전을 게시하세요. 이미 설치된 앱에는 영향이 없습니다. 유효 기간 안에 과거의 유효한 서명본을 다시 제공하는 공격까지 방지하지는 않습니다.

GitHub에 올리는 설치기에는 Windows Authenticode 서명이 없습니다. 직접 브라우저에서 설치기를 받으면 USB 런처의 검증을 거치지 않습니다. 설치 파일의 SHA-256을 릴리스 본문과 대조하세요.
