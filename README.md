<h1 align="center">🦉 Switching Box</h1>
<p align="center"><b>A little owl watching over your PC.</b><br>
Windows 11 x64 · v25 Preview 1 · English / 한국어</p>

<p align="center">
<a href="https://github.com/seongukh101/switching-box/releases/tag/v25-preview1"><b>⬇ Download v25 Preview</b></a> · <a href="#english">English</a> · <a href="#한국어">한국어</a> · <a href="https://github.com/seongukh101/switching-box/issues">Feedback / 의견</a>
</p>

<p align="center"><img src="docs/v25-en-home.png" alt="Switching Box: temperature and clock dial, owl, CPU RAM and SSD usage, and action explanation" width="100%"><br><sub>Demo data · Actual v25 UI captured in an isolated screen test.</sub></p>

## English

### See why your PC is busy.

When your PC slows down, opening Task Manager doesn't always tell you what to do next. Switching Box explains what rose, by how much, and which apps may be responsible. If the evidence is insufficient, it says so. When CPU pressure is high, the owl can briefly lower eligible background app priority and restore it afterward, while you keep working.

- **Automatic optimization:** starts when the app opens. The owl keeps watching from the system tray.
- **Understand the spike:** five-minute CPU, RAM and disk graphs, process-level explanations, and action history.
- **See everything at a glance:** CPU temperature and clock, familiar process icons, PC specifications, Windows update info, and recent actions.
- **Reversible decisions:** foreground and protected apps are excluded; priority changes are temporary. No forced app closure or aggressive memory clearing.
- **Your language:** English and Korean. Follows Windows display language by default; manual changes apply after fully exiting and reopening.

<details><summary><b>See the full English dashboard</b></summary>
<img src="docs/v25-en-dashboard.png" width="100%" alt="Full English dashboard"><br><sub>Demo data.</sub></details>

