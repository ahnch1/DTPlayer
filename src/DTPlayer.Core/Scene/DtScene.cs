using Newtonsoft.Json;

namespace DTPlayer.Core.Scene;

/// <summary>
/// 트윈 씬 (.dtscene.json): HTML 트윈(three.js)을 변환기가 내보낸 결과. Unity 가 그대로 읽어 GameObject 로 만든다.
///   좌표 = Unity 규약 (왼손 · Y 위 · 미터). 회전 = 쿼터니언 (x, y, z, w). 원본 월드(X 가로, Y 깊이, Z 높이, mm) 와는
///   Unity (x, y, z) = (X, Z, Y) / 1000.
///   형상 · 재질 · 텍스처는 목록에 한 번씩, 노드는 번호로 가리킴. 탭(유닛 · 서브유닛 · 조립)마다 뿌리 노드 하나.
/// </summary>
public sealed class DtScene
{
    public const string FormatName = "dtplayer-scene";
    public const int CurrentVersion = 2;   // 2: 탭별 공정 클립 (Clips)

    public string Format { get; set; } = FormatName;
    public int Version { get; set; } = CurrentVersion;
    public string Title { get; set; } = "";
    /// <summary>판 표시 (예: "공유용 — Sub-unit 1세션 축소안(...)")</summary>
    public string Edition { get; set; } = "";
    public DtSource Source { get; set; } = new();
    public List<DtTab> Tabs { get; set; } = new();
    public List<DtNode> Nodes { get; set; } = new();
    public List<DtMesh> Meshes { get; set; } = new();
    public List<DtMaterial> Materials { get; set; } = new();
    public List<DtTexture> Textures { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

/// <summary>원본 HTML 정보 (어떤 파일에서 언제 어떤 변환기로)</summary>
public sealed class DtSource
{
    public string File { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Bytes { get; set; }
    public string ConvertedAt { get; set; } = "";
    public string Converter { get; set; } = "";
}

/// <summary>탭 하나 = 따로 보는 씬 (Unit 1 · Sub-unit A · Unit Assemble …)</summary>
public sealed class DtTab
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsSub { get; set; }
    /// <summary>배경색 "#RRGGBB" (없으면 앱 기본)</summary>
    public string? Background { get; set; }
    public int Root { get; set; } = -1;
    /// <summary>미리 정한 시점 (iso · front · rear · side · top · deck · gantry · portL · portR · amr · store)</summary>
    public Dictionary<string, DtView> Views { get; set; } = new();
    public List<DtLabel> Labels { get; set; } = new();
    public List<DtStep> Steps { get; set; } = new();
    /// <summary>공정마다 클립 하나 (Steps 와 같은 순서). 비었으면 움직임 없음</summary>
    public List<DtClip> Clips { get; set; } = new();
}

/// <summary>
/// 공정 하나의 움직임: 노드별 트랙. 이 탭에서 한 번이라도 움직이는 노드는 모든 클립에 트랙이 있고 첫 키가 t = 0
/// (어느 공정으로 건너뛰어도 바로 그 상태가 됨).
/// </summary>
public sealed class DtClip
{
    /// <summary>길이 (초, 속도 1×)</summary>
    public float Duration { get; set; }
    public List<DtTrack> Tracks { get; set; } = new();
}

/// <summary>
/// 노드 하나의 키프레임 (Unity 좌표, 클립 시작 기준 초). 위치 · 크기 = 직선 보간, 회전 = 구면 보간, 보임 · 재질 = 다음 키까지 유지.
/// 채널은 이 탭에서 바뀌는 것만 있음.
/// </summary>
public sealed class DtTrack
{
    public int Node { get; set; }
    public float[]? PositionTimes { get; set; }
    /// <summary>키마다 xyz</summary>
    public float[]? Positions { get; set; }
    public float[]? RotationTimes { get; set; }
    /// <summary>키마다 xyzw</summary>
    public float[]? Rotations { get; set; }
    public float[]? ScaleTimes { get; set; }
    public float[]? Scales { get; set; }
    public float[]? VisibleTimes { get; set; }
    public bool[]? Visible { get; set; }
    public float[]? MaterialTimes { get; set; }
    /// <summary>키마다 서브메시별 재질 번호</summary>
    public int[][]? Materials { get; set; }
}

/// <summary>카메라 위치 · 바라보는 점 (Unity 좌표, m)</summary>
public sealed class DtView
{
    public float[] Position { get; set; } = new float[3];
    public float[] Target { get; set; } = new float[3];
}

/// <summary>화면 라벨 (HTML 오버레이): 위치(Unity 좌표, m) · 글 · 코드명 · 분류</summary>
public sealed class DtLabel
{
    public float[] Position { get; set; } = new float[3];
    public string Text { get; set; } = "";
    /// <summary>코드명 표기 (없으면 Text)</summary>
    public string? Code { get; set; }
    /// <summary>색 분류 (red · org · blue …, HTML 의 CSS 클래스)</summary>
    public string? Style { get; set; }
    /// <summary>size = 크기 라벨, 그 밖 = 기타</summary>
    public string? Kind { get; set; }
    /// <summary>필수 라벨 (기본 표시 묶음)</summary>
    public bool Essential { get; set; }
    /// <summary>속한 묶음 (ext · top …): 그 묶음을 숨기면 같이 숨김</summary>
    public string? Group { get; set; }
}

/// <summary>공정 스텝 설명 (움직임은 같은 번호의 Clips)</summary>
public sealed class DtStep
{
    public string No { get; set; } = "";
    public string Name { get; set; } = "";
    public string What { get; set; } = "";
    public string Where { get; set; } = "";
    /// <summary>원본 재생 시간 (초, 속도 1×)</summary>
    public float Duration { get; set; }
}

public enum DtNodeKind { Group, Mesh, Lines, Light }

/// <summary>씬 노드: 부모 기준 위치 · 회전 · 크기 + (메시면) 형상 · 재질</summary>
public sealed class DtNode
{
    public string Name { get; set; } = "";
    public DtNodeKind Kind { get; set; }
    public float[]? Position { get; set; }
    /// <summary>쿼터니언 (x, y, z, w). 없으면 회전 없음</summary>
    public float[]? Rotation { get; set; }
    public float[]? Scale { get; set; }
    public bool Hidden { get; set; }
    public int Mesh { get; set; } = -1;
    /// <summary>서브메시별 재질 번호</summary>
    public int[]? Materials { get; set; }
    public int RenderOrder { get; set; }
    /// <summary>클릭하면 보이는 출처 정보 (없으면 부모의 것)</summary>
    public DtInfo? Info { get; set; }
    /// <summary>절개 보기 때 숨김 (예: "inc" = 인큐베이터 옆면)</summary>
    public string? Cut { get; set; }
    /// <summary>절개 보기 때만 보임</summary>
    public string? Fill { get; set; }
    public DtLight? Light { get; set; }
    public int[]? Children { get; set; }

    [JsonIgnore] public bool IsRenderable => Mesh >= 0 && (Kind == DtNodeKind.Mesh || Kind == DtNodeKind.Lines);
}

public sealed class DtInfo
{
    public string Name { get; set; } = "";
    public string Source { get; set; } = "";
    public string Note { get; set; } = "";
}

public sealed class DtLight
{
    /// <summary>HemisphereLight · DirectionalLight · AmbientLight …</summary>
    public string Type { get; set; } = "";
    public string Color { get; set; } = "#FFFFFF";
    public string? Ground { get; set; }
    public float Intensity { get; set; }
}

public enum DtTopology { Triangles, Lines }

/// <summary>
/// 형상: Unity Mesh 와 같은 배열 (정점 xyz · 법선 xyz · uv · 서브메시별 인덱스). 삼각형은 Unity 앞면 방향(시계 방향)으로 맞춰 둠.
/// </summary>
public sealed class DtMesh
{
    public DtTopology Topology { get; set; }
    public float[] Vertices { get; set; } = Array.Empty<float>();
    public float[]? Normals { get; set; }
    public float[]? Uvs { get; set; }
    /// <summary>서브메시마다 인덱스 목록 (재질 번호는 노드의 Materials[i])</summary>
    public List<int[]> Submeshes { get; set; } = new();

    [JsonIgnore] public int VertexCount => Vertices.Length / 3;
}

public enum DtShading { Lit, Unlit }

/// <summary>재질: 색 · 불투명도 · 금속성 · 매끄러움 · 양면 · 텍스처</summary>
public sealed class DtMaterial
{
    public DtShading Shading { get; set; }
    /// <summary>"#RRGGBB" (sRGB)</summary>
    public string Color { get; set; } = "#FFFFFF";
    public float Opacity { get; set; } = 1f;
    public bool Transparent { get; set; }
    public bool DoubleSided { get; set; }
    public float Metallic { get; set; }
    public float Smoothness { get; set; } = 0.35f;
    public string? Emission { get; set; }
    public float EmissionIntensity { get; set; }
    public int Texture { get; set; } = -1;
    /// <summary>이 값보다 알파가 작으면 버림 (0 = 안 버림)</summary>
    public float AlphaCutoff { get; set; }
    public bool DepthWrite { get; set; } = true;
    /// <summary>원본 재질 형식 (MeshStandardMaterial …)</summary>
    public string Origin { get; set; } = "";
}

/// <summary>텍스처: PNG (base64). 이미지 아래쪽이 v = 0 (Unity 규약)</summary>
public sealed class DtTexture
{
    public int Width { get; set; }
    public int Height { get; set; }
    public string Png { get; set; } = "";
}
