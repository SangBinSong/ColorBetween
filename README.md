# 색 사이 · WinUI 3 미리보기

이 브랜치에서는 Windows 11 기본 컨트롤로 설정 창, 이미지 비교, 숫자판 검사, 고급 설정을 다시 만들었습니다. 기존 [v0.1.0 릴리스](https://github.com/SangBinSong/ColorBetween/releases/tag/v0.1.0)는 별도로 유지합니다.

![WinUI 3 설정 창](WinUI/preview.png)

## 실행

Windows 11 x64와 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0)가 필요합니다. 이 빌드에는 Windows App SDK 구성 요소가 포함됩니다. Microsoft Store 패키지나 서명된 정식 릴리스는 아닙니다.

1. 이전 버전을 사용 중이라면 먼저 트레이에서 **종료**하세요. 두 앱은 같은 단축키와 설정 파일을 사용합니다. X 버튼을 누르면 트레이로 숨겨집니다.
2. ZIP 전체를 풀고 **ColorBetween.exe**를 실행하세요. 이전 설정은 %LOCALAPPDATA%\ColorBetween\settings.json에서 읽으며 시작 시 Windows 보정은 꺼져 있습니다.
3. **화면 보정**에서 유형과 강도를 고르거나 **숫자판으로 자동 설정**을 누르세요. 기본 14문항을 모두 맞히면 강도 0을 저장합니다. 유형이 모호하면 기존 설정을 유지합니다.
4. **검사와 비교**에서 보정 효과를 확인합니다. 가상의 색각 시뮬레이션은 실제 화면 필터에 적용되지 않습니다. 진단용 검사가 아닙니다.
5. SDR 모니터를 한 대 선택해 **10초 미리보기**를 실행합니다. **저장하고 적용**을 누르면 창이 숨겨집니다.
6. **Ctrl + Alt + F8**로 전환합니다. 트레이 아이콘을 두 번 누르면 보정이 해제되고 설정을 엽니다. **사용 안내**에서 완전히 종료할 수 있습니다.

## 주의할 점

색상표를 바꾸면 일부 색이 더 헷갈릴 수 있습니다. LCD 참조 모델과 실험용 노치를 사용합니다. Windows Graphics Capture와 Direct3D 11 출력은 캡처 테두리와 추가 지연이 발생할 수 있습니다. HDR, 보호 영상, 게임의 독점 전체 화면 및 다중 화면 동시 출력은 검증하지 않았습니다.

## 소스 빌드와 검사

Windows x64에서 .NET 10 SDK와 PowerShell 7을 사용합니다. 기존 build.ps1은 v0.1.0용입니다. 이 브랜치에서는 아래 명령을 사용하세요.

```powershell
dotnet restore WinUI/ColorBetween.csproj -p:Platform=x64 --locked-mode
dotnet build WinUI/ColorBetween.csproj -c Release -p:Platform=x64 --no-restore
$dir = 'WinUI/bin/x64/Release/net10.0-windows10.0.22621.0/win-x64'
Start-Process -FilePath "$dir/ColorBetween.exe" -ArgumentList '--verify' -Wait
Get-Content "$dir/test.log"
node WinUI/compare.cjs $dir
node check.cjs
```

자체 검사는 기본 설정으로 창을 열어 화면 렌더링, 설정 직렬화, 숫자판 취소, 보정 색상표와 GPU 시험 텍스처를 확인합니다. 전역 캡처와 단축키 등록은 생략합니다. 검사 결과, 화면 이미지와 색상표는 실행 파일 옆에 기록됩니다. Node.js 검사는 기본 35% 강도에서 세 유형의 65³ 색상표를 이전 JavaScript 계산과 바이트 단위로 대조합니다.

WinUI 폴더의 앱은 설정과 보정을 C# 및 XAML로 처리합니다. 기존 WinForms 요소는 오버레이, 트레이와 단축키 처리를 위해 남겨두었습니다. [기존 엔진 문서](WINDOWS.md) · [외부 자료와 라이선스](NOTICE.md)