### Download
**[Get Switching Box v25 Preview 1](https://github.com/seongukh101/switching-box/releases/tag/v25-preview1)** · [ZIP download](https://github.com/seongukh101/switching-box/releases/download/v25-preview1/SwitchingBox-v25-preview1-win-x64.zip) · [Previous v24 Preview](https://github.com/seongukh101/switching-box/releases/tag/v24-preview1)

1. Extract the ZIP. Fully exit an older Switching Box instance from its tray first.
2. Run `SwitchingBoxSetup.exe`. v25 installs separately, leaving v24 in place.
3. Open **Switching Box v25**. If you want it on sign-in, enable the startup checkbox; verified older entries can be migrated.

> **Before installing:** Windows 11 x64 preview, unsigned installer. Windows may warn or block it; do not disable security. CPU temperature and clock readings may require administrator approval for the sensor helper and official [PawnIO](https://pawnio.eu/) driver. Existing PawnIO is preserved; declining sensor setup does not prevent core installation. If Microsoft WebView2 is missing, setup attempts to obtain it from Microsoft; see the [official WebView2 page](https://developer.microsoft.com/microsoft-edge/webview2/) if needed.

**Uninstall:** fully exit from the tray, then open **Switching Box v25 Uninstall** in Start. Leave the shared PawnIO option unchecked unless you specifically intend to remove it; other apps may depend on it. Reports and language preferences are kept.

### What has been tested?
- The developer reported that the v25 candidate worked on his PC.
- Automated isolated install/removal, payload hashes, startup migration and bilingual screen checks passed. The six core optimization engine files match v24.
- Actual sign-in, clean installs on other configurations, sensor/removal paths and long-run responsiveness have not yet been fully verified for v25. We have not benchmarked speed improvements.

Installer SHA-256: `83C926BAA64E4B2A9E0C0E9FFACDA85E972602F3F753E4B92928900EE595B2A4`

### Feedback
Found a bug or awkward translation? Tell us the version, language, where you got stuck and what you expected. For device issues, add your Windows version and CPU model if relevant. Remove personal information from screenshots and logs; do not post an entire QA records folder publicly.

## 한국어

### 내 PC에 부하가 걸릴 때, 부엉이가 자동으로 관리합니다.

PC가 갑자기 느려지면 작업 관리자를 열어도 무엇을 해야 할지 막막할 때가 있습니다. 스위칭 박스는 무엇이, 얼마나, 어느 앱 때문에 바빴는지 알기 쉽게 설명하고, CPU가 바쁠 때 조정 가능한 뒤쪽 앱의 우선순위를 잠시 낮춘 뒤 복원합니다. 여러분은 하던 일을 계속하시면 됩니다.

<img src="docs/v25-ko-home.png" alt="스위칭 박스 한국어 메인 화면" width="100%">
<sub>격리 화면 검수에서 사용한 예시 데이터입니다.</sub>

- 앱 실행 시 자동 최적화, 트레이에서 계속 관리
- 최근 5분 사용량 그래프, 원인 설명과 조치 기록
- 프로세스 아이콘, CPU 온도·클럭, PC 사양, Windows 업데이트 정보
- 전경 앱 및 보호 대상 제외, 일시적인 우선순위 조정 후 복원
- Windows 표시 언어 자동 선택, 한국어/영어 수동 전환 (완전 종료 후 다시 열기)

<details><summary><b>전체 대시보드 보기</b></summary>
<img src="docs/v25-ko-dashboard.png" width="100%" alt="전체 대시보드"><br><sub>예시 데이터.</sub></details>

### 설치
**[v25 Preview 1 다운로드](https://github.com/seongukh101/switching-box/releases/tag/v25-preview1)** · [ZIP 받기](https://github.com/seongukh101/switching-box/releases/download/v25-preview1/SwitchingBox-v25-preview1-win-x64.zip) · [기존 v24](https://github.com/seongukh101/switching-box/releases/tag/v24-preview1)

압축을 풀고 기존 스위칭 박스를 트레이에서 완전히 종료한 뒤 `SwitchingBoxSetup.exe`를 실행하세요. v24는 덮어쓰지 않으며 v25가 별도로 설치됩니다. 로그인 자동 실행은 체크박스로 선택합니다. 서명되지 않은 Windows 11 x64 시험판이므로 보안 기능을 끄지 마세요. 온도·클럭 센서 연결에는 관리자 승인이 필요할 수 있고 기존 PawnIO는 유지합니다. 제거하려면 트레이에서 완전히 종료한 후 시작 메뉴 **Switching Box v25 Uninstall**을 사용하고, 공유 드라이버는 기본값(체크 해제)으로 남겨 두세요.

개발자 PC에서 정상 동작을 보고했고 설치/제거 격리 검수와 언어·화면·자동 시작 테스트를 통과했습니다. v25의 여러 실제 PC에서의 설치·로그인·센서·제거 및 장시간 동작 검증은 아직 남아 있습니다. 속도 개선 효과를 보장하지 않습니다.

오류나 어색한 번역이 있다면 앱 버전과 언어, 문제가 발생한 화면, 기대했던 동작을 알려 주세요. 기기 관련 문제라면 Windows 버전과 CPU 모델도 알려 주세요. 스크린샷과 로그의 개인 정보는 가리고 검수 기록 폴더 전체는 공개 이슈에 올리지 말아 주세요.

## Build / 직접 만들어 보기

The app keeps usage/action records locally in `%LOCALAPPDATA%\SwitchingBox.NightOptimization.v25`. No usage telemetry is intended. WebView2 setup may connect to Microsoft to obtain the runtime.

Build in Windows PowerShell 5.1 using the Windows .NET Framework C# compiler. Vendor binaries are not checked into the repository; see [vendor.sha256](vendor.sha256) and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

```powershell
.\Build.ps1 -Vendor <vendor folder> -Out <output folder>
```

The separate new-PC checker remains a localization development tool and is **not included in the v25 release ZIP**. The release's setup executable is the tested candidate, unchanged.

## Made with care / 만든 사람들

One person chose the direction, refined the design and tested the app on real PCs. Several AI assistants helped write the code and words. The owl kept watch through the night.

한 사람이 방향을 정하고, 고르고, 실제 PC에서 오류를 찾아냈습니다. 코드와 글은 여러 AI가 함께 썼습니다. 부엉이는 밤새 자리를 지켰습니다.

Source code: [MIT](LICENSE). Character artwork and icons have separate rights: [ASSETS-LICENSE.md](ASSETS-LICENSE.md). See [third-party notices](THIRD-PARTY-NOTICES.md).
