using Daycord.Core.Application.Contracts;
using Daycord.Core.Application.Models;

namespace Daycord.Core.Application.Services;

/// <summary>
/// Application-level operations for saved report presets.
/// </summary>
public sealed class WorkReportPresetService
{
    private readonly IWorkReportPresetRepository _repository;

    public WorkReportPresetService(
        IWorkReportPresetRepository repository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(nameof(repository));
    }

    public Task<WorkReportPresetState> GetStateAsync(
        CancellationToken cancellationToken = default)
    {
        return _repository.GetStateAsync(cancellationToken);
    }

    /// <summary>
    /// Creates a user preset with the default duration format.
    /// </summary>
    public Task<WorkReportPresetState> CreatePresetAsync(
        string name,
        IReadOnlyCollection<WorkReportColumn> columns,
        CancellationToken cancellationToken = default)
    {
        return CreatePresetAsync(
            name,
            columns,
            WorkReportDurationFormat.HoursAndMinutes,
            cancellationToken);
    }

    /// <summary>
    /// Creates a user preset without modifying other presets.
    /// </summary>
    public async Task<WorkReportPresetState> CreatePresetAsync(
        string name,
        IReadOnlyCollection<WorkReportColumn> columns,
        WorkReportDurationFormat durationFormat,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var preset = new WorkReportPreset(
            Guid.NewGuid(),
            name,
            false,
            columns,
            durationFormat);

        await _repository.SavePresetAsync(
            preset,
            cancellationToken);

        return await _repository.GetStateAsync(
            cancellationToken);
    }

    /// <summary>
    /// Updates a preset without changing its duration format.
    /// </summary>
    public Task<WorkReportPresetState> UpdatePresetAsync(
        Guid presetId,
        string name,
        IReadOnlyCollection<WorkReportColumn> columns,
        CancellationToken cancellationToken = default)
    {
        return UpdatePresetAsync(
            presetId,
            name,
            columns,
            durationFormat: null,
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Saves the preset name, columns and duration format.
    /// A null duration format preserves the existing value.
    /// </summary>
    public async Task<WorkReportPresetState> UpdatePresetAsync(
        Guid presetId,
        string name,
        IReadOnlyCollection<WorkReportColumn> columns,
        WorkReportDurationFormat? durationFormat,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var state = await _repository.GetStateAsync(
            cancellationToken);

        var existing = state.Presets.FirstOrDefault(
            preset => preset.Id == presetId);

        if (existing is null)
        {
            throw new KeyNotFoundException(
                $"Report preset '{presetId}' was not found.");
        }

        var updated = new WorkReportPreset(
            existing.Id,
            name,
            existing.IsBuiltIn,
            columns,
            durationFormat ?? existing.DurationFormat);

        await _repository.SavePresetAsync(
            updated,
            cancellationToken);

        return await _repository.GetStateAsync(
            cancellationToken);
    }

    /// <summary>
    /// Selects a preset and persists that selection.
    /// </summary>
    public async Task<WorkReportPresetState> ActivatePresetAsync(
        Guid presetId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await _repository.SetActivePresetAsync(
            presetId,
            cancellationToken);

        return await _repository.GetStateAsync(
            cancellationToken);
    }

    /// <summary>
    /// Deletes a custom preset. The repository protects
    /// the built-in preset and maintains active selection.
    /// </summary>
    public async Task<WorkReportPresetState> DeletePresetAsync(
        Guid presetId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (presetId == WorkReportPreset.DefaultPresetId)
        {
            throw new InvalidOperationException(
                "The built-in report preset cannot be deleted.");
        }

        await _repository.DeletePresetAsync(
            presetId,
            cancellationToken);

        return await _repository.GetStateAsync(
            cancellationToken);
    }

    /// <summary>
    /// Restores the standard contract-work report.
    /// Custom presets remain saved for future reuse.
    /// </summary>
    public async Task<WorkReportPresetState> ResetAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await _repository.ResetToDefaultAsync(
            cancellationToken);

        return await _repository.GetStateAsync(
            cancellationToken);
    }
}