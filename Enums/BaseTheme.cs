using System.Text.Json.Serialization;

namespace libQBAvalonia.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<BaseTheme>))]
public enum BaseTheme
{
    Light,
    Dark,
}
