using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Bridge;

public sealed class BridgePayloadTests
{
    [Fact]
    public void Liest_positive_ID()
    {
        Assert.Equal(12, BridgePayload.RequireId(Parse("{\"id\":12}")));
        Assert.Equal(3, BridgePayload.RequireId(Parse("{\"runId\":3}"), "runId"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"id\":0}")]
    [InlineData("{\"id\":-1}")]
    [InlineData("{\"id\":1.5}")]
    [InlineData("{\"id\":\"12\"}")]
    [InlineData("[12]")]
    public void Ungueltige_ID_ist_VALIDATION(string json)
    {
        var error = Assert.Throws<BridgeException>(() => BridgePayload.RequireId(Parse(json)));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Fact]
    public void Fehlendes_payload_ist_VALIDATION()
    {
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => BridgePayload.RequireId(null)).Code);
    }

    [Fact]
    public void Text_wird_gekuerzt_und_geprueft()
    {
        Assert.Equal("abc", BridgePayload.RequireString(Parse("{\"t\":\"  abc \"}"), "t"));
        Assert.Null(BridgePayload.OptionalText(Parse("{\"t\":\"   \"}"), "t"));
        Assert.Null(BridgePayload.OptionalText(Parse("{\"t\":null}"), "t"));
        Assert.Null(BridgePayload.OptionalText(null, "t"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"t\":\"\"}")]
    [InlineData("{\"t\":5}")]
    [InlineData("{\"t\":\"zu lang\"}")]
    public void Ungueltiger_Text_ist_VALIDATION(string json)
    {
        var error = Assert.Throws<BridgeException>(() => BridgePayload.RequireString(Parse(json), "t", maxLength: 5));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Fact]
    public void Liest_optionalen_Monat()
    {
        Assert.Equal("2026-03", BridgePayload.OptionalMonth(Parse("{\"month\":\"2026-03\"}")));
        Assert.Null(BridgePayload.OptionalMonth(null));
        Assert.Null(BridgePayload.OptionalMonth(Parse("{}")));
        Assert.Null(BridgePayload.OptionalMonth(Parse("{\"month\":null}")));
    }

    [Theory]
    [InlineData("{\"month\":\"2026-13\"}")]
    [InlineData("{\"month\":\"2026-3\"}")]
    [InlineData("{\"month\":\"März\"}")]
    [InlineData("{\"month\":202603}")]
    public void Ungueltiger_Monat_ist_VALIDATION(string json)
    {
        var error = Assert.Throws<BridgeException>(() => BridgePayload.OptionalMonth(Parse(json)));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Fact]
    public void Wahrheitswert_mit_Vorgabe()
    {
        Assert.True(BridgePayload.OptionalBool(Parse("{\"b\":true}"), "b", false));
        Assert.False(BridgePayload.OptionalBool(Parse("{}"), "b", false));
        Assert.True(BridgePayload.OptionalBool(Parse("{\"b\":null}"), "b", true));
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => BridgePayload.OptionalBool(Parse("{\"b\":1}"), "b", false)).Code);
    }

    [Fact]
    public void Unterobjekt()
    {
        Assert.Equal(JsonValueKind.Object, BridgePayload.OptionalObject(Parse("{\"o\":{}}"), "o")?.ValueKind);
        Assert.Null(BridgePayload.OptionalObject(Parse("{}"), "o"));
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => BridgePayload.OptionalObject(Parse("{\"o\":[]}"), "o")).Code);
    }

    [Fact]
    public void Optionale_Felder_lesen_Text_und_Wahrheitswert()
    {
        var payload = Parse("{\"value\":\"a\",\"label\":null,\"on\":true,\"off\":false}");

        Assert.Equal("a", BridgePayload.OptionalString(payload, "value"));
        Assert.Null(BridgePayload.OptionalString(payload, "label"));
        Assert.Null(BridgePayload.OptionalString(payload, "missing"));
        Assert.True(BridgePayload.RequireBool(payload, "on"));
        Assert.False(BridgePayload.OptionalBool(payload, "off"));
        Assert.Null(BridgePayload.OptionalBool(payload, "missing"));
    }

    [Fact]
    public void Falscher_Feldtyp_oder_fehlender_Wahrheitswert_ist_VALIDATION()
    {
        var payload = Parse("{\"value\":3,\"on\":\"ja\"}");

        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => BridgePayload.OptionalString(payload, "value")).Code);
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => BridgePayload.OptionalBool(payload, "on")).Code);
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => BridgePayload.RequireBool(payload, "missing")).Code);
    }

    [Fact]
    public void Liest_optionalen_Text()
    {
        Assert.Equal("C:\\P", BridgePayload.OptionalString(Parse("{\"path\":\"C:\\\\P\"}"), "path"));
        Assert.Null(BridgePayload.OptionalString(Parse("{\"path\":null}"), "path"));
        Assert.Null(BridgePayload.OptionalString(Parse("{}"), "path"));
        Assert.Null(BridgePayload.OptionalString(null, "path"));
        Assert.Equal(BridgeErrorCodes.Validation,
            Assert.Throws<BridgeException>(() => BridgePayload.OptionalString(Parse("{\"path\":1}"), "path")).Code);
    }

    [Theory]
    [InlineData("{\"name\":\"KI\"}", "KI")]
    [InlineData("{\"name\":null}", null)]
    [InlineData("{}", null)]
    public void Optionaler_Text(string json, string? expected)
    {
        Assert.Equal(expected, BridgePayload.OptionalString(Parse(json), "name"));
        Assert.Null(BridgePayload.OptionalString(null, "name"));
    }

    [Fact]
    public void Optionaler_Text_muss_Text_sein()
    {
        var error = Assert.Throws<BridgeException>(() => BridgePayload.OptionalString(Parse("{\"name\":5}"), "name"));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Fact]
    public void Liest_Wahrheitswert()
    {
        Assert.True(BridgePayload.RequireBool(Parse("{\"selected\":true}"), "selected"));
        Assert.False(BridgePayload.RequireBool(Parse("{\"selected\":false}"), "selected"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"selected\":1}")]
    [InlineData("{\"selected\":\"true\"}")]
    public void Ungueltiger_Wahrheitswert_ist_VALIDATION(string json)
    {
        var error = Assert.Throws<BridgeException>(() => BridgePayload.RequireBool(Parse(json), "selected"));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Theory]
    [InlineData("{\"value\":\"UP\"}", RatingValue.Up)]
    [InlineData("{\"value\":\"DOWN\"}", RatingValue.Down)]
    [InlineData("{\"value\":null}", null)]
    public void Liest_Enum_oder_null(string json, RatingValue? expected)
    {
        Assert.Equal(expected, BridgePayload.RequireNullableEnum<RatingValue>(Parse(json), "value"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"value\":\"up\"}")]
    [InlineData("{\"value\":\"MAYBE\"}")]
    [InlineData("{\"value\":1}")]
    [InlineData("{\"value\":true}")]
    public void Ungueltiges_Enum_ist_VALIDATION(string json)
    {
        var error = Assert.Throws<BridgeException>(() => BridgePayload.RequireNullableEnum<RatingValue>(Parse(json), "value"));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Fact]
    public void Enum_ohne_payload_ist_VALIDATION()
    {
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => BridgePayload.RequireNullableEnum<RatingValue>(null, "value")).Code);
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
