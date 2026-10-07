# MAYDAY — Substance 3D Painter 재질 원본

`MAYDAY_SurfaceMasters.spp`는 Adobe Substance 3D Painter에서 작성한 16종 공통 표면 재질 라이브러리입니다. 수피, 잎, 마른 모래, 젖은 모래, 바위, 풀밭, 목재, 페인트, 금속, 직물, 고무, 가죽, 피부, 콘크리트, 아스팔트, 종이를 포함합니다.

각 Texture Set은 Substance 기본 재질, MAYDAY 색상·거칠기·금속성 조정, 마스크를 사용한 햇빛에 바랜 흔적과 미세한 마모의 세 레이어로 구성됩니다. 게임 모델마다 별도 UV 페인팅을 한 프로젝트는 아니며, 재사용하는 표면 원본입니다. 모델의 기존 색상과 무인도 설정을 유지하는 방식으로 연결했습니다.

## 출력과 게임 연결

- Painter 출력: `Assets/MaydayIslands/Art/PainterSurfaces/`의 2048×2048 BaseColor, Normal(OpenGL), Roughness, Metallic, Height PNG. Normal과 Height 원본은 16비트입니다.
- 일반 모델: BaseColor의 색 변화, Painter 금속성·거칠기·높이·노멀을 기존 모델 셰이더에 연결합니다. 직물·피부는 모델 UV를 사용하고 다른 표면은 트라이플래너 투영을 사용합니다.
- 나무·잎: Painter 수피·잎의 색, 높이, 거칠기를 연결합니다. 잎맥과 얇은 가장자리의 투과 정보는 기존 나뭇잎 구조에 맞게 런타임 맵에 결합합니다.
- 섬 지형: 모래·바위·풀·수피 높이와 거칠기를 RGBA 채널로 묶어 기존 지형의 재질 가중치와 젖은 해안 표현에 연결합니다.
- 런타임 채널 묶음은 8비트 PNG이며, Painter의 개별 16비트 원본은 그대로 보관합니다. 유리의 투명도, 발광 및 기존 바다 셰이더는 각각의 기존 재질 설정을 사용합니다.

## 후속 편집

Painter에서 `.spp`를 열어 각 Texture Set의 레이어를 수정합니다. 원본 맵을 같은 이름으로 다시 내보낸 뒤 `Tools/SubstancePainter/pack_runtime.py`로 런타임 채널을 묶고 Unity 메뉴 `Tools > Mayday > Art > Apply Painter Materials Without Review`로 연결을 저장합니다. Painter 원격 내보내기용 도구는 `send.py` 및 `export_saved.py`입니다.

이번 작업에서는 테스트, Play Mode, 빌드, 미리보기 렌더링, 시각적 검수를 수행하지 않았습니다.

## 이번 저장 상태

Unity 편집기의 자동 가져오기가 모래 재질 단계에서 멈춰, `save_asset_bindings.py`로 텍스처 가져오기 설정과 169개 재질 파일의 연결을 직접 저장했습니다. 기존 GUID, 모델 색상, 원래 텍스처 연결은 유지합니다. 편집기의 다음 새로고침에서 이 소스 파일들이 반영됩니다. 가져오기 완료와 화면 결과를 검수하지 않았으며, 저장 작업 기록은 `Artifacts/PainterSurfaces-20261007/saved.json`에 있습니다.
