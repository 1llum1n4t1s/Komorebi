// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

using Avalonia.Controls;
using Avalonia.Media;

namespace Komorebi;

/// <summary>
/// Avalonia <see cref="Color"/>のJSON変換コンバーター。
/// 色を文字列表現（例: "#FF0000FF"）でシリアライズ/デシリアライズする。
/// </summary>
public class ColorConverter : JsonConverter<Color>
{
    /// <summary>
    /// JSON文字列からAvaloniaのColorを復元する。
    /// </summary>
    public override Color Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return Color.Parse(reader.GetString());
    }

    /// <summary>
    /// AvaloniaのColorをJSON文字列に変換する。
    /// </summary>
    public override void Write(Utf8JsonWriter writer, Color value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString());
    }
}

/// <summary>
/// Avalonia <see cref="GridLength"/>のJSON変換コンバーター。
/// ピクセル値のdoubleとしてシリアライズし、読み込み時はPixel単位のGridLengthに復元する。
/// </summary>
public class GridLengthConverter : JsonConverter<GridLength>
{
    /// <summary>
    /// JSON数値からPixel単位のGridLengthを生成する。
    /// </summary>
    public override GridLength Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var size = reader.GetDouble();
        // StarやAutoではなく、常にPixel単位で復元する（レイアウト状態の永続化用途）
        return new GridLength(size, GridUnitType.Pixel);
    }

    /// <summary>
    /// GridLengthのピクセル値をJSON数値として出力する。
    /// </summary>
    public override void Write(Utf8JsonWriter writer, GridLength value, JsonSerializerOptions options)
    {
        writer.WriteNumberValue(value.Value);
    }
}

/// <summary>
/// System.Text.Jsonのソース生成を使用したJSONシリアライズコンテキスト。
/// AOTコンパイル時にリフレクションを使わずにシリアライズを行うため、
/// アプリ内で永続化が必要な全モデル型をここに登録する。
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    IgnoreReadOnlyFields = true,
    IgnoreReadOnlyProperties = true,
    Converters = [
        typeof(ColorConverter),
        typeof(GridLengthConverter),
    ]
)]
[JsonSerializable(typeof(Models.ExternalToolCustomization))]
[JsonSerializable(typeof(Models.InteractiveRebaseJobCollection))]
[JsonSerializable(typeof(Models.JetBrainsState))]
[JsonSerializable(typeof(Models.ThemeOverrides))]
[JsonSerializable(typeof(Models.RepositorySettings))]
[JsonSerializable(typeof(Models.RepositoryUIStates))]
[JsonSerializable(typeof(List<Models.ConventionalCommitType>))]
[JsonSerializable(typeof(List<Models.LFSLock>))]
[JsonSerializable(typeof(List<Models.VisualStudioInstance>))]
[JsonSerializable(typeof(ViewModels.Preferences))]
[JsonSerializable(typeof(ViewModels.RepositoryNodeMinimalInfo))]
internal partial class JsonCodeGen : JsonSerializerContext { }
