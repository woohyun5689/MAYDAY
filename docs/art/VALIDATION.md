# 에셋 검증 — 2026-09-23

Blender 5.1.2에서 변환하고 저장소에 지정된 Unity 6000.3.15f1 / URP 17.3에서 실제 임포트·렌더링을 실행했다.

| 검사 | 결과 |
|---|---|
| 캐릭터·동작 수 | 4종, 95개 클립 |
| 비행기 | 50개 부품 메시, 29,826 삼각형, 2초 프로펠러 루프 |
| Unity 구성 | 5개 프리팹, Generic Avatar, 모든 Controller 상태·재질 연결 통과 |
| Unity 애니메이션 | 30fps, 96개 클립의 길이·루프 설정·커브 존재 검사 통과 |
| Unity 포즈 | 캐릭터 475포즈 + 비행기 5포즈, 비정상 좌표 없음 |
| Unity DQ | 캐릭터 475포즈 모두 DQ 경로 사용, fallback 없음 |
| 정면·크기 | +Z 정면 확인, 캐릭터 약1.8m, 비행기20×6.5×18m |
| 소품 | 상자·렌치·지도 7개, 별도 메시·소켓·상태별 표시 연결 |
| 실제 화면 | 아래 Unity 캡처에서 재질, 의상·부츠, 소품 위치 확인 |

![Unity 에셋 확인](UnityAssetReview.png)

`UnityImportValidation.json`과 `UnityPoseValidation.json`은 최종 Unity 실행 결과다. 에디터 렌더링은 첫 프레임의 재질 상수 버퍼가 갱신될 시간을 확보한 뒤 캡처했다.

Blender 왕복 검사는 `Tools/Validation/character_fbx_roundtrip_report.json`, 비행기는 `Tools/Export/reports/plane_reimport_report.json`을 참고한다. 캐릭터 검사는 동작 중 본 행렬뿐 아니라 **REST 기준 행렬과 실제 변형된 정점**을 함께 비교한다. 이 검증으로 발견한 본 생성 순서 문제를 수정했다. 새 본의 길이를 먼저 설정한 뒤 원본 기준 행렬을 복사하며, exporter가 기준 행렬의 오차를 즉시 검사한다.

DQ 수식 자체는 Blender와 최대 약0.0066mm 차이였다(`Tools/Validation/dq_formula_validation.json`). 게임용 정적 modifier 베이크는 일부 의상 두께의 변형 결과를 미세하게 바꾼다. 최대 차이는 Forager의 ClimbStep 19프레임 어깨끈에서 **0.9503mm**였고, 원본의 `ARMATURE → SOLIDIFY(13mm) → BEVEL` 순서를 FBX에서 REST 두께·bevel 베이크 후 스키닝으로 바꾸면서 생긴다. 정점 비교는 이 순서 차이를 명시해 1mm 허용값을 사용한다. 본·REST 기준의 더 엄격한 허용값은 유지했다. 단순 스키닝 부츠·반바지의 같은 포즈 차이는 약0.005mm 수준이다.

원본 `.blend`는 다시 저장하거나 수정하지 않고 복사했다. 내보낸 캐릭터 JSON에 입력 원본의 SHA256이 남아 있다. 프리팹에는 게임 이동·충돌·아이템 소유권 시스템이 포함되지 않으며, 이 검증은 기존 게임 전체의 회귀 검사나 출시 성능 인증이 아니다.

## 재현

Unity를 닫고 저장소 루트에서 실행한다. 첫 명령은 제공 재질·Controller·프리팹을 재생성한다.

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe' -batchmode -nographics -projectPath (Get-Location).Path -executeMethod Mayday.Editor.MaydayDeliveryReview.SetupProbeBatch -logFile art-validation.log
& 'C:\Program Files\Blender Foundation\Blender 5.1\blender.exe' -b --python-exit-code 1 --python Tools/Validation/audit_character_fbx_roundtrip.py
```

Unity의 `Mayday.Editor.MaydayDeliveryReview.FullReviewBatch`는 같은 검증 뒤 실제 렌더 이미지와 확인 씬까지 만든다. 렌더링 시에는 `-nographics`를 사용하지 않는다.
