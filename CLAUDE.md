# DTPlayer

HTML 디지털 트윈(three.js 단일 HTML) → Unity 전용 변환기 & 3D 플레이어. Unity (URP) + C#, PC(Windows). 뷰어 환경은 LEGOBuilder(D:\github\ahnch1\LEGOBuilder)에서 이식.
첫 대상: doc/ATI_AXCS_통합트윈_3D_공유용.html (doc/ 는 저장소에 넣지 않음, doc/README.md 만)

## 구조

- DTPlayer.sln (dotnet · VS2022 · VSCode): Unity 와 무관한 코드
  - src/DTPlayer.Core (netstandard2.1): 순수 C#, UnityEngine 비의존. AppInfo · Polyfills
    - Scene: DtScene (.dtscene.json 모델: 탭 · 노드 트리 · 메시 · 재질 · 텍스처(PNG base64) · 라벨 · HTML 시점 · 공정 · 공정 클립(Clips: 노드별 위치 · 회전 · 크기 · 보임 · 재질 키), 형식 판 2), DtSceneJson (Newtonsoft, camelCase, 형식 이름 · 판 검사), ThreeAxes (three.js 오른손 Y 위 mm → Unity 왼손 Y 위 m: z 뒤집기 · 쿼터니언 (−x, −y, z, w) · 감김 뒤집기. 원본 월드 (X, Y 깊이, Z 높이) → Unity (X, Z, Y)), SceneStats, Keyframes (키 줄이기 · 보간: 위치/크기 선형, 회전 nlerp, 보임/재질 유지 — 변환기와 Unity 가 같이 씀)
    - View: ViewMath (궤도 시점 · 맞춤 거리 · FromLookAt = HTML 카메라 위치/목표 → yaw · pitch · 거리), Lighting (프리셋 트윈(기본) · 낮 · 스튜디오 · 저녁, 그림자 단계)
    - 빌드하면 DLL · PDB 를 unity/Assets/Plugins/DTPlayer/ 로 복사 (CopyToUnity, 저장소에 넣지 않음)
  - src/DTPlayer.Converter (net8.0, 실행 파일 dtconvert): HTML → .dtscene.json
    - 방식: HTML 을 headless Edge/Chrome 에서 실제로 실행 (HeadlessBrowser: 임시 프로필 · DevTools 프로토콜 웹소켓) → Js/exporter.js 가 three.js 장면 그래프를 훑어 JSON (three 좌표 그대로) → SceneConverter 가 Unity 좌표로
    - TwinHtml: 하네스 HTML = three.js 뒤에 Js/prehook.js (만들어지는 THREE.Scene 기록, 대비책) + 탭 스크립트의 "let cam, renderer, controls" 앞에 window.__DT__ = { TABS, U, USUB, asmU, asmS } (탭 이름 · 시점 · 라벨 · 공정). 원본은 안 바꿈. HTML 판이 바뀌어 훅 자리가 없으면 씬만 내보냄 (경고)
    - exporter.js: 탭마다 페이지 루프와 같은 첫 상태 (유닛 setState(0, 0), Assemble 은 유닛 (0, 0.45) · 서브유닛 (0, 0)) 로 놓고 내보냄. 같은 형상 · 재질 · 텍스처는 하나로. userData.info(출처) · cut/fill(인큐베이터 절개) 보존. 광원은 노드로만 (Unity 는 자체 조명)
    - 공정 애니메이션: 탭마다 페이지 재생과 같은 순서로 setState(공정, 진행률) 을 초당 rate(기본 15)번 표본 → 바뀐 노드만 기록. AnimationBuilder 가 움직이는 노드 · 채널을 골라 공정별 클립으로 (움직이는 노드는 모든 클립에 첫 키 → 아무 공정으로 바로 이동 가능), 직선 구간 키는 줄임
    - SceneConverter: 정점 색 선(GridHelper)은 색별 서브메시 + 단색 재질로 나눔. MeshBasic/LineBasic = Unlit, 나머지 Lit. 거칠기 → 매끄러움 = 1 − rough
    - 명령줄: convert <입력.html> [-o 출력] [--browser 경로] [--timeout 초] [--rate 표본/초, 0 = 애니메이션 없음] [--raw 원본내보내기.json] [--harness 하네스.html] · info <씬.dtscene.json>. 출력 기본 = unity/Assets/StreamingAssets/Scenes/<입력 이름>.dtscene.json
  - tests/DTPlayer.Core.Tests (net8.0, xUnit): 좌표 변환 · 하네스 훅 · 변환기(작은 가짜 내보내기) · JSON 왕복 · 키프레임 · 공정 클립
