# Unity 가져오기

`Assets/MAYDAY` 폴더 전체를 Unity 프로젝트의 `Assets` 아래로 복사합니다. 제공된 프리팹을 바로 사용하고, FBX/JSON을 바꿔 다시 생성할 때 **MAYDAY > Setup**, 검사할 때 **MAYDAY > Validate Generated Assets**를 실행합니다. 프리팹이 없는 첫 복사 상태에서도 Setup으로 생성합니다. 에디터 재실행이나 임포트만으로 기존 프리팹을 덮어쓰지 않습니다. Unity 2022.3 / Unity 6의 Generic 리그 API를 사용합니다. 현재 렌더 파이프라인이 URP이면 URP/Lit, 기본 파이프라인이면 Standard 재질을 생성합니다. 프로젝트 설정은 바꾸지 않습니다.

생성되는 `Prefabs/<Role>.prefab`을 씬에 놓고 실행합니다. 캐릭터 기본 동작은 Idle이며, 비행기는 PropellerLoop입니다. `Controllers`, `Materials`, `Prefabs`는 JSON/FBX로부터 재생성되는 결과이므로 게임 전용 수정본은 이 폴더 밖에 복제해 사용하세요. 입력 FBX, 원본 Blender 파일은 수정하지 않습니다.

```csharp
using Mayday;
// actor는 씬에 놓은 캐릭터 프리팹의 MaydayActor 컴포넌트입니다.
actor.Play("Walk");                 // 또는 "Pilot_Walk"
actor.Play("Lift", fadeSeconds: 0); // 원본 접촉 포즈를 정확히 확인하는 하드 컷
actor.Play("CarryWalk");
actor.Play("PutDown");
```

게임 이동, 입력, 충돌, 낙하 물리는 포함하지 않습니다. 동작의 `speed`는 메타데이터상의 이동 속도이며 Animator 재생 배속이 아닙니다. 걷기/달리기는 제자리 동작입니다. 회전, 점프와 오르기에는 원본 Root 이동이 있으므로 캐릭터 프리팹은 `Apply Root Motion`을 켭니다. 물리 컨트롤러와 결합할 때에는 게임에서 `OnAnimatorMove`로 deltaPosition/deltaRotation을 소비하거나 루트 이동 정책을 정하세요. Forager의 ClimbStep은 0.22m 단차 / 0.24m 전진용 애니메이션입니다.

캐릭터 프리팹의 `MaydayDualQuaternionSkin`은 재생 중 원본 Blender의 볼륨 보존 스키닝을 CPU에서 계산합니다. 이를 위해 캐릭터 FBX의 Read/Write를 켭니다. 컴포넌트를 끄면 Unity 기본 선형 스키닝으로 돌아가며, 이 경우 크게 굽힌 어깨와 다리의 형태가 원본과 달라질 수 있습니다. 에디터 정지 상태에서는 기본 SkinnedMeshRenderer가 보이며, 볼륨 보존 결과는 Play 모드에서 확인합니다. 같은 캐릭터를 많이 표시하는 게임은 대상 기기에서 CPU 비용을 확인하세요.

소품 FBX는 `Prop` 본 아래에 붙고 액션 상태 진입 시 표시가 전환됩니다(0 없음, 1 상자, 2 렌치, 3 지도). 직접 Animator.Play를 호출해도 상태의 MaydayPropState가 적용됩니다. 교차 페이드는 포즈를 혼합하므로 짧은 소품 접촉 장면의 정확한 확인에는 fadeSeconds=0을 사용하세요. 한 번 재생하는 동작 뒤의 다음 상태 선택은 게임 코드에서 담당합니다.

현재 FBX의 Prop 본 축과 정적 소품 축을 맞추기 위해 소품의 기본 로컬 회전은 X=-90도입니다. 이는 Unity에서 확인한 본의 휴식 자세 축 보정이며 동작 중 회전을 없애지 않습니다. 다른 축으로 다시 내보낼 때 JSON props 항목의 `rotationEuler:[x,y,z]`로 보정값을 명시할 수 있습니다.

각 JSON의 firstFrame/lastFrame은 원본 구간을 나타냅니다. Unity 임포트는 이름이 일치하는 FBX take의 실제 시작/끝을 사용하며, 선택적으로 importFirstFrame/importLastFrame을 지정할 수 있습니다. 반복의 마지막 중복 포즈도 유지하며 길이는 `(lastFrame-firstFrame)/fps`입니다. 자동 loop-pose 보정이나 압축으로 원본 접촉을 바꾸지 않습니다.

배치 검증 진입점: `Mayday.Editor.MaydaySetup.SetupAndValidateBatch`. 검사 결과는 프로젝트 `Library/MAYDAY_Validation.json`에 기록됩니다. 4개 캐릭터, 총 95개 클립, Generic Avatar, 클립 길이/프레임률/루프, 프리팹 상태 수와 소품 연결, 재질 리맵을 검사합니다. 비행기 manifest가 포함되면 함께 검사합니다.
