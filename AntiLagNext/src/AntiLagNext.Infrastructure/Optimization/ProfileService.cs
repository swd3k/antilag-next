using AntiLagNext.Core.Abstractions;
using AntiLagNext.Core.Enums;
using AntiLagNext.Core.Models;
using AntiLagNext.Core.Plugins;
using AntiLagNext.Infrastructure.Safety;
using AntiLagNext.Infrastructure.Services;
using AntiLagNext.Infrastructure.Storage;
using AntiLagNext.Infrastructure.Tweaks;

namespace AntiLagNext.Infrastructure.Optimization;

/// <summary>
/// Применение / откат профиля: ядро (timer/power/gpu/…) + catalog latency tweaks + enabled extension plugins.
/// System mutations run under <see cref="SystemMutationGate"/>.
/// </summary>
public sealed class ProfileService : IProfileService
{
    private readonly ISafetyService _safety;
    private readonly ITimerManager _timer;
    private readonly IPowerManager _power;
    private readonly ICoreParkingManager _parking;
    private readonly IGameModeManager _gameMode;
    private readonly IMemoryManager _memory;
    private readonly IGpuManager _gpu;
    private readonly IBackupService _backup;
    private readonly IPluginCatalog _plugins;
    private readonly SystemMutationGate _mutationGate;
    private readonly RegistryTweakEngine _tweakEngine;

    /// <summary>
    /// Last successful/partial apply "What changed" snapshot. Cleared on <see cref="RevertAsync"/>.
    /// UI reads via <c>engine.Profiles</c> cast to <see cref="ProfileService"/> or <c>EngineBootstrap.LastApplySummary</c>.
    /// </summary>
    public ApplyChangeSummary? LastApplySummary { get; private set; }

    public ProfileService(
        ISafetyService safety,
        ITimerManager timer,
        IPowerManager power,
        ICoreParkingManager parking,
        IGameModeManager gameMode,
        IMemoryManager memory,
        IGpuManager gpu,
        IBackupService backup,
        IPluginCatalog plugins,
        SystemMutationGate mutationGate,
        RegistryTweakEngine tweakEngine)
    {
        _safety = safety;
        _timer = timer;
        _power = power;
        _parking = parking;
        _gameMode = gameMode;
        _memory = memory;
        _gpu = gpu;
        _backup = backup;
        _plugins = plugins;
        _mutationGate = mutationGate;
        _tweakEngine = tweakEngine;
    }

    public Task<OperationResult> ApplyAsync(OptimizationProfile profile, CancellationToken cancellationToken = default)
        => _mutationGate.RunAsync(() => ApplyCoreAsync(profile, cancellationToken), cancellationToken);

    public async Task<OperationResult> RevertAsync(CancellationToken cancellationToken = default)
    {
        var result = await _mutationGate.RunAsync(() => _safety.ResetAllAsync(cancellationToken), cancellationToken)
            .ConfigureAwait(false);
        // Clear "What changed" whether full reset succeeded or not — user asked to leave optimized state.
        LastApplySummary = null;
        return result;
    }

