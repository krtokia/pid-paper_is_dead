# Windows 도구 원본과 검증 기록

아래 파일은 cache에 내려받아 압축을 풀기 전에 SHA-256을 확인했다. Arm은 공급자의 .sha256asc, 나머지는 GitHub 공식 릴리스의 digest와 비교했다. Ghostscript는 기존 Bandizip으로 배포 파일에서 추출했으며 설치 프로그램은 실행하지 않았다.

- [arm-gnu-toolchain-14.3.rel1-mingw-w64-i686-arm-none-eabi.zip](https://developer.arm.com/-/media/Files/downloads/gnu/14.3.rel1/binrel/arm-gnu-toolchain-14.3.rel1-mingw-w64-i686-arm-none-eabi.zip) → tools/arm
  - `836ebe51fd71b6542dd7884c8fb2011192464b16c28e4b38fddc9350daba5ee8`
- [pico-sdk-tools-2.3.1-x64-win.zip](https://github.com/raspberrypi/pico-sdk-tools/releases/download/v2.3.1-0/pico-sdk-tools-2.3.1-x64-win.zip) → tools/pico
  - `c5d18dae371eb088da61a038ccf56a23fbd19171a319461efebeae1646c06ade`
- [picotool-2.3.1-x64-win.zip](https://github.com/raspberrypi/pico-sdk-tools/releases/download/v2.3.1-0/picotool-2.3.1-x64-win.zip) → tools/picotool
  - `68730be0813f8f35be2cca147cf7f1572662d5dcf0f5ba468e02a6dd9e85db2b`
- [qpdf-12.4.4-msvc64.zip](https://github.com/qpdf/qpdf/releases/download/v12.4.4/qpdf-12.4.4-msvc64.zip) → tools/qpdf
  - `1923ff288877af3ed67dcf3cfa2ef17eebb7e7b230f6775beeb2aa85dbd6cdad`
- [gs10081w64.exe](https://github.com/ArtifexSoftware/ghostpdl-downloads/releases/download/gs10081/gs10081w64.exe) → tools/gs
  - `e661bfbbbbbd3935a5b6f26dd5e5856e3b1434288178a1132be1cdd5fc28adb8`

Microsoft 도구는 winget에서 설치 관리자 해시를 검증했다.

```powershell
winget install -e --id Microsoft.VisualStudio.2022.BuildTools --source winget --override '--quiet --wait --norestart --nocache --add Microsoft.VisualStudio.Component.VC.Tools.x86.x64 --add Microsoft.VisualStudio.Component.Windows11SDK.26100'
```
