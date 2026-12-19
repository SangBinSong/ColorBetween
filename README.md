# 색 사이 · ColorBetween

Windows 11에서 색을 구별할 때 필요한 만큼만 화면을 보정하는 실험용 데스크톱 앱입니다. **v0.1.0**은 WinForms와 WebView2로 만든 첫 버전입니다.

![화면 보정 설정](ui-preview/layout.png)

## 시작하기

1. GitHub Releases에서 **ColorBetween-Windows-x64.zip**을 받아 압축을 모두 풉니다.
2. app 폴더에서 **ColorBetween.exe**를 실행합니다. Windows 11 x64, .NET Framework 4.8, WebView2 Runtime과 Direct3D 11 지원 GPU가 필요합니다.
3. 숫자판으로 자동 설정하거나 직접 유형과 강도를 고릅니다. 기본 검사에서 14문항을 모두 맞히면 보정이 꺼집니다.
4. SDR 모니터 한 대에서 **10초 미리보기**를 먼저 사용하세요. **저장하고 적용**을 누르면 설정 창이 숨겨집니다.

**Ctrl + Alt + F8**로 필터를 전환합니다. 트레이 아이콘을 두 번 클릭하면 보정이 해제되고 설정 창이 열립니다. [전체 사용 안내](app/사용안내.md)

## 적용 범위와 한계

- 원형 숫자판과 보정 비교 검사는 개인 설정용입니다. 의학적 진단이나 색 구분 개선을 보장하지 않습니다.
- 공개 LCD 스펙트럼과 실험용 멀티 노치 설정을 사용합니다. 실제 모니터와 개인의 시각 특성에 따라 결과가 다릅니다.
- Windows Graphics Capture와 Direct3D 11을 사용합니다. 화면은 로컬에서만 처리합니다. 캡처 표시나 추가 지연이 발생할 수 있습니다.
- HDR, 보호 영상, 독점 전체 화면 게임, 다중 모니터 동시 출력은 검증되지 않았습니다. 이 빌드는 코드 서명이 없습니다.
- HTML 파일만 열면 사진 미리보기와 검사 기능만 사용할 수 있습니다.

## 빌드

Windows x64의 PowerShell 7에서 다음 명령을 실행합니다. restore.ps1은 공식 NuGet 패키지를 받아 SHA-256을 확인합니다. 회귀 검사에만 Node.js가 필요합니다.

```powershell
./restore.ps1
./build.ps1
node check.cjs
```

[구조와 GPU 검사 방법](WINDOWS.md) · [외부 자료와 라이선스](NOTICE.md)
