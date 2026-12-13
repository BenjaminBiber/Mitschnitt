using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Prompts;

namespace Mitschnitt.Core.Tests.Claude;

public sealed class SchemaValidatorTests
{
    private const string ListSchema = """
        {
          "type": "object",
          "required": ["items"],
          "properties": {
            "items": {
              "type": "array", "minItems": 1, "maxItems": 2,
              "items": {
                "type": "object",
                "required": ["title", "score", "kind"],
                "properties": {
                  "title": { "type": "string", "minLength": 2, "maxLength": 5 },
                  "score": { "type": "integer", "minimum": 0, "maximum": 10 },
                  "kind": { "enum": ["news", "tool"] },
                  "note": { "type": ["string", "null"] }
                },
                "additionalProperties": false
              }
            }
          }
        }
        """;

    [Fact]
    public void Probe_Schema_akzeptiert_ok()
    {
        var schema = new PromptLibrary().GetSchema("probe").Json;

        Assert.Empty(SchemaValidator.Validate("""{"ok": true}""", schema));
        Assert.Equal(["$.ok: fehlt"], SchemaValidator.Validate("{}", schema));
        Assert.Equal(["$.ok: erwartet boolean, erhalten string"], SchemaValidator.Validate("""{"ok": "ja"}""", schema));
        Assert.Equal(["$.extra: nicht erlaubt"], SchemaValidator.Validate("""{"ok": true, "extra": 1}""", schema));
    }

    [Fact]
    public void Gueltige_Liste_besteht()
    {
        Assert.Empty(SchemaValidator.Validate(
            """{"items":[{"title":"KI","score":3,"kind":"news","note":null},{"title":"Tool","score":10.0,"kind":"tool"}]}""",
            ListSchema));
    }

    [Fact]
    public void Verletzungen_werden_mit_Pfad_gemeldet()
    {
        var errors = SchemaValidator.Validate(
            """{"items":[{"title":"x","score":1.5,"kind":"blog"},{"title":"zu lang","score":11,"kind":"news","x":1},{"score":0,"kind":"news","title":"ab"}]}""",
            ListSchema);

        Assert.Equal(
        [
            "$.items: mehr als 2 Einträge",
            "$.items[0].title: kürzer als 2 Zeichen",
            "$.items[0].score: erwartet integer, erhalten number",
            """$.items[0].kind: nicht in ["news", "tool"]""",
            "$.items[1].title: länger als 5 Zeichen",
            "$.items[1].score: größer als 10",
            "$.items[1].x: nicht erlaubt",
        ], errors);
    }

    [Fact]
    public void Leere_Liste_und_falscher_Wurzeltyp()
    {
        Assert.Equal(["$.items: weniger als 1 Einträge"], SchemaValidator.Validate("""{"items":[]}""", ListSchema));
        Assert.Equal(["$: erwartet object, erhalten array"], SchemaValidator.Validate("[]", ListSchema));
    }

    [Fact]
    public void Kein_JSON_ist_eine_Verletzung()
    {
        var error = Assert.Single(SchemaValidator.Validate("{kaputt", ListSchema));
        Assert.StartsWith("$: kein gültiges JSON", error);
    }
}
