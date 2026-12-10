namespace NewsPlug.Core.Pipeline;

/// <summary>Claude ist nicht nutzbar (fehlt, nicht angemeldet): der Lauf endet mit <c>BLOCKED</c>.</summary>
public sealed class RunBlockedException(string message) : Exception(message);
