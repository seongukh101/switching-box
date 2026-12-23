<p align="center">
  <img src="docs/hero.png" alt="스위칭 박스 메인 화면: 온도 다이얼, 부엉이 모자를 쓴 캐릭터, CPU·RAM·SSD 그릇" width="100%">
</p>

<h1 align="center">스위칭 박스</h1>

<p align="center">
  <b>내 PC에 부하가 걸릴 때, 부엉이가 자동으로 관리하고 최적화합니다.</b><br>
  Windows 11 · 시험판 v24 · 한국어
</p>

<p align="center">
  <a href="#설치">설치</a> ·
  <a href="#이-앱은-말이죠">이 앱은 말이죠…</a> ·
  <a href="#부엉이가-하는-일">하는 일</a> ·
  <a href="#english">English</a>
</p>

---

PC가 갑자기 느려지면 우리는 작업 관리자를 엽니다. 그 의미와 원리도 잘 이해하지 못한 채 결국은 포기합니다.

스위칭 박스는 이해하기 어려운 그 순간을 최적화 합니다. **무엇이, 얼마나, 어느 앱 때문에** 바빴는지 말해 주고, 정말 바쁠 때는 뒤쪽 앱이 잠깐 대기하죠. 여러분은 하던 일을 계속하시면 됩니다.

## 부엉이가 하는 일

### 1. 왜 컴퓨터가 힘겨웠는지 알려줍니다.

<img src="docs/insight.png" alt="CPU, RAM, SSD의 최근 5분 그래프와 그 아래의 쉬운 설명" width="100%">

최근 5분의 흐름을 보여 주고, 그래프가 치솟은 순간이 어느 앱 때문이었는지 쉬운 말로 설명합니다. 근거가 부족하면 짐작하지 않고 "원인 미확정"이라고 씁니다.

### 2. 컴퓨터가 계속 힘들면, 리소스 우선 순위를 자동으로 바꾸며 최적화 합니다.

<img src="docs/apps.png" alt="앱별 사용량 표와 1분 양보시키기 버튼" width="100%">

전체 CPU가 75%를 넘으면 뒤쪽 앱의 CPU 우선순위를 잠깐 낮춥니다. 길어도 6초 뒤에는 원래대로 돌려놓습니다. 직접 고른 앱을 1분 동안 대기할 수 있습니다.

### 3. 온도와 사용량 등 모든 프로세스와 변화를 한눈에 보여 줘요

맨 위 화면의 다이얼은 CPU 온도와 클럭, 유리그릇은 CPU, RAM, SSD 사용량입니다. 그릇이 차오를수록 PC가 바쁜 거예요. 창을 닫으면 부엉이는 트레이에서 계속 지켜봅니다.

<details>
<summary><b>전체 대시보드 보기</b></summary>
<br>
<img src="docs/dashboard.png" alt="전체 대시보드" width="100%">
</details>

<sub>그림의 앱 이름과 수치는 화면을 보여 드리기 위한 예시입니다.</sub>

## 이 앱은 말이죠…

**PC의 성능을 극단적으로 올리는 앱은 아닙니다. 하지만 신경 쓰지 않아도, 부엉이가 최선을 다해 관리해 드립니다.**

- 바쁜 순간을 대신 지켜보고, 이유를 기록해 둡니다.
- 지금 쓰는 앱이 먼저 일할 수 있게 백그라운드의 리소스를 조절합니다.
- 백그라운도가 메인으로 돌아오면 모두 복원해요. 스위칭 박스가 갑자기 꺼져도 복원만 맡는 작은 프로그램이 이어받습니다.
- 앱을 강제로 끄거나 메모리를 억지로 비우지 않습니다. 지금 쓰는 창, Windows, 보안 프로그램은 건드리지 않습니다.

## 설치

64비트(x64) Windows용 **첫 시험판**입니다.

