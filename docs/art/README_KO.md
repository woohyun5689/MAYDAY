# MAYDAY 모델 · 리깅 · 애니메이션

Unity **6000.3.15f1 / URP 17.3** 프로젝트에서 임포트와 프리팹 구성을 확인한 에셋이다. `Assets/MAYDAY/Prefabs`의 캐릭터 또는 비행기 프리팹을 씬으로 끌어 넣으면 된다. 확인용 씬은 `Assets/MAYDAY/Scenes/AssetReview.unity`다.

| 프리팹 | 애니메이션 |
|---|---:|
| Pilot | 23개 |
| Mechanic | 23개 |
| Forager | 25개 |
| Cargo | 24개 |
| Plane | 프로펠러 회전 1개 |

캐릭터에는 대기, 걷기, 달리기, 뒷걸음, 좌우 이동, 회전, 점프/착지, 웅크리기, 들기, 운반, 내려놓기, 밀기, 상호작용, 지시, 기뻐하기가 있다. 지도 보기·수리·채집·단차 오르기·무거운 짐 운반·쌓기는 해당 역할에 포함된다. 각 FBX 옆 JSON에서 전체 동작 목록·시간·이동 속도를 확인할 수 있다.

## 동작 사용

프리팹의 `MaydayActor`에서 동작을 재생한다. 소품은 해당 Animator 상태에 맞춰 자동 전환된다.

```csharp
using Mayday;

MaydayActor actor = character.GetComponent<MaydayActor>();
actor.Play("Walk");
actor.Play("CarryWalk");
actor.Play("Idle");
```

`Play`의 두 번째 인자는 전환 시간(초)이며 기본값은 0.1이다. 정확한 키포즈를 비교할 때는 `actor.Play("Lift", 0f)`처럼 즉시 전환한다. 모든 동작은 Animator Controller에서도 직접 선택할 수 있다.

캐릭터는 23개 본의 **Generic** 리그, 초당 30프레임, +Z 정면, 미터 단위다. 걷기·달리기는 제자리 동작이므로 게임의 이동 코드에서 위치를 움직여야 한다. 회전·점프·착지·단차 오르기에는 실제 Root 변위가 있고, 프리팹은 `applyRootMotion=true`로 이를 보존한다. JumpStart는 0→0.26m, JumpAir는 0.26m 공중 자세, Land는 0.26→0m 구간이다. `Jump`는 연결된 전체 점프다. `ClimbStep`은 0.22m 단차에 맞춰 제작됐다.

상자·지도·렌치는 `Prop` 본에 연결된다. 게임의 실제 아이템을 사용한다면 프리팹의 시각용 소품과 게임 아이템의 표시를 함께 관리한다. `Lift`, `PutDown`, `StackPlace`의 상자는 클립 전체에서 표시된다. 물리 아이템의 소유권 변경·충돌·상호작용 판정은 게임 코드에서 연결한다.

## 원본 형태 보존

`MaydayDualQuaternionSkin`은 Blender 원본의 관절 부피를 보존한다. 플레이 중 복제 메시를 CPU에서 변형하고 원본 메시 데이터는 유지한다. 캐릭터당 약 2천 개의 정점만 여러 본을 섞으며 나머지는 단일 본 경로를 사용한다. 이 PC의 Unity Editor 배치 검사에서는 캐릭터당 약 3~5ms가 측정됐다. 대상 기기의 실제 플레이 성능은 별도로 측정해야 한다. 컴포넌트를 끄면 Unity 기본 스키닝으로 돌아가며 일부 팔·다리 모양이 달라진다. 이 에셋의 리그는 표정 블렌드셰이프나 개별 손가락 본을 포함하지 않는다.

비행기는 폭 20m × 높이 6.5m × 길이 18m이며, 50개의 조립 부품 메시와 편집 가능한 계층을 보존했다. 양쪽 프로펠러는 120RPM, 2초 루프다. 프리팹은 자동 재생하며 실제 엔진 상태에 따른 재생·정지는 게임 코드에서 설정할 수 있다.

## 파일과 재생성

- `Assets/MAYDAY`: FBX, 재질, Animator Controller, 프리팹, 런타임 코드, 확인 씬.
- `ArtSource/Blender`: 캐릭터 4종의 리깅·동작 원본과 최종 비행기 `.blend`.
- `Tools/Export`: Blender에서 다시 FBX를 만드는 스크립트.
- `Tools/Validation`: FBX 왕복 검사 코드와 결과.
- `docs/art/VALIDATION.md`: 실제 실행한 검사와 범위.

Blender 원본은 Unity Assets 바깥에 보관되어, Unity에서 사용할 때 Blender 설치가 필요하지 않다. 복원한 캐릭터 원본의 메시와 95개 동작을 그대로 기반으로 변환했다. FBX의 IK 제어는 프레임별 본 애니메이션으로 베이크했고, 게임용 메시의 재질 슬롯을 유지하면서 캐릭터별로 결합했다.

FBX나 JSON을 다시 생성한 뒤 Unity 메뉴 **MAYDAY > Setup**을 실행하면 제공 재질·Controller·프리팹을 재생성한다. 이 명시적 작업은 해당 생성물을 갱신하므로 사용자 수정본은 별도 프리팹으로 보관한다. 프로젝트를 여는 것만으로는 재생성하지 않는다.

저장소 루트에서 Blender 5.1로 실행하는 예:

```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.1\blender.exe' -b --python Tools/Export/export_characters.py -- Pilot
& 'C:\Program Files\Blender Foundation\Blender 5.1\blender.exe' -b --python Tools/Export/export_plane.py
```
