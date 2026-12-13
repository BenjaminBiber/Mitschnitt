namespace Mitschnitt.Core.Onboarding;

/// <summary>Quellen eines Typs für den Schritt „Quellen prüfen“.</summary>
/// <param name="Type">Typ wie in <c>sources.type</c>, z. B. <c>HN_STORIES</c>.</param>
/// <param name="Total">Anzahl Quellen.</param>
/// <param name="Enabled">Davon eingeschaltet.</param>
/// <param name="Labels">Anzeigenamen der eingeschalteten Quellen.</param>
public sealed record OnboardingSourceGroup(string Type, int Total, int Enabled, IReadOnlyList<string> Labels);