    private async Task<OperationResult> ApplyCoreAsync(OptimizationProfile profile, CancellationToken cancellationToken)
    {
        if (profile == null)
            return OperationResult.Fail("Profile is not set.");
        if (ApplySessionGuard.HasIncompleteApply())
            return OperationResult.Fail(
                "A previous apply still needs recovery. Run Reset all before applying another profile.",
                code: "recovery_pending");

        var messages = new List<string>();
        var errors = new List<string>();

        // Track only successfully applied pieces for ApplyChangeSummary
        bool okTimer = false;
        bool okPower = false;
        bool okParking = false;
        bool okGameMode = false;
        bool okHags = false;
        bool okGpu = false;
        bool okMemory = false;
        var appliedTweaks = new List<TweakDefinition>();
        var appliedPluginIds = new List<string>();

        // 1. Safety backup
        var before = await _safety.BeforeChangesAsync($"Activate profile '{profile.Name}'", cancellationToken);
        // T? for unconstrained T=Guid is not Nullable<Guid> — Value is Guid
        if (!before.Success || before.Value == Guid.Empty)
            return OperationResult.Fail("Could not prepare safety backup.", detail: before.Detail ?? before.Message);

        Guid sessionId = before.Value;

        try
        {
            // The marker and the empty session backup must both be durable before any mutation.
            ApplySessionGuard.MarkBegin(sessionId, $"Activate profile '{profile.Name}'");

            // Привязка сессии к менеджерам, умеющим snapshot
            if (_gameMode is GameModeManager gmm) gmm.BindBackupSession(sessionId);
            if (_gpu is GpuManager gpuMgr) gpuMgr.BindBackupSession(sessionId);

            // 2. Power scheme
            if (profile.EnablePowerScheme)
            {
                var source = _power.GetCurrentPowerSource();

                // Snapshot current scheme AC+DC so Reset can restore, even if we skip the switch.
                var schemeBefore = _power.GetActiveScheme();
                if (schemeBefore.Success)
                {
                    SnapshotPower(sessionId, schemeBefore.Value, PowerGuids.SubProcessor, PowerGuids.ProcessorMinimumState, true);
                    SnapshotPower(sessionId, schemeBefore.Value, PowerGuids.SubProcessor, PowerGuids.ProcessorMinimumState, false);
                    SnapshotPower(sessionId, schemeBefore.Value, PowerGuids.SubProcessor, PowerGuids.ProcessorMaximumState, true);
                    SnapshotPower(sessionId, schemeBefore.Value, PowerGuids.SubProcessor, PowerGuids.ProcessorMaximumState, false);
                    SnapshotPower(sessionId, schemeBefore.Value, PowerGuids.SubPciExpress, PowerGuids.PciExpressAspm, true);
                    SnapshotPower(sessionId, schemeBefore.Value, PowerGuids.SubPciExpress, PowerGuids.PciExpressAspm, false);
                }

                if (source == PowerSource.Dc)
                {
                    messages.Add("On battery: skipped power-scheme switch / min CPU 100% / ASPM-off (DC indexes never written).");
                }
                else
                {
                    Guid target = profile.UseUltimatePerformance
                        ? PowerGuids.SchemeUltimatePerformance
                        : PowerGuids.SchemeHighPerformance;

                    var set = _power.SetActiveScheme(target);
                    if (!set.Success && profile.UseUltimatePerformance)
                    {
                        set = _power.SetActiveScheme(PowerGuids.SchemeHighPerformance);
                        messages.Add("Ultimate Performance unavailable — using High Performance.");
                    }
                    if (set.Success)
                    {
                        messages.Add(set.Message);
                        okPower = true;
                    }
                    else errors.Add(set.Message);

                    // Min/Max processor 100% + ASPM Off — AC index only (never poison DC).
                    var active = _power.GetActiveScheme();
                    if (active.Success)
                    {
                        SnapshotPower(sessionId, active.Value, PowerGuids.SubProcessor, PowerGuids.ProcessorMinimumState, true);
                        SnapshotPower(sessionId, active.Value, PowerGuids.SubProcessor, PowerGuids.ProcessorMaximumState, true);
                        SnapshotPower(sessionId, active.Value, PowerGuids.SubPciExpress, PowerGuids.PciExpressAspm, true);
                        _power.WriteAcOnly(active.Value, PowerGuids.SubProcessor, PowerGuids.ProcessorMinimumState, 100);
                        _power.WriteAcOnly(active.Value, PowerGuids.SubProcessor, PowerGuids.ProcessorMaximumState, 100);
                        _power.WriteAcOnly(active.Value, PowerGuids.SubPciExpress, PowerGuids.PciExpressAspm, 0);
                    }
                }
            }

            // 3. Core parking
            if (profile.EnableCoreParkingControl)
            {
                var scheme = _power.GetActiveScheme();
                if (scheme.Success)
                {
                    SnapshotPower(sessionId, scheme.Value, PowerGuids.SubProcessor, PowerGuids.ProcessorCoreParkingMinCores, true);
                    SnapshotPower(sessionId, scheme.Value, PowerGuids.SubProcessor, PowerGuids.ProcessorCoreParkingMinCores, false);
                    var park = _parking.ApplyMode(scheme.Value, profile.CoreParkingMode);
                    if (park.Success)
                    {
                        messages.Add(park.Message);
                        okParking = true;
                    }
                    else errors.Add(park.Message);
                }
            }

            // 4. Timer
            if (profile.EnableTimer)
            {
                double timerMs = profile.TimerTargetMs;
                if (double.IsNaN(timerMs) || double.IsInfinity(timerMs))
                    timerMs = 0.5;
                timerMs = Math.Clamp(timerMs, 0.5, 15.6);
                var tune = await _timer.TuneAsync(timerMs, cancellationToken);
                if (tune.Success)
                {
                    messages.Add(tune.Message);
                    okTimer = true;
                }
                else errors.Add(tune.Message);
            }

            // 5. Game Mode / HAGS
            if (profile.EnableGameModeTweak)
            {
                var gameModeResult = _gameMode.SetGameMode(enabled: true, disableGameDvr: true);
                if (gameModeResult.Success)
                {
                    messages.Add(gameModeResult.Message);
                    okGameMode = true;
                }
                else errors.Add(gameModeResult.Message);
            }
            if (profile.EnableHags)
            {
                var hags = _gameMode.SetHags(true);
                if (hags.Success)
                {
                    messages.Add(hags.Message);
                    okHags = true;
                }
                else errors.Add(hags.Message);
            }

            // 6. GPU
            if (profile.EnableGpuLowLatency)
            {
                var gpu = _gpu.SetLowLatencyMode(true);
                if (gpu.Success)
                {
                    messages.Add(gpu.Message);
                    okGpu = true;
                }
                else errors.Add(gpu.Message);
                if (profile.MaxPreRenderedFrames > 0)
                {
                    var prf = _gpu.SetMaxPreRenderedFrames(profile.MaxPreRenderedFrames);
                    if (prf.Success) messages.Add(prf.Message); else errors.Add(prf.Message);
                }

                // NVIDIA multi-path DPC (Winrift-inspired) — Gaming / Max only
                if (profile.Kind is ProfileKind.Gaming or ProfileKind.MaxPerformance)
                {
                    var dpc = _gpu.SetNvidiaPerCpuCoreDpc(true);
                    if (dpc.Success) messages.Add(dpc.Message);
                    else errors.Add(dpc.Message);
                }
            }

            // 6b. Aggressive GPU preemption off — Max Performance only (opt-in risk)
            if (profile.Kind == ProfileKind.MaxPerformance && profile.EnableGpuLowLatency)
            {
                var prep = _gpu.SetGpuPreemption(enabled: false);
                if (prep.Success) messages.Add(prep.Message);
                else errors.Add(prep.Message);
            }

            // 7. Memory cleanup (одноразовая при активации)
            if (profile.EnableMemoryCleanup)
            {
                var mem = _memory.EmptyWorkingSets(profile.MemoryCleanupExclusions);
                if (mem.Success)
                {
                    messages.Add(mem.Message);
                    okMemory = true;
                }
                else errors.Add(mem.Message);
            }

            // 7b. Catalog latency tweaks (Winrift-inspired; Safe+Moderate for Gaming/Max/Office subset)
            var catalogTweaks = TweakCatalog.ForProfile(profile.Kind);
            if (catalogTweaks.Count > 0)
            {
                var tweaks = await _tweakEngine.ApplyAsync(
                    catalogTweaks, sessionId, cancellationToken, appliedTweaks);
                if (tweaks.Success) messages.Add(tweaks.Message);
                else errors.Add(tweaks.Message);
            }

            // 8. Extension plugins (network, input, …) — after core, same backup session
            var pluginCtx = new PluginApplyContext
            {
                Profile = profile,
                BackupSessionId = sessionId,
                CancellationToken = cancellationToken,
                IsReCalibrate = false
            };
            var plugins = await _plugins.ApplyEnabledExtensionsAsync(pluginCtx, appliedPluginIds);
            if (plugins.Success) messages.Add(plugins.Message);
            else errors.Add(plugins.Message);

            // 9. Commit backup
            var commit = _safety.CommitChanges(sessionId);
            if (!commit.Success)
                errors.Add(commit.Message);

            // 9b. What-changed summary (only pieces that actually succeeded)
            var appliedFlags = new OptimizationProfile
            {
                Id = profile.Id,
                Name = profile.Name,
                Kind = profile.Kind,
                Description = profile.Description,
                EnableTimer = okTimer,
                TimerTargetMs = profile.TimerTargetMs,
                EnablePowerScheme = okPower,
                UseUltimatePerformance = profile.UseUltimatePerformance,
                EnableCoreParkingControl = okParking,
                CoreParkingMode = profile.CoreParkingMode,
                EnableGameModeTweak = okGameMode,
                EnableHags = okHags,
                EnableMemoryCleanup = okMemory,
                EnableGpuLowLatency = okGpu,
                MaxPreRenderedFrames = profile.MaxPreRenderedFrames,
            };
            LastApplySummary = ApplyChangeSummaryBuilder.FromProfile(
                appliedFlags, appliedTweaks, appliedPluginIds);

            // 10. ActiveState only on full success — partial apply must not claim "active"
            if (errors.Count == 0)
            {
                // Store stable UI id (gaming/office/max) so UI can localize the name
                ActiveStateStore.MarkActive(OptimizationProfile.UiId(profile.Kind));
                if (commit.Success)
                    ApplySessionGuard.MarkComplete();
                return OperationResult.Ok(
                    $"Profile '{profile.Name}' applied. " + string.Join(" ", messages));
            }

            // Clear the marker only if the partial result was durably committed.
            ActiveStateStore.MarkInactive();
            if (commit.Success)
                ApplySessionGuard.MarkComplete();
            return OperationResult.Fail(
                $"Profile '{profile.Name}' applied partially.",
                detail: string.Join("; ", errors) + " | " + string.Join(" ", messages),
                code: "partial_apply");
        }
        catch (Exception ex)
        {
            try { _safety.CommitChanges(sessionId); } catch { /* best-effort */ }
            // Leave incomplete marker so next start can recover
            LastApplySummary = null;
            return OperationResult.Fail("Profile apply failed.", detail: ex.Message, ex: ex, code: "apply_failed");
        }
    }

    private void SnapshotPower(Guid sessionId, Guid scheme, Guid sub, Guid setting, bool isAc)
    {
        var read = _power.ReadValue(scheme, sub, setting, isAc);
        if (!read.Success)
            throw new InvalidOperationException(
                $"Could not snapshot power setting {scheme}/{sub}/{setting} (AC={isAc}): {read.Message}");

        _backup.SnapshotPowerValue(sessionId, new PowerBackupEntry
        {
            SchemeGuid = scheme.ToString(),
            SubGroupGuid = sub.ToString(),
            SettingGuid = setting.ToString(),
            IsAc = isAc,
            OriginalValue = read.Value
        });
    }
}
