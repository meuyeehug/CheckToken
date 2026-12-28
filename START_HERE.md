# 체크토큰 통합 소스 패키지

기존 체크토큰 v1.3.1 전체 소스에 BAZE 크레딧 연결 개선을 이미 합쳐 놓은 버전이다. 이전 파일에 패치를 수동으로 덮어쓸 필요는 없다.

## Windows에서 실행하기

1. ZIP을 압축 해제하고 `CheckToken` 폴더로 이동한다.
2. 기존 체크토큰 위젯을 종료한다.
3. `BUILD_CHECKTOKEN.cmd`를 실행한다. Windows x64 및 .NET Framework 4.8이 필요하다. (또는 PowerShell에서 `./build.ps1 -Test` 실행.)
4. 빌드 성공 후 `dist/CheckToken.exe`를 실행한다.
5. 우클릭 → 계정 연결 → BAZE 크레딧 연결 → 유효한 API 키 입력.

기존 확장 프로그램을 쓰는 경우 새 EXE로 브라우저 확장 연결을 다시 등록한다. 기존 사용자 설정 파일을 유지하며, 별도 JSON 파일이나 Node.js는 새 직접 API 연결 방식에 필요하지 않다.

이 ZIP에는 이미 컴파일된 EXE가 포함되어 있지 않다. PowerShell 실행 정책에 의해 스크립트가 차단되면 관리자 또는 기기 소유자에게 확인한다.

- README.md: 전체 사용법
- BAZE_CREDITS_FIX.md: 변경 사항 및 검증 기록
