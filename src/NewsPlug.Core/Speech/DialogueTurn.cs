namespace NewsPlug.Core.Speech;

/// <summary>Ein Redebeitrag im Dialogskript.</summary>
public sealed record DialogueTurn(DialogueSpeaker Speaker, string Text);
