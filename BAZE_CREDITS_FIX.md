# BAZE 크레딧 연결 개선 (v1.3.1 소스 기준)

## 변경점
- 기존 `credits --json`은 출력 형식 옵션이지만 CLI/Node 설치가 필요해 초기 설정이 어려웠다.
- 신규 `src/BazeCredits.cs`가 공식 HTTPS GET 잔액 조회, API 키 입력 창, Windows 사용자 단위 DPAPI 암호화 저장, 저장 키 삭제를 제공한다.
- `src/Multi.cs`: **계정 연결 → BAZE 크레딧 연결** / **BAZE 저장 키 삭제** 메뉴.
- `src/Slides.cs`: 설정 링크, 오류 안내, 새 키 변경 후 오래된 요청 응답 무시, 기존 15초/상태 변화 갱신 유지.
- `build.ps1`: System.Security 참조 추가. `.gitignore`: *.dpapi 제외.
- `tests/SmokeTest.cs`: 합성 잔액 계약, 비정상 API 키, 상태별 오류, DPAPI 왕복 및 교체 테스트 추가.
- README: 새 연결 절차와 기존 v1.3.1 CLI 방식 구분.

## Windows에서 사용

1. ZIP을 풀고 해당 폴더에서 PowerShell을 연다.
2. `./build.ps1 -Test` 실행.
3. 기존 CheckToken 위젯을 종료하고 `dist/CheckToken.exe` 실행.
4. 우클릭 → 계정 연결 → BAZE 크레딧 연결 → 본인 계정의 유효한 API 키 입력 → 연결 확인.

API 키 발급 및 조회 권한은 BAZE의 공식 정책을 따른다. 키가 없는 계정에서는 대화 상태 감지만 사용할 수 있다. 키를 외부에 공유하지 않는다.

## 검증 상태

- `node tests/live.cjs`: PASS
- `node tests/baze-turns.cjs`: PASS
- `node tests/worker.cjs`: PASS
- Windows 전용 WPF/DPAPI 빌드 및 C# SmokeTest: Windows 빌드 및 102개 검사 통과
- 실제 계정 API 연결: 미실행 (키를 요청하거나 수집하지 않음)


잔액 조회 경로는 [BAZE API Gateway](https://docs.factchat.kr/docs/general/api-gateway/reference/credits)에서 확인할 수 있다.
