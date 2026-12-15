using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace DTPlayer.Core.Scene;

/// <summary>.dtscene.json 읽기 · 쓰기 (이름은 camelCase, 열거형은 글자, 기본값은 생략)</summary>
public static class DtSceneJson
{
    public const string Extension = ".dtscene.json";

    static readonly JsonSerializerSettings Settings = new()
    {
        ContractResolver = new CamelCasePropertyNamesContractResolver(),
        Converters = { new StringEnumConverter(new CamelCaseNamingStrategy()) },
        DefaultValueHandling = DefaultValueHandling.Include,
        NullValueHandling = NullValueHandling.Ignore,
        Formatting = Formatting.None,
        FloatFormatHandling = FloatFormatHandling.DefaultValue,
    };

    public static string Write(DtScene scene) => JsonConvert.SerializeObject(scene, Settings);

    public static void Write(DtScene scene, TextWriter writer)
    {
        var serializer = JsonSerializer.Create(Settings);
        serializer.Serialize(writer, scene);
    }

    /// <summary>읽고 형식 확인 (형식 이름이 다르거나 더 새 판이면 예외)</summary>
    public static DtScene Read(string json)
    {
        using var reader = new StringReader(json);
        return Read(reader);
    }

    public static DtScene Read(TextReader text)
    {
        using var reader = new JsonTextReader(text);
        var scene = JsonSerializer.Create(Settings).Deserialize<DtScene>(reader)
            ?? throw new InvalidDataException("빈 씬 파일");
        if (scene.Format != DtScene.FormatName) throw new InvalidDataException($"씬 형식이 아님: {scene.Format}");
        if (scene.Version > DtScene.CurrentVersion) throw new InvalidDataException($"더 새 판의 씬 (v{scene.Version}) — 플레이어를 올리세요");
        return scene;
    }
}
