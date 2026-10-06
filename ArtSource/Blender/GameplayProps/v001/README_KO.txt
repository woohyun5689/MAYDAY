MAYDAY 부품·자재 모델링 v001 — 2026-10-06

검토 기준
- MAYDAY 폴더의 메이데이_아일랜드_아이디어랩_기획신청서_초안.docx
- mayday_unity/docs/design/revised_design_extracted.md
- 현재 README_MAYDAY.md, MaydayData/Models/Crafting/RepairMotion, WorldItem 구현
- 기존 캐릭터·비행기의 둥근 형태, 파랑·올리브·주황 계열과 큰 표식

이번 1차 제작: 14종
MetalParts / ElectronicsParts / Sealant: 금속·전자 부품·밀봉재
FuelCan / Extinguisher / Ration / WaterBottle / FlareLauncher: 연료통·소화기·식량·식수·비상 신호탄 발사기
RepairHammer: 기존 자동 수리 동작 규격의 망치
EngineKit / FuelKit / ElectricalKit / NavigationKit / HullKit: 수리 키트 5종

초안과 현재 구현의 차이 반영
초안의 별도 다목적 공구·정비 패널·작업대는 현재 구현에서 제거되어 제작 대상에서 제외했다.
수리 키트 5종은 개인 인벤토리·제작·정비 화면의 모델 렌더 아이콘에 연결했다. 새 월드 아이템이나 별도 제작 메커니즘을 추가하지 않았다.
개별 배터리·전선·볼트는 자재 묶음의 시각 요소이며 새 자원 종류가 아니다.

파일
MAYDAY_GameplayProps_v001.blend: 14종을 함께 검토하는 Blender 장면
Models/MAYDAY_<이름>.blend: 부품별 이름·모디파이어가 보존된 편집 원본
Models/MAYDAY_<이름>.json: 크기·재질·삼각형 수·Unity 코드 연결 기준
Preview/MAYDAY_GameplayProps_ContactSheet.png: 14종 라벨이 있는 실제 렌더 모음
Preview/Gallery_3D.png: 함께 배치한 Blender 렌더
Unity/Models: 모디파이어와 곡선·문자를 메시로 변환한 FBX
Source: 재생성 가능한 Blender Python 스크립트

좌표 및 제작 규격
1 Blender unit = 1 metre = 1 Unity unit.
Blender +Z 위 / +Y 전방. FBX -Z forward, Y up; Unity importer bakeAxisConversion=true.
보급품·자재는 바닥 중심 피벗이며 보이는 메시를 감싸는 루트 BoxCollider 하나를 사용한다.
망치는 손잡이 중심 피벗. Contact: Blender (0, .155, .30), Unity (0, .30, .155).
3D 모델은 컬러 텍스처 없이 13개 공용 URP 재질과 입체 표식으로 표현한다.
UI에는 같은 모델에서 렌더한 투명 PNG 아이콘 8종을 사용한다.
모든 모델은 정적 소품이며 개폐·방아쇠 등 별도 동작 애니메이션은 아직 없다.
수리 망치 동작은 기존 게임의 MaydayRepairMotion에서 처리한다.

Unity 전달
Assets/MAYDAY/GameplayProps 아래 FBX·URP 재질·프리팹과 별도 검토 장면을 둔다.
Scenes/MAYDAY_GameplayProps_Review.unity에서 14종을 확인할 수 있다.
Editor/MaydayGameplayPropsSetup.cs의 MAYDAY > Gameplay Props > Build Library 메뉴로 재생성 가능하다.
2026-10-06 게임 연결 완료
Assets/MaydayIslands/Scenes/MaydayIslands.unity의 기존 월드 아이템 94개에 새 모델을 연결했다.
기존 id/kind/initialAmount, 루트 Transform·Collider와 저장 데이터 식별을 보존했다.
제거된 구형 Tool 2개는 새 아이템으로 되살리지 않고 기존 호환 정보를 보존했다.
기존 개별 아이템 프리팹 16개도 연결했으며 MaydayModels.Item의 새 생성 경로도 같은 라이브러리를 사용한다.
Resources/MAYDAY/GameplayProps.asset이 아이템 8종·수리 망치·수리 키트 5종·UI 아이콘 8종을 매핑한다.
수리 망치는 기존 자동 수리 동작의 그립과 Contact를 유지한다.
1인칭 운반 위치 및 3인칭/보조 캐릭터의 CarryIdle/CarryWalk 소켓에 새 아이템을 표시한다.
물병·소화기·신호탄은 Grip 마커를 맞추고 빈 왼팔을 내린다. 예제 상자는 숨긴다.
Tools > Mayday > Connect Gameplay Props to Open Scene은 이미 열린 플레이 장면의 연결을 갱신한다.
이 메뉴는 기존 아이템 식별을 검사하고 장면 및 개별 아이템 프리팹을 저장한다.

재생성
Blender 5.1.2에서 Source/build_props.py를 실행한 다음 Source/assemble_gallery.py를 실행한다.
Blender CLI: --background --threads 4 --python-exit-code 1 --python <script>
Source/contact_sheet.py는 Pillow가 있는 Python에서 실행한다.
검증 결과는 Unity 라이브러리 Review/gameplay_props_validation.json에 기록한다.

검증
Review/scene_connection.json: 실제 작업 프로젝트의 장면·프리팹 연결 검사.
Review/prop_integration_tests.json: 자재 수집, 5종 제작·수리, 운반·적재·사용, 저장/로드 및 스냅샷 표시.
Review/interaction_tests.json: 별도 Unity 복제 프로젝트에서 실제 E/G 입력·주유·탑승·기내 보행·물건 내려놓기 검사.
수리 시간은 전용 검사에서 production TickRepairs를 0.1초 단계로 진행한다.
보조 캐릭터와 스냅샷 표시는 로컬 검사이며 실제 두 컴퓨터 간 네트워크 재접속 검사는 아니다.
기내 높이 계산은 위를 향한 지지면만 선택하도록 보정했다.
장거리 LOD 및 플랫폼별 성능 최적화는 별도 작업이다.
