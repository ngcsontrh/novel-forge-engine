using NovelForgeEngine.API.Dtos;

namespace NovelForgeEngine.API.Services;

/// <summary>
/// Provides health and model status responses for system endpoints.
/// </summary>
internal interface ISystemApiService
{
    /// <summary>
    /// Returns current service health and the list of models loaded in memory.
    /// </summary>
    HealthResponse GetHealth();

    /// <summary>
    /// Returns all configured models along with their availability and load status.
    /// </summary>
    ModelsResponse GetModels();
}
