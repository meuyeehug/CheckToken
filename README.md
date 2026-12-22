# 체크토큰 · CheckToken

**Windows 바탕화면에서 AI 사용 한도와 대화 진행 상태를 확인하는 작은 위젯입니다.** 다른 창 위에 띄워 두고 Codex 한도가 언제 초기화되는지, ChatGPT 답변이 끝났는지, BAZE 크레딧이 얼마나 남았는지 확인할 수 있습니다.

[Windows x64 실행 파일 다운로드](https://github.com/meuyeehug/CheckToken/releases/latest/download/CheckToken.exe) · [릴리스와 SHA-256 확인](https://github.com/meuyeehug/CheckToken/releases/latest) · [소스에서 빌드하기](#소스에서-빌드하기)

<p align="center">
  <img src="assets/light.png" width="285" alt="눈꽃 테마에서 Codex 작업 중, ChatGPT 완료, BAZE 잔액을 표시한 예시">
  <img src="assets/dark.png" width="285" alt="미드나이트 테마에서 같은 세 서비스를 표시한 예시">
</p>

이미지와 GIF의 대화 제목, 잔액, 사용률은 모두 예시입니다.

## 무엇을 확인할 수 있나요?

| 서비스 | 사용량과 한도 | 대화 상태 | 필요한 연결 |
|---|---|---|---|
| Codex | 5시간·주간 잔여율, 초기화 시각 | 여러 로컬 대화 | 로그인한 Codex와 로컬 세션 기록 |
| 일반 ChatGPT | 제공하지 않음 | 선택된 대화의 제목과 응답 상태 | Windows 앱 또는 지원 브라우저 |
| Claude Code | 세션·주간 잔여율 | 제공하지 않음 | Claude Code 로그인과 선택 도구 |
| Gemini · Antigravity | 계정에서 제공하는 Gemini 모델 그룹별 한도 | 제공하지 않음 | Google 계정으로 로그인한 Antigravity CLI |
| BAZE | 총 잔액과 항목별 크레딧 사용량 | 열린 웹 대화 | 잔액은 BAZE CLI, 대화는 브라우저 |

**표시 단위를 먼저 확인하세요.** Codex가 5시간 한도의 24%를 사용했다고 알려주면 체크토큰은 남은 **76%**를 표시합니다. 이 비율만으로 정확한 잔여 토큰 수나 앞으로 보낼 수 있는 메시지 수를 계산할 수 없습니다. ChatGPT 일반 채팅의 한도와 Codex 한도도 서로 다릅니다.

## 처음 실행하기

1. Windows 10 또는 11 x64에서 [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) 이상이 설치되어 있는지 확인합니다.
2. [최신 릴리스](https://github.com/meuyeehug/CheckToken/releases/latest)에서 `CheckToken.exe`를 원하는 폴더에 저장합니다. 설치 프로그램이나 관리자 권한은 필요하지 않습니다.
3. 기존 AgentFloat 위젯이 실행 중이라면 위젯을 우클릭해 **위젯 종료**를 선택합니다. 두 버전이 같은 설정과 실행 잠금을 사용합니다.
4. 실행 파일을 열고 카드의 빈 부분을 드래그해 위치를 정합니다. 새 환경에서는 Codex와 일반 ChatGPT가 기본으로 켜집니다.
5. **우클릭 → 표시할 에이전트**에서 필요한 서비스만 선택합니다. 사용하지 않는 서비스의 CLI는 설치하지 않아도 됩니다.

배포 파일에는 코드 서명이 없습니다. 다운로드한 파일의 SHA-256을 릴리스에 기재한 값과 비교할 수 있습니다.

```powershell
Get-FileHash .\CheckToken.exe -Algorithm SHA256
```

## 위젯 사용법

| 조작 | 동작 |
|---|---|
| 카드의 빈 곳 드래그 | 전체 위젯 이동 및 위치 저장 |
| 대화 제목 클릭 | 여러 대화 중 다음 대화로 이동 |
| 한도에 마우스 올리기 | 제공되는 초기화 시각과 조회 정보 확인 |
| 우클릭 → 새로고침 | 한도와 대화 상태를 다시 확인 |
| 우클릭 → 대화 모니터링 | Codex 실시간 표시와 최근 24시간 기록을 각각 설정 |
| 우클릭 → BAZE 크레딧 상세 접기 | 총 잔액을 유지하고 사용량 막대 숨기기 |
| 우클릭 → 색상 설정 | 미드나이트·눈꽃·라벤더·숲·복숭아 중 선택 |
| 우클릭 → 위젯 종료 | 위젯과 주기적 조회 종료 |

### 대화는 어떻게 표시되나요?

<img src="assets/activity.gif" width="320" alt="예시 대화가 나타나고 작업 중에서 초록색 체크가 있는 완료 상태로 전환되는 모습">

- 대화 행에는 **제목과 현재 상태**만 표시합니다. 새 작업이 감지되면 행이 펼쳐지고, 작업이 끝나면 제목 오른쪽에 초록색 체크가 그려집니다. 별도 팝업이나 알림음은 없습니다.
- 같은 서비스의 대화는 한 번에 한 개씩 보입니다. 새 작업이 우선 표시되며 대화가 여러 개면 약 10초마다 전환됩니다.
- Codex에서 **최근 24시간 포함**을 끄면 완료 기록은 보통 약 35초 뒤에 접힙니다. 대화 수가 많으면 한 바퀴 돌아갈 시간을 고려해 더 오래 남습니다. 기준은 마지막 대화 이벤트 시각이며 마우스나 키보드 사용 여부는 관계없습니다.
- 일반 ChatGPT와 BAZE는 화면에서 감지되는 동안 표시합니다. 열린 대화와 응답을 생성하는 대화를 구분합니다. 완료는 응답 종료를 뜻하며 답변의 정확성이나 코드 테스트 성공까지 보장하지 않습니다.
- 한도는 시작할 때와 5분마다 조회합니다. Codex 기록은 약 2초, ChatGPT는 약 1.5초, BAZE 화면은 약 5초마다 확인합니다. 실제 간격은 도구의 응답 속도에 따라 늘어날 수 있습니다.

## 서비스별 연결

### Codex

Codex 데스크톱 앱을 열고 로그인한 뒤 실행합니다. 체크토큰은 실행 중인 Windows용 Codex의 도구 또는 기본 npm 설치 경로에서 `codex.exe`를 찾습니다. 로컬 `app-server`의 `account/rateLimits/read`로 한도를 읽습니다.

- 5시간과 주간 라벨은 약 6초마다 남은 시간과 번갈아 표시됩니다. 잔여율은 유지됩니다.
- 남은 시간이 하루 이상이면 일·시간, 하루 미만이면 시간·분으로 표시합니다.
- 대화 정보는 `CODEX_HOME` 또는 기본 `%USERPROFILE%\.codex` 아래의 `session_index.jsonl`과 `sessions` 폴더에서 읽습니다. 다른 PC에서만 실행 중인 작업은 로컬 기록에 없을 수 있습니다.

### 일반 ChatGPT

Windows 앱이나 Chrome·Edge 등에서 로그인하고 대화를 엽니다. 웹은 `chatgpt.com` 또는 `chat.openai.com`의 대화 주소를 확인합니다. Windows 접근성 인터페이스에서 제공하는 문서 제목, 선택 항목, 중지·평가 버튼 등을 바탕으로 상태를 추정합니다.

이 기능은 대화 목록 전체를 동기화하지 않습니다. **창마다 선택된 대화**를 대상으로 하므로 배경 탭, 최소화된 창, 매우 빠른 응답, 제목 변경, 앱 언어 또는 화면 구성 변경으로 감지가 누락될 수 있습니다. 제목을 확인할 수 없으면 ‘제목 미제공’이 표시될 수 있습니다.

### Claude Code

이 기능은 실험 단계입니다. Node.js x64와 npm이 필요합니다. 현재 버전은 `%ProgramFiles%\nodejs\node.exe`를 사용합니다. 소스 ZIP을 풀고 저장소 루트에서 다음 명령을 실행합니다. 기존 AgentFloat 전용 폴더의 의존성을 다시 설치하므로 위젯을 먼저 종료하세요.

```powershell
$dir = Join-Path $env:LOCALAPPDATA 'AgentFloat'
New-Item -ItemType Directory -Force $dir | Out-Null
Copy-Item .\tools\claude\package.json, .\tools\claude\package-lock.json, .\tools\claude\claude.cjs -Destination $dir
npm.cmd ci --prefix $dir
node "$dir\claude.cjs" test
```

위젯의 **계정 연결 → Claude Code 로그인**을 선택합니다. 초기 안내가 남아 있으면 **Claude Code 초기 설정 열기**를 사용합니다. 로그인 후 보조 도구가 가상 터미널에서 `/usage` 화면의 영문 세션·주간 비율을 읽습니다. 출력 형식이 다르거나 구독 한도가 제공되지 않으면 표시되지 않습니다. 파서 테스트와 실제 구독 계정 검증은 구분해야 합니다.

### Gemini · Antigravity

[Antigravity CLI](https://antigravity.google/docs/cli/commands/usage/)에서 `agy usage --json`을 지원하는 Windows 버전을 준비합니다. 실행 파일을 `%LOCALAPPDATA%\AgentFloat\agy.exe`로 둔 뒤 **계정 연결 → Gemini · Antigravity 로그인**에서 Google 로그인 절차를 마칩니다.

Gemini 모델 그룹에 반환된 잔여율만 표시합니다. 주간 한도만 제공하는 계정에서는 주간 한 줄만 나옵니다. 일반 Gemini 웹 채팅이나 Google AI Studio API의 잔여량과는 별개입니다.

### BAZE

**대화 감지**는 로그인된 `app.baze.co` 브라우저 창을 이용합니다. **크레딧 잔액**은 [BAZE Credits API](https://docs.mindlogic.ai/docs/general/api-gateway/reference/credits)를 사용하는 공식 CLI에서 읽습니다. 웹 로그인만으로는 CLI 인증이 완료되지 않습니다.

Node.js x64를 설치하고 PowerShell에서 다음과 같이 위젯 전용 폴더에 CLI를 설치합니다.

```powershell
$tools = Join-Path $env:LOCALAPPDATA 'AgentFloat\baze-tools'
npm.cmd install --prefix $tools @mindlogic-ai/baze@0.1.0 --ignore-scripts
$cli = Join-Path $tools 'node_modules\@mindlogic-ai\baze\dist\index.js'
node $cli login
node $cli credits --json
```

키는 공식 CLI가 입력을 요청할 때만 붙여 넣으세요. 이미 `BAZE_API_KEY`가 설정되어 있다면 해당 키가 사용될 수 있습니다. 키의 계정과 브라우저 계정이 같은지 확인하세요. 환경 변수를 바꿨다면 위젯을 다시 실행합니다.

| 화면 항목 | 조회값과 읽는 방법 |
|---|---|
| 총 잔여 크레딧 | `total.remaining`을 소수점 두 자리로 표시 |
| 월간 사용량 | `monthly_allocated.used / quota` |
| 내 크레딧 사용량 | `org_granted.used / quota` |
| 구매분 사용량 | 별도 구매량 또는 사용량이 있을 때 `purchased` 표시 |

예를 들어 월간 10,000 중 2,500을 쓰고 추가 지급분 2,000 중 800을 썼다면 총 잔여량은 **8,700**입니다. 각 막대는 사용한 비율입니다. 정수로 반올림한 항목을 직접 빼면 API가 계산한 소수점 잔액과 조금 다를 수 있습니다.

## 개인정보와 로컬 저장

- 위젯은 별도의 분석 서버를 두지 않습니다. 한도 조회를 위해 실행하는 각 서비스의 CLI는 해당 서비스와 통신할 수 있습니다.
- 로컬 세션 파일에는 대화 본문이 포함될 수 있습니다. 체크토큰은 이벤트를 판별하기 위해 기록을 읽지만 별도 대화 본문 파일을 만들지 않습니다. 창 감지는 Windows 접근성 정보를 사용합니다.
- 위젯 설정은 호환성을 위해 `%LOCALAPPDATA%\AgentFloat\settings.txt`와 `monitor.txt`에 기록합니다. 위치, 테마, 표시할 서비스, 대화 표시 옵션을 저장합니다. 로그인과 API 키 관리는 각 CLI가 맡습니다.
- 화면 공유 중에는 대화 제목과 크레딧이 보일 수 있습니다. 민감한 제목이 있다면 해당 서비스를 숨기거나 위젯을 종료하세요. 오류 제보에 API 키, 원본 세션 파일, 개인 대화 캡처를 첨부하지 마세요.
- 위젯을 제거할 때는 먼저 종료한 뒤 실행 파일을 삭제합니다. 개별 CLI의 설치와 로그인 정보는 별도로 관리됩니다.

## 문제 해결

| 증상 | 확인할 사항 |
|---|---|
| 실행해도 창이 하나 더 생기지 않음 | 같은 버전이나 기존 AgentFloat가 이미 실행 중인지 확인합니다. |
| Codex 연결 확인 | Codex를 열고 로그인한 뒤 위젯을 새로고침합니다. |
| 일반 채팅이 보이지 않음 | ChatGPT 카드가 켜져 있는지, 대화가 현재 선택된 탭인지 확인합니다. |
| 대화가 계속 남아 있음 | Codex의 최근 24시간 옵션과 일반 ChatGPT·BAZE에서 열려 있는 창을 확인합니다. |
| BAZE 조회 실패 | 위의 CLI 조회 명령이 성공하는지 확인합니다. 인증값은 공개하지 마세요. |
| Claude 또는 Gemini 연결 확인 | 전용 폴더의 실행 파일 위치, 로그인 상태와 CLI 출력 형식을 확인합니다. |

## 소스에서 빌드하기

Windows x64와 .NET Framework 4.8 환경에서 PowerShell로 실행합니다. 기본 위젯을 빌드할 때 Node.js나 서비스 계정은 필요하지 않습니다.

```powershell
git clone https://github.com/meuyeehug/CheckToken.git
Set-Location CheckToken
.\build.ps1 -Test
.\dist\CheckToken.exe
```

`-Test`는 예시 데이터로 잔여율, 초기화 시간, 대화 상태 전환, 중단 처리, 중복 완료 방지 등을 검사합니다. 실제 서비스 로그인이나 모든 브라우저 조합을 검증하는 테스트는 아닙니다.

| 파일 | 역할 |
|---|---|
| [Multi.cs](src/Multi.cs) | WPF 창, 테마, 메뉴, CLI 호출, 한도와 시간 표시 |
| [Watch.cs](src/Watch.cs) | Codex 세션 추적과 대화 표시 설정 |
| [ChatGPT.cs](src/ChatGPT.cs) · [Baze.cs](src/Baze.cs) | 창 감지 및 대화 상태 판별 |
| [Slides.cs](src/Slides.cs) | 카드, 크레딧, 슬라이드, 등장·완료·퇴장 효과 |
| [claude.cjs](tools/claude/claude.cjs) | Claude Code 사용량 화면 파싱 |
| [SmokeTest.cs](tests/SmokeTest.cs) | 계정 없이 실행할 수 있는 기본 검증 |

체크토큰은 독립적으로 제작한 비공식 도구입니다. 각 서비스의 UI, CLI, 로컬 기록 형식이 바뀌면 연동 수정이 필요할 수 있습니다.
