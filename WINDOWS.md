# 개발 및 확인

PowerShell 7에서 프로젝트 폴더의 ./build.ps1을 실행합니다. .NET Framework x64 csc.exe를 사용합니다. packages 하위에 SharpDX, SharpDX.Direct3D11, SharpDX.DXGI, SharpDX.D3DCompiler 4.2.0과 Microsoft.Web.WebView2 1.0.2903.40의 공식 NuGet 패키지를 각 소문자 패키지명으로 풀어 둡니다. 실행 중인 앱을 종료한 상태로 빌드하세요.

- Desktop.cs — WinForms, WebView2 설정, 단축키, 트레이, 프레임 감시, 표시 창
- Graphics.cs — Windows Graphics Capture ABI 및 Direct3D 11
- desktop.js — 기존 HTML의 색 변환을 샘플링하고 네이티브 앱에 65³ LUT 전달
- screen.hlsl — 화면 픽셀별 3D 보간
- node check.cjs — 숫자판, 색상 변환 및 복원 로직 회귀 검사

앱 실행 파일의 검사 모드는 종료 코드 0이 성공입니다. --test는 기본 GPU에서 시험 텍스처를 그립니다. --test warp는 소프트웨어 D3D 렌더러를 사용합니다. --verify는 앱 UI와 초기 색상표를 확인하고 빨간 시험 창을 잠시 띄워 해당 창만 캡처합니다. --verify-monitor는 주 모니터에 시험용 오버레이를 약 1.5초 표시하고 중앙 사각형의 GPU 출력 및 종료를 확인합니다. 일반 실행에는 검사 옵션을 사용하지 않습니다.

2026-12-19 초기 검증에서 기본 GPU와 WARP의 단색 변환, WebView2의 1,098,500바이트 색상표 전달 및 녹색 표본, 시험 창 캡처를 확인했습니다. 주 화면 시험에서 프레임 84개와 중앙 표본 66회 일치를 확인했고 종료 시 오버레이와 작업 스레드가 사라졌습니다. 실물 모니터의 외부 측정이나 게임 벤치마크 결과는 아닙니다. 다중 화면 동시 출력, 다른 GPU가 담당하는 모니터, HDR, 보호 영상, 게임별 지연 및 호환성은 검증되지 않았습니다.
