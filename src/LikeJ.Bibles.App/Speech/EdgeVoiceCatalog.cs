using System.Collections.ObjectModel;

namespace LikeJ.Bibles.App.Speech;

/// <summary>
/// Edge 線上語音的精選清單。語音代碼由微軟服務命名，和本機語音無關；
/// 只列穩定、常用的一般語音，避免把幾百個角色語音塞進下拉。
/// </summary>
public static class EdgeVoiceCatalog
{
    public static IReadOnlyList<SpeechVoice> All { get; } = new ReadOnlyCollection<SpeechVoice>(
    [
        // 台灣華語
        new("zh-TW-HsiaoChenNeural", "曉臻（台灣）", "zh-TW", "Female"),
        new("zh-TW-HsiaoYuNeural", "曉雨（台灣）", "zh-TW", "Female"),
        new("zh-TW-YunJheNeural", "雲哲（台灣）", "zh-TW", "Male"),

        // 中國華語
        new("zh-CN-XiaoxiaoNeural", "曉曉（中國）", "zh-CN", "Female"),
        new("zh-CN-XiaoyiNeural", "曉伊（中國）", "zh-CN", "Female"),
        new("zh-CN-YunxiNeural", "雲希（中國）", "zh-CN", "Male"),
        new("zh-CN-YunjianNeural", "雲健（中國）", "zh-CN", "Male"),
        new("zh-CN-YunyangNeural", "雲揚（中國）", "zh-CN", "Male"),

        // 美國英語
        new("en-US-AriaNeural", "Aria（美國）", "en-US", "Female"),
        new("en-US-JennyNeural", "Jenny（美國）", "en-US", "Female"),
        new("en-US-MichelleNeural", "Michelle（美國）", "en-US", "Female"),
        new("en-US-AvaNeural", "Ava（美國）", "en-US", "Female"),
        new("en-US-EmmaNeural", "Emma（美國）", "en-US", "Female"),
        new("en-US-GuyNeural", "Guy（美國）", "en-US", "Male"),
        new("en-US-ChristopherNeural", "Christopher（美國）", "en-US", "Male"),
        new("en-US-EricNeural", "Eric（美國）", "en-US", "Male"),
        new("en-US-RogerNeural", "Roger（美國）", "en-US", "Male"),
        new("en-US-SteffanNeural", "Steffan（美國）", "en-US", "Male"),
        new("en-US-AndrewNeural", "Andrew（美國）", "en-US", "Male"),
        new("en-US-BrianNeural", "Brian（美國）", "en-US", "Male"),

        // 英國英語
        new("en-GB-SoniaNeural", "Sonia（英國）", "en-GB", "Female"),
        new("en-GB-LibbyNeural", "Libby（英國）", "en-GB", "Female"),
        new("en-GB-RyanNeural", "Ryan（英國）", "en-GB", "Male"),
    ]);

    public static SpeechVoice? Resolve(string? name) =>
        All.FirstOrDefault(voice => string.Equals(voice.Name, name, StringComparison.OrdinalIgnoreCase));
}
