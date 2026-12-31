# Dragon Breeder — Codex 작업 규칙

## 탐색과 변경
- 작업 관련 경로만 `rg -n PATTERN Assets/_DragonBreeder/Scripts/<대상>`처럼 명시해 탐색한다. 파일 목록도 해당 디렉터리로 제한한다.
- Library, Temp, Logs, obj, Builds, .vs, vendor, node_modules는 기본 탐색에서 제외한다. 로그/패키지 자체 문제일 때만 필요한 파일을 연다.
- .unity/.prefab/.asset 전체, 전체 Unity 로그, CLI 명령 카탈로그 전체를 출력하지 않는다. 필요한 속성·줄·명령 도움말만 읽는다.
- 요청 범위의 최소 수정만 하고 기존 구조·스타일·.meta·GUID를 보존한다. 무관한 리팩터링/패키지·Unity 버전 변경은 하지 않는다.
- 관련 diff만 확인한다. Git 저장소가 아니면 보고하고 변경 전 사본/해시로 비교한다. Git을 임의로 초기화하지 않는다.

## 프로젝트 보호 규칙 — 항상 적용
- 로드된 씬과 사용자가 저장한 Lobby_Scene.unity/UI 프리팹이 기준이다. UI 수정 전 로드 여부·dirty 상태를 확인하고 대상 씬/프리팹을 백업한다. 미저장 변경 위에 디스크 씬을 다시 열지 않는다.
- 메뉴/닫기 버튼의 배치·앵커·형제 순서·활성 상태·스프라이트·폰트/재질을 보존한다. 설치기/빌더/스냅샷으로 UI를 재구성·복구하지 않는다.
- UI는 기존 메뉴 직속 Hierarchy에서 편집 가능해야 한다. Canvas_Lobby의 MenuUiRegistry 참조를 사용하고 별도 MenuUI 계층·공유 가변 화면·불필요한 복제본을 만들지 않는다. VisualStates는 부모의 첫 자식이다.
- UI 검증은 컴파일과 관련 기능/직렬화 참조 검사만 한다. 스크린샷·시각 리뷰·Play Mode UI 검증은 사용자가 한다. 실제 계정/PlayerPrefs/서버 설정을 테스트 목적으로 바꾸지 않는다.
- 재화·상점·광고·IAP·소유권 권한, 확정 응답, 동일 request ID 복구/429 대기/기기 펜싱을 보존한다. 결과·보상·테스트 데이터를 실제 계정이나 저장 씬에 만들지 않는다. 서버 게시·데이터 초기화는 별도 명시 요청이 필요하다.
- 최신 승인 동기화는 메뉴 닫기/이동·생명주기·필요한 권한 명령 전 경계에서만 신규 변경을 보낸다. 3초 주기 업로드를 되살리지 않는다. 캐릭터는 최종 DB_SaveCharacterState 한 요청으로 저장한다.
- 기획서는 Data/DragonBreeder_Integrated_GDD_v3.7.md 및 Data/DragonBreeder_UI_Design_v1.21_Updated.md다. 게임 규칙/UI 동작을 바꿀 때 관련 절을 확인해 둘 다 갱신한다. GradeSellPrice.csv 정의 밖의 가격은 추정하지 않는다.

## 작업별 상세 규칙 — 해당 작업 전에 필요한 절만 읽기
- 캐릭터 아트는 플레이어·드래곤·NPC·몬스터 모두 **귀여운 픽셀아트**를 유지한다. 기존 기사 및 승인된 픽셀 오크처럼 큰 머리·작은 몸, 굵은 외곽선, 제한 팔레트와 명확한 색 면을 기준으로 한다. 실사·반실사·3D 렌더 질감과 흐릿한 보간을 사용하지 않는다. 새 제작/수정에 공통 적용하며 기존 승인 아트·시트 규격·GUID는 보존한다. 세부 기준은 두 최신 기획서의 `캐릭터 아트 공통 기준 (2026-11-11)`을 따른다.
- 이전 AGENTS.md 전문은 `.agents/project-rules.md`에 바이트 그대로 보존했다. 규칙 삭제가 아니며 해당 분야의 상세 제약은 계속 적용한다. `rg -n '^##|핵심어' .agents/project-rules.md`로 제목을 찾고 관련 절만 읽는다. 현재 실행 지침, 최신 사용자 지시/날짜별 결정이 오래된 서술보다 우선한다.
- UI/Forge/Nest/Quest/Research/Collection/Shop, 아이콘·수량·결과·로딩: 상세 파일의 해당 메뉴/기능 절과 최신 기획서 관련 절을 읽는다. Canonical species는 thunder(legacy lightning alias)이며 기존 ID·아트는 유지한다.
- 캐릭터/저장: 상세 파일 끝의 최신 기본 수치·훈련 비용·일괄 저장·자동 저장 제거 규칙을 읽는다. 테스트 fixture 수치를 운영 설정으로 복사하지 않는다.
- 픽셀 VFX/스프라이트: `.agents/skills/pixelfx/SKILL.md`를 읽고 고정 Tools/PixelFX/vendor 및 export.mjs를 사용한다. vendor-lock/라이선스를 보존한다.

## 실행과 보고
- 일반 코드 탐색에 Unity CLI를 호출하지 않는다. 실제 검증이 필요할 때만 CLI를 Shell로 실행한다. MCP 서버/패키지는 설치하지 않는다.
- 전체 빌드보다 관련 컴파일/테스트를 우선한다. 범위를 정해 한 번 검증하고 새 변경·실패·미해결 의문이 없으면 반복하지 않는다.
- Windows 요약 검증은 `powershell -NoProfile -File Tools/unity-check.ps1 recompile` 또는 `... eval Tools/Tests/<관련검사>.cs`를 사용한다. 전체 로그 경로와 종료 코드를 보존하고 기본 오류 출력은 최대 30줄이다. 필요한 직접 CLI 호출도 유지한다.
- 명령 탐색은 `unity command --query <이름> --detail compact --json`으로 좁힌다. Editor 테스트는 detached 제출 후 job wait 한 번을 우선하고 짧은 반복 polling을 피한다.
- Codex 모델/전역 sandbox·승인 정책을 바꾸지 않는다. 현재 기본 medium을 유지하고 low/high는 작업별 명시 선택만 한다. 불필요한 웹/도구 호출은 피하되 필요한 검증은 생략하지 않는다.
- 최종 보고는 변경 파일, 주요 변경, 검증 성공/실패, 오류·남은 문제만 간결하게 쓴다. 측정하지 않은 토큰 절감률을 단정하지 않는다.
