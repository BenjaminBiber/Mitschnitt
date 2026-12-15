using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Onboarding;

/// <summary>
/// Ersteinrichtung (contracts/ui-contract.md › Ersteinrichtung): liefert den Stand für den Assistenten und schließt ihn ab.
/// Abschließen verlangt mindestens <see cref="MinInterests"/> ausgewählte Themen (data-model.md › Interessenthema.selected),
/// ein vorhandenes Claude-Konto und einen vorhandenen Ausgabeordner, falls einer angegeben ist. Erst danach startet ein Lauf.
/// </summary>
public sealed class OnboardingService(
    SettingsStore settings,
    InterestRepository interests,
    ChannelRepository channels,
    SourceRepository sources,
    ProjectRepository projects,
    ISecretStore secrets,
    Func<string, ClaudeProfile?> resolveProfile,
    SettingsValidator? validator = null)
{
    /// <summary>Mindestzahl ausgewählter Themen.</summary>
    public const int MinInterests = 3;

    private readonly SettingsStore _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly InterestRepository _interests = interests ?? throw new ArgumentNullException(nameof(interests));
    private readonly ChannelRepository _channels = channels ?? throw new ArgumentNullException(nameof(channels));
    private readonly SourceRepository _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly ProjectRepository _projects = projects ?? throw new ArgumentNullException(nameof(projects));
    private readonly ISecretStore _secrets = secrets ?? throw new ArgumentNullException(nameof(secrets));
    private readonly Func<string, ClaudeProfile?> _resolveProfile = resolveProfile ?? throw new ArgumentNullException(nameof(resolveProfile));
    private readonly SettingsValidator _validator = validator ?? new SettingsValidator();

    /// <summary>Aktueller Stand.</summary>
    /// <exception cref="InvalidDataException">Einstellungen und Sicherungskopie sind unlesbar.</exception>
    public OnboardingState State()
    {
        var current = _settings.Load();
        return new OnboardingState
        {
            Completed = current.OnboardingCompleted,
            MinInterests = MinInterests,
            SelectedInterests = _interests.ListSelected().Count,
            ClaudeProfile = current.Claude.Profile,
            Sources = [.. _sources.List()
                .GroupBy(s => s.Type)
                .OrderBy(g => g.Key)
                .Select(g => new OnboardingSourceGroup(
                    DbValue.FromEnum(g.Key),
                    g.Count(),
                    g.Count(s => s.Enabled),
                    [.. g.Where(s => s.Enabled).Select(s => s.Label ?? s.Value)]))],
            Projects = _projects.List().Count,
            SpeechProvider = ProviderName(current.Speech.Provider),
            ElevenLabsConfigured = _secrets.Has(ElevenLabsDialogSynthesizer.SecretService),
            OutputFolder = string.IsNullOrWhiteSpace(current.OutputFolder) ? null : current.OutputFolder,
        };
    }

    /// <summary>Prüft die Eingaben, speichert sie und markiert die Ersteinrichtung als abgeschlossen.</summary>
    /// <exception cref="BridgeException"><c>VALIDATION</c> mit verständlichem Text.</exception>
    public OnboardingState Complete(OnboardingInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var selected = _interests.ListSelected().Count;
        if (selected < MinInterests)
        {
            throw new BridgeException(BridgeErrorCodes.Validation,
                $"Bitte mindestens {MinInterests} Themen auswählen – bisher {(selected == 1 ? "ist 1 Thema" : $"sind {selected} Themen")} ausgewählt.");
        }

        var current = _settings.Load();
        var profileKey = string.IsNullOrWhiteSpace(input.ClaudeProfile) ? current.Claude.Profile : input.ClaudeProfile.Trim();
        var profile = _resolveProfile(profileKey)
            ?? throw new BridgeException(BridgeErrorCodes.Validation, $"Das Claude-Konto „{profileKey}“ gibt es nicht.");

        var provider = input.SpeechProvider is null ? current.Speech.Provider : ParseProvider(input.SpeechProvider);
        var key = input.ElevenLabsKey?.Trim();
        var hasKey = !string.IsNullOrEmpty(key) || _secrets.Has(ElevenLabsDialogSynthesizer.SecretService);
        if (provider == SpeechProvider.Elevenlabs && !hasKey)
        {
            throw new BridgeException(BridgeErrorCodes.Validation,
                "Für ElevenLabs bitte einen Schlüssel eingeben – oder die Windows-Stimme wählen.");
        }

        var folder = string.IsNullOrWhiteSpace(input.OutputFolder) ? null : input.OutputFolder.Trim();
        var updated = current with
        {
            OnboardingCompleted = true,
            Claude = current.Claude with { Profile = profile.ConfigDirectory is null ? ClaudeCheckService.StandardKey : profile.Name },
            Speech = current.Speech with { Provider = provider },
            OutputFolder = folder,
        };

        var errors = _validator.Validate(updated);
        if (errors.Count > 0)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, string.Join(" ", errors));
        }

        if (!string.IsNullOrEmpty(key))
        {
            _secrets.Set(ElevenLabsDialogSynthesizer.SecretService, key);
        }

        if (!current.OnboardingCompleted)
        {
            // Die Vorlagen-Kanäle entstehen pausiert; aktiv wird, wofür der Hörer Themen gewählt hat.
            var chosen = _interests.ListSelected().Select(i => i.ChannelId).ToHashSet();
            foreach (var channel in _channels.List().Where(c => !c.Active && chosen.Contains(c.Id)))
            {
                _channels.Update(channel with { Active = true });
            }
        }

        _settings.Save(updated);
        return State();
    }

    private static string ProviderName(SpeechProvider provider) => provider == SpeechProvider.Windows ? "windows" : "elevenlabs";

    private static SpeechProvider ParseProvider(string value) => value.Trim().ToLowerInvariant() switch
    {
        "elevenlabs" => SpeechProvider.Elevenlabs,
        "windows" => SpeechProvider.Windows,
        _ => throw new BridgeException(BridgeErrorCodes.Validation, "Sprachdienst muss „elevenlabs“ oder „windows“ sein."),
    };
}
