# 체크토큰 · CheckToken

## 소스에서 빌드한 버전의 완료 알림

Windows에서 기존 위젯을 종료한 뒤 `BUILD_CHECKTOKEN.cmd`를 실행하고 `dist\CheckToken.exe`를 여세요. **CheckToken Live 1.3.3**으로 확장을 새로고침한 뒤 기존 대화 탭도 새로고침하세요.

- BAZE와 ChatGPT에서 완료된 대화 탭에 포커스가 있으면 소리만 울립니다. 다른 탭이나 창에서 작업 중이면 대화 제목과 서비스명이 담긴 팝업도 5초간 표시합니다.
- Codex와 Claude Code는 작업 기록에서 완료를 감지하고 앱과 창 제목으로 현재 대화를 판단합니다. 터미널 제목으로 구분하기 어려운 경우 팝업이 뜰 수 있습니다.
- Gemini · Antigravity는 위젯 우클릭 → **Antigravity 완료 알림 연결**에서 Stop 이벤트를 등록하고 새 세션을 시작하세요.
- 위젯 우클릭 → **전체 대화 완료 알림 (소리 · 팝업)**에서 알림을 켜거나 끕니다. **완료 알림 미리보기**에서 모양과 소리를 확인할 수 있습니다.

## v1.3.1 변경 사항