> **설치 전에 알아 두세요**
> - 아직 코드 서명이 없어서 Windows가 "알 수 없는 게시자"라고 경고하거나 막을 수 있습니다. Windows 보안 기능은 끄지 마세요.
> - CPU 온도와 클럭을 읽을 때 공식 서명된 [PawnIO](https://pawnio.eu/) 드라이버와 관리자 승인이 필요합니다. 거절해도 나머지는 그대로 쓸 수 있습니다.

1. Releases에서 `SwitchingBox-v24-preview1-win-x64.zip`을 받아 압축을 풉니다.
2. `SwitchingBoxSetup.exe`를 엽니다. 명령어를 입력할 일은 없습니다.
3. 관리자 승인을 물으면 "예"를 누릅니다.

PawnIO가 이미 있으면 공식 도구로 지우고 다시 설치합니다. PawnIO를 쓰는 다른 프로그램은 먼저 닫아 주세요. WebView2가 없으면 설치 중에 Microsoft에서 내려받습니다. 잘 안 되면 [Microsoft 공식 페이지](https://developer.microsoft.com/microsoft-edge/webview2/)에서 WebView2를 먼저 설치해 주세요.

받은 파일이 맞는지 확인하려면 PowerShell에서 SHA-256을 비교합니다.

```powershell
Get-FileHash .\SwitchingBoxSetup.exe
```

`DC991EE3DA9FD8DD9301D5EFEF455494B90331FFF0F7B5ABD92DCCE46CAA4C19`

**제거:** 트레이의 부엉이에서 앱을 종료하고, 시작 메뉴의 "스위칭 박스 v24 제거"를 엽니다. 드라이버까지 지울지는 직접 고릅니다. 보고서와 개인 설정은 남습니다.

<details>
<summary><b>어디까지 확인했나요?</b></summary>
<br>

| 확인했어요 | 아직 확인하지 못했어요 |
|---|---|
| AMD 데스크톱(Ryzen 7 9800X3D, Windows 11)에서 설치, 온도와 클럭, 자동 시작, 제거, 재설치 | Windows 10, 그 밖의 여러 PC |
| 관리자 승인을 거절했을 때의 안내 | WebView2가 없는 PC에서의 자동 설치 |
| 드라이버를 남기는 제거와 함께 지우는 제거 | 설치 중에 다시 시작이 필요할 때의 안내 |
| 시험용 프로그램으로 리소스 우선 적용과 복원 | 실제 업무에서 느껴지는 속도 변화 |

- 설치와 제거는 이전 설치 파일을 한 번 설치했다가 지운 PC에서 검수했습니다. 그때 찾은 제거 버그를 고친 뒤 처음부터 다시 했습니다.
- 이 앱도 CPU를 조금 씁니다. i7-1165G7 노트북에서 한 번 재 보니 창을 볼 때 코어 하나의 약 18%, 트레이에 있을 때 약 12%였습니다.

</details>

## 내 정보는 어디로 가나요?

아무 데도 보내지 않습니다. 앱 이름, 사용량, 조치 기록은 이 PC의 `%LOCALAPPDATA%\SwitchingBox.NightOptimization.v24`에만 저장합니다. 창 제목, 문서 내용, 웹 주소, 입력한 글자는 읽지 않습니다.

## 직접 만들어 보기

Visual Studio 없이 Windows에 들어 있는 C# 컴파일러로 만듭니다. 외부 구성 요소는 저장소에 넣지 않았습니다. 필요한 파일과 해시는 [`vendor.sha256`](vendor.sha256)에, 출처는 [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md)에 있습니다.

```powershell
.\Build.ps1 -Vendor <외부 구성 요소 폴더> -Out <결과 폴더>
```

| 폴더 | 내용 |
|---|---|
| `src/app` | 화면, 측정, 피크 해석, 우선순위 조정과 복원 |
| `src/sensor` | CPU 온도와 클럭 읽기 |
| `src/installer` | 설치와 제거 |
| `src/check` | 새 PC 검수 도구 |

## 의견을 기다려요

"설치가 안 돼요"도, "이 설명이 틀렸어요"도 큰 도움이 됩니다. Issues에 Windows 버전과 CPU 이름을 함께 적어 주세요. 화면 사진을 올릴 때는 개인 정보가 보이지 않는지 먼저 확인해 주세요.

## 만든 사람들

한 사람이 방향을 정하고, 고르고, 실제 PC에서 오류를 찾아냈습니다. 코드와 글은 여러 AI가 함께 썼습니다. 부엉이는 밤새 자리를 지켰습니다.

## 라이선스

소스 코드는 [MIT](LICENSE)입니다. **캐릭터 그림과 아이콘은 MIT가 아닙니다.** 자세한 내용은 [`ASSETS-LICENSE.md`](ASSETS-LICENSE.md)에 있습니다. 외부 구성 요소는 각자의 라이선스를 따릅니다.

---

## English

**Switching Box tells you why your PC is busy.**

It is a small Windows monitor with an owl. Instead of only showing "CPU 90%", it explains in plain sentences what went up, by how much, and which app was behind it. If the evidence is weak, it says so. When the whole CPU is above 75%, it lowers a background app's priority by one step for up to 6 seconds, then puts it back. It never kills apps or force-clears memory, and it sends no data anywhere.

**It won't make your PC a faster PC. It quietly does its best to look after it, so you don't have to.**

Before you install:

- This is a preview. The interface is Korean only.
- The installer is not code-signed, so Windows may warn you or block it. Please don't turn off Windows security for it.
- CPU temperature and clock need the officially signed PawnIO driver and administrator approval. If you decline, the rest of the app still installs.
- We verified that priorities change and are restored. We have not measured any change in how fast a PC feels.
- Install and removal were tested on one Windows 11 desktop (Ryzen 7 9800X3D). Windows 10 is untested.

Source code is MIT. The character art and icon are not.
