# 메이데이 아일랜드 구현 환경

아래 `D:\MAYDAY` 절대 경로는 최초 개발 PC의 기록이다. 다른 컴퓨터에서는 클론한 저장소 루트가 Unity 프로젝트이며, 빌드와 검사 결과는 그 상위 폴더에 생성된다.

- 작업 프로젝트: `D:\MAYDAY\My project`
- Unity: 6000.3.15f1, URP 17.3.0, Input System 1.19.0.
- 초기 프로젝트는 SampleScene과 Unity 안내 코드만 있는 3D 템플릿이었다. Git 저장소 및 적용할 AGENTS.md는 없었다.
- 원본 SampleScene, 템플릿 설정, 기존 패키지는 보존했다.
- Windows Standalone 빌드 모듈이 설치되어 있다.
- 원본 편집기는 열려 있으므로 같은 버전의 별도 `D:\MAYDAY\Validation` 프로젝트로 컴파일·씬 생성·빌드를 검증한다. 이 검증 프로젝트의 Assets는 원본 Assets로 연결된다. 원본과 검증 편집기에서 동시에 에셋 편집을 실행하지 않는다.
- 신규 소스·모델·씬·프리팹은 Assets/MaydayIslands 하위에 있다. 생성된 메시와 재질은 Art/Generated-*의 네이티브 Unity 에셋이다.
- 문서는 `D:\MAYDAY\Reference\MAYDAY_Codex_Handoff`로 안전하게 압축 해제했다. 제공 DOC와 압축 내부 DOC의 SHA-256이 일치한다.
- 두 DOC의 SHA-256: `DEEF006F30C9EF39C9D45435F93F2E6DC3026AA3FDA99EB84613E4760439BBD7`.
- 본문은 제공된 전체 `source/revised_design_extracted.md`로 읽고 원본 해시·개정 이력·구현 전달 문서와 대조했다. DOC의 쪽별 시각 편집 검수는 게임 구현 범위가 아니다.
- 첨부 문서의 작업 프롬프트는 기획 근거로 취급한다. 현재 사용자 지시, 특히 W 하강/S 상승 및 시험용 추천안 승인, 를 우선한다.

## 기술 선택

객실은 별도 정적 충돌 프록시에서 CharacterController를 움직이고 비행기 Transform과 로컬 위치를 한 번 합성한다. 외부에서는 월드 CharacterController를 사용한다.

호스트가 비행·연료·아이템·수리·기상·생존·전투를 계산한다. LAN 연결은 TCP 7777의 길이 제한 JSON 메시지와 메인 스레드 명령 큐를 사용한다. 별도 Relay 서비스·구매·계정 없이 로컬 네트워크 기능을 시험하기 위한 선택이다. 공개 인터넷 연결, 인증된 공중 재접속, 지연 보상, 완성된 부정행위 방지를 제공하는 출시용 네트워크라고 주장하지 않는다.

## API 근거

- Unity 6.3 커스텀 빌드: https://docs.unity.com/en-us/engine/6000.3/manual/building-and-publishing/build-customize-build-pipeline/build-script-build
- Unity Input System 공식 API 대응: https://github.com/Unity-Technologies/InputSystem/blob/develop/Packages/com.unity.inputsystem/Documentation~/corresponding-old-new-api.md

실제 로컬 6000.3.15f1의 Roslyn과 참조 어셈블리로 먼저 정적 컴파일하고, 이후 Unity 에디터·플레이어에서 검사한다.
