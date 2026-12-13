using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Speech;

public sealed class PronunciationEditorTests : TempDatabase
{
    private readonly PronunciationRepository _repository;
    private readonly PronunciationEditor _editor;

    public PronunciationEditorTests()
    {
        _repository = new PronunciationRepository(Database);
        _editor = new PronunciationEditor(_repository);
    }

    [Fact]
    public void Add_legt_an_und_List_liefert_nach_Begriff()
    {
        var added = _editor.Add(Parse("{\"term\":\" Claude \",\"spoken\":\"Klod\"}"));
        _editor.Add(Parse("{\"term\":\"API\",\"spoken\":\"A P I\",\"enabled\":false}"));

        Assert.True(added.Id > 0);
        Assert.Equal("Claude", added.Term);
        Assert.True(added.Enabled);
        Assert.Equal(["API", "Claude"], _editor.List().Select(p => p.Term));
        Assert.False(_editor.List()[0].Enabled);
    }

    [Fact]
    public void Doppelter_Begriff_ist_CONFLICT_andere_Schreibweise_nicht()
    {
        _editor.Add(Parse("{\"term\":\"Claude\",\"spoken\":\"Klod\"}"));

        var error = Assert.Throws<BridgeException>(() => _editor.Add(Parse("{\"term\":\"Claude\",\"spoken\":\"Klaude\"}")));
        _editor.Add(Parse("{\"term\":\"claude\",\"spoken\":\"klod\"}"));

        Assert.Equal(BridgeErrorCodes.Conflict, error.Code);
        Assert.Equal(2, _editor.List().Count);
    }

    [Theory]
    [InlineData("{\"term\":\"\",\"spoken\":\"x\"}")]
    [InlineData("{\"term\":\"x\"}")]
    [InlineData("{\"term\":\"x\",\"spoken\":\"y\",\"enabled\":\"ja\"}")]
    public void Ungueltige_Eingaben_sind_VALIDATION(string json)
    {
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => _editor.Add(Parse(json))).Code);
    }

    [Fact]
    public void Update_aendert_und_behaelt_den_Schalter_ohne_Angabe()
    {
        var entry = _editor.Add(Parse("{\"term\":\"GPT\",\"spoken\":\"G P T\",\"enabled\":false}"));

        var updated = _editor.Update(Parse($"{{\"id\":{entry.Id},\"term\":\"GPT\",\"spoken\":\"Dschi Pi Ti\"}}"));
        var toggled = _editor.Update(Parse($"{{\"id\":{entry.Id},\"term\":\"GPT\",\"spoken\":\"Dschi Pi Ti\",\"enabled\":true}}"));

        Assert.False(updated.Enabled);
        Assert.Equal("Dschi Pi Ti", _repository.Get(entry.Id)!.Spoken);
        Assert.True(toggled.Enabled);
        Assert.True(_repository.Get(entry.Id)!.Enabled);
    }

    [Fact]
    public void Update_auf_vorhandenen_Begriff_ist_CONFLICT()
    {
        _editor.Add(Parse("{\"term\":\"A\",\"spoken\":\"a\"}"));
        var b = _editor.Add(Parse("{\"term\":\"B\",\"spoken\":\"b\"}"));

        var error = Assert.Throws<BridgeException>(() => _editor.Update(Parse($"{{\"id\":{b.Id},\"term\":\"A\",\"spoken\":\"b\"}}")));

        Assert.Equal(BridgeErrorCodes.Conflict, error.Code);
    }

    [Fact]
    public void Unbekannte_ID_ist_NOT_FOUND()
    {
        Assert.Equal(BridgeErrorCodes.NotFound, Assert.Throws<BridgeException>(() => _editor.Update(Parse("{\"id\":99,\"term\":\"x\",\"spoken\":\"y\"}"))).Code);
        Assert.Equal(BridgeErrorCodes.NotFound, Assert.Throws<BridgeException>(() => _editor.Delete(Parse("{\"id\":99}"))).Code);
    }

    [Fact]
    public void Delete_entfernt()
    {
        var entry = _editor.Add(Parse("{\"term\":\"X\",\"spoken\":\"Ix\"}"));

        Assert.Equal(entry.Id, _editor.Delete(Parse($"{{\"id\":{entry.Id}}}")));
        Assert.Empty(_editor.List());
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