**[실행 파일만 받기](https://github.com/meuyeehug/CheckToken/releases/download/v1.3.1/CheckToken.exe)** · **[브라우저 확장 포함 ZIP 받기](https://github.com/meuyeehug/CheckToken/releases/download/v1.3.1/CheckToken-Live.zip)**

### 위젯에서 달라진 점

- **Codex와 ChatGPT**를 한 카드에 모았습니다. 제목 앞에 서비스 이름이 표시되고, 같은 대화가 두 번 보이는 문제를 줄였습니다. Codex 내부 검토 작업은 숨깁니다.
- 위젯을 우클릭해 **대화 표시 방식**에서 한 줄 슬라이드와 전체 목록을 선택할 수 있습니다. 슬라이드는 10초마다 바뀌고, 목록은 작업 중인 대화부터 보여 줍니다. 선택은 자동 저장됩니다.
- 답변이나 승인이 필요하면 **주황색**, 중단이나 오류가 감지되면 **빨간색**으로 표시합니다. 완료된 대화가 보이는 동안 체크 표시와 강조선이 유지되고 배경이 부드럽게 반복해서 밝아집니다.
- 남은 한도나 크레딧이 **10% 이하**면 해당 숫자와 게이지가 빨간색으로 바뀝니다.

### 자동 갱신과 백그라운드 감지

기존 5분 간격의 사용량 조회를 아래 방식으로 변경했습니다. 서버 응답이 늦거나 조회에 실패하면 갱신 간격이 길어질 수 있습니다.

| 서비스 | 사용량과 대화 확인 방식 |
|---|---|
| Codex | 로컬 한도 기록이 바뀌면 반영하고 30초마다 다시 조회합니다. 대화별 작업 기록도 확인합니다. |
| 일반 ChatGPT | 열린 창을 약 1초마다 확인합니다. 웹 확장을 연결하면 다른 탭의 상태 신호도 받습니다. |
| BAZE | 대화 상태가 바뀔 때와 15초마다 크레딧을 조회합니다. 확장이 숨은 탭도 약 1.5초마다 확인합니다. |
| Claude Code | 로컬 대화 기록 변경 시와 60초마다 한도를 조회합니다. |
| Gemini · Antigravity | 기록 변경 시와 30초마다 한도를 조회합니다. ‘기록 갱신’은 파일 변경을 뜻하며 작업 완료를 보장하지 않습니다. |

BAZE에서는 전송 직후나 답변이 끝날 때 **완료와 작업 중이 번갈아 뜨는 현상**을 줄였습니다. 새 답변의 평가 버튼이 나타나고 생성 중지 버튼이 사라진 상태가 약 1.6초 이상 유지되는지 확인한 뒤 완료로 표시합니다.

### 브라우저 확장을 사용하려면

1. 위의 **브라우저 확장 포함 ZIP**을 풀고 기존 위젯을 종료한 뒤 새 `CheckToken.exe`를 실행하세요.
2. 위젯 우클릭 → **브라우저 확장 연결 설정 → 예**를 선택하세요. 이미 같은 위치에 연결했다면 이 단계는 건너뛰세요.
3. Chrome은 `chrome://extensions`, Edge는 `edge://extensions`에서 **개발자 모드**를 켜고 **압축해제된 확장 프로그램 로드**로 `extension` 폴더를 선택하세요. 기존 폴더를 업데이트했다면 **CheckToken Live**의 새로고침 버튼을 누르고 버전이 **1.3.3**인지 확인하세요.
4. 입력 중인 내용을 저장한 뒤 열려 있던 ChatGPT와 BAZE 탭을 각각 새로고침하세요. 위젯 우클릭 메뉴에서 BAZE의 **배경** 수신 시각과 **완료** 수신 시각을 따로 확인할 수 있습니다.

확장은 이 PC의 위젯으로 대화 제목, 페이지 경로, 작업 구분값, 상태와 탭 표시 여부를 보냅니다. 대화 본문은 보내지 않습니다. 브라우저가 탭을 정지하거나 사이트의 화면 구성이 바뀌면 감지가 늦어지거나 누락될 수 있습니다.

**Windows 바탕화면에서 AI 사용 한도와 대화 진행 상태를 확인하는 작은 위젯입니다.** 다른 창 위에 띄워 두고 한도가 언제 초기화되는지, 답변이 끝났는지, 크레딧이 얼마나 남았는지 확인할 수 있습니다.

## 처음이라면 여기부터 시작하세요

**[Windows용 체크토큰 다운로드 · CheckToken.exe](https://github.com/meuyeehug/CheckToken/releases/latest/download/CheckToken.exe)**

Windows 10·11 64비트용입니다. **Codex나 일반 ChatGPT를 쓰려면 위 파일 하나만 받으세요.** GitHub의 초록색 `Code` 버튼이나 `Source code` 압축 파일은 건너뛰어도 됩니다.

1. **실행하기** — 파일 탐색기에서 **다운로드** 폴더를 열고 `CheckToken.exe`를 두 번 클릭하세요. 처음에는 화면 오른쪽 아래에 작은 창이 뜹니다.
2. **보고 싶은 대화 열기** — 평소 쓰는 Codex 앱이나 [ChatGPT](https://chatgpt.com/)에 로그인하고 대화를 하나 열어 두세요. 체크토큰에 따로 가입할 필요는 없습니다.
3. **필요한 카드만 남기기** — 작은 창을 **마우스 오른쪽 버튼으로 클릭 → 표시할 에이전트**로 들어가세요. 처음에는 Codex와 ChatGPT가 켜져 있습니다. 일반 ChatGPT만 쓴다면 Codex의 체크를 해제하세요.

**잘 연결됐는지 확인해 보세요.** Codex 카드는 남은 한도가 %로 보이고, 일반 ChatGPT 카드는 열어 둔 대화의 제목과 상태가 보이면 됩니다. 일반 ChatGPT 카드에는 사용량 %가 나오지 않습니다.

> 다운로드가 시작되지 않으면 [배포 페이지](https://github.com/meuyeehug/CheckToken/releases/latest) 아래의 **Assets → CheckToken.exe**를 누르세요. 배포 파일은 코드 서명이 없습니다. 보안 경고가 뜨면 아래의 파일 확인 방법을 먼저 읽어 주세요.

<details>
<summary>다운로드한 파일 확인하기</summary>

파일을 저장한 폴더를 열고 위쪽 주소 표시줄에 `powershell`을 입력한 뒤 Enter를 누르세요. 다음 명령을 붙여 넣고 Enter를 누르면 파일의 확인값이 나옵니다.

```powershell
Get-FileHash .\CheckToken.exe -Algorithm SHA256
```

`Hash` 아래의 긴 값과 [같은 버전의 배포 페이지](https://github.com/meuyeehug/CheckToken/releases/latest)에 적힌 SHA-256이 일치하는지 확인하세요. 값이 다르면 실행하지 마세요.

</details>

## 어떤 기능을 쓰고 싶으세요?

| 하고 싶은 일 | 어디를 보면 되나요? |
|---|---|
| Codex 한도가 얼마나 남았는지 보기 | [Codex 설정](#codex) |
| 일반 ChatGPT 답변이 끝났는지 보기 | [일반 ChatGPT 설정](#일반-chatgpt) |
| Claude 구독 한도 확인하기 | [Claude Code 연결](#claude-code) |
| Gemini 모델의 남은 한도 확인하기 | [Antigravity 연결](#gemini) |
| BAZE 대화 또는 남은 크레딧 보기 | [BAZE 연결](#baze) |
| 실행이 안 되거나 카드가 비어 있을 때 | [문제 해결](#문제-해결) |

<p align="center">
  <img src="assets/light.png" width="285" alt="눈꽃 테마에서 Codex 작업 중, ChatGPT 완료, BAZE 잔액을 표시한 예시">
  <img src="assets/dark.png" width="285" alt="미드나이트 테마에서 같은 세 서비스를 표시한 예시">
</p>

이미지와 GIF의 대화 제목, 잔액, 사용률은 모두 예시입니다.

## 매일 쓰는 방법

| 하고 싶은 일 | 이렇게 하세요 |
|---|---|
| 위젯 옮기기 | 카드의 빈 부분을 마우스로 잡고 끌어 놓으세요. |
| 다른 대화 보기 | 제목을 클릭하세요. 대화가 여러 개면 10초마다 자동으로 바뀝니다. |
| 지금 바로 다시 확인하기 | 우클릭 → **새로고침** |
| 배경색 바꾸기 | 우클릭 → **색상 설정** → 원하는 색 선택 |
| 프로그램 닫기 | 우클릭 → **위젯 종료**. 다시 열 때는 같은 실행 파일을 두 번 클릭하세요. |

<img src="assets/activity.gif" width="320" alt="예시 대화가 나타나고 작업 중에서 초록색 체크가 있는 완료 상태로 전환되는 모습">

새 대화가 감지되면 제목이 나타납니다. **작업 중**은 답변을 만드는 중이고, **✓ 완료**는 답변이 끝났다는 뜻입니다. 대화 본문은 위젯에 표시하지 않습니다. 완료 표시는 제목 옆에 나타나며 별도 팝업이나 소리는 없습니다.

## Codex

1. Codex 앱에 로그인하고 체크토큰을 우클릭해 **새로고침**을 누르세요.
2. **5시간**과 **주간** 옆의 숫자를 확인하세요. 예를 들어 `76%`라면 한도의 76%가 남았습니다. 정확히 몇 토큰이나 몇 번의 질문이 남았는지는 알 수 없습니다.
3. 약 6초 기다리면 **5시간**이 **1시간 20분**처럼 바뀝니다. 한도가 초기화되기까지 남은 시간입니다. 마우스를 올리면 초기화 시각도 볼 수 있습니다.

**지금 진행 중인 작업만 보고 싶다면** 우클릭 → **대화 모니터링**에서 **Codex 대화 실시간 표시**를 켜고 **Codex 최근 24시간 포함**을 끄세요. 완료한 대화는 보통 35초 뒤에 접힙니다. 대화가 많으면 조금 더 오래 남습니다.

## 일반 ChatGPT

1. Windows용 ChatGPT 앱이나 Chrome·Edge에서 [ChatGPT](https://chatgpt.com/)를 여세요.
2. 왼쪽 목록에서 대화 하나를 선택한 뒤 그 화면을 열어 두세요.
3. 위젯의 **ChatGPT** 카드에서 제목을 확인하세요. **열림**은 대화 화면을 찾았다는 뜻입니다.

창마다 현재 선택된 대화를 확인합니다. 뒤에 숨은 탭, 최소화된 창, 아주 짧은 답변은 놓칠 수 있습니다. **Codex 대화 실시간 표시** 설정은 일반 ChatGPT에 영향을 주지 않습니다.

## Claude Code

**Claude 사용량만 한 번 확인하려면** [Claude 설정 → 사용량](https://claude.ai/settings/usage)을 여세요. 위젯에도 표시하려면 아래 순서로 연결하세요.

1. 위젯 우클릭 → **표시할 에이전트 → Claude Code**를 켜세요.
2. **이 PC에 연결 도구를 처음 설치한다면** 아래의 ‘Claude 연결 도구 설치하기’를 먼저 펼쳐 보세요. 이미 설치했다면 3번으로 가세요.
3. 위젯 우클릭 → **계정 연결 → Claude Code 로그인**을 선택하고 브라우저에서 로그인을 마치세요.
4. **새로고침**을 누르세요. 세션과 주간 잔여율이 보이면 연결된 것입니다.

<details>
<summary>Claude 연결 도구 설치하기 · 처음 한 번만</summary>

1. [Node.js](https://nodejs.org/en/download)에서 Windows용 LTS 64비트를 기본 위치에 설치하세요. 설치 후 위젯을 우클릭해 **위젯 종료**를 누르세요.
2. [체크토큰 도구가 든 ZIP 받기](https://github.com/meuyeehug/CheckToken/archive/refs/tags/v1.0.0.zip)를 눌러 내려받고, ZIP 파일을 우클릭해 **압축 풀기**를 선택하세요.
3. 풀린 폴더 안으로 들어가 **`tools` 폴더와 `build.ps1` 파일이 함께 보이는 곳**을 찾으세요.
4. 파일 탐색기 위쪽 주소 표시줄을 클릭하고 `powershell`을 입력한 뒤 Enter를 누르세요.
5. 아래 명령을 복사해 열린 창에 붙여 넣고 Enter를 누르세요. 체크토큰 전용 폴더에 필요한 도구가 설치됩니다. 기존 설치가 있으면 해당 폴더의 Node.js 패키지가 교체됩니다.

```powershell
$dir = Join-Path $env:LOCALAPPDATA 'AgentFloat'
New-Item -ItemType Directory -Force $dir | Out-Null
Copy-Item .\tools\claude\package.json, .\tools\claude\package-lock.json, .\tools\claude\claude.cjs -Destination $dir
npm.cmd ci --prefix $dir
node "$dir\claude.cjs" test
```

6. 마지막에 `Claude parser OK`가 보이면 설치 확인이 끝났습니다. 이 문구는 예시 데이터로 읽기 기능을 확인했다는 뜻입니다. `CheckToken.exe`를 다시 실행하고 위의 **3번 로그인**으로 돌아가세요.

</details>

**Claude 초기 설정 확인**이 보이면 우클릭 → **계정 연결 → Claude Code 초기 설정 열기**에서 첫 설정을 마치세요. 이 기능은 실험 단계입니다. Claude Code가 영문 `/usage` 화면에 구독 한도를 제공해야 하며, 실제 구독 계정에서의 동작은 아직 검증하지 못했습니다.

## Gemini

체크토큰은 **Google Antigravity에서 쓰는 Gemini 모델의 한도**를 보여줍니다. 일반 Gemini 웹 채팅과 Google AI Studio의 사용량은 표시하지 않습니다.

<details>
<summary>Gemini 한도 연결하기</summary>

1. [Google Antigravity CLI](https://antigravity.google/docs/cli/commands/usage/)의 Windows용 도구를 준비하세요. `agy usage --json` 명령을 지원해야 합니다.
2. 파일 탐색기 주소 표시줄에 `%LOCALAPPDATA%\AgentFloat`를 입력하고 Enter를 누르세요. 체크토큰을 한 번 실행하면 이 폴더가 생깁니다.
3. 준비한 `agy.exe`를 그 폴더에 복사하세요. 이미 파일이 있으면 버전을 확인하고 덮어쓰기에 주의하세요.
4. 위젯 우클릭 → **계정 연결 → Gemini · Antigravity 로그인**에서 Google 계정으로 로그인하세요.
5. **새로고침**을 눌러 잔여율을 확인하세요. 계정에서 주간 한도만 제공하면 주간 한 줄만 나옵니다.

</details>

## BAZE

**대화 제목과 상태만 보려면** 우클릭 → **표시할 에이전트 → BAZE**를 켜고, Chrome이나 Edge에서 [BAZE](https://app.baze.co/)에 로그인해 대화를 열어 두세요. 크레딧 숫자를 보려면 아래 연결이 추가로 필요합니다.

### BAZE 크레딧 연결하기 (수정된 소스에서 빌드한 위젯)

1. [BAZE](https://app.baze.co/)의 API Gateway에서 본인 계정의 사용 가능한 API 키를 준비하세요. [공식 인증 가이드](https://docs.mindlogic.ai/docs/baze/api-gateway/getting-started/authentication)를 참고하세요.
2. 체크토큰 위젯 우클릭 → **계정 연결 → BAZE 크레딧 연결**을 선택하거나, BAZE 카드의 API 키 연결 설정을 누르세요.
3. 키를 붙여넣고 **연결 확인**을 선택하세요. JSON 파일, Node.js, 명령 프롬프트가 필요하지 않습니다.
4. 연결에 성공하면 BAZE 카드가 활성화되고 15초 간격 및 대화 상태 변화에 따라 크레딧을 조회합니다. API 요청 실패 시 다시 시도하며 이전 성공값은 갱신 시각과 함께 표시합니다.

이 방식은 [공식 크레딧 조회 API](https://docs.mindlogic.ai/docs/general/api-gateway/reference/credits)에 HTTPS GET으로 접속합니다. API 키는 연결 확인 성공 후 Windows DPAPI(CurrentUser)로 암호화하여 이 PC에 저장합니다. 키는 채팅/GitHub에 올리지 마세요. 기존 키가 있으면 유효한 새 키로 교체하거나 **계정 연결 → BAZE 저장 키 삭제**에서 위젯에 저장된 키만 지울 수 있습니다. 기존 `BAZE_API_KEY` 환경 변수 또는 기존 CLI 연결은 삭제하지 않습니다.

API 키 발급이 제한된 계정은 공식 조건을 충족한 기존 키가 없으면 크레딧을 연결할 수 없습니다. 해당 계정에서도 대화 상태 감지는 계속 사용할 수 있습니다. 기존 GitHub 배포 exe에는 아래 CLI 방식만 포함되어 있으므로 신규 UI를 쓰려면 수정된 소스에서 빌드해야 합니다.

<details>
<summary>기존 v1.3.1 CLI 방식 (신규 빌드에는 필요 없음)</summary>

1. [Node.js](https://nodejs.org/en/download) Windows용 LTS 64비트를 기본 위치에 설치하세요. Claude 연결 때 이미 설치했다면 건너뛰세요.
2. BAZE의 **API Gateway**에서 본인 계정의 API 키를 준비하세요. API 키는 사용 권한을 가진 비밀값이므로 채팅이나 GitHub에 올리지 마세요.
3. Windows 시작 메뉴에서 **PowerShell**을 검색해 열고 아래 명령을 실행하세요.

```powershell
$tools = Join-Path $env:LOCALAPPDATA 'AgentFloat\baze-tools'
npm.cmd install --prefix $tools @mindlogic-ai/baze@0.1.0 --ignore-scripts
$cli = Join-Path $tools 'node_modules\@mindlogic-ai\baze\dist\index.js'
node $cli login
```

4. 공식 도구가 키를 요청할 때 입력하세요. 이미 `BAZE_API_KEY`가 설정되어 있으면 해당 키가 우선 사용될 수 있습니다.
5. 같은 PowerShell 창에서 `node $cli credits --json`을 실행하세요. `--json`은 잔액 결과를 JSON 형식으로 출력하는 옵션이며 파일을 넣거나 복사할 필요는 없습니다. 잔액 정보가 나오면 위젯을 다시 열고 **새로고침**을 누르세요.

웹에 로그인한 계정과 API 키의 계정이 같은지 확인하세요. 자세한 계산 방식은 [BAZE 공식 잔액 조회 문서](https://docs.mindlogic.ai/docs/general/api-gateway/reference/credits)에서 확인할 수 있습니다.

</details>

**큰 숫자는 남은 크레딧**, **막대는 사용한 양**입니다. 월간 10,000 중 2,500을 쓰고 추가 지급분 2,000 중 800을 썼다면 총 **8,700**이 남습니다. 각 항목은 반올림해 표시하므로 합계와 조금 다를 수 있습니다. 총액만 보려면 우클릭 → **BAZE 크레딧 상세 접기**를 선택하세요.

## 문제 해결

| 화면에 보이는 문제 | 먼저 해 볼 일 |
|---|---|
| ZIP 파일만 받았어요 | [CheckToken.exe 받기](https://github.com/meuyeehug/CheckToken/releases/latest/download/CheckToken.exe)를 직접 누르세요. |
| 실행해도 창이 안 보여요 | 기존 체크토큰이나 AgentFloat가 이미 떠 있는지 확인하세요. 실행 오류가 나면 [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) 이상이 설치되어 있는지 확인하세요. |
| Codex 연결 확인이 떠요 | Codex 앱에 로그인하고 켜 둔 채 **새로고침**을 누르세요. |
| ChatGPT에 ‘열린 대화 감지 대기’가 떠요 | 새 채팅 시작 화면에서 기존 대화를 선택하고 창을 최소화하지 않은 채 몇 초 기다리세요. |
| 완료한 대화가 계속 보여요 | Codex는 **최근 24시간 포함**을 확인하세요. 일반 ChatGPT와 BAZE는 화면에서 감지되는 동안 표시됩니다. |
| Claude 로그인 창이 안 떠요 | [Claude 연결 도구 설치](#claude-code)를 먼저 마쳤는지 확인하세요. |
| Gemini 연결 확인이 떠요 | `%LOCALAPPDATA%\AgentFloat\agy.exe` 파일과 Google 로그인 상태를 확인하세요. |
| BAZE 연결 확인/조회 실패 | 위젯 우클릭 → 계정 연결 → BAZE 크레딧 연결에서 키를 확인하세요. 기존 v1.3.1은 CLI 연결 단계도 확인하세요. |

## 개인정보와 설정

화면을 공유할 때 **대화 제목과 잔액**이 보일 수 있습니다. 민감한 대화가 있다면 우클릭 → **표시할 에이전트**에서 해당 카드를 끄거나 **위젯 종료**를 누르세요.

<details>
<summary>위젯이 읽는 정보와 설정 저장 위치</summary>

- 위젯은 별도의 분석 서버를 두지 않습니다. 한도 조회를 위해 실행하는 각 서비스의 CLI는 해당 서비스와 통신할 수 있습니다.
- 로컬 세션 파일에는 대화 본문이 포함될 수 있습니다. 체크토큰은 이벤트를 판별하기 위해 기록을 읽지만 별도 대화 본문 파일을 만들지 않습니다. 창 감지는 Windows 접근성 정보를 사용합니다.
- 위젯 설정은 호환성을 위해 `%LOCALAPPDATA%\AgentFloat\settings.txt`와 `monitor.txt`에 기록합니다. 위치, 테마, 표시할 서비스, 대화 표시 옵션을 저장합니다. 로그인과 API 키 관리는 각 CLI가 맡습니다.

위젯을 제거하려면 프로그램을 종료하고 실행 파일을 삭제하세요. 추가 설치한 도구와 계정 로그인 정보는 따로 관리됩니다.

</details>

<details>
<summary>사용량과 상태를 확인하는 방식</summary>

- Codex는 로컬 `app-server`의 `account/rateLimits/read`로 한도를 확인합니다. 대화 상태는 `CODEX_HOME` 또는 `%USERPROFILE%\.codex`의 `session_index.jsonl`과 `sessions` 기록에서 읽습니다.
- ChatGPT와 BAZE는 Windows 접근성 정보에 나타나는 제목과 버튼 등을 통해 상태를 추정합니다. 화면 구성과 언어에 따라 결과가 달라질 수 있습니다.
- 한도는 시작 시점과 5분마다 확인합니다. Codex 대화는 약 2초, ChatGPT는 약 1.5초, BAZE 화면은 약 5초 간격입니다. 도구 응답 시간이 길면 표시가 늦어질 수 있습니다.

| 화면 항목 | 조회값과 읽는 방법 |
|---|---|
| 총 잔여 크레딧 | `total.remaining`을 소수점 두 자리로 표시 |
| 월간 사용량 | `monthly_allocated.used / quota` |
| 내 크레딧 사용량 | `org_granted.used / quota` |
| 구매분 사용량 | 별도 구매량 또는 사용량이 있을 때 `purchased` 표시 |

</details>

## 소스에서 빌드하기

<details>
<summary>개발자용 빌드와 테스트 방법 · 일반 사용자는 건너뛰세요</summary>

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
| [BazeCredits.cs](src/BazeCredits.cs) | BAZE 공식 크레딧 API, API 키 입력·암호화 저장, 기존 CLI 호환 |
| [claude.cjs](tools/claude/claude.cjs) | Claude Code 사용량 화면 파싱 |
| [SmokeTest.cs](tests/SmokeTest.cs) | 계정 없이 실행할 수 있는 기본 검증 |

</details>

체크토큰은 독립적으로 제작한 비공식 도구입니다. 서비스 화면이나 사용량 제공 방식이 바뀌면 일부 기능이 작동하지 않을 수 있습니다.