- unity/: Unity 6.7 LTS (6000.7.0f1), LEGOBuilder 의 unity/ 에서 ProjectSettings · Packages · Assets/Settings(URP) · Main 씬을 복사 (제품 DTPlayer, 앱 ID com.dtplayer.app, productGUID 새로)
  - 패키지: URP 17.7.0 · Input System 6.7.0 · Newtonsoft.Json 3.2.2 · uGUI
  - Assets/DTPlayer/Scripts (이름공간 DTPlayer.App, C# 9)
    - PlayerApp: 시작점 (씬에 스스로 붙음, 로그 "DTPlayer v버전 시작"). 처음 여는 것 = -dtScene 경로 (.dtscene.json 또는 .html) → 없으면 보관함 · 앱 씬 중 가장 최근 것. Load(경로) = (HTML 이면 변환) → 백그라운드에서 JSON 읽기 → SceneBuilder 갈아 끼움 (언제든 다른 트윈 열기).
    - TwinSources: 보관함 = 문서\DTPlayer (HTML · .dtscene.json 을 넣으면 목록에) + StreamingAssets/Scenes. HTML 은 dtconvert 로 persistentDataPath/Converted 에 변환 (HTML 이 더 새것이거나 형식 판이 다를 때만 다시). 변환기 = -dtConverter → 실행 파일 옆 Converter/dtconvert.exe → 저장소 src/DTPlayer.Converter/bin/*/net8.0
    - 탭 전환 = 배경색 + HTML 등각 시점. 카메라 세로 시야각 38° (HTML 과 같음)
    - PlayerApp.CommandLine: -dtScene · -dtTab 키|번호 · -dtView HTML시점 · -dtPreset · -dtOrtho · -dtLabels ess|size|other|all · -dtCode · -dtCut · -dtStep 공정(0부터) · -dtProgress 0~1 · -dtSpeed 배속 · -dtPlay · -dtConverter 경로 · -dtClick x,y · -dtCapture 파일.png (UI 없음) · -dtShot 파일.png (찍고 종료)
    - Render/StepPlayer: 공정 재생 (HTML 스텝 플레이어처럼 끝나면 다음 공정, 마지막 뒤 처음). Seek(공정, 초) · Progress · Speed
    - Render/SceneBuilder: 탭마다 GameObject 트리 (처음 볼 때 만듦, 한 탭만 켬). 노드마다 NodeTag (원본 번호 · 출처 정보 · cut/fill). 광원 노드는 안 만듦. SetCut = 절개 보기. MeshFactory (형상 공유, 클릭 판정용 정점 보관) · MaterialFactory (Resources/Materials 의 틀 복사 → 색 · 금속성 · 매끄러움 · 양면(_Cull) · 텍스처 · 발광. three 처럼 transparent 가 꺼져 있으면 opacity 무시)
    - View/CameraRig · ViewerInput · SceneLighting · AppSettings (LEGOBuilder 에서 이식; CameraRig 에 SetBounds · LookAt 추가, 입력은 상자 선택 뺌, F11 전체 화면) · Picker (충돌체 없이 경계 상자 → 삼각형 광선 검사, 부모로 올라가며 출처 정보) · OpenPanel (O 키: 트윈 열기 목록 · 보관함 3초마다 확인, 새 HTML 이 들어오면 알림) · PlaybackBar (공정 재생 막대: 이전 · 재생 · 다음 · 처음 · 진행 막대 · 속도 0.25~32×, Space · ← → · Home) · LabelOverlay (HTML 라벨: 필수 · 크기 · 기타 · 코드명, 겹치면 위로) · PlayerHud (임시 IMGUI: 탭 · 공통 시점 · HTML 시점 · 라벨/절개 · 공정 목록 · 부품 정보 · 상태 줄) · Ui
  - Assets/DTPlayer/Resources/Materials: DT_Lit_Opaque · DT_Lit_Transparent · DT_Lit_Emissive · DT_Unlit_Opaque · DT_Unlit_Transparent (메뉴 DTPlayer › Setup › Create Materials 로 만듦)
  - Assets/DTPlayer/Editor: BuildMenu (메뉴 DTPlayer › Build › Windows → unity/Builds/Windows/DTPlayer.exe + Converter/ (dotnet publish 한 dtconvert, 앱이 HTML 을 바로 엶: .NET 8 런타임 · Edge 필요)) · MaterialSetup
  - Assets/StreamingAssets/Scenes: 변환 결과 (저장소에 넣지 않음, dtconvert 로 다시 만듦)

## 규칙

- 변환 로직(형식 · 좌표 · JSON)은 Core/Converter 에, Unity 쪽은 렌더링 · 입력 · UI 만
- 좌표 규약: three(x, y, z) → Unity (x, y, −z) / 1000. HTML 트윈 원본 월드 (X, Y 깊이 +후면, Z 높이) → Unity (X, Z, Y). 정면(작업자 쪽, −Y) = Unity −z
- Core 는 UnityEngine · Windows 전용 API 금지, 최신 C# 가능 (dotnet 이 컴파일)
- Unity 스크립트는 C# 9: 파일 범위 namespace · global using · ImplicitUsings 불가
- Unity 스크립트 폴더 이름에 Editor 를 쓰지 않음 (편집기 전용으로 빌드에서 빠짐)
- 버전 · 패키지 버전은 Directory.Build.props 한 곳에서 관리 (Unity 앱 버전은 Player Settings 에서 따로)
- 파일당 300줄 이하, UI와 로직 분리

## 빌드/검증

- 처음 한 번, Unity 를 열기 전에: dotnet build DTPlayer.sln (Core DLL 이 있어야 Unity 스크립트가 컴파일됨)
- dotnet test tests/DTPlayer.Core.Tests
- 변환: dotnet run --project src/DTPlayer.Converter -- convert "doc/ATI_AXCS_통합트윈_3D_공유용.html" (Edge 필요, 약 6초)
- 재질 틀 (처음 한 번 · 틀을 바꿀 때): Unity.exe -batchmode -quit -nographics -projectPath unity -executeMethod DTPlayer.App.EditorTools.MaterialSetup.CreateAll -logFile unity/Logs/setup.log
- Windows 빌드: Unity.exe -batchmode -quit -nographics -projectPath unity -executeMethod DTPlayer.App.EditorTools.BuildMenu.BuildWindows -logFile unity/Logs/build-windows.log
  - 확인: unity/Builds/Windows/DTPlayer.exe -dtTab u1 -dtShot 파일.png -logFile <로그> → 로그에 "DTPlayer v0.1 시작" · "씬 열기"
- Unity 에디터 경로: C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe (.vscode/settings.json 의 dtplayer.unityEditor)
- batchmode 는 Unity 편집기에서 프로젝트가 열려 있으면 실패 → 편집기에서는 메뉴 DTPlayer › …

## 다음 단계 (아직 없음)

- 클리핑 평면(단면 보기) · 패널/갠트리/외부 장비 묶음 토글 · Android (StreamingAssets 는 UnityWebRequest 로 읽어야 함)

## 주의

- 사용자 대화는 한국어
