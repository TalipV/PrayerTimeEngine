using System.Text.Json;
using PrayerTimeEngine.Core.Domain.ConfigurationManagement.DTOs;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Interfaces;

namespace PrayerTimeEngine.Core.Domain.ConfigurationManagement;

public class ConfigurationImportExportService(IProfileRepository profileRepository) : IConfigurationImportExportService
{
    private readonly IProfileRepository _profileRepository = profileRepository;

    /// <summary>Shared: the options cache the type metadata, which would be built again per instance.</summary>
    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        WriteIndented = true
    };

    public string SerializeConfiguration(Configuration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration, nameof(configuration));

        var configDTO = ConfigurationMapper.ToConfigurationDTO(configuration);
        return JsonSerializer.Serialize(configDTO, s_jsonOptions);
    }

    public async Task<Configuration> Import(string content, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content, nameof(content));

        ConfigurationDTO configDTO = JsonSerializer.Deserialize<ConfigurationDTO>(content, s_jsonOptions);
        var configuration = ConfigurationMapper.ToConfiguration(configDTO);

        await _profileRepository.SaveProfiles(configuration.Profiles, cancellationToken).ConfigureAwait(false);

        return configuration;
    }
}
